using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.View
{
    /// <summary>
    /// 银色海克斯 Hover。保留原版的 8 个发射层，并按各自的寿命计算透明度。
    /// 外发光是持续粒子，扫光、短闪和背景侵蚀是单次粒子，不能共用一个淡入曲线。
    /// </summary>
    public class AugmentHoverVfxPlayer : MonoBehaviour
    {
        [Header("原版 8 层（留空时按名字查找）")]
        [SerializeField] Image _glow;
        [SerializeField] Image _glow1;
        [SerializeField] Image _frameBaseIdle;
        [SerializeField] Image _frameFlash;
        [SerializeField] Image _frameIdle;
        [SerializeField] Image _frameSweep;
        [SerializeField] Image _bg;
        [SerializeField] Image _bg1;

        [Header("进入与退出")]
        [SerializeField] float _glowFadeIn = 0.25f;
        [SerializeField] float _frameDelay = 0.14f;
        [SerializeField] float _frameFadeIn = 0.10f;
        [SerializeField] float _fadeOut = 0.15f;

        [Header("斜向扫光（UV 数值为当前近似校准值，不是反编译出的完整曲线）")]
        [SerializeField] float _sweepDuration = 0.8f;
        [SerializeField] Vector2 _sweepFrom = new Vector2(-1.15f, -1.15f);
        [SerializeField] Vector2 _sweepTo = new Vector2(0.65f, 0.65f);

        static readonly int MultOffsetId = Shader.PropertyToID("_MultOffset");
        static readonly int ProgressId = Shader.PropertyToID("_Progress");
        static readonly int UnscaledTimeId = Shader.PropertyToID("_UnscaledTime");

        readonly List<Material> _runtimeMaterials = new List<Material>();

        Material _glowMaterial;
        Material _glow1Material;
        Material _frameBaseIdleMaterial;
        Material _frameFlashMaterial;
        Material _frameIdleMaterial;
        Material _sweepMaterial;
        Material _bgMaterial;
        Material _bg1Material;

        Tween _fadeTween;
        bool _initialized;
        bool _hovering;
        float _time;
        float _masterAlpha;

        void Reset()
        {
            AutoBindLayers();
        }

        void Awake()
        {
            Initialize();
        }

        void AutoBindLayers()
        {
            if (_glow == null) _glow = FindLayer("Glow");
            if (_glow1 == null) _glow1 = FindLayer("Glow1");
            if (_frameBaseIdle == null) _frameBaseIdle = FindLayer("FrameBaseIdle");
            if (_frameFlash == null) _frameFlash = FindLayer("FrameFlash");
            if (_frameIdle == null) _frameIdle = FindLayer("FrameIdle");
            if (_frameSweep == null) _frameSweep = FindLayer("FrameSweep");
            if (_bg == null) _bg = FindLayer("BG");
            if (_bg1 == null) _bg1 = FindLayer("BG1");
        }

        Image FindLayer(string childName)
        {
            Transform child = transform.Find(childName);
            return child != null ? child.GetComponent<Image>() : null;
        }

        /// <summary>供编辑器构建器一次性写入引用，运行时不需要拖 8 次。</summary>
        public void ConfigureLayers(
            Image glow, Image glow1, Image frameBaseIdle, Image frameFlash,
            Image frameIdle, Image frameSweep, Image bg, Image bg1)
        {
            _glow = glow;
            _glow1 = glow1;
            _frameBaseIdle = frameBaseIdle;
            _frameFlash = frameFlash;
            _frameIdle = frameIdle;
            _frameSweep = frameSweep;
            _bg = bg;
            _bg1 = bg1;
        }

        void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            AutoBindLayers();
            _glowMaterial = CloneMaterial(_glow);
            _glow1Material = CloneMaterial(_glow1);
            _frameBaseIdleMaterial = CloneMaterial(_frameBaseIdle);
            _frameFlashMaterial = CloneMaterial(_frameFlash);
            _frameIdleMaterial = CloneMaterial(_frameIdle);
            _sweepMaterial = CloneMaterial(_frameSweep);
            _bgMaterial = CloneMaterial(_bg);
            _bg1Material = CloneMaterial(_bg1);

            _masterAlpha = 0f;
            SetAllAlpha(0f);
            SetSweepOffset(_sweepFrom);
            gameObject.SetActive(false);
        }

        Material CloneMaterial(Image image)
        {
            if (image == null || image.material == null) return null;

            // UI Image 不使用 MaterialPropertyBlock；每张卡克隆材质，避免改到另外两张卡。
            Material instance = new Material(image.material)
            {
                name = image.material.name + " (Hover Runtime)"
            };
            image.material = instance;
            _runtimeMaterials.Add(instance);
            return instance;
        }

        public void PlayHover()
        {
            Initialize();
            if (_hovering) return;

            _hovering = true;
            _time = 0f;
            gameObject.SetActive(true);
            SetSweepOffset(_sweepFrom);

            _fadeTween?.Kill();
            _fadeTween = DOTween.To(
                () => _masterAlpha,
                value => _masterAlpha = value,
                1f,
                Mathf.Max(0.01f, _glowFadeIn)
            ).SetEase(Ease.OutQuad).SetUpdate(true);

            UpdateLayers();
        }

        public void StopHover()
        {
            if (!_initialized) return;
            _hovering = false;

            _fadeTween?.Kill();
            if (!gameObject.activeSelf)
            {
                _masterAlpha = 0f;
                return;
            }

            _fadeTween = DOTween.To(
                () => _masterAlpha,
                value => _masterAlpha = value,
                0f,
                Mathf.Max(0.01f, _fadeOut)
            ).SetEase(Ease.OutQuad).SetUpdate(true);
        }

        void Update()
        {
            if (_hovering) _time += Time.unscaledDeltaTime;
            UpdateLayers();

            if (!_hovering && _masterAlpha <= 0.001f)
            {
                _masterAlpha = 0f;
                SetAllAlpha(0f);
                gameObject.SetActive(false);
            }
        }

        void UpdateLayers()
        {
            float shaderTime = Time.unscaledTime;
            for (int i = 0; i < _runtimeMaterials.Count; i++)
            {
                if (_runtimeMaterials[i] != null)
                    _runtimeMaterials[i].SetFloat(UnscaledTimeId, shaderTime);
            }

            // GLOW：4 秒生命；GLOW1：2 秒生命。原发射器会连续生成多个粒子，
            // 这里用不完全归零的重叠包络近似多粒子叠加，避免变成一张静态底光。
            float glowPulse = Pulse(_time + 2f, 4f);
            float glow1Pulse = Pulse(_time + 0.4f, 2f);
            SetAlpha(_glow, Mathf.Lerp(0.25f, 1f, glowPulse));
            SetAlpha(_glow1, Mathf.Lerp(0.15f, 0.85f, glow1Pulse));

            // 0.1 秒出现的非加法持续框。
            SetAlpha(_frameBaseIdle, FadeAfterDelay(_time, 0.10f, 0.06f));

            // 0.1 秒短闪：前 40% 为 0，随后升到 1，寿命结束立即消失。
            SetAlpha(_frameFlash, EvaluateFrameFlash(_time));

            // 0.14 秒出现的加法持续框，Alpha 0.75 已保存在材质 Birth Color 中。
            SetAlpha(_frameIdle, FadeAfterDelay(_time, _frameDelay, _frameFadeIn));

            // 0.8 秒单次扫光；只让一条窄渐变经过边框，而不是整张图一直发亮。
            float sweepT = Mathf.Clamp01(_time / Mathf.Max(0.01f, _sweepDuration));
            SetSweepOffset(Vector2.LerpUnclamped(_sweepFrom, _sweepTo, sweepT));
            SetAlpha(_frameSweep, EvaluateSweep(_time));

            // 两层 0.3 秒弱背景，峰值出现在归一化寿命 0.3（即 0.09 秒）。
            float bgT = Mathf.Clamp01(_time / 0.3f);
            float bgAlpha = EvaluateBackground(bgT);
            SetAlpha(_bg, bgAlpha);
            SetAlpha(_bg1, bgAlpha);
            SetProgress(_bgMaterial, bgT);
            SetProgress(_bg1Material, bgT);
        }

        static float Pulse(float time, float lifetime)
        {
            float t = Mathf.Repeat(time, lifetime) / lifetime;
            return t < 0.5f
                ? Mathf.SmoothStep(0f, 1f, t * 2f)
                : Mathf.SmoothStep(1f, 0f, (t - 0.5f) * 2f);
        }

        static float FadeAfterDelay(float time, float delay, float duration)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((time - delay) / Mathf.Max(0.01f, duration)));
        }

        static float EvaluateFrameFlash(float time)
        {
            if (time < 0f || time >= 0.1f) return 0f;
            float t = time / 0.1f;
            return t <= 0.4f ? 0f : (t - 0.4f) / 0.6f;
        }

        float EvaluateSweep(float time)
        {
            if (time < 0f || time >= _sweepDuration) return 0f;
            float fadeIn = Mathf.Clamp01(time / 0.05f);
            float fadeOut = Mathf.Clamp01((_sweepDuration - time) / 0.15f);
            return Mathf.Min(fadeIn, fadeOut);
        }

        static float EvaluateBackground(float t)
        {
            if (t <= 0f || t >= 1f) return 0f;
            return t < 0.3f ? t / 0.3f : 1f - (t - 0.3f) / 0.7f;
        }

        void SetSweepOffset(Vector2 offset)
        {
            if (_sweepMaterial == null) return;
            _sweepMaterial.SetVector(MultOffsetId, new Vector4(offset.x, offset.y, 0f, 0f));
        }

        static void SetProgress(Material material, float progress)
        {
            if (material != null) material.SetFloat(ProgressId, progress);
        }

        void SetAllAlpha(float alpha)
        {
            SetAlpha(_glow, alpha);
            SetAlpha(_glow1, alpha);
            SetAlpha(_frameBaseIdle, alpha);
            SetAlpha(_frameFlash, alpha);
            SetAlpha(_frameIdle, alpha);
            SetAlpha(_frameSweep, alpha);
            SetAlpha(_bg, alpha);
            SetAlpha(_bg1, alpha);
        }

        void SetAlpha(Image image, float alpha)
        {
            if (image == null) return;
            Color color = image.color;
            color.a = alpha * _masterAlpha;
            image.color = color;
        }

        void OnDisable()
        {
            _fadeTween?.Kill();
            _hovering = false;
            _masterAlpha = 0f;
        }

        void OnDestroy()
        {
            _fadeTween?.Kill();
            for (int i = 0; i < _runtimeMaterials.Count; i++)
            {
                if (_runtimeMaterials[i] != null) Destroy(_runtimeMaterials[i]);
            }
            _runtimeMaterials.Clear();
        }
    }
}
