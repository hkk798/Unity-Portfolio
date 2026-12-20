Shader "Custom/CustomVolumeLight"
{
    Properties
    {
        _Steps               ("Ray March Steps",    Int)   = 32
        _MaxDistance         ("Max Distance",       Float) = 100.0
        _JitterVolumetric    ("Jitter",             Range(0,1)) = 1.0
        _Scattering          ("Scattering",         Range(-1,1)) = 0.0
        _Intensity           ("Intensity",          Float) = 1.0
        _Density             ("Density",            Range(0,5)) = 1.0
        _LightColor          ("Light Color",        Color) = (1,1,1,1)
        _SunDirection        ("Sun Direction",      Vector) = (1,1,1,0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue"          = "Overlay"
        }

        Pass
        {
            Name "VolumeLightPass"
            ZWrite Off
            ZTest  Always
            Cull   Off
            Blend  One Zero

            HLSLPROGRAM

            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            // 场景颜色：Blitter 在画全屏三角形前自动绑定为 _BlitTexture
            TEXTURE2D_X(_BlitTexture);
            // 3D 密度纹理（material.SetTexture 传入，可拖资产）
            TEXTURE3D(_FogTexture3D);
            SAMPLER(sampler_FogTexture3D);
            // 注意：sampler_PointClamp 是 URP 内置全局采样器，直接使用不用声明

            // 参数：运行时由 C# 的 material.SetInt/SetFloat/SetVector 覆盖
            int     _Steps;
            float   _MaxDistance;
            float   _JitterVolumetric;
            float   _Scattering;
            float   _Intensity;
            float   _Density;
            float4  _LightColor;
            float3  _SunDirection;          // 光传播方向，由 C# 传入（零向量=自动获取）

            // ★ 时域抖动开关：1 = 时域开启（抖动随时间变化），0 = 关闭（抖动静态）
            float   _TemporalJitter;


            float3 _FogCenter;   // 雾体积中心（C# 自动传）
            float3 _FogSize;     // 雾体积尺寸

            float  _NoiseSpeed;  // 雾流动速度（UV 滚动用，C# 传）

            // ============================================================
            // 窗户透射率（WindowTransmittanceFeature 每帧写入全局）
            // R 通道 = 透光率 1-alpha（太阳视角渲染），用于"光穿过玻璃"
            // ============================================================
            TEXTURE2D(_WindowTransmittance);
            float4x4 _WindowLightVP;   // 世界坐标 → 太阳视角UV 的矩阵（proj * view）


            // ============================================================
            // 顶点：全屏三角形（无需网格，GPU 按 SV_VertexID 生成 3 个顶点）
            // ============================================================
            struct Attributes
            {
                uint vertexID : SV_VertexID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv         = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            // ============================================================
            // 工具函数
            // ============================================================

            // 空间哈希：同一输入永远同一输出 → 抖动稳定不闪
            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float IGN(float2 pixelPos)
            {
                return frac(52.9829189 * frac(dot(pixelPos, float2(0.06711056, 0.00583715))));
            }

            // HG 相位函数：光被散射到某个方向上的概率分布
            float HenyeyGreenstein(float cosTheta, float g)
            {
                float g2 = g * g;
                float denominator = 1.0 + g2 - 2.0 * g * cosTheta;
                return (1.0 - g2) / (4.0 * PI * pow(max(denominator, 0.0001), 1.5));
            }

            // 世界坐标 → 屏幕 UV（遮挡检测用）
            float2 WorldToScreenPos(float3 posWS)
            {
                float4 posCS = TransformWorldToHClip(posWS);
                float2 uv = posCS.xy / posCS.w;
                uv = uv * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                    uv.y = 1.0 - uv.y;
                #endif
                return uv;
            }

            // 无 mip 的深度采样（遮挡检测需要精确深度）
            float GetDepthLevel0(float2 uv)
            {
                return _CameraDepthTexture.SampleLevel(sampler_CameraDepthTexture, uv, 0).r;
            }



            // 自动检测：采样点在雾体积内 → 密度1，窗外/墙外 → 密度0
            // 密度从 3D 纹理采样（material.SetTexture 传入，可拖资产/烘焙生成）
            float DensityAt(float3 posWS)
            {
                // 盒子区域（0~1）
                float3 d = abs(posWS - _FogCenter) - _FogSize * 0.5;
                float outside = max(max(d.x, d.y), d.z);
                float box = smoothstep(0.0, 0.3, -outside);

                // 世界坐标 → 雾体积局部 UV（0~1）
                float3 boxMin = _FogCenter - _FogSize * 0.5;
                float3 localUV = (posWS - boxMin) / max(_FogSize, 0.001);

                // ✨ 流动：UV 随时间偏移（_NoiseSpeed 控制速度，feature 里可调）
                // frac 让 UV 在 0~1 循环 → 雾在盒子里流动，不会跑出去
                float3 flowSpeed = float3(_NoiseSpeed, _NoiseSpeed * 0.5, _NoiseSpeed * 0.3);
                float3 movingUV = frac(localUV + _Time.y * flowSpeed);

                // 采样 3D 密度纹理（Point 采样保住尘埃颗粒，避免双线性抹平）
                float texDensity = _FogTexture3D.Sample(sampler_PointClamp, movingUV).r;

                // 盒子 × 纹理密度
                return box * texDensity;

            }

            // ============================================================
            // 窗户透射率：光从太阳方向穿过窗户后还剩多少（0~1）
            // 把采样点投到"太阳视角UV"，查透射图（R = 1-alpha）
            // 越透明(alpha低) → 透射率越接近1 → 光越强
            // ============================================================
            float4 WindowTransmittance(float3 posWS)
            {
                // 世界坐标 → 太阳视角的裁剪坐标
                float4 clipPos = mul(_WindowLightVP, float4(posWS, 1.0));
                if (clipPos.w <= 0.0)
                   return float4(0, 0, 0, 0);   // 在相机背后，直接放行

                // 裁剪坐标 → UV（0~1）
                // 注意：_WindowLightVP 已用 GL.GetGPUProjectionMatrix 烘焙过平台差异，
                // 直接除 w 就是正确的采样 UV（和 URP 阴影图采样同一约定），不要再翻转 Y
                float2 uv = clipPos.xy / clipPos.w;
                uv = uv * 0.5 + 0.5;

                #if UNITY_UV_STARTS_AT_TOP
                    uv.y = 1.0 - uv.y;
                #endif

                // 出图范围 → 窗户没盖住这里，光不受影响
                if (uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1)
                    //return 1.0;
                    return float4(0, 0, 0, 0);

                // 查透射图：R = 透光率（白=全透，黑=全挡，灰=半透）
                return _WindowTransmittance.Sample(sampler_PointClamp, uv);
            }

            // ============================================================
            // 片元：屏幕空间光线步进体积光
            // ============================================================
            float4 Frag(Varyings input) : SV_Target
            {
                // 1. 场景颜色（最后叠加用）
                float4 sceneColor = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.uv);

                // 2. 深度 + 重建场景表面世界坐标
                float rawDepth = SampleSceneDepth(input.uv);
                float3 cameraPosWS = _WorldSpaceCameraPos;
                float3 scenePosWS  = ComputeWorldSpacePosition(input.uv, rawDepth, UNITY_MATRIX_I_VP);

                // 3. 视线方向与距离（rayDist 限制步进长度，sceneDist 用于提前退出）
                float3 rayVector = scenePosWS - cameraPosWS;
                float  sceneDist = length(rayVector);
                float  rayDist   = min(sceneDist, _MaxDistance);
                //单位向量
                float3 rayDir    = rayVector / max(sceneDist, 0.0001);

                // 4. 步长与抖动（空间 hash，帧间稳定）
                float stepSize = rayDist / max((float)_Steps, 1.0);

                // ★ 时间抖动：每帧换一套图案（帧内稳定、帧间变化）→ 时域平均才能生效
                float frame = floor(_Time.y * 60.0) * _TemporalJitter;
                float rand = IGN(input.uv * _ScreenParams.xy + float2(137.0, 91.0) * frame);
                //float rand     = Hash21(input.uv * _ScreenParams.xy + float2(57.0, 13.0) * frame);

                float jitter   = (rand - 0.5) * _JitterVolumetric * stepSize;
                float3 volumeLight = 0.0;

                // 5. 光线步进主循环（[loop] 强制不展开：循环体太大，展开会爆）
                [loop]
                for (int i = 0; i < _Steps; i++)
                {
                    //当前采样点到摄像机的位置
                    float dist = stepSize * ((float)i + 0.5) + jitter;

                    // 采样点超过物体表面 → 退出
                    if (dist > sceneDist)
                        break;

                    //采样点的世界空间
                    float3 samplePosWS = cameraPosWS + rayDir * dist;

                    // 主光源（含阴影衰减）
                    Light mainLight = GetMainLight(TransformWorldToShadowCoord(samplePosWS));
                    float shadow = mainLight.shadowAttenuation;

                    //   低于 0.35 视为完全没光，高于 0.75 视为完全有光
                    float lightMask = smoothstep(0.75, 0.75, shadow);

                    // ✨ 窗户透射：光穿过窗户后还剩多少（1-alpha 连续值，支持半透明玻璃）
                    float4 windowInfo = WindowTransmittance(samplePosWS);
                    float transmittance = windowInfo.a;      // 挡光判断用（0=挡，1=透）
                    float3 glassColor   = windowInfo.rgb;    // 染色用

                    // 阴影里没有光，跳过（性能优化）
                    if (shadow > 0 && transmittance > 0.001)
                    {
                        // ================================================
                        // 遮挡检测：沿光方向步进探测，防止光漏过薄墙
                        // ================================================
                        float3 depthRayPos = samplePosWS;
                        float depthStepLength = rayDist / 32.0;
                        float3 depthStep = _SunDirection * depthStepLength;

                        /*
                        bool occluded = false;

                        for (int z = 0; z < 16; z++)
                        {
                            float distToDepthRay = length(depthRayPos - cameraPosWS);

                            // 投影回屏幕 UV
                            float2 uvDepthPos = WorldToScreenPos(depthRayPos);

                            // 出屏幕 → 无法判断，视为通过
                            if (uvDepthPos.x < 0 || uvDepthPos.x > 1 || uvDepthPos.y < 0 || uvDepthPos.y > 1)
                                break;

                            // 查该 UV 处场景深度，重建世界坐标
                            float depthInUV = GetDepthLevel0(uvDepthPos);
                            float3 posInUV = ComputeWorldSpacePosition(uvDepthPos, depthInUV, UNITY_MATRIX_I_VP);
                            float distInUV = length(posInUV - cameraPosWS);

                            // 探测点比场景表面更远 → 被物体挡住
                            if (distToDepthRay > distInUV)
                            {
                                occluded = true;
                                break;
                            }

                            depthRayPos += depthStep;
                        }
                        */

                        // 没被遮挡 → 累加散射贡献
                        //if (!occluded)
                        //{
                            float3 lightDir = normalize(mainLight.direction);
                            float3 viewDir  = normalize(rayDir);

                            float cosTheta = dot(lightDir, viewDir);
                            float phase    = HenyeyGreenstein(cosTheta, _Scattering);
                            float _ColorBoost = 2.0;

                            float3 scattering = mainLight.color * glassColor * _ColorBoost * lightMask * phase * _Density;
                        
                            volumeLight += scattering * stepSize * DensityAt(samplePosWS);

                        //}
                    }
                }

                // 6. 强度与颜色
                volumeLight *= _Intensity;
                volumeLight *= _LightColor.rgb;

                
                
                return float4(volumeLight, 1.0);   // 只输出散射，场景合成留给最后的 composite pass
            }

            ENDHLSL
        }

        Pass
        {
             Name "VolumeLightDepthDownsample"
             ZWrite Off
             ZTest  Always
             Cull   Off
             Blend  One Zero

             HLSLPROGRAM
             #pragma vertex Vert
             #pragma fragment Frag

             #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
             #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

             struct Attributes
             {
                  uint vertexID : SV_VertexID;
             };


             struct Varyings
             {
                 float4 positionCS : SV_POSITION;
                 float2 uv         : TEXCOORD0;
             };

             Varyings Vert(Attributes input)
             {
                  Varyings output;
                  output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                  output.uv         = GetFullScreenTriangleTexCoord(input.vertexID);
                  return output;
             }

             float4 Frag(Varyings input) : SV_Target
             {
                 return SampleSceneDepth(input.uv);   // 逐像素输出 0~1 深度
             }
             ENDHLSL
        }

        // ============================================
        // Pass 2：双边模糊（_BlurAxis 控制 X/Y 方向）
        // ============================================
        Pass
        {
            Name "BilateralBlur"
            ZWrite Off
            ZTest  Always
            Cull   Off
            Blend  One Zero

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            // 待模糊的低清散射（Blitter 绑定为 _BlitTexture）
            TEXTURE2D_X(_BlitTexture);
            // 双边权重参考：低清深度（C# SetGlobalTexture 传入）
            TEXTURE2D(_LowResDepth);

            float2 _BlurAxis;      // (1,0)=横向 (0,1)=纵向
            float2 _LowResTexel;   // (1/低清宽, 1/低清高)

            struct Attributes
            {
                uint vertexID : SV_VertexID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv         = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            // 11-tap 高斯权重（中心 + 每侧 5，双边会重归一化，绝对值不重要）
            static const float gaussWeight[3] = { 0.402, 0.247, 0.052 }; 

            float4 Frag(Varyings input) : SV_Target
            {
                float depthCenter = _LowResDepth.Sample(sampler_LinearClamp, input.uv).r;

                float4 sum = 0;
                float totalWeight = 0;

                // 5 tap：-2 到 +2，沿 _BlurAxis 方向
                for (int i = -2; i <= 2; i++)
                {
                    // 用 UV 偏移采样（避免 offset 必须编译期常量的坑）
                    float2 uvSample = input.uv + _BlurAxis * (float)i * _LowResTexel;

                    float4 kernelSample = _BlitTexture.SampleLevel(sampler_LinearClamp, uvSample, 0);
                    float depthKernel   = _LowResDepth.Sample(sampler_LinearClamp, uvSample).r;

                    // 双边权重 = 高斯 × 深度差衰减（深度差大 → 权重小 → 边缘不被糊）
                    float depthDiff = abs(depthKernel - depthCenter);
                    float bilateral = exp(-depthDiff * depthDiff * 100.0);
                    float weight = gaussWeight[abs(i)] * bilateral;

                    sum += kernelSample * weight;
                    totalWeight += weight;
                }

                return sum / max(totalWeight, 0.0001);
            }
            ENDHLSL
        }
        Pass
        {
            Name "TemporalFilter"
            ZWrite Off
            ZTest  Always
            Cull   Off
            Blend  One Zero

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D_X(_BlitTexture);      // 当前帧散射（Blitter 自动绑定）
            TEXTURE2D(_HistoryTexture);     // 上帧结果（C# 传）
            TEXTURE2D(_LowResDepth);        // 当前低清深度

            float2   _LowResTexel;          // 低清 texel 尺寸（邻域夹紧用）
            float4x4 _VolLightPrevVP;   // ★ 上一帧 VP 矩阵（重投影用）
            float    _HistoryFeedback;
            float    _HistoryDepthSensitivity;

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings  { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                o.uv         = GetFullScreenTriangleTexCoord(input.vertexID);
                return o;
            }

            // ★ 重投影：用【上一帧 VP】把当前世界坐标投回上一帧的屏幕 UV
            //   这样相机移动时，历史能取到"同一个世界位置"的上帧结果，而不是屏幕同位置
            float2 WorldToScreenPosPrev(float3 posWS)
            {
                float4 posCS = mul(_VolLightPrevVP, float4(posWS, 1.0));
                if (posCS.w <= 0.0) return float2(-1.0, -1.0);
                float2 uv = posCS.xy / posCS.w * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                    uv.y = 1.0 - uv.y;
                #endif
                return uv;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float4 cur  = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.uv);
                float  dCur = _LowResDepth.SampleLevel(sampler_LinearClamp, input.uv, 0).r;

                // ---------- ① 重投影：找到这个像素在上一帧的屏幕位置 ----------
                float3 posWS  = ComputeWorldSpacePosition(input.uv, dCur, UNITY_MATRIX_I_VP);
                float2 prevUV = WorldToScreenPosPrev(posWS);

                float4 his   = 0;
                float  trust = 0;

                if (prevUV.x >= 0.0 && prevUV.x <= 1.0 && prevUV.y >= 0.0 && prevUV.y <= 1.0)
                {
                    his = _HistoryTexture.SampleLevel(sampler_LinearClamp, prevUV, 0);

                    // ---------- ② 深度信任：线性深度 + 相对阈值 ----------
                    // 原始深度是非线性的，直接做差在近处/远处含义完全不同
                    float lCur = LinearEyeDepth(dCur,  _ZBufferParams);
                    float lHis = LinearEyeDepth(his.a, _ZBufferParams);
                    float relDiff = abs(lCur - lHis) / max(lCur, 0.001);
                    trust = 1.0 - saturate(relDiff / max(_HistoryDepthSensitivity, 1e-4));

                    // ---------- ③ 邻域夹紧：把历史夹到当前帧 3×3 邻域内（治鬼影） ----------
                    float3 nmin =  1e9;
                    float3 nmax = -1e9;
                    [unroll]
                    for (int yy = -1; yy <= 1; yy++)
                    {
                        [unroll]
                        for (int xx = -1; xx <= 1; xx++)
                        {
                            float3 ns = _BlitTexture.SampleLevel(sampler_LinearClamp,
                                            input.uv + float2((float)xx, (float)yy) * _LowResTexel, 0).rgb;
                            nmin = min(nmin, ns);
                            nmax = max(nmax, ns);
                        }
                    }
                    his.rgb = clamp(his.rgb, nmin, nmax);
                }

                // ---------- ④ 混合（NaN 安全） ----------
                float  w   = _HistoryFeedback * trust;
                float3 col = (w > 0.001) ? lerp(cur.rgb, his.rgb, w) : cur.rgb;
                       col = any(isnan(col)) ? float3(0, 0, 0) : col;

                return float4(col, dCur);   // RGB=降噪结果, A=当前深度（留给下帧）
            }
            ENDHLSL
        }
        Pass
        {
            Name "Compositepass"

            ZWrite Off
            ZTest  Always
            Cull   Off
            Blend  One Zero

             HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            // ★ 阴影关键字（表面重着色要用）
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"


            // 场景色：Blitter 自动绑定为 _BlitTexture（= cameraColor）
            TEXTURE2D_X(_BlitTexture);
            // 低清散射 / 低清深度：由 C# SetGlobalTexture 传入
            TEXTURE2D(_LowResScatter);
            TEXTURE2D(_LowResDepth);

            // ★ 透射图（全局，WindowTransmittanceFeature 每帧写入）
            TEXTURE2D(_WindowTransmittance);
            SAMPLER(sampler_WindowTransmittance);
            float4x4 _WindowLightVP;   // 太阳视角矩阵（必须由 C# 设为全局）


            // 合成参数（C# 已 Set 或材质面板值）
            float  _Intensity;
            float4 _LightColor;
            float  _TintAmount;        // 表面重着色强度 0~1（0 = 关闭）
            float  _TintBrightness;    // 重着色亮度倍数（1 = 保持原亮度）

            struct Attributes
            {
                uint vertexID : SV_VertexID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv         = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            // ★ 采样透射图：世界坐标 → 太阳视角 UV → 彩窗颜色 + 透光率
            float4 WindowTransmittance(float3 posWS)
            {
                float4 clipPos = mul(_WindowLightVP, float4(posWS, 1.0));
                if (clipPos.w <= 0.0) return float4(0, 0, 0, 0);

                float2 uv = clipPos.xy / clipPos.w * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                    uv.y = 1.0 - uv.y;
                #endif

                if (uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1)
                    return float4(0, 0, 0, 0);

                return _WindowTransmittance.Sample(sampler_PointClamp, uv);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                // 1. 场景色（全清）
                float4 sceneColor = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.uv);

                // 2. 当前像素的全清深度
                float d0 = SampleSceneDepth(input.uv);

                // 3. 四个邻居的低清深度（int2 第三个参数 = 低清纹理的像素偏移）
                float dUp    = _LowResDepth.Sample(sampler_LinearClamp, input.uv, int2( 0,  1)).r;
                float dDown  = _LowResDepth.Sample(sampler_LinearClamp, input.uv, int2( 0, -1)).r;
                float dRight = _LowResDepth.Sample(sampler_LinearClamp, input.uv, int2( 1,  0)).r;
                float dLeft  = _LowResDepth.Sample(sampler_LinearClamp, input.uv, int2(-1,  0)).r;

                /*
                // 4. 深度差：谁和我最接近，谁的光才属于我
                float diffUp    = abs(d0 - dUp);
                float diffDown  = abs(d0 - dDown);
                float diffRight = abs(d0 - dRight);
                float diffLeft  = abs(d0 - dLeft);
                float minDiff   = min(min(diffUp, diffDown), min(diffRight, diffLeft));

                // 5. 按"深度最接近的邻居"方向采样低清散射（防糊/防穿模的核心）
                float3 col;
                if (minDiff == diffUp)
                    col = _LowResScatter.Sample(sampler_LinearClamp, input.uv, int2( 0,  1)).rgb;
                else if (minDiff == diffDown)
                    col = _LowResScatter.Sample(sampler_LinearClamp, input.uv, int2( 0, -1)).rgb;
                else if (minDiff == diffRight)
                    col = _LowResScatter.Sample(sampler_LinearClamp, input.uv, int2( 1,  0)).rgb;
                else if (minDiff == diffLeft)
                    col = _LowResScatter.Sample(sampler_LinearClamp, input.uv, int2(-1,  0)).rgb;
                else
                    col = _LowResScatter.Sample(sampler_LinearClamp, input.uv).rgb;   // 兜底：中心

                */
                // 替换第 585-603 行

float depthCenter = LinearEyeDepth(d0, _ZBufferParams);
float3 col = 0;
float wsum = 0;

// 中心 + 4 邻居，按深度差加权
// 偏移仍是低清 texel
const float2 offs[5] = { float2(0,0), float2(0,1), float2(0,-1), float2(1,0), float2(-1,0) };
for (int i = 0; i < 5; i++)
{
    float dK = LinearEyeDepth(
        _LowResDepth.Sample(sampler_LinearClamp, input.uv, int2(offs[i])).r,
        _ZBufferParams);

    // 深度越接近，权重越大
    float relDiff = abs(dK - depthCenter) / max(depthCenter, 0.001);
    float w = exp(-relDiff * relDiff / (2.0 * 0.05 * 0.05));   // 0.05 可调

    col += _LowResScatter.Sample(sampler_LinearClamp, input.uv, int2(offs[i])).rgb * w;
    wsum += w;
}
col /= max(wsum, 0.0001);







                // ================================================
                // 6. ★ 表面重着色：保持亮度，替换色相
                //    白色光斑 → 彩窗颜色，亮度不变
                // ================================================
                if (_TintAmount > 0.001)
                {
                    // 6.1 重建该像素的世界坐标
                    float3 posWS = ComputeWorldSpacePosition(input.uv, d0, UNITY_MATRIX_I_VP);

                    // 6.2 采样透射图 → 彩窗颜色 + 透光率
                    float4 winInfo = WindowTransmittance(posWS);

                    // 6.3 主光阴影：这个表面被光照到了吗
                    float4 shadowCoord = TransformWorldToShadowCoord(posWS);
                    float  shadow = MainLightRealtimeShadow(shadowCoord);

                    // 6.4 遮罩：被照亮 且 光穿过窗户 → 才染色
                    //float mask = saturate(shadow * winInfo.a) * _TintAmount;
                    float lit  = smoothstep(0.6, 0.9, shadow);          // 低于 0.6 视为没被照亮
                    float mask = saturate(lit * winInfo.a) * _TintAmount;

                    if (mask > 0.001)
                    {
                        // 6.5 把玻璃颜色归一化成"纯色相"（亮度 = 1）
                        float3 glassRGB = winInfo.rgb;
                        float  gLum = dot(glassRGB, float3(0.299, 0.587, 0.114));
                        float3 hue  = glassRGB / max(gLum, 1e-3);

                        // 6.6 取原光斑的亮度
                        float lum = dot(sceneColor.rgb, float3(0.299, 0.587, 0.114));

                        // 6.7 纯色相 × 原亮度 × 亮度倍数
                        float3 colored = hue * lum * _TintBrightness * mask;

                        // 6.8 按遮罩插值
                        sceneColor.rgb = lerp(sceneColor.rgb, colored, mask);
                    }
                }

                // 7. 合成：散射 × 强度 × 光色 + 场景色
                col *= _Intensity * _LightColor.rgb;
                float3 finalColor = sceneColor.rgb + col;

                return float4(finalColor, sceneColor.a);
            }
            ENDHLSL
        }
    }
}
