using TMPro;
using UnityEngine;
using Game.Model;
using Game.UI.Framework;

namespace Game.UI.View
{
    /// <summary>
    /// 金币显示（HUD 右下角那个数字）。
    /// 【UI-MVC 的 V】只订阅、只画，不算任何数值。
    ///
    /// 【常驻 HUD】和血条/经验条同款模式：
    ///   Layer = Hud、JoinBackStack = false
    ///   订阅在 Init 里（跟随 Model 生命周期），OnShow 拉一次当前值。
    /// </summary>
    public class GoldView : UIBase
    {
        [SerializeField] TextMeshProUGUI _goldText;   // 金币数字

        PlayerModel _player;

        public override UILayer Layer => UILayer.Hud;
        public override bool JoinBackStack => false;

        // ---------------------------------------------------------------- 框架生命周期

        protected override void OnShow()
        {
            if (_player != null) Refresh();
        }

        // ---------------------------------------------------------------- 依赖注入（Bootstrap 调一次）

        public void Init(PlayerModel player)
        {
            if (player == null) { Debug.LogError("[GoldView] Init 传了 null", this); return; }
            if (_player == player) return;               // 重复 Init 不重复订阅

            if (_player != null)
                _player.OnGoldChanged -= Refresh;        // 换 Model 先解绑旧的

            _player = player;
            _player.OnGoldChanged += Refresh;            // 金币一变就刷新（M 变了 → V 刷新）
            Refresh();                                   // 首次填充
        }

        void OnDestroy()
        {
            if (_player != null)
                _player.OnGoldChanged -= Refresh;        // ★ 订阅/取消必须配对
        }

        // ---------------------------------------------------------------- 绘制（逻辑不变）
        void Refresh()
        {
            if (_player == null) return;
            if (_goldText != null)
                _goldText.text = _player.Gold.ToString();
        }
    }
}
