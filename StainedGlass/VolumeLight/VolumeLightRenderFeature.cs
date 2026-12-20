using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class VolumeLightRenderFeature : ScriptableRendererFeature
{
    [System.Serializable]
    public class Settings
    {
        [Header("Material")]
        public Material material;

        [Header("Ray March")]
        [Range(1, 128)]
        public int samples = 32;
        [Min(0.1f)]
        public float maxDistance = 100f;
        [Range(0f, 1f)]
        public float jitter = 1f;

        [Header("Lighting")]
        [Range(-1f, 1f)]
        public float scattering = 0f;
        [Min(0f)]
        public float intensity = 1f;

        [Header("Sun Direction (Override)")]
        public Vector3 sunDirection = Vector3.zero;   // ✅ 新增，零向量表示自动获取

        [Header("Rendering")]
        [Range(1, 8)]
        public int downsampling = 2;

        [Header("3D Fog")]
        [Min(0f)]
        public float noiseSpeed = 0.05f;                                // 雾流动速度（UV 滚动）

        [Header("3D Fog Texture")]
        public Texture3D fogTexture3D;   // ← 拖 3D 密度纹理资产（采样雾密度）

        [Header("Temporal Denoise")]
        public bool temporalEnable = true;                 // 历史帧降噪总开关
        [Range(0f, 0.95f)]
        public float temporalFeedback = 0.85f;             // 历史占比（越大越平滑，越易拖影）
        [Range(0f, 0.5f)]
        public float temporalDepthSensitivity = 0.02f;     // 深度差灵敏度（防残影）

        [Header("Surface Tint (表面重着色)")]
        [Tooltip("染色强度。0 = 关闭；1 = 完全用彩窗颜色替换白色光斑")]
        [Range(0f, 1f)]
        public float tintAmount = 0f;
        [Tooltip("染色后的亮度倍数。1 = 保持原亮度")]
        [Range(0f, 4f)]
        public float tintBrightness = 1.0f;

        [Header("Debug")]
        public Stage stage = Stage.Full;
        public DebugTarget debugTarget = DebugTarget.Final;   // ← 新增：看哪个中间产物

        public enum DebugTarget { None, Scatter, Depth, BlurMid, Final }   // ← 新增
        public enum Stage{RayMarch,GaussianBlur,Full}
    }


    public Settings settings = new Settings();

    private VolumeLightRenderPass renderPass;

    public static readonly int Steps = Shader.PropertyToID("_Steps");

    public static readonly int MaxDistance = Shader.PropertyToID("_MaxDistance");

    public static readonly int Jitter = Shader.PropertyToID("_JitterVolumetric");

    public static readonly int Scattering = Shader.PropertyToID("_Scattering");

    public static readonly int Intensity = Shader.PropertyToID("_Intensity");

    public static readonly int SunDirection = Shader.PropertyToID("_SunDirection");

    // 雾流动速度
    public static readonly int NoiseSpeed = Shader.PropertyToID("_NoiseSpeed");

    // 3D 密度纹理
    public static readonly int FogTexture = Shader.PropertyToID("_FogTexture3D");

    // 历史帧降噪
    public static readonly int HistoryTexture = Shader.PropertyToID("_HistoryTexture");
    public static readonly int HistoryFeedback = Shader.PropertyToID("_HistoryFeedback");
    public static readonly int HistoryDepthSensitivity = Shader.PropertyToID("_HistoryDepthSensitivity");


    // ★ 时域抖动开关（由 temporalEnable 驱动）
    public static readonly int TemporalJitter = Shader.PropertyToID("_TemporalJitter");

    // 表面重着色
    public static readonly int TintAmount = Shader.PropertyToID("_TintAmount");
    public static readonly int TintBrightness = Shader.PropertyToID("_TintBrightness");



    public override void Create()
    {
        renderPass = new VolumeLightRenderPass();
        renderPass.renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
    }


    /*
    public override void SetupRenderPasses(ScriptableRenderer renderer, in RenderingData renderingData)
    {
        renderPass.Setup();
    }
    */

    protected override void Dispose(bool disposing)
    {
        if (renderPass != null)
        {
            renderPass.Dispose();
            renderPass = null;
        }
    }


    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if(settings.material == null)
        {
            return;
        }
        renderPass.Setup(settings);
        renderer.EnqueuePass(renderPass);
    }
}
