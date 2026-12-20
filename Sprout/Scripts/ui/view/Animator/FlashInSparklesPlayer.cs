using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// FlashIn 的 UI 星光发射器。每个发射器使用自己的 Image 对象池。
/// 发射寿命、单颗粒子寿命、随机尺寸、初速度、阻力和缩放曲线分别配置。
/// 运行时使用 unscaledDeltaTime，编辑预览使用固定步长模拟。
/// </summary>
public class FlashInSparklesPlayer : MonoBehaviour
{
    [Serializable]
    public class SparkleEmitter
    {
        [Header("基础")]
        public string emitterName;
        public RectTransform root;
        public Sprite sprite;
        public Material material;
        public Color birthColor = Color.white;
        public Gradient colorOverLife = new Gradient();

        [Tooltip("可选：棱彩 particleColorTexture 展开成的颜色表；金色留空")]
        public Gradient colorRampOverLife;

        [Header("出生区域与尺寸")]
        public Vector2 emitterPosition;
        public Vector2 spawnSize;
        public Vector2 birthSize = new Vector2(100f, 1f);

        [Header("运动")]
        public Vector2 birthVelocity = new Vector2(0f, 500f);
        public Vector2 birthDrag = new Vector2(0f, 5f);

        [Header("发射")]
        [Min(0f)] public float emissionDuration = 0.15f;
        [Min(0f)] public float emissionRate = 50f;
        public AnimationCurve emissionRateOverLife = AnimationCurve.Constant(0f, 1f, 1f);

        [Header("单颗粒子")]
        [Min(0.001f)] public float particleLifetime = 0.3f;
        public AnimationCurve lifetimeFactor = AnimationCurve.Linear(0f, 0.5f, 1f, 1f);
        public AnimationCurve birthSizeXFactor = AnimationCurve.Constant(0f, 1f, 1f);
        public AnimationCurve velocityYFactor = AnimationCurve.Constant(0f, 1f, 1f);
        public AnimationCurve scaleOverLife = new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0f));

        [Min(1)] public int maxParticles = 128;
    }

    sealed class Particle
    {
        public Image image;
        public float age;
        public float lifetime;
        public Vector2 size;
        public Vector2 origin;
        public Vector2 velocity;
    }

    sealed class EmitterRuntime
    {
        public SparkleEmitter config;
        public Material material;
        public float emittedTime;
        public float emissionAccumulator;
        public readonly List<Particle> pool = new List<Particle>();
    }

    [SerializeField] List<SparkleEmitter> _emitters = new List<SparkleEmitter>();

    [Range(0.05f, 2f)]
    public float playbackSpeed = 1f;

    readonly List<EmitterRuntime> _runtimes = new List<EmitterRuntime>();
    System.Random _random;
    float _elapsed;
    bool _playing;
    bool _initialized;

    public List<SparkleEmitter> Emitters => _emitters;
    public bool IsPlaying => _playing;

    public float PreviewDuration
    {
        get
        {
            float duration = 0f;
            foreach (var e in _emitters)
            {
                if (e == null) continue;
                float end = e.emissionDuration + e.particleLifetime;
                if (end > duration) duration = end;
            }
            return Mathf.Max(duration, 0.0001f);
        }
    }

    void Awake()
    {
        // 父播放器可能先调用 Stop；这里复用已完成的初始化，避免重复克隆材质。
        EnsureInitialized();
        Stop();
    }

    void Update()
    {
        if (!_playing) return;

        Advance(Time.unscaledDeltaTime * playbackSpeed);
        if (_elapsed >= PreviewDuration)
            _playing = false;
    }

    [ContextMenu("Play")]
    public void Play()
    {
        EnsureInitialized();
        ResetSimulation();
        _playing = true;
    }

    [ContextMenu("Stop")]
    public void Stop()
    {
        EnsureInitialized();
        ResetSimulation();
    }

    /// <summary>供 FlashInVfxTweenPlayer 的编辑器时间条同步调用。</summary>
    public void PreviewAt(float elapsed)
    {
        EnsureInitialized();
        ResetSimulation();

        float remaining = Mathf.Clamp(elapsed, 0f, PreviewDuration);
        const float fixedStep = 1f / 120f;
        while (remaining > 0f)
        {
            float dt = Mathf.Min(fixedStep, remaining);
            Advance(dt);
            remaining -= dt;
        }

        _playing = false;
    }

    void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;
        _runtimes.Clear();

        foreach (var config in _emitters)
        {
            if (config == null) continue;

            var runtime = new EmitterRuntime { config = config };
            if (Application.isPlaying && config.material != null)
            {
                runtime.material = new Material(config.material)
                {
                    name = config.material.name + " (Sparkles Runtime)"
                };
            }
            else
            {
                runtime.material = config.material;
            }

            _runtimes.Add(runtime);
        }
    }

    void ResetSimulation()
    {
        _elapsed = 0f;
        _playing = false;
        _random = new System.Random(17017);

        foreach (var runtime in _runtimes)
        {
            runtime.emittedTime = 0f;
            runtime.emissionAccumulator = 0f;
            foreach (var particle in runtime.pool)
                Deactivate(particle);
        }
    }

    void Advance(float dt)
    {
        if (dt <= 0f) return;
        _elapsed += dt;

        // 先更新已有粒子，新生成的粒子从当前帧的 0 岁开始了。
        foreach (var runtime in _runtimes)
        {
            foreach (var particle in runtime.pool)
            {
                if (particle.image == null || !particle.image.gameObject.activeSelf)
                    continue;

                particle.age += dt;
                if (particle.age >= particle.lifetime)
                {
                    Deactivate(particle);
                    continue;
                }

                ApplyParticle(runtime.config, particle);
            }
        }

        foreach (var runtime in _runtimes)
        {
            var config = runtime.config;
            float remainingEmission = Mathf.Max(0f, config.emissionDuration - runtime.emittedTime);
            float emissionDt = Mathf.Min(dt, remainingEmission);
            if (emissionDt <= 0f || config.emissionRate <= 0f) continue;

            float middle = runtime.emittedTime + emissionDt * 0.5f;
            float emissionT = config.emissionDuration > 0f
                ? Mathf.Clamp01(middle / config.emissionDuration)
                : 1f;
            float rateScale = Mathf.Max(0f, config.emissionRateOverLife.Evaluate(emissionT));
            runtime.emissionAccumulator += config.emissionRate * rateScale * emissionDt;
            runtime.emittedTime += emissionDt;

            while (runtime.emissionAccumulator >= 1f)
            {
                runtime.emissionAccumulator -= 1f;
                Spawn(runtime);
            }
        }
    }

    void Spawn(EmitterRuntime runtime)
    {
        var config = runtime.config;
        if (config.sprite == null) return;

        Particle particle = null;
        foreach (var candidate in runtime.pool)
        {
            if (candidate.image != null && !candidate.image.gameObject.activeSelf)
            {
                particle = candidate;
                break;
            }
        }

        if (particle == null)
        {
            if (runtime.pool.Count >= config.maxParticles) return;
            particle = CreateParticle(runtime);
            if (particle == null) return;
            runtime.pool.Add(particle);
        }

        float randomLife = Random01();
        float randomSize = Random01();
        float randomVelocity = Random01();
        float sizeFactor = Mathf.Max(0f, config.birthSizeXFactor.Evaluate(randomSize));
        float velocityFactor = config.velocityYFactor.Evaluate(randomVelocity);

        particle.age = 0f;
        particle.lifetime = Mathf.Max(0.001f,
            config.particleLifetime * Mathf.Max(0.001f, config.lifetimeFactor.Evaluate(randomLife)));
        particle.size = new Vector2(config.birthSize.x * sizeFactor, config.birthSize.y);
        particle.origin = config.emitterPosition + new Vector2(
            (Random01() - 0.5f) * config.spawnSize.x,
            (Random01() - 0.5f) * config.spawnSize.y);
        particle.velocity = new Vector2(
            config.birthVelocity.x,
            config.birthVelocity.y * velocityFactor);

        particle.image.gameObject.SetActive(true);
        ApplyParticle(config, particle);
    }

    Particle CreateParticle(EmitterRuntime runtime)
    {
        var config = runtime.config;
        Transform parent = config.root != null ? config.root : transform;

        var go = new GameObject(config.emitterName + "_Particle",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        if (!Application.isPlaying)
            go.hideFlags = HideFlags.DontSave;

        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.localScale = Vector3.one;

        var image = go.GetComponent<Image>();
        image.sprite = config.sprite;
        image.material = runtime.material;
        image.type = Image.Type.Simple;
        image.preserveAspect = false;
        image.raycastTarget = false;

        go.SetActive(false);
        return new Particle { image = image };
    }

    void ApplyParticle(SparkleEmitter config, Particle particle)
    {
        float t = Mathf.Clamp01(particle.age / particle.lifetime);
        var rect = particle.image.rectTransform;
        rect.anchoredPosition = particle.origin + new Vector2(
            IntegrateDrag(particle.velocity.x, config.birthDrag.x, particle.age),
            IntegrateDrag(particle.velocity.y, config.birthDrag.y, particle.age));

        float scale = Mathf.Max(0f, config.scaleOverLife.Evaluate(t));
        rect.sizeDelta = particle.size * scale;

        Gradient gradient = config.colorOverLife;
        Color overLife = gradient != null ? gradient.Evaluate(t) : Color.white;
        Color ramp = config.colorRampOverLife != null
            ? config.colorRampOverLife.Evaluate(t)
            : Color.white;
        particle.image.color = config.birthColor * overLife * ramp;
    }

    static float IntegrateDrag(float velocity, float drag, float age)
    {
        if (Mathf.Abs(drag) < 0.0001f) return velocity * age;
        return velocity * (1f - Mathf.Exp(-drag * age)) / drag;
    }

    float Random01()
    {
        return _random != null ? (float)_random.NextDouble() : 0.5f;
    }

    static void Deactivate(Particle particle)
    {
        if (particle?.image == null) return;
        particle.image.color = Color.clear;
        particle.image.gameObject.SetActive(false);
    }

    void OnDisable()
    {
        _playing = false;
    }

    void OnDestroy()
    {
        if (!Application.isPlaying) return;

        foreach (var runtime in _runtimes)
            if (runtime.material != null)
                Destroy(runtime.material);
    }
}
