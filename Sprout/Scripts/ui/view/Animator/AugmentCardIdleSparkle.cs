using Game.Model;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.View
{
    /// <summary>
    /// 单张卡片的程序化常驻边框星光。
    /// 只切换现有 Image 的材质和启用状态，不创建任何星光子物体。
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Image))]
    public class AugmentCardIdleSparkle : MonoBehaviour
    {
        [SerializeField] Image _image;
        [SerializeField] Material _goldMaterial;
        [SerializeField] Material _prismaticMaterial;
        [SerializeField] AugmentRarity _rarity = AugmentRarity.Gold;

        [Header("每张卡独立的出生带（勾选后 Play 时覆盖材质里的 _Band*）")]
        [SerializeField] bool _overrideBands;
        [SerializeField] Vector4 _bandTop = new Vector4(0.5f, 0.965f, 0.227f, 0.007f);
        [SerializeField] Vector4 _bandBot = new Vector4(0.5f, 0.035f, 0.227f, 0.007f);
        [SerializeField] Vector4 _bandLeft = new Vector4(0.035f, 0.5f, 0.008f, 0.243f);
        [SerializeField] Vector4 _bandRight = new Vector4(0.965f, 0.5f, 0.008f, 0.243f);

        [Header("调试：0 关 / 1 红色遮罩范围 / 2 黄色四条边出生带 / 3 quadUv 可视化(R=x,G=y)")]
        [SerializeField, Range(0, 3)] int _debugMode;

        public AugmentRarity Rarity => _rarity;

        void Reset()
        {
            _image = GetComponent<Image>();
        }

        void OnEnable()
        {
            Apply();
        }

        void OnValidate()
        {
            Apply();
        }

        public void SetRarity(AugmentRarity rarity)
        {
            _rarity = rarity;
            Apply();
        }

        [ContextMenu("Preview Silver / Off")]
        void PreviewSilver()
        {
            SetRarity(AugmentRarity.Silver);
        }

        [ContextMenu("Preview Gold")]
        void PreviewGold()
        {
            SetRarity(AugmentRarity.Gold);
        }

        [ContextMenu("Preview Prismatic")]
        void PreviewPrismatic()
        {
            SetRarity(AugmentRarity.Prismatic);
        }

        void Apply()
        {
            if (_image == null) _image = GetComponent<Image>();
            if (_image == null) return;

            Material selected = null;
            if (_rarity == AugmentRarity.Gold) selected = _goldMaterial;
            else if (_rarity == AugmentRarity.Prismatic) selected = _prismaticMaterial;

            _image.enabled = selected != null;
            _image.raycastTarget = false;
            if (selected == null) return;

            if (_image.material != selected) _image.material = selected;

            var driver = GetComponent<UiUnscaledTimeDriver>();
            if (driver != null) driver.RefreshMaterial();

            var mat = _image.material;
            if (mat != null)
            {
                mat.SetFloat("_DebugMode", _debugMode);

                // 每张卡自己的出生带：Play 时 driver 已经给每张卡克隆了独立材质，
                // 写进这里只影响这一张卡；编辑模式材质是共享资产，不写，避免三张卡互相覆盖。
                if (_overrideBands && Application.isPlaying)
                {
                    mat.SetVector("_BandTop", _bandTop);
                    mat.SetVector("_BandBot", _bandBot);
                    mat.SetVector("_BandLeft", _bandLeft);
                    mat.SetVector("_BandRight", _bandRight);
                }
            }
        }
    }
}
