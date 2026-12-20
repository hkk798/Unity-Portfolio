using TMPro;
using UnityEngine.UI;
using UnityEngine;
using Game.Core;
using Game.Model;
using Game.System;
using Game.UI.Framework;

namespace Game.UI.View
{
    /// <summary>
    /// 海克斯三选一弹窗。
    /// 升级时（EventBus.PlayerLevelUp）自动打开，选完才关闭。
    /// 显隐和 Time.timeScale 由 UIManager 统一管理。
    /// </summary>
    public class AugmentPanelView : UIBase
    {
        [Header("引用")]
        [SerializeField] TextMeshProUGUI _title;
        [SerializeField] AugmentCardView[] _cards;          // 3 张卡
        [SerializeField] AugmentCardsShowAnimator _cardsShowAnimator;

        [Header("海克斯图标（顺序必须和 AugmentCatalog 一致，可以留空）")]
        [SerializeField] Sprite[] _icons;

        [SerializeField] Button[] _reroll;
        [SerializeField] Text[] _rerollLabels;
        AugmentOffer _offer;
        AugmentSystem _augment;
        BattleDeck _deck;
        int _pending;        // 排队等待选择的数量（连升多级时用）

        public override UILayer Layer => UILayer.Popup;
        public override bool PauseWhenOpen => true;

        // 海克斯必须选一项才能继续，不允许 ESC/返回键直接跳过。
        public override bool JoinBackStack => false;

        protected override void OnCreate()
        {
            for (int i=0;i<_reroll.Length;i++)
            {
                int slot=i;
                _reroll[i].onClick.AddListener(()=>RefreshSlot(slot));
            }
        }

        void RefreshSlot(int index)
        {
            if (!IsOpen || (_cardsShowAnimator && !_cardsShowAnimator.AcceptingInput)) return;
            if (_offer==null || !_offer.Refresh(index)) return;
            var card=_offer[index];
            _cards[index].Bind(card,IconOf(card),OnPicked);
            if (_cardsShowAnimator)
            {
                _cardsShowAnimator.SetRarity(index,card.Rarity);
                _cardsShowAnimator.ReplaySlot(index);
            }
            PaintRefresh();
        }

        void PaintRefresh()
        {
            for (int i=0;i<_reroll.Length;i++)
            {
                bool exists=i<_offer.Count;
                _reroll[i].gameObject.SetActive(exists);
                if (!exists) continue;
                _reroll[i].interactable=_offer.CanRefresh(i);
                _rerollLabels[i].text=_offer.Used(i)?"已刷新":_offer.CanRefresh(i)?"刷新   1 / 1":"暂无可换";
            }
        }

        public void Init(AugmentSystem augment, BattleDeck deck=null)
        {
            if (augment == null)
            {
                Debug.LogError("[AugmentPanelView] Init 传了 null", this);
                return;
            }
            if (_augment == augment) return;

            EventBus.Unsubscribe<PlayerLevelUp>(OnPlayerLevelUp);
            _augment = augment;
            _deck = deck;
            EventBus.Subscribe<PlayerLevelUp>(OnPlayerLevelUp);
        }

        void OnDestroy()
        {
            EventBus.Unsubscribe<PlayerLevelUp>(OnPlayerLevelUp);
        }

        void OnPlayerLevelUp(PlayerLevelUp e)
        {
            _pending++;
            if (IsOpen) return;

            if (UIManager.Instance == null)
            {
                Debug.LogError("[AugmentPanelView] 场景里没有 UIManager", this);
                _pending = 0;
                return;
            }

            var panel = UIManager.Instance.Open<AugmentPanelView>();
            if (panel == null) _pending = 0;
        }

        protected override void OnShow()
        {
            ShowNext();
        }

        void ShowNext()
        {
            if (_augment == null)
            {
                Debug.LogError("[AugmentPanelView] AugmentSystem 尚未注入", this);
                _pending = 0;
                UIManager.Instance.Close(this);
                return;
            }
            if (_cards == null || _cards.Length == 0)
            {
                Debug.LogError("[AugmentPanelView] 忘了把 3 张卡拖到 _cards", this);
                _pending = 0;
                UIManager.Instance.Close(this);
                return;
            }
            if (_pending <= 0)
            {
                UIManager.Instance.Close(this);
                return;
            }

            var picks = _offer = new AugmentOffer(_augment,_cards.Length);
            if (picks.Count == 0)
            {
                _pending = 0;
                UIManager.Instance.Close(this);
                return;
            }

            _pending--;
            PaintRefresh();

            for (int i = 0; i < _cards.Length; i++)
            {
                if (_cards[i] == null) continue;

                bool has = i < picks.Count;
                _cards[i].gameObject.SetActive(has);
                if (!has) continue;

                var data = picks[i];
                _cards[i].Bind(data, IconOf(data), OnPicked);

                // 数据绑定完成后，只激活当前稀有度的出场特效。
                if (_cardsShowAnimator != null)
                    _cardsShowAnimator.SetRarity(i, data.Rarity);
            }

            if (_title != null) _title.text = "选择一项强化";

            // 群体出场只调用一次；timeScale = 0，动画使用独立时间。
            if (_cardsShowAnimator != null)
            {
                _cardsShowAnimator.PlayShow();
            }
            else
            {
                // 回退：没有配置群体控制器时，至少播放卡片本体动画。
                for (int i = 0; i < _cards.Length; i++)
                {
                    if (_cards[i] == null || !_cards[i].gameObject.activeSelf) continue;

                    var anim = _cards[i].GetComponentInChildren<AugmentCardAnimator>();
                    if (anim != null) anim.PlayShow();
                }
            }
        }

        Sprite IconOf(AugmentData data)
        {
            if (_deck && _deck.Icon(data.Id)) return _deck.Icon(data.Id);
            if (_icons == null || _icons.Length == 0 || _augment == null) return null;

            int idx = _augment.IndexOf(data);
            if (idx < 0 || idx >= _icons.Length) return null;

            return _icons[idx];
        }

        void OnPicked(AugmentData data)
        {
            if (_cardsShowAnimator != null && !_cardsShowAnimator.AcceptingInput) return;
            int index = global::System.Array.FindIndex(_cards, card => card && card.Data == data && card.gameObject.activeSelf);
            if (index < 0) return;
            if (!_offer.Pick(index)) return;
            foreach(var button in _reroll) button.gameObject.SetActive(false);
            if (_cardsShowAnimator != null)
                _cardsShowAnimator.PlaySelection(index, FinishPick);
            else
                FinishPick();
        }

        void FinishPick()
        {
            if (_pending > 0)
            {
                ShowNext();
                return;
            }

            UIManager.Instance.Close(this);
        }
    }
}
