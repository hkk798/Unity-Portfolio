using UnityEngine;
using UnityEngine.UI;
using Game.Model;
using Game.UI.Framework;
using TMPro;


namespace Game.View
{
    /// <summary>
    /// 血条显示：订阅 Model 的通知，只读、只画。
    /// 【View 层】绝不修改数据。
    ///
    /// 【常驻 HUD】游戏开始由 Bootstrap 经 UIManager 打开一次，之后不关闭：
    ///   PauseWhenOpen 用默认 false —— 血条不该暂停游戏
    ///   JoinBackStack = false      —— 返回键/ESC 不该把血条关掉
    ///
    /// 两种画法自动适配，不需要你在 Inspector 里做任何额外设置：
    ///   A. Image Type = Filled → 用 fillAmount 裁剪（标准做法）
    ///   B. 其他任何类型        → 退回按宽度缩放
    /// </summary>
    public class HpBarView : UIBase
    {
        [SerializeField] Image _fill;             // 血条 Image（在 Prefab 上拖好）
        [SerializeField] TextMeshProUGUI _label;  // 可选：显示「70 / 100」

        PlayerModel _player;
        bool _useFillAmount;

        public override bool JoinBackStack => false;   // 常驻 HUD，不进返回栈
        public override UILayer Layer => UILayer.Hud;  // 放进 HudRoot，永远垫在面板下面

        // ---------------------------------------------------------------- 框架生命周期

        /// <summary>只一次：检查引用、确定画法。这段和 Model 无关，所以放 OnCreate。</summary>
        protected override void OnCreate()
        {
            if (_fill == null)
            {
                Debug.LogError("[HpBarView] 忘了在 Inspector 里把血条的 Image 拖到 _fill", this);
                return;
            }
            _useFillAmount = (_fill.type == Image.Type.Filled);
        }

        /// <summary>每次打开：拉取一次当前值（重开/切场景回来时 Model 可能已经是新值）。</summary>
        protected override void OnShow()
        {
            if (_player != null) Refresh();
        }

        // ---------------------------------------------------------------- 依赖注入

        /// <summary>
        /// 由 Bootstrap 在 Open 之后调用一次，注入 Model。
        /// 为什么订阅放这里而不是 OnCreate：OnCreate 时 Model 还不存在（框架先创建面板，Bootstrap 后注入）。
        /// 为什么不在 OnShow/OnHide 里订阅/解绑：HUD 的订阅生命周期和 Model 一致，与显示状态无关。
        /// </summary>
        public void Init(PlayerModel player)
        {
            if (player == null) { Debug.LogError("[HpBarView] Init 传了 null", this); return; }
            if (_player == player) return;               // 重复 Init 不重复订阅

            if (_player != null)
                _player.OnHpChanged -= Refresh;          // 换 Model：先解绑旧的

            _player = player;
            _player.OnHpChanged += Refresh;              // 订阅新的
            Refresh();                                   // 首次填充（拉取一次当前值）
        }

        void OnDestroy()
        {
            if (_player != null)
                _player.OnHpChanged -= Refresh;          // ★ 订阅 / 取消必须配对
        }

        // ---------------------------------------------------------------- 绘制（逻辑不变）
        void Refresh()
        {
            if (_fill == null || _player == null) return;

            float ratio = _player.MaxHp <= 0f ? 0f : _player.Hp / _player.MaxHp;

            if (_useFillAmount)
                _fill.fillAmount = ratio;                                   // 画法 A
            else
                _fill.rectTransform.localScale =                            // 画法 B
                    new Vector3(Mathf.Max(ratio, 0.0001f), 1f, 1f);

            if (_label != null)
                _label.text = $"{_player.Hp:F0} / {_player.MaxHp:F0}";
        }
    }
}
