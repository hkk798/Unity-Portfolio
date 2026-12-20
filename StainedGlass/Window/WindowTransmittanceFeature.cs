// ============================================================
// WindowTransmittanceFeature —— "太阳视角"透射率渲染器
//
// 原理（对应 HDRP 的 Transparent Shadows）：
//   1. 每个帧，用一个"从太阳看向窗户"的正交相机，
//      把所有 WindowLightBlocker 用 WindowTransmittance 材质
//      渲染进一张 R8 纹理（R = 透光率 1-alpha）
//   2. 用 SetGlobalTextureAfterPass 把纹理发布成全局变量
//      （RenderGraph 会正式追踪这个依赖 → 体积光 pass
//       保证排在透射图 pass 之后）
//   3. 体积光 ray march 采样它，当作光的透射率乘进 shadow
//
// 调试说明：
//   debugShowTexture 用一个"最后执行"的独立 pass 显示透射图，
//   这样不会被后续渲染覆盖（之前 blit 在 BeforeRenderingOpaques
//   执行，立刻被场景覆盖，导致永远看不到透射图）。
// ============================================================
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public class WindowTransmittanceFeature : ScriptableRendererFeature
{
    [System.Serializable]
    public class Settings
    {
        public bool enabled = true;
        [Min(64)] public int renderSize = 512;   // 透射图分辨率（越小越快，256~1024）
        public bool debugLog = false;            // 调试：打印 pass 是否执行
        public bool debugShowTexture = false;    // 调试：在最后把透射图显示到屏幕

        [Tooltip("体积光材质（VolumeLightRenderFeature 里用的同一个）。每帧把太阳视角矩阵 SetMatrix 到它上面，比全局变量可靠")]
        public Material volumeLightMaterial;
    }

    public Settings settings = new Settings();

    // 全局纹理的 shader property id（CustomVolumeLight.shader 里同名）
    private static readonly int s_WindowTransmittanceId = Shader.PropertyToID("_WindowTransmittance");
    // 合并矩阵（vp × localToWorld），通过 PropertyBlock 传给透射 shader
    private static readonly int s_WorldToClipId = Shader.PropertyToID("_WorldToWindowClip");
    // 体积光 shader 里采样用的太阳视角矩阵
    private static readonly int s_WindowLightVPId = Shader.PropertyToID("_WindowLightVP");

    private WindowTransmittancePass m_Pass;
    private DebugShowPass m_DebugPass;

    // 两个 pass 之间共享的透射图（渲染 pass 每帧写入，debug pass 读取）
    private TextureHandle m_SharedTarget;

    public override void Create()
    {
        m_Pass = new WindowTransmittancePass();
        m_DebugPass = new DebugShowPass();
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (!settings.enabled || m_Pass == null)
            return;

        // 渲染透射图（提前执行）
        m_Pass.Setup(settings, target => m_SharedTarget = target);
        renderer.EnqueuePass(m_Pass);

        // 调试显示（最后执行，不会被覆盖）
        if (settings.debugShowTexture && m_DebugPass != null)
        {
            m_DebugPass.Setup(settings, () => m_SharedTarget);
            renderer.EnqueuePass(m_DebugPass);
        }
    }

    // ============================================================
    // Pass 1：渲染透射图（提前执行，确保早于体积光）
    // ============================================================
    private class WindowTransmittancePass : ScriptableRenderPass
    {
        private class PassData
        {
            internal TextureHandle target;
            internal Material transmittanceMaterial;
            internal Matrix4x4 view;
            internal Matrix4x4 proj;
            internal Matrix4x4 vp;          // proj * view（采样用）
            internal Mesh[] meshes;
            internal Matrix4x4[] matrices;
            internal bool debugLog;
        }

        private Settings m_Settings;
        private Action<TextureHandle> m_SetSharedTarget;

        public void Setup(Settings settings, Action<TextureHandle> setSharedTarget)
        {
            m_Settings = settings;
            m_SetSharedTarget = setSharedTarget;
            // ★ 提前到不透明渲染之前，确保远早于体积光
            renderPassEvent = RenderPassEvent.BeforeRenderingShadows;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            // 每帧从场景里找窗户组件，不依赖静态注册
            var blockers = UnityEngine.Object.FindObjectsByType<WindowLightBlocker>(FindObjectsSortMode.None);
            if (blockers == null || blockers.Length == 0)
                return;

            // ============================================
            // ★★★ 无包围盒方案 ★★★
            // 参考 = 第一个窗户（学习版：单窗户；多窗户请自行求平均中心）
            // ============================================
            // ============================================
            // ★★★ HDRP 式太阳阴影矩阵 ★★★
            // 仿 HDShadowUtils.ExtractDirectionalLightData：
            //   ① up 固定（不跟窗户转）
            //   ② 把待覆盖点转到"光源空间"求 AABB
            //   ③ 由该 AABB 长宽构造正交投影
            //   ④ 纹素对齐（防相机移动时闪烁）
            // 注：HDRP 覆盖的是"相机视锥"，这里覆盖"窗户"（保分辨率）
            // ============================================
            Transform winT = blockers[0].targetRenderer.transform;

            // 1. 光源方向（世界固定）
            Vector3 sunDir = Vector3.zero;
            if (RenderSettings.sun != null)
                sunDir = RenderSettings.sun.transform.forward;
            if (sunDir == Vector3.zero)
                sunDir = new Vector3(1, 1, 0).normalized;
            sunDir.Normalize();

            // 2. ★HDRP 式：up 固定，不依赖任何物体朝向
            //   （仅当太阳接近天顶时换备用 up，防 LookRotation 退化）
            Vector3 up = Mathf.Abs(Vector3.Dot(sunDir, Vector3.up)) > 0.99f
                ? Vector3.forward : Vector3.up;

            // 3. 光源空间坐标系：forward = 光方向，up = 上面选的 up
            Quaternion camRot = Quaternion.LookRotation(sunDir, up);
            Matrix4x4 worldToLight = Matrix4x4.TRS(Vector3.zero, camRot, Vector3.one).inverse;

            // 4. 待覆盖点：窗户 localBounds 的 8 角 → 世界（含旋转）
            Bounds lb = blockers[0].targetRenderer.localBounds;
            Matrix4x4 l2w = winT.localToWorldMatrix;
            Vector3 lmin = lb.min, lmax = lb.max;
            Vector3[] pts = {
                new Vector3(lmin.x, lmin.y, lmin.z), new Vector3(lmax.x, lmin.y, lmin.z),
                new Vector3(lmin.x, lmax.y, lmin.z), new Vector3(lmax.x, lmax.y, lmin.z),
                new Vector3(lmin.x, lmin.y, lmax.z), new Vector3(lmax.x, lmin.y, lmax.z),
                new Vector3(lmin.x, lmax.y, lmax.z), new Vector3(lmax.x, lmax.y, lmax.z)
            };
            for (int i = 0; i < 8; i++)
                pts[i] = l2w.MultiplyPoint3x4(pts[i]);

            // 5. ★HDRP 式：把点转到光源空间，直接求 AABB（min/max）
            Vector3 lightMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 lightMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int i = 0; i < 8; i++)
            {
                Vector3 lp = worldToLight.MultiplyPoint3x4(pts[i]);
                lightMin = Vector3.Min(lightMin, lp);
                lightMax = Vector3.Max(lightMax, lp);
            }

            float extR = Mathf.Max((lightMax.x - lightMin.x) * 0.5f, 0.05f);
            float extU = Mathf.Max((lightMax.y - lightMin.y) * 0.5f, 0.05f);
            Vector3 lightCenter = (lightMin + lightMax) * 0.5f;

            // 光源空间中心 → 世界（即取景框中心）
            Vector3 center = camRot * lightCenter;

            // 7. 相机：沿光源方向退后，看向 center
            float baseSize = Mathf.Max(extR, extU) * 2f;
            Vector3 camPos = center - sunDir * (baseSize * 2f + 1f);
            Matrix4x4 view = Matrix4x4.TRS(camPos, camRot, Vector3.one).inverse;

            // 8. 正交投影：由光源空间 AABB 的长宽决定（HDRP 同款）
            Matrix4x4 proj = Matrix4x4.Ortho(-extR, extR, -extU, extU, 0.01f, baseSize * 25f);
            Matrix4x4 vp = GL.GetGPUProjectionMatrix(proj, true) * view;
            // ★ 设成全局：ShadowCaster 也要读（原本只 SetMatrix 给体积光材质，别的 shader 读不到）
            Shader.SetGlobalMatrix(s_WindowLightVPId, vp);


            Vector3 camRight = camRot * Vector3.right;
            Vector3 camUpVec = camRot * Vector3.up;
            Vector3 lookDir = sunDir;                   // 视线方向（供调试画线用）


            // ============================================
            // ★ 调试：可视化（Scene 视图）
            // ============================================
            // ============================================
            // ★ 调试：可视化（Scene 视图）
            // ============================================
            if (m_Settings.debugLog)
            {
                // ① 透射图覆盖框（= 投影矩阵对应的世界矩形）
                Vector3 qR = camRight * extR;
                Vector3 qU = camUpVec * extU;
                Vector3 q0 = center - qR - qU, q1 = center + qR - qU;
                Vector3 q2 = center + qR + qU, q3 = center - qR + qU;
                Debug.DrawLine(q0, q1, Color.magenta, 0f, false);
                Debug.DrawLine(q1, q2, Color.magenta, 0f, false);
                Debug.DrawLine(q2, q3, Color.magenta, 0f, false);
                Debug.DrawLine(q3, q0, Color.magenta, 0f, false);

                // ② 窗户自己的世界包围盒（青色）——用来对比"框是否贴住窗户"
                Vector3 wmin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                Vector3 wmax = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                for (int i = 0; i < 8; i++)
                {
                    wmin = Vector3.Min(wmin, pts[i]);
                    wmax = Vector3.Max(wmax, pts[i]);
                }
                Vector3 c0 = new Vector3(wmin.x, wmin.y, wmin.z), c1 = new Vector3(wmax.x, wmin.y, wmin.z);
                Vector3 c2 = new Vector3(wmin.x, wmax.y, wmin.z), c3 = new Vector3(wmax.x, wmax.y, wmin.z);
                Vector3 c4 = new Vector3(wmin.x, wmin.y, wmax.z), c5 = new Vector3(wmax.x, wmin.y, wmax.z);
                Vector3 c6 = new Vector3(wmin.x, wmax.y, wmax.z), c7 = new Vector3(wmax.x, wmax.y, wmax.z);
                Debug.DrawLine(c0, c1, Color.cyan, 0f, false); Debug.DrawLine(c1, c3, Color.cyan, 0f, false);
                Debug.DrawLine(c3, c2, Color.cyan, 0f, false); Debug.DrawLine(c2, c0, Color.cyan, 0f, false);
                Debug.DrawLine(c4, c5, Color.cyan, 0f, false); Debug.DrawLine(c5, c7, Color.cyan, 0f, false);
                Debug.DrawLine(c7, c6, Color.cyan, 0f, false); Debug.DrawLine(c6, c4, Color.cyan, 0f, false);
                Debug.DrawLine(c0, c4, Color.cyan, 0f, false); Debug.DrawLine(c1, c5, Color.cyan, 0f, false);
                Debug.DrawLine(c2, c6, Color.cyan, 0f, false); Debug.DrawLine(c3, c7, Color.cyan, 0f, false);

                // ③ 相机位置（十字）+ 视线
                Vector3 right = camRot * Vector3.right * 0.5f;
                Vector3 upDir = camRot * Vector3.up * 0.5f;
                Debug.DrawLine(camPos - right, camPos + right, Color.yellow, 0f, false);
                Debug.DrawLine(camPos - upDir, camPos + upDir, Color.yellow, 0f, false);
                Debug.DrawLine(camPos, camPos + lookDir * 3f, Color.yellow, 0f, false);

                // ④ ★关键验证：窗户 8 个角投影后的 UV 是否都在 [0,1] 内
                float minU = 2f, maxU = -1f, minV = 2f, maxV = -1f;
                for (int i = 0; i < 8; i++)
                {
                    Vector4 cp = vp * new Vector4(pts[i].x, pts[i].y, pts[i].z, 1.0f);
                    float u = cp.x / cp.w * 0.5f + 0.5f;
                    float v = cp.y / cp.w * 0.5f + 0.5f;
                    minU = Mathf.Min(minU, u); maxU = Mathf.Max(maxU, u);
                    minV = Mathf.Min(minV, v); maxV = Mathf.Max(maxV, v);
                }
                Debug.Log($"[WindowTransmittance] HDRP式矩阵 extR={extR:F3} extU={extU:F3} " +
                          $"窗户UV范围 U=[{minU:F3},{maxU:F3}] V=[{minV:F3},{maxV:F3}] " +
                          $"up={up} vpNaN={float.IsNaN(vp.m00)}");
            }

            // 2. 创建 ARGB32 透射率纹理（RGB 为预乘颜色，A 为透光率）
            var desc = new RenderTextureDescriptor(m_Settings.renderSize, m_Settings.renderSize,
                RenderTextureFormat.ARGB32, 0);
            desc.msaaSamples = 1;
            desc.depthBufferBits = 0;
            TextureHandle target = UniversalRenderer.CreateRenderGraphTexture(renderGraph, desc, "WindowTransmittance", false);

            // 共享给 debug pass（同帧有效）
            m_SetSharedTarget?.Invoke(target);

            // 3. 把所有窗户网格渲染进这张纹理
            // ★ 用 UnsafePass：RasterPass 会接管矩阵状态，SetViewProjectionMatrices
            //   在里面不生效；UnsafePass 允许自由设置渲染目标/矩阵/绘制
            using (var builder = renderGraph.AddUnsafePass<PassData>("WindowTransmittancePass", out var data))
            {
                data.target = target;
                data.transmittanceMaterial = blockers[0].transmittanceMaterial;
                data.view = view;
                data.proj = GL.GetGPUProjectionMatrix(proj, true);
                data.vp = vp;
                data.debugLog = m_Settings.debugLog;

                int n = blockers.Length;
                data.meshes = new Mesh[n];
                data.matrices = new Matrix4x4[n];
                for (int i = 0; i < n; i++)
                {
                    data.meshes[i] = blockers[i].targetRenderer.GetComponent<MeshFilter>()?.sharedMesh;
                    data.matrices[i] = blockers[i].targetRenderer.transform.localToWorldMatrix;

                    if (m_Settings.debugLog)
                        Debug.Log($"[WindowTransmittance] 窗户{i}: mesh={(data.meshes[i] != null ? data.meshes[i].name : "NULL!")} " +
                                  $"材质={(blockers[i].transmittanceMaterial != null ? blockers[i].transmittanceMaterial.name : "NULL!")}");
                }

                builder.UseTexture(data.target, AccessFlags.Write);
                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);
                // ★ 关键：发布全局纹理，RenderGraph 记录依赖 →
                //   任何采样 _WindowTransmittance 的 pass 都排在后面
                builder.SetGlobalTextureAfterPass(data.target, s_WindowTransmittanceId);
                builder.SetRenderFunc<PassData>((PassData data, UnsafeGraphContext context) => ExecutePass(data, context));
            }
        }

        private void ExecutePass(PassData data, UnsafeGraphContext context)
        {
            // ★ 先清成白色（1 = 全透光），否则未定义内存是垃圾值
            // 再画窗户：所有矩阵走 MaterialPropertyBlock（每次调用级别，RenderGraph 不会动）
            if (data.debugLog)
                Debug.Log("[WindowTransmittance] 透射图渲染中 (DrawMesh)");

            // ★ 关键修复：把太阳视角矩阵直接 SetMatrix 到体积光材质上
            //   （不能用 SetGlobalMatrix —— 在 RenderGraph 的 UnsafePass 里不生效，
            //    导致体积光采样用错误矩阵 → 遮挡位置偏移）
            if (m_Settings.volumeLightMaterial != null)
                m_Settings.volumeLightMaterial.SetMatrix(s_WindowLightVPId, data.vp);

            context.cmd.SetRenderTarget(data.target);
            context.cmd.ClearRenderTarget(true, true, Color.clear);
            if (data.meshes != null && data.transmittanceMaterial != null)
            {
                for (int i = 0; i < data.meshes.Length; i++)
                {
                    if (data.meshes[i] != null)
                    {
                        // ★ 把 vp×localToWorld 合并成一个矩阵，通过 PropertyBlock 传进 shader
                        //   shader 顶点：positionCS = mul(_WorldToWindowClip, float4(posOS,1))
                        //   完全不依赖 UNITY_MATRIX_M / UNITY_MATRIX_VP（RenderGraph 会接管这些）
                        if (m_PropertyBlock == null)
                            m_PropertyBlock = new MaterialPropertyBlock();
                        Matrix4x4 combined = data.vp * data.matrices[i];
                        m_PropertyBlock.SetMatrix(s_WorldToClipId, combined);

                        // ★ 验证：窗户中心物体坐标（0,0,0 附近）经过合并矩阵后在哪
                        if (data.debugLog)
                        {
                            Vector4 clipCenter = combined * new Vector4(0, 0, 0, 1);
                            Debug.Log($"[WindowTransmittance] 合并矩阵m00={combined.m00:F3} m11={combined.m11:F3} " +
                                      $"窗户物体原点→clip=({clipCenter.x:F2},{clipCenter.y:F2},{clipCenter.z:F2},w={clipCenter.w:F2})");
                        }

                        context.cmd.DrawMesh(data.meshes[i], Matrix4x4.identity, data.transmittanceMaterial, 0, 0, m_PropertyBlock);
                    }
                }
            }
        }
        private MaterialPropertyBlock m_PropertyBlock;
    }

    // ============================================================
    // Pass 2：调试显示（最后执行，不会被场景覆盖）
    // ============================================================
    private class DebugShowPass : ScriptableRenderPass
    {
        private class PassData
        {
            internal TextureHandle target;
        }

        private Settings m_Settings;
        private Func<TextureHandle> m_GetSharedTarget;

        public void Setup(Settings settings, Func<TextureHandle> getSharedTarget)
        {
            m_Settings = settings;
            m_GetSharedTarget = getSharedTarget;
            // ★ 在所有渲染之后执行，屏幕显示的一定是透射图
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            TextureHandle target = m_GetSharedTarget != null ? m_GetSharedTarget() : default;
            if (!target.IsValid())
                return;

            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            TextureHandle cameraColor = resourceData.activeColorTexture;

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("WindowTransmittanceDebugShow", out var data))
            {
                data.target = target;
                builder.UseTexture(data.target, AccessFlags.Read);
                builder.SetRenderAttachment(cameraColor, 0, AccessFlags.Write);
                builder.SetRenderFunc<PassData>((PassData data, RasterGraphContext context) => Execute(data, context));
            }
        }

        private void Execute(PassData data, RasterGraphContext context)
        {
            // 直接把透射图画满屏幕（TextureHandle 隐式转 RTHandle）
            Blitter.BlitTexture(context.cmd, data.target, new Vector4(1, 1, 0, 0), 0.0f, false);
        }
    }
}
