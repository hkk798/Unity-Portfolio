using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.View
{
    /// <summary>
    /// 为自定义 UI 材质提供非缩放时间和宽高比（宽度/高度，用来让星星格子保持正方形）。
    /// 编辑模式同样更新时间，因此无需进入 Play 就能预览 Shader 动画。
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Graphic))]
    public class UiUnscaledTimeDriver : MonoBehaviour
    {
        static readonly int TimeId = Shader.PropertyToID("_UnscaledTime");
        static readonly int AspectId = Shader.PropertyToID("_Aspect");
        static readonly int RectMinId = Shader.PropertyToID("_RectMin");
        static readonly int RectSizeId = Shader.PropertyToID("_RectSize");
        static readonly int MaskUVRectId = Shader.PropertyToID("_MaskUVRect");

        Material _mat;
        RectTransform _rt;
        bool _ownsMaterial;

        void OnEnable()
        {
            RefreshMaterial();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= EditorTick;
            UnityEditor.EditorApplication.update += EditorTick;
#endif
        }

        void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= EditorTick;
#endif
        }

        void Update()
        {
            if (Application.isPlaying) PushRuntimeValues(Time.unscaledTime);
        }

        /// <summary>稀有度切换材质后调用；运行时每张卡保留自己的材质实例。</summary>
        public void RefreshMaterial()
        {
            var graphic = GetComponent<Graphic>();
            if (graphic == null) return;

            _rt = graphic.rectTransform;
            Material current = graphic.material;

            if (!Application.isPlaying)
            {
                _mat = current;
                _ownsMaterial = false;
            }
            else
            {
                if (current == null)
                {
                    _mat = null;
                    _ownsMaterial = false;
                    return;
                }

                // current == _mat 表示已经克隆过，直接沿用，避免每帧重复创建。
                if (current != _mat)
                {
                    if (_ownsMaterial && _mat != null) Destroy(_mat);
                    _mat = new Material(current)
                    {
                        name = current.name + " (UI Runtime)"
                    };
                    graphic.material = _mat;
                    _ownsMaterial = true;
                }
            }

            PushAspect();
            PushMaskMapping(graphic);
        }

        void PushRuntimeValues(float time)
        {
            if (_mat == null) return;
            _mat.SetFloat(TimeId, time);
            PushAspect();
        }

        void PushAspect()
        {
            if (_rt == null || _mat == null) return;
            Rect rect = _rt.rect;
            if (rect.height <= 0.0001f) return;
            _mat.SetFloat(AspectId, rect.width / rect.height);
            _mat.SetVector(RectMinId, new Vector4(rect.xMin, rect.yMin, 0f, 0f));
            _mat.SetVector(RectSizeId, new Vector4(rect.width, rect.height, 0f, 0f));
        }

        void PushMaskMapping(Graphic graphic)
        {
            if (_mat == null) return;

            Vector4 maskUVRect = new Vector4(0f, 0f, 1f, 1f);
            if (graphic is Image image && image.sprite != null)
            {
                // 与 UI.Image 生成网格时使用的 outerUV 保持一致，兼容多图 Sprite 和图集。
                Vector4 outerUV = UnityEngine.Sprites.DataUtility.GetOuterUV(image.sprite);
                maskUVRect = new Vector4(
                    outerUV.x,
                    outerUV.y,
                    outerUV.z - outerUV.x,
                    outerUV.w - outerUV.y);
            }

            _mat.SetVector(MaskUVRectId, maskUVRect);
        }

#if UNITY_EDITOR
        void EditorTick()
        {
            if (Application.isPlaying || this == null) return;
            PushRuntimeValues((float)UnityEditor.EditorApplication.timeSinceStartup);
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
            UnityEditor.SceneView.RepaintAll();
        }
#endif

        void OnDestroy()
        {
            if (_ownsMaterial && _mat != null) Destroy(_mat);
        }
    }
}
