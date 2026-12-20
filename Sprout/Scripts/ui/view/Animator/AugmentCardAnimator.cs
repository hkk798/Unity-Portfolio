using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.View
{
    /// <summary>
    /// 单张卡片的动画器。
    /// 群体 FlashIn 出场由 AugmentCardsShowAnimator 协调；
    /// 本类只负责自己卡片本体的显示，以及后续的 Hover / Selected。
    /// </summary>
    public class AugmentCardAnimator : MonoBehaviour
    {
        const string P0 = "_Progress";
        const string P1 = "_Progress1";

        [Serializable]
        public class Layer
        {
            public Image image;

            [Tooltip("比【上一层】晚多少秒开始。0 = 同时；0.17 = 第一层播到一半时开始；0.34 = 上一层播完再开始")]
            public float startOffset = 0f;

            [Header("_Progress")]
            public float p0Start = 1.2f;
            public float p0End = 0.2f;
            public float p0Duration = 0.34f;

            [Header("_Progress1（层内，相对本层起点）")]
            public float p1Start = 0.0f;
            public float p1End = 0.8f;
            public float p1Duration = 0.34f;
            public float p1Delay = 0f;

            [NonSerialized] public Material mat;
        }

        [Header("卡片本体层列表（按 startOffset 错开）")]
        [SerializeField] List<Layer> _layers = new List<Layer>();

        [Header("卡片本体")]
        [SerializeField] CanvasGroup _cardVisual;
        [SerializeField, Min(0f)] float _cardFadeInDuration = 0.08f;

        [Header("单卡测试按键；群体测试时设为 None")]
        [SerializeField] KeyCode _testKey = KeyCode.None;

        Sequence _seq;

        void Update()
        {
            if (_testKey != KeyCode.None && Input.GetKeyDown(_testKey))
                PlayShow();
        }

        /// <summary>单卡测试/回退入口：不包含 FlashIn，只显示卡片本体。</summary>
        public void PlayShow()
        {
            PrepareShow();
            PlayReveal();
        }

        /// <summary>群体出场第一阶段：隐藏卡片本体并重置材质，但不启动卡片动画。</summary>
        public void PrepareShow()
        {
            _seq?.Kill();

            if (_cardVisual != null)
                _cardVisual.alpha = 0f;

            EnsureLayerMaterials();

            for (int i = 0; i < _layers.Count; i++)
            {
                var layer = _layers[i];
                if (layer == null || layer.mat == null) continue;

                layer.mat.SetFloat(P0, layer.p0Start);
                layer.mat.SetFloat(P1, layer.p1Start);
            }
        }

        /// <summary>群体出场第二阶段：显示卡片本体，并播放自己的材质层动画。</summary>
        public void PlayReveal()
        {
            _seq?.Kill();
            _seq = DOTween.Sequence().SetUpdate(true);

            if (_cardVisual != null)
            {
                _seq.Insert(0f,
                    _cardVisual.DOFade(1f, Mathf.Max(0.0001f, _cardFadeInDuration))
                        .SetUpdate(true));
            }

            float cursor = 0f;

            for (int i = 0; i < _layers.Count; i++)
            {
                var layer = _layers[i];
                if (layer == null || layer.image == null || layer.mat == null) continue;

                _seq.Insert(cursor,
                    TweenTo(layer.mat, P0, layer.p0End, layer.p0Duration));
                _seq.Insert(cursor + layer.p1Delay,
                    TweenTo(layer.mat, P1, layer.p1End, layer.p1Duration));

                cursor += layer.startOffset;
            }
        }

        void EnsureLayerMaterials()
        {
            for (int i = 0; i < _layers.Count; i++)
            {
                var layer = _layers[i];
                if (layer == null || layer.image == null || layer.mat != null) continue;

                var src = layer.image.material;
                if (src == null) continue;

                layer.mat = new Material(src);
                layer.image.material = layer.mat;
            }
        }

        /// <summary>编辑模式预览：按秒数直接设置卡片 alpha 和各层材质参数，不启动 DOTween。</summary>
        public void PreviewAt(float elapsed)
        {
            EnsureLayerMaterials();

            if (_cardVisual != null)
                _cardVisual.alpha = Mathf.Clamp01(elapsed / Mathf.Max(0.0001f, _cardFadeInDuration));

            for (int i = 0; i < _layers.Count; i++)
            {
                var layer = _layers[i];
                if (layer == null || layer.mat == null) continue;

                float local = elapsed - layer.startOffset;
                if (local < 0f) continue;

                float p0 = Mathf.Lerp(layer.p0Start, layer.p0End, Mathf.Clamp01(local / Mathf.Max(0.0001f, layer.p0Duration)));
                float p1Local = local - layer.p1Delay;
                float p1 = Mathf.Lerp(layer.p1Start, layer.p1End, Mathf.Clamp01(p1Local / Mathf.Max(0.0001f, layer.p1Duration)));

                layer.mat.SetFloat(P0, p0);
                layer.mat.SetFloat(P1, p1);
            }
        }

        public float PreviewDuration
        {
            get
            {
                float d = _cardFadeInDuration;
                for (int i = 0; i < _layers.Count; i++)
                {
                    var l = _layers[i];
                    if (l == null) continue;
                    d = Mathf.Max(d, l.startOffset + Mathf.Max(l.p0Duration, l.p1Delay + l.p1Duration));
                }
                return Mathf.Max(0.0001f, d);
            }
        }

        // 后续个体状态在这里扩展：
        // public void PlayHover() { }
        // public void PlayNormal() { }
        // public void PlaySelected() { }
        // public void PlayNotSelected() { }

        Tweener TweenTo(Material mat, string paramName, float end, float duration)
        {
            return DOTween.To(
                () => mat.GetFloat(paramName),
                v => mat.SetFloat(paramName, v),
                end, duration)
                .SetEase(Ease.InOutQuad);
        }

        void OnDisable()
        {
            _seq?.Kill();
        }

        void OnDestroy()
        {
            _seq?.Kill();

            for (int i = 0; i < _layers.Count; i++)
                if (_layers[i]?.mat != null) Destroy(_layers[i].mat);
        }
    }
}
