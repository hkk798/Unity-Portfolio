using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Rendering.RenderGraphModule.Util.RenderGraphUtils;

public class VolumeLightRenderPass : ScriptableRenderPass
{
    private VolumeLightRenderFeature.Settings settings;

    private RTHandle m_HistoryA, m_HistoryB;   // 两块常驻历史纹理（跨帧存活）
    private bool m_Swap = false;
    private Matrix4x4 m_PrevViewProj = Matrix4x4.identity;   // ★ 上一帧 VP（时域重投影用）

    private class CustomPassData
    {
        internal TextureHandle cameraColor;
        internal TextureHandle cameraDepth;
        internal TextureHandle mainShadows;
        internal TextureHandle tempColor;
        internal TextureHandle depthLow;
        internal TextureHandle compositeColor;
        internal TextureHandle blurSrc;
        internal TextureHandle blurDst;
        internal Vector2 blurAxis;
        internal Material material;
    }

    public void Init(Material material)
    {
        profilingSampler = new ProfilingSampler("VolumeLightRenderPass");
        renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
    }

    public void Setup(VolumeLightRenderFeature.Settings settings)
    {
        this.settings = settings;
    }


    public void Dispose()
    {
        m_HistoryA?.Release();
        m_HistoryB?.Release();
        m_HistoryA = m_HistoryB = null;
    }

    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
    {
        //base.RecordRenderGraph(renderGraph, frameData);
        // 1. 材质空值保护
        if (settings == null)
            return;
        if (settings.material == null)
            return;

        settings.material.SetInt(VolumeLightRenderFeature.Steps,settings.samples);

        settings.material.SetFloat(VolumeLightRenderFeature.MaxDistance,settings.maxDistance);

        settings.material.SetFloat(VolumeLightRenderFeature.Jitter,settings.jitter);

        settings.material.SetFloat(VolumeLightRenderFeature.Scattering,settings.scattering);

        settings.material.SetFloat(VolumeLightRenderFeature.Intensity,settings.intensity);

        settings.material.SetFloat(VolumeLightRenderFeature.TintAmount, settings.tintAmount);

        // ★ 用 temporalEnable 驱动抖动模式
        settings.material.SetFloat(VolumeLightRenderFeature.TemporalJitter,settings.temporalEnable ? 1f : 0f);

        settings.material.SetFloat(VolumeLightRenderFeature.TintBrightness, settings.tintBrightness);

        Vector3 sunDir = settings.sunDirection;
        if (sunDir == Vector3.zero && RenderSettings.sun != null)
        {
            // 自动获取场景主光源方向
            sunDir = -RenderSettings.sun.transform.forward;
        }
        if (sunDir == Vector3.zero)
        {
            // Fallback：如果仍未获取到，使用默认方向
            sunDir = new Vector3(1, 1, 0).normalized;
        }
        settings.material.SetVector(VolumeLightRenderFeature.SunDirection, sunDir);

        // 雾流动速度（UV 滚动用）
        settings.material.SetFloat(VolumeLightRenderFeature.NoiseSpeed, settings.noiseSpeed);

        // 3D 密度纹理（material 传参，只影响本材质）
        if (settings.fogTexture3D != null)
            settings.material.SetTexture(VolumeLightRenderFeature.FogTexture, settings.fogTexture3D);

        // 2. 获取资源数据
        UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();

        UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

        // ★ 时域重投影：本帧 VP（与 UNITY_MATRIX_VP 同约定）
        //   先把【上一帧】VP 传给 shader，再把本帧 VP 存下来给下一帧用
        Matrix4x4 gpuProj = GL.GetGPUProjectionMatrix(cameraData.GetProjectionMatrix(), true);
        Matrix4x4 curVP = gpuProj * cameraData.GetViewMatrix();
        settings.material.SetMatrix("_VolLightPrevVP", m_PrevViewProj);
        m_PrevViewProj = curVP;

        TextureHandle cameraColor = resourceData.activeColorTexture;
        TextureHandle cameraDepth = resourceData.activeDepthTexture;
        TextureHandle mainShadows = resourceData.mainShadowsTexture;   // ✅ 获取阴影贴图

        // 3. 创建临时纹理
        var descriptor = cameraData.cameraTargetDescriptor;
        descriptor.depthBufferBits = 0;
        descriptor.msaaSamples = 1;                                    // 低清纹理不需要 MSAA
        descriptor.width = Mathf.Max(1, descriptor.width / settings.downsampling);
        descriptor.height = Mathf.Max(1, descriptor.height / settings.downsampling);
        TextureHandle tempColor = UniversalRenderer.CreateRenderGraphTexture(renderGraph, descriptor, "VolumeLightTemp", false);

        // 创建低清深度纹理（R32Float 保证深度精度，用于深度感知上采样）
        var depthDescriptor = cameraData.cameraTargetDescriptor;
        depthDescriptor.width = Mathf.Max(1, depthDescriptor.width / settings.downsampling);
        depthDescriptor.height = Mathf.Max(1, depthDescriptor.height / settings.downsampling);
        depthDescriptor.depthBufferBits = 0;
        depthDescriptor.colorFormat = RenderTextureFormat.RFloat;
        depthDescriptor.msaaSamples = 1;
        TextureHandle depthLow = UniversalRenderer.CreateRenderGraphTexture(renderGraph, depthDescriptor, "VolumeLightDepthLow", false);

        // 创建 blur 中间纹理（和 tempColor 同分辨率，乒乓用）
        var blurDescriptor = cameraData.cameraTargetDescriptor;
        blurDescriptor.depthBufferBits = 0;
        blurDescriptor.width = Mathf.Max(1, blurDescriptor.width / settings.downsampling);
        blurDescriptor.height = Mathf.Max(1, blurDescriptor.height / settings.downsampling);
        TextureHandle blurMid = UniversalRenderer.CreateRenderGraphTexture(renderGraph, blurDescriptor, "VolumeLightBlurMid", false);

        // 把低清 texel 尺寸传给 blur shader（descriptor 此时已是低清尺寸）
        settings.material.SetVector(Shader.PropertyToID("_LowResTexel"),
            new Vector4(1f / Mathf.Max(1, descriptor.width), 1f / Mathf.Max(1, descriptor.height), 0, 0));

        var compositeDescriptor = cameraData.cameraTargetDescriptor;
        compositeDescriptor.depthBufferBits = 0;
        TextureHandle compositeColor = UniversalRenderer.CreateRenderGraphTexture(renderGraph, compositeDescriptor, "VolumeLightComposite", false);
        

        using (var builder = renderGraph.AddRasterRenderPass<CustomPassData>("VolumeLightPass", out CustomPassData data))
        {
            data.cameraColor = cameraColor;
            data.cameraDepth = cameraDepth;
            data.mainShadows = mainShadows;
            data.tempColor = tempColor;
            data.material = settings.material;

            builder.UseTexture(data.cameraColor, AccessFlags.Read);
            builder.UseTexture(data.cameraDepth,AccessFlags.Read);
            builder.UseTexture(mainShadows, AccessFlags.Read);
            builder.SetRenderAttachment(data.tempColor, 0, AccessFlags.Write);
            builder.SetRenderFunc<CustomPassData>((CustomPassData data, RasterGraphContext context) => ExecutePass(data, context));
        }
        // 深度降采样 pass（输出到 depthLow）
        using (var builder = renderGraph.AddRasterRenderPass<CustomPassData>("VolumeLightDepthDownsample", out CustomPassData data))
        {
            data.cameraColor = cameraColor;   
            data.depthLow = depthLow;
            data.cameraDepth = cameraDepth;
            data.material = settings.material;

            builder.UseTexture(data.cameraColor, AccessFlags.Read);
            builder.UseTexture(data.cameraDepth, AccessFlags.Read);
            builder.SetRenderAttachment(data.depthLow, 0, AccessFlags.Write);
            builder.SetRenderFunc<CustomPassData>((CustomPassData data, RasterGraphContext context) => ExecuteDepthPass(data, context));
        }


        ///*
        // blurX：tempColor → blurMid，横向
        using (var builder = renderGraph.AddRasterRenderPass<CustomPassData>("BlurX", out CustomPassData data))
        {
            data.blurSrc = tempColor;
            data.blurDst = blurMid;
            data.depthLow = depthLow;
            data.blurAxis = new Vector2(1, 0);
            data.material = settings.material;

            builder.UseTexture(data.blurSrc, AccessFlags.Read);
            builder.UseTexture(data.depthLow, AccessFlags.Read);
            builder.SetRenderAttachment(data.blurDst, 0, AccessFlags.Write);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc<CustomPassData>((CustomPassData d, RasterGraphContext ctx) => ExecuteBlurPass(d, ctx));
        }

        // blurY：blurMid → tempColor，纵向（覆盖原始散射）
        using (var builder = renderGraph.AddRasterRenderPass<CustomPassData>("BlurY", out CustomPassData data))
        {
            data.blurSrc = blurMid;
            data.blurDst = tempColor;
            data.depthLow = depthLow;
            data.blurAxis = new Vector2(0, 1);
            data.material = settings.material;

            builder.UseTexture(data.blurSrc, AccessFlags.Read);
            builder.UseTexture(data.depthLow, AccessFlags.Read);
            builder.SetRenderAttachment(data.blurDst, 0, AccessFlags.Write);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc<CustomPassData>((CustomPassData d, RasterGraphContext ctx) => ExecuteBlurPass(d, ctx));
        }
        //*/

        // ---------- 历史帧降噪（时域累积）----------
        TextureHandle scatterSrc = tempColor;      // 默认：未降噪散射
        if (settings.temporalEnable)
        {
            var histDesc = cameraData.cameraTargetDescriptor;
            histDesc.width = Mathf.Max(1, histDesc.width / settings.downsampling);
            histDesc.height = Mathf.Max(1, histDesc.height / settings.downsampling);
            histDesc.depthBufferBits = 0;
            histDesc.msaaSamples = 1;
            histDesc.colorFormat = RenderTextureFormat.ARGBHalf;   // HDR 散射 + 深度存 A
            RenderingUtils.ReAllocateHandleIfNeeded(ref m_HistoryA, histDesc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "VolumeLightHistA");
            RenderingUtils.ReAllocateHandleIfNeeded(ref m_HistoryB, histDesc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "VolumeLightHistB");

            m_Swap = !m_Swap;                          // 本帧读A写B，下帧对调
            RTHandle histIn = m_Swap ? m_HistoryB : m_HistoryA;
            RTHandle histOut = m_Swap ? m_HistoryA : m_HistoryB;

            TextureHandle histInH = renderGraph.ImportTexture(histIn);
            TextureHandle histOutH = renderGraph.ImportTexture(histOut);

            settings.material.SetFloat(VolumeLightRenderFeature.HistoryFeedback, settings.temporalFeedback);
            settings.material.SetFloat(VolumeLightRenderFeature.HistoryDepthSensitivity, settings.temporalDepthSensitivity);

            using (var builder = renderGraph.AddRasterRenderPass<CustomPassData>("TemporalFilter", out CustomPassData data))
            {
                data.tempColor = tempColor;    // 当前散射（Blitter 源）
                data.depthLow = depthLow;
                data.blurSrc = histInH;      // 历史输入
                data.blurDst = histOutH;     // 本帧输出（= 下帧历史）
                data.material = settings.material;

                builder.UseTexture(data.tempColor, AccessFlags.Read);
                builder.UseTexture(data.depthLow, AccessFlags.Read);
                builder.UseTexture(data.blurSrc, AccessFlags.Read);
                builder.SetRenderAttachment(data.blurDst, 0, AccessFlags.Write);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc<CustomPassData>((CustomPassData d, RasterGraphContext ctx) => ExecuteTemporalPass(d, ctx));
            }

            scatterSrc = histOutH;             // ★ 降噪结果给 composite 用
        }


        using (var builder = renderGraph.AddRasterRenderPass<CustomPassData>("Compositepass",out CustomPassData data))
        {
            data.tempColor = scatterSrc;
            data.depthLow = depthLow;
            data.cameraColor = cameraColor;
            data.compositeColor = compositeColor;
            data.material = settings.material;

            builder.UseTexture(data.tempColor, AccessFlags.Read);
            builder.UseTexture(data.depthLow, AccessFlags.Read);
            builder.UseTexture(data.cameraColor, AccessFlags.Read);

            builder.SetRenderAttachment(data.compositeColor, 0, AccessFlags.Write);

            builder.AllowGlobalStateModification(true);

            builder.SetRenderFunc<CustomPassData>((CustomPassData data, RasterGraphContext context) => ExecuteCompositePass(data, context));
        }
        // 根据 Inspector 的 debugTarget 选择要显示的中间纹理
        TextureHandle showTex = settings.debugTarget switch
        {
            VolumeLightRenderFeature.Settings.DebugTarget.Scatter => tempColor,
            VolumeLightRenderFeature.Settings.DebugTarget.Depth => depthLow,
            VolumeLightRenderFeature.Settings.DebugTarget.BlurMid => blurMid,
            _ => compositeColor
        };
        renderGraph.AddBlitPass(showTex, cameraColor, Vector2.one, Vector2.zero,
            filterMode: BlitFilterMode.ClampBilinear, passName: "DebugShow");

    }



    private void ExecutePass(CustomPassData data, RasterGraphContext context)
    {
        Blitter.BlitTexture(context.cmd, data.cameraColor, new Vector4(1, 1, 0, 0), data.material, 0);
    }

    private void ExecuteDepthPass(CustomPassData data, RasterGraphContext context)
    {
        // 执行 material 的 pass 1（DepthDownsample），输出到 depthLow
        Blitter.BlitTexture(context.cmd, data.cameraColor, new Vector4(1, 1, 0, 0), data.material, 1);
    }

    private void ExecuteBlurPass(CustomPassData data, RasterGraphContext context)
    {
        // 低清深度给双边权重用
        context.cmd.SetGlobalTexture("_LowResDepth", data.depthLow);
        // 方向（X 或 Y）
        context.cmd.SetGlobalVector("_BlurAxis", data.blurAxis);
        // 源纹理绑为 _BlitTexture，跑 shader pass 2（Blur）
        Blitter.BlitTexture(context.cmd, data.blurSrc, new Vector4(1, 1, 0, 0), data.material, 2);
    }

    private void ExecuteCompositePass(CustomPassData data, RasterGraphContext context)
    {
        context.cmd.SetGlobalTexture("_LowResScatter", data.tempColor);
        context.cmd.SetGlobalTexture("_LowResDepth", data.depthLow);
        Blitter.BlitTexture(context.cmd, data.cameraColor, new Vector4(1, 1, 0, 0), data.material, 4);
    }


    private void ExecuteTemporalPass(CustomPassData data, RasterGraphContext context)
    {
        // 历史纹理绑为全局供 pass 3 采样（已 UseTexture 登记，RG 保证顺序）
        context.cmd.SetGlobalTexture("_HistoryTexture", data.blurSrc);
        // 源 = 当前帧散射，自动绑为 _BlitTexture；跑 shader pass 3
        Blitter.BlitTexture(context.cmd, data.tempColor, new Vector4(1, 1, 0, 0), data.material, 3);
    }
}
