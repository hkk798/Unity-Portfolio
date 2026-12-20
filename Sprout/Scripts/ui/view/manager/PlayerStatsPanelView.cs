using System;
using UnityEngine;
using UnityEngine.UI;
using Game.Model;
using Game.UI.Framework;
using TMPro;

namespace Game.UI.View
{
    /// <summary>
    /// 角色属性面板（复刻 LOL 左下角那块）。
    /// 【UI-MVC 的 V】只订阅、只画，不算任何数值。
    ///
    /// 【可开关面板】和常驻血条的区别：
    ///   它会被 C 键反复开关，所以订阅跟显示状态走——
    ///   OnShow 订阅 + 刷新，OnHide 取消订阅（关着就不该浪费字符串格式化）。
    /// </summary>
    public class PlayerStatsPanelView : UIBase
    {
        public enum DisplayFormat { Number, OneDecimal, Percent }

        [Serializable]
        public class StatRow
        {
            public StatType Stat;                              // 这一行显示哪个属性
            public TextMeshProUGUI ValueText;                  // 这一行的数字
            public DisplayFormat Format = DisplayFormat.Number; // 怎么显示
        }

        [SerializeField] StatRow[] _rows;

        PlayerModel _player;
        bool _subscribed;

        public override UILayer Layer => UILayer.Hud;        // 左下角常驻区域，归 HUD 层
        public override bool JoinBackStack => false;         // C 键管开关，ESC/返回键不该管它

        // ---------------------------------------------------------------- 框架生命周期

        protected override void OnShow()
        {
            Subscribe();
            Refresh();          // 打开瞬间拉一次最新值（关着期间属性可能变了）
        }

        protected override void OnHide()
        {
            Unsubscribe();      // 关着就不再响应属性变化
        }

        // ---------------------------------------------------------------- 依赖注入（Bootstrap 调一次）

        public void Init(PlayerModel player)
        {
            if (player == null) { Debug.LogError("[PlayerStatsPanelView] Init 传了 null", this); return; }
            if (_player == player) return;

            Unsubscribe();      // 换 Model 先解绑旧的
            _player = player;
            if (IsOpen) { Subscribe(); Refresh(); }
        }

        void OnDestroy()
        {
            Unsubscribe();      // 保险：销毁时一定不残留订阅
        }

        // ---------------------------------------------------------------- 订阅配对（有标志位，绝不重复/漏解）

        void Subscribe()
        {
            if (_subscribed || _player == null) return;
            _player.Stats.OnStatsChanged += Refresh;
            _subscribed = true;
        }

        void Unsubscribe()
        {
            if (!_subscribed) return;
            _player.Stats.OnStatsChanged -= Refresh;
            _subscribed = false;
        }

        // ---------------------------------------------------------------- 绘制（逻辑不变）

        void Refresh()
        {
            if (_player == null || _rows == null) return;

            foreach (var row in _rows)
            {
                if (row == null || row.ValueText == null) continue;

                float v = _player.Stats.Get(row.Stat);
                row.ValueText.text = Format(v, row.Format);
            }
        }

        static string Format(float v, DisplayFormat fmt)
        {
            switch (fmt)
            {
                case DisplayFormat.Percent: return $"{v * 100f:F0}%";   // 0.05 → "5%"
                case DisplayFormat.OneDecimal: return v.ToString("F1"); // 1.0
                default: return v.ToString("F0");                       // 10
            }
        }
    }
}
