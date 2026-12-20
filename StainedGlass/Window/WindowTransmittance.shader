// ============================================================
// WindowTransmittance —— "透射率"替换材质
//
// 用途：WindowTransmittanceFeature 在渲染体积光之前，用一个
// "从太阳视角看窗户"的正交相机，把窗户网格用这个材质重画一遍，
// 输出到一张 R8 纹理（R 通道 = 透光率 1-alpha）。
//
// 关键点：
//   - 这张图不是给相机看的，是给体积光 ray march 查的"光闸"
//   - 白(1) = 光全过，黑(0) = 光全挡，灰 = 半透
//   - 多个窗户叠加时用乘法混合：总透光率 = Π(1 - alpha_i)
// ============================================================
Shader "Custom/WindowTransmittance"
{
    Properties
    {
        // 注意：把窗户的 D 贴图拖进来（A 通道 = 不透明度）
        _BaseMap ("Window Texture (A=不透明度)", 2D) = "white" {}
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue"          = "Transparent"
            "RenderType"     = "Transparent"
        }

        Pass
        {
            Name "Transmittance"

            Cull Off          // 窗户可能双面，都算
            ZWrite Off
            ZTest  Always     // 我们不比深度，只取 alpha
            Blend One Zero //覆盖

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                // ★ 合并矩阵：vp × localToWorld（C# 通过 MaterialPropertyBlock 传入）
                float4x4 _WorldToWindowClip;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                // ★ 合并矩阵算出 xy（屏幕位置），z 强制设安全值
                //   因为本 shader 是 ZTest Always + ZWrite Off，深度完全没用；
                //   之前 z 超出 NDC 范围导致顶点被 GPU 裁剪 → 全白！
                float4 clipPos = mul(_WorldToWindowClip, float4(input.positionOS.xyz, 1.0));
                clipPos.z = 0.5;   // 强制在 NDC 范围内（深度无意义，防裁剪）
                output.positionCS = clipPos;
                output.uv         = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                // R = 透光率 = 1 - 不透明度
                // 白(1)=全透光，黑(0)=全挡光，灰=半透
                float4 glass = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                float t = 1.0 - glass.a;              // 透光率
                return float4(glass.rgb * t, t);      // RGB=颜色×透光, A=透光率
            }
            ENDHLSL
        }
    }
}
