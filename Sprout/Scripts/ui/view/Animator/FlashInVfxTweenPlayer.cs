using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 独立的八层 UI FlashIn 特效播放器，使用 DOTween 驱动。
/// 数据结构、材质克隆、播放、停止和编辑预览全部包含在本类中。
///
/// 运行时：Sequence + Tween 推进每层 0→1 的归一化生命。
/// 编辑预览：PreviewAt 按指定秒数手动计算，不启动 Tween。
/// </summary>
public class FlashInVfxTweenPlayer : MonoBehaviour
{
    [Serializable]
    public class VfxLayer
    {
        [Tooltip("层名，仅用于 Inspector 识别")]
        public string layerName;

        [Tooltip("这一层对应的 Image")]
        public Image img;

        [Tooltip("这一层的模板材质（UI/AugmentVfx）。运行时自动克隆，不会污染资产文件")]
        public Material mat;

        [Tooltip("渲染顺序：越小越先画（在下面）")]
        public int pass;

        [Tooltip("RectTransform 尺寸")]
        public Vector2 size = new Vector2(374.5f, 585f);

        [Tooltip("这一层的寿命（秒）")]
        [Min(0.0001f)]
        public float lifetime = 0.35f;

        [Tooltip("Color over lifetime。x = 本层归一化生命 0~1")]
        public Gradient colorOverLife = new Gradient();

        [Tooltip("是否驱动 _Progress（溶解）")]
        public bool useErosion = true;

        [Tooltip("是否驱动 _UnscaledTime（UV 滚动 / 旋转）")]
        public bool useUvTime = true;

        [Tooltip("是否把本层归一化生命写进 _LifeT（颜色 LUT）")]
        public bool useRamp;

        [NonSerialized] public Material runtimeMat;
    }

    [Header("特效层列表")]
    [SerializeField] List<VfxLayer> _layers = new();

    [Tooltip("可选：金色/棱彩的运动星光。银色保持为空即可")]
    [SerializeField] FlashInSparklesPlayer _sparkles;

    public FlashInSparklesPlayer Sparkles
    {
        get => _sparkles;
        set => _sparkles = value;
    }

    [Header("播放设置")]
    public KeyCode playKey = KeyCode.T;
    public bool hideOnStart = true;
    public bool sortHierarchyByPass = true;

    [Range(0.05f, 2f)]
    public float playbackSpeed = 1f;

    Sequence _seq;
    bool _playing;
    float _elapsed;          // 供 PreviewAt 使用
    float _totalDuration = -1f;

    public bool IsPlaying => _playing || (_sparkles != null && _sparkles.IsPlaying);

    /// <summary>给编辑器生成工具填充配置；运行时仍由本组件统一管理。</summary>
    public List<VfxLayer> Layers => _layers;

    void OnValidate()
    {
        // 在 Inspector 修改 lifetime 后，重新计算预览总时长。
        _totalDuration = -1f;
    }

    void Awake()
    {
        EnsureSparklesReference();

        if (sortHierarchyByPass)
        {
            _layers.Sort((a, b) => a.pass.CompareTo(b.pass));
            for (int i = 0; i < _layers.Count; i++)
            {
                if (_layers[i].img == null) continue;
                _layers[i].img.transform.SetSiblingIndex(i);
            }
        }

        foreach (var l in _layers)
        {
            if (l.img == null) continue;

            l.img.raycastTarget = false;
            l.img.rectTransform.sizeDelta = l.size;
            l.img.rectTransform.anchoredPosition = Vector2.zero;

            // 每层使用自己的材质实例，不污染资产，也不影响其他卡片。
            if (l.mat != null)
            {
                l.runtimeMat = new Material(l.mat);
                l.runtimeMat.name = l.mat.name + " (Tween Runtime)";
                l.img.material = l.runtimeMat;
            }
        }

        if (hideOnStart)
        {
            Apply(true);
            if (_sparkles != null) _sparkles.Stop();
        }
    }

    void EnsureSparklesReference()
    {
        if (_sparkles == null)
            _sparkles = GetComponentInChildren<FlashInSparklesPlayer>(true);
    }

    void Update()
    {
        if (playKey != KeyCode.None && Input.GetKeyDown(playKey))
            Play();

        // 运行时不在这里累计时间，由 DOTween 推进。
    }

    float TotalDuration
    {
        get
        {
            if (_totalDuration < 0f)
            {
                EnsureSparklesReference();
                _totalDuration = 0.0001f;
                foreach (var l in _layers)
                    if (l.lifetime > _totalDuration) _totalDuration = l.lifetime;

                if (_sparkles != null && _sparkles.PreviewDuration > _totalDuration)
                    _totalDuration = _sparkles.PreviewDuration;
            }
            return _totalDuration;
        }
    }

    // ---------------------------------------------------------------- 播放

    [ContextMenu("Play")]
    public void Play()
    {
        EnsureSparklesReference();
        _seq?.Kill();
        _playing = false;
        _elapsed = 0f;

        _seq = DOTween.Sequence().SetUpdate(true); // Time.timeScale = 0 也能播放
        _seq.timeScale = playbackSpeed;

        foreach (var l in _layers)
        {
            if (l.img == null) continue;

            float lifetime = Mathf.Max(l.lifetime, 0.0001f);

            // 每层从 0 秒同时开始，但使用各自的 lifetime。
            _seq.Insert(0f, DOTween.To(
                () => 0f,
                lt =>
                {
                    float layerElapsed = lt * lifetime;
                    ApplyLayer(l, lt, layerElapsed, false);
                },
                1f,
                lifetime
            ).SetEase(Ease.Linear));

            // 本层寿命结束后隐藏。
            _seq.InsertCallback(lifetime, () => SetLayerHidden(l));
        }

        _seq.OnComplete(() => _playing = false);

        _playing = true;
        Apply(false); // 重置并显示第 0 帧

        if (_sparkles != null)
        {
            _sparkles.playbackSpeed = playbackSpeed;
            _sparkles.Play();
        }
    }

    [ContextMenu("Stop")]
    public void Stop()
    {
        EnsureSparklesReference();
        _seq?.Kill();
        _playing = false;
        Apply(true);
        if (_sparkles != null) _sparkles.Stop();
    }

    void SetLayerHidden(VfxLayer l)
    {
        if (l.img == null) return;

        Color c = l.img.color;
        c.a = 0f;
        l.img.color = c;
    }

    // ---------------------------------------------------------------- 应用参数

    void ApplyLayer(VfxLayer l, float lt, float elapsed, bool forceHidden)
    {
        if (l.img == null) return;

        Color c = l.colorOverLife != null
            ? l.colorOverLife.Evaluate(lt)
            : Color.white;

        if (forceHidden) c.a = 0f;
        l.img.color = c;

        // 编辑模式预览时没有 runtimeMat，使用模板材质。
        var m = l.runtimeMat != null ? l.runtimeMat : l.mat;
        if (m == null) return;

        if (l.useErosion)
            m.SetFloat("_Progress", lt);
        if (l.useUvTime)
            m.SetFloat("_UnscaledTime", elapsed);
        if (l.useRamp)
            m.SetFloat("_LifeT", lt);
    }

    /// <summary>按 _elapsed 设置整个效果，供编辑器预览或停止状态使用。</summary>
    void Apply(bool forceHidden)
    {
        foreach (var l in _layers)
        {
            if (l.img == null) continue;

            float lt = Mathf.Clamp01(_elapsed / Mathf.Max(l.lifetime, 0.0001f));
            bool dead = _elapsed > l.lifetime;
            ApplyLayer(l, lt, _elapsed, forceHidden || dead);
        }
    }

    // ---------------------------------------------------------------- 编辑器预览

    /// <summary>定格到指定秒数；会停止当前 Tween，避免两套时间系统同时写参数。</summary>
    public void PreviewAt(float elapsed)
    {
        EnsureSparklesReference();
        _seq?.Kill();
        _playing = false;
        _elapsed = Mathf.Max(0f, elapsed);
        Apply(false);
        if (_sparkles != null) _sparkles.PreviewAt(_elapsed);
    }

    public float PreviewDuration => TotalDuration;

    void OnDisable()
    {
        _seq?.Kill();
        _playing = false;
    }

    void OnDestroy()
    {
        _seq?.Kill();

        foreach (var l in _layers)
            if (l.runtimeMat != null) Destroy(l.runtimeMat);
    }
}
