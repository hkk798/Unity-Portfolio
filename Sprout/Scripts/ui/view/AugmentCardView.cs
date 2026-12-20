using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Game.Model;
using UnityEngine.EventSystems;

namespace Game.UI.View
{
    /// <summary>
    /// 一张海克斯卡。只负责显示 + 点击回调。
    /// 【UI-MVC 的 V】
    ///
    /// 三张图分工：
    ///   _cardImage : Button 身上的 Image      → 按【稀有度】换（银/金/棱彩）
    ///   _iconImage : Button 子物体的 Image    → 按【具体海克斯】换
    /// </summary>
    public class AugmentCardView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Header("引用")]
        [SerializeField] Button _button;
        [SerializeField] Image _cardImage;               // 卡面（Button 身上的 Image）
        [SerializeField] Image _iconImage;               // 海克斯图标
        [SerializeField] TextMeshProUGUI _rarityText;    // 银 / 金 / 棱彩
        [SerializeField] TextMeshProUGUI _nameText;
        [SerializeField] TextMeshProUGUI _descText;

        [Header("稀有度卡面（拖 3 张不同的底图）")]
        [SerializeField] Sprite _silverSprite;
        [SerializeField] Sprite _goldSprite;
        [SerializeField] Sprite _prismaticSprite;

        [Header("稀有度文字颜色")]
        [SerializeField] Color _silverColor    = new Color(0.76f, 0.79f, 0.84f);
        [SerializeField] Color _goldColor      = new Color(0.91f, 0.76f, 0.35f);
        [SerializeField] Color _prismaticColor = new Color(0.68f, 0.45f, 0.95f);

        [Header("悬停时的边框（留空则不换）")]
        [SerializeField] Sprite _silverHoverSprite;
        [SerializeField] Sprite _goldHoverSprite;
        [SerializeField] Sprite _prismaticHoverSprite;

        [Header("悬停特效（留空则自动从子物体查找）")]
        [SerializeField] AugmentHoverVfxPlayer _hoverVfx;

        AugmentEmblem _emblem;
        Sprite _normalSprite;
        Sprite _hoverSprite;
        bool _hovering;
        internal bool IsHovered => _hovering;
        internal AugmentData Data => _data;

        void OnDisable() => _hovering = false;

        Action<AugmentData> _onPick;
        AugmentData _data;

        void Awake()
        {
            if (_button == null) _button = GetComponentInChildren<Button>(true);
            if (_button != null) _button.onClick.AddListener(HandleClick);

            // 兜底：没拖 _cardImage 就用 Button 上的那张图
            if (_cardImage == null && _button != null)
            {
                _cardImage = _button.targetGraphic as Image;
                if (_cardImage == null) _cardImage = _button.GetComponent<Image>();
            }

            // 兜底：没拖 _iconImage 就找 Button 下第一个"不是卡面"的 Image
            if (_iconImage == null && _button != null)
            {
                var all = _button.GetComponentsInChildren<Image>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] == _cardImage) continue;
                    _iconImage = all[i];
                    break;
                }
            }

            if (_hoverVfx == null)
                _hoverVfx = GetComponentInChildren<AugmentHoverVfxPlayer>(true);

            // 兼容已经搭好静态层级、但尚未挂播放器的卡片。
            if (_hoverVfx == null)
            {
                Transform hoverRoot = transform.Find("HoverVfxRoot_Silver");
                if (hoverRoot != null)
                {
                    _hoverVfx = hoverRoot.GetComponent<AugmentHoverVfxPlayer>();
                    if (_hoverVfx == null)
                        _hoverVfx = hoverRoot.gameObject.AddComponent<AugmentHoverVfxPlayer>();
                }
            }
        }

        void OnDestroy()
        {
            if (_button != null) _button.onClick.RemoveListener(HandleClick);
        }

        /// <summary>绑定数据。iconSprite 由面板按"哪个海克斯"传进来。</summary>
        public void Bind(AugmentData data, Sprite iconSprite, Action<AugmentData> onPick)
        {
            _data = data;
            _onPick = onPick;

            if (data == null) return;

            if (_nameText != null) _nameText.text = data.DisplayName;
            if (_descText != null) _descText.text = data.Description?.Replace("，", "\n");

            ApplyRarity(data.Rarity);      // ① 卡面按稀有度
            ApplyIcon(iconSprite);         // ② 图标按海克斯
        }

        // ==================== 稀有度 → 卡面 ====================

        void ApplyRarity(AugmentRarity rarity)
        {
            var sprite = RaritySprite(rarity);

            // ★ 记录"普通"和"悬停"两张图
            _normalSprite = sprite;
            _hoverSprite = HoverSprite(rarity);

            // 悬停中也要刷新：否则 Bind 时鼠标已经在卡上，会跳过设置，卡片保留上一次/默认的图
            if (_cardImage != null)
            {
                if (_hovering && _hoverSprite != null)
                    _cardImage.sprite = _hoverSprite;
                else if (sprite != null)
                    _cardImage.sprite = sprite;
            }

            if (_rarityText != null)
            {
                _rarityText.text = RarityName(rarity);
                _rarityText.color = RarityColor(rarity);
            }
        }

        // ==================== 海克斯 → 图标 ====================

        void ApplyIcon(Sprite iconSprite)
        {
            if (_iconImage == null) return;

            _iconImage.sprite  = iconSprite;
            _iconImage.color   = iconSprite != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            _iconImage.enabled = iconSprite != null;
            if (!iconSprite && !_emblem)
            {
                var go = new GameObject("Emblem", typeof(RectTransform), typeof(CanvasRenderer), typeof(AugmentEmblem));
                go.layer = _iconImage.gameObject.layer;
                _emblem = go.GetComponent<AugmentEmblem>();
                var rt = _emblem.rectTransform;
                var icon = _iconImage.rectTransform;
                rt.SetParent(icon.parent, false);
                rt.anchorMin = icon.anchorMin;
                rt.anchorMax = icon.anchorMax;
                rt.sizeDelta = icon.sizeDelta;
                rt.anchoredPosition = icon.anchoredPosition;
            }
            if (_emblem)
            {
                _emblem.enabled = !iconSprite;
                if (!iconSprite) _emblem.Bind(_data);
            }
        }

        void HandleClick()
        {
            if (_onPick != null) _onPick(_data);
        }

        // ==================== 稀有度查表 ====================

        Sprite RaritySprite(AugmentRarity r)
        {
            switch (r)
            {
                case AugmentRarity.Gold:      return _goldSprite;
                case AugmentRarity.Prismatic: return _prismaticSprite;
                default:                      return _silverSprite;
            }
        }

        static string RarityName(AugmentRarity r)
        {
            switch (r)
            {
                case AugmentRarity.Gold:      return "金";
                case AugmentRarity.Prismatic: return "棱彩";
                default:                      return "银";
            }
        }

        Color RarityColor(AugmentRarity r)
        {
            switch (r)
            {
                case AugmentRarity.Gold:      return _goldColor;
                case AugmentRarity.Prismatic: return _prismaticColor;
                default:                      return _silverColor;
            }
        }


        Sprite HoverSprite(AugmentRarity r)
        {
            switch (r)
            {
                case AugmentRarity.Gold: return _goldHoverSprite;
                case AugmentRarity.Prismatic: return _prismaticHoverSprite;
                default: return _silverHoverSprite;
            }
        }

        // ==================== 鼠标悬停 ====================

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovering = true;
            if (_cardImage != null && _hoverSprite != null)
                _cardImage.sprite = _hoverSprite;

            if (_hoverVfx != null)
                _hoverVfx.PlayHover();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovering = false;
            if (_cardImage != null && _normalSprite != null)
                _cardImage.sprite = _normalSprite;

            if (_hoverVfx != null)
                _hoverVfx.StopHover();
        }
        // ==================== 编辑期预览（组件 ⋮ 菜单） ====================

        [ContextMenu("预览：银")]
        void PreviewSilver()    => ApplyRarity(AugmentRarity.Silver);

        [ContextMenu("预览：金")]
        void PreviewGold()      => ApplyRarity(AugmentRarity.Gold);

        [ContextMenu("预览：棱彩")]
        void PreviewPrismatic() => ApplyRarity(AugmentRarity.Prismatic);
    }
}
