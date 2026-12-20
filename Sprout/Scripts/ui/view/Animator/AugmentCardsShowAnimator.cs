using System;
using DG.Tweening;
using Game.Model;
using UnityEngine;

namespace Game.UI.View
{
    /// <summary>
    /// 三张卡的群体出场控制器。
    /// 每张卡按 data.Rarity 只激活对应品质的 FlashIn；缺少的实例从面板内的品质模板补齐。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class AugmentCardsShowAnimator : MonoBehaviour
    {
        sealed class CardFlashSet
        {
            public FlashInVfxTweenPlayer Silver;
            public FlashInVfxTweenPlayer Gold;
            public FlashInVfxTweenPlayer Prismatic;
            public FlashInVfxTweenPlayer Active;
            public AugmentRarity ActiveRarity = AugmentRarity.Silver;
            public AugmentCardIdleSparkle Idle;
            public AugmentCardFx Fx;
            public float StartTime;

            public FlashInVfxTweenPlayer Get(AugmentRarity rarity)
            {
                switch (rarity)
                {
                    case AugmentRarity.Gold: return Gold;
                    case AugmentRarity.Prismatic: return Prismatic;
                    default: return Silver;
                }
            }

            public void Set(AugmentRarity rarity, FlashInVfxTweenPlayer player)
            {
                switch (rarity)
                {
                    case AugmentRarity.Gold: Gold = player; break;
                    case AugmentRarity.Prismatic: Prismatic = player; break;
                    default: Silver = player; break;
                }
            }
        }

        [Header("按卡片顺序一一对应")]
        [SerializeField] AugmentCardAnimator[] _cards;

        [Tooltip("旧版银色引用，保留作兼容和未调用 SetRarity 时的回退")]
        [SerializeField] FlashInVfxTweenPlayer[] _flashIns;

        [Header("品质模板（通常留空，自动从面板子物体查找）")]
        [SerializeField] FlashInVfxTweenPlayer _silverTemplate;
        [SerializeField] FlashInVfxTweenPlayer _goldTemplate;
        [SerializeField] FlashInVfxTweenPlayer _prismaticTemplate;

        [Header("统一出场节奏")]
        [Tooltip("FlashIn 先播放多少秒，卡片再出现")]
        [SerializeField, Min(0f)] float _cardShowDelay = 0.12f;

        [Tooltip("从 FlashIn 开始计时，多少秒后允许点击卡片")]
        [SerializeField, Min(0f)] float _inputUnlockTime = 0.25f;

        [Header("群体测试按键")]
        [SerializeField] KeyCode _testKey = KeyCode.T;

        [SerializeField] UnityEngine.UI.Image _dim;
        [SerializeField] AugmentFxTextures _light;
        CanvasGroup _inputGroup;
        float _age, _exit = -1, _duration;
        int _chosen;
        Action _finished;
        bool _running;
        public bool AcceptingInput => _running && _exit < 0 && _age >= _inputUnlockTime;
        Sequence _seq;
        CardFlashSet[] _cardFlashSets;

        void Awake()
        {
            _inputGroup = GetComponent<CanvasGroup>();
        }

        void Update()
        {
            if (_exit < 0 && _testKey != KeyCode.None && Input.GetKeyDown(_testKey))
                PlayShow();
        }

        /// <summary>面板在卡片 Bind 后调用，切换该卡唯一激活的 FlashIn。</summary>
        public void SetRarity(int cardIndex, AugmentRarity rarity)
        {
            var set = GetOrCreateSet(cardIndex);
            if (set == null) return;

            if (set.Fx != null)
            {
                set.ActiveRarity = rarity;
                return;
            }
            EnsureRarityInstance(_cards[cardIndex], set, rarity);
            var selected = set.Get(rarity);
            if (selected == null)
            {
                Debug.LogWarning("[AugmentCardsShowAnimator] 卡片 " + cardIndex +
                                 " 缺少 " + rarity + " 特效，回退为银色。", this);
                selected = set.Silver;
            }

            Activate(set, selected);
            if (set.Idle != null && set.Idle.Rarity != set.ActiveRarity)
                set.Idle.SetRarity(set.ActiveRarity);
        }

        CardFlashSet GetOrCreateSet(int cardIndex)
        {
            if (_cards == null || cardIndex < 0 || cardIndex >= _cards.Length) return null;
            var card = _cards[cardIndex];
            if (card == null) return null;

            if (_cardFlashSets == null || _cardFlashSets.Length != _cards.Length)
                _cardFlashSets = new CardFlashSet[_cards.Length];

            if (_cardFlashSets[cardIndex] != null) return _cardFlashSets[cardIndex];

            var set = new CardFlashSet();
            _cardFlashSets[cardIndex] = set;

            var localPlayers = card.GetComponentsInChildren<FlashInVfxTweenPlayer>(true);
            foreach (var player in localPlayers)
            {
                if (player == null) continue;
                player.playKey = KeyCode.None;

                var rarity = RarityOf(player);
                if (set.Get(rarity) == null) set.Set(rarity, player);
            }

            set.Idle = card.GetComponentInChildren<AugmentCardIdleSparkle>(true);
            if (_light?.shader != null && _light.tracks && card.GetComponent<AugmentCardView>() != null)
            {
                // The baked tracks replace both legacy passes. Never run them twice.
                foreach (var player in localPlayers) player.gameObject.SetActive(false);
                if (set.Idle) set.Idle.gameObject.SetActive(false);
                set.Fx = new AugmentCardFx(card, _light, cardIndex);
            }
            return set;
        }

        void EnsureRarityInstance(AugmentCardAnimator card, CardFlashSet set, AugmentRarity rarity)
        {
            if (set.Get(rarity) != null) return;

            var template = FindTemplate(rarity);
            if (template == null)
            {
                Debug.LogWarning("[AugmentCardsShowAnimator] 面板内找不到 " + rarity +
                                 " FlashIn 模板。", this);
                return;
            }

            var instance = Instantiate(template, card.transform, false);
            instance.name = "FlashInVfxRoot_" + rarity;
            instance.playKey = KeyCode.None;
            set.Set(rarity, instance);
        }

        FlashInVfxTweenPlayer FindTemplate(AugmentRarity rarity)
        {
            var configured = ConfiguredTemplate(rarity);
            if (configured != null) return configured;

            var all = GetComponentsInChildren<FlashInVfxTweenPlayer>(true);
            foreach (var player in all)
                if (player != null && RarityOf(player) == rarity)
                    return player;

            return null;
        }

        FlashInVfxTweenPlayer ConfiguredTemplate(AugmentRarity rarity)
        {
            switch (rarity)
            {
                case AugmentRarity.Gold: return _goldTemplate;
                case AugmentRarity.Prismatic: return _prismaticTemplate;
                default: return _silverTemplate;
            }
        }

        static AugmentRarity RarityOf(FlashInVfxTweenPlayer player)
        {
            string name = player.gameObject.name;
            if (name.IndexOf("Prismatic", StringComparison.OrdinalIgnoreCase) >= 0)
                return AugmentRarity.Prismatic;
            if (name.IndexOf("Gold", StringComparison.OrdinalIgnoreCase) >= 0)
                return AugmentRarity.Gold;
            return AugmentRarity.Silver;
        }

        static void Activate(CardFlashSet set, FlashInVfxTweenPlayer selected)
        {
            set.Active = selected;
            set.ActiveRarity = selected != null ? RarityOf(selected) : AugmentRarity.Silver;
            StopAndHide(set.Silver, selected);
            StopAndHide(set.Gold, selected);
            StopAndHide(set.Prismatic, selected);

            if (selected == null) return;
            selected.gameObject.SetActive(true);
            selected.playKey = KeyCode.None;
            selected.Stop();
        }

        static void StopAndHide(FlashInVfxTweenPlayer player, FlashInVfxTweenPlayer selected)
        {
            if (player == null || player == selected || !player.gameObject.activeSelf) return;
            player.Stop();
            player.gameObject.SetActive(false);
        }

        FlashInVfxTweenPlayer ResolveFlash(int cardIndex)
        {
            var set = GetOrCreateSet(cardIndex);
            if (set == null) return LegacyFlash(cardIndex);

            var flash = set.Active;
            if (flash == null) flash = LegacyFlash(cardIndex);
            if (flash == null) flash = set.Silver;

            Activate(set, flash);
            return flash;
        }

        FlashInVfxTweenPlayer LegacyFlash(int cardIndex)
        {
            if (_flashIns == null || cardIndex < 0 || cardIndex >= _flashIns.Length) return null;
            return _flashIns[cardIndex];
        }

        public void PlayShow()
        {
            if (_exit >= 0) return;
            _seq?.Kill();
            _inputGroup = GetComponent<CanvasGroup>();
            _inputGroup.blocksRaycasts = false;
            _age = 0;
            if (_dim) _dim.canvasRenderer.SetAlpha(0);
            _running = true;
            for (int i = 0; i < _cards.Length; i++)
            {
                var card = _cards[i];
                if (!card || !card.gameObject.activeSelf) continue;
                var set = GetOrCreateSet(i);
                set.StartTime=0;
                if (set.Fx != null)
                    set.Fx.Begin(set.ActiveRarity);
                else
                {
                    var flash = ResolveFlash(i);
                    if (flash)
                    {
                        flash.transform.SetAsLastSibling();
                        flash.Play();
                    }
                    card.PrepareShow();
                    _seq ??= DOTween.Sequence().SetUpdate(true);
                    _seq.InsertCallback(_cardShowDelay, card.PlayReveal);
                }
            }
        }

        public void ReplaySlot(int index)
        {
            var set=GetOrCreateSet(index);
            if (set==null) return;
            set.StartTime=_age;
            if (set.Fx!=null) set.Fx.Begin(set.ActiveRarity);
            else
            {
                ResolveFlash(index)?.Play();
                _cards[index].PlayReveal();
            }
        }

        public void PlaySelection(int index, Action finished)
        {
            if (!AcceptingInput || index < 0 || index >= _cards.Length ||
                !_cards[index] || !_cards[index].gameObject.activeSelf) return;
            _chosen = index;
            _duration = _cardFlashSets[index].Fx?.Duration ?? .68f;
            _exit = 0;
            _finished = finished;
            _inputGroup.blocksRaycasts = false;
            for (int i = 0; i < _cardFlashSets.Length; i++)
            {
                var set = _cardFlashSets[i];
                if (set == null) continue;
                if (set.Active) set.Active.Stop();
            }
        }

        void LateUpdate()
        {
            if (!_running) return;
            float dt = Time.unscaledDeltaTime;
            _age += dt;
            if (_exit >= 0) _exit += dt;
            if (_dim)
                _dim.canvasRenderer.SetAlpha(Mathf.Clamp01(_age / .18f) * (1 - Mathf.SmoothStep(0, 1, (_exit - .32f) / Mathf.Max(.36f, _duration - .32f))));
            if (AcceptingInput && !_inputGroup.blocksRaycasts) _inputGroup.blocksRaycasts = true;
            for (int i = 0; i < _cards.Length; i++)
                if (_cards[i] && _cards[i].gameObject.activeSelf)
                    _cardFlashSets[i].Fx?.Render(_age-_cardFlashSets[i].StartTime, dt, _exit, _chosen == i && _exit >= 0);

            if (_exit < _duration) return;
            var done = _finished;
            ResetPlayback();
            done?.Invoke();
        }

        void ResetPlayback()
        {
            _running = false;
            _finished = null;
            _exit = -1;
            _seq?.Kill();
            _seq = null;
        }

        void OnDisable() => ResetPlayback();

        void OnDestroy()
        {
            if (_cardFlashSets == null) return;
            foreach (var set in _cardFlashSets) set?.Fx?.Dispose();
        }
    }
}
