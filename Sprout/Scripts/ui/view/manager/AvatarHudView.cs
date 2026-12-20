using UnityEngine;
using UnityEngine.UI;
using Game.Model;
using Game.System;
using Game.UI.Framework;

namespace Game.UI.View
{
    /// <summary>
    /// 头像区 HUD：头像 + 经验条 + 等级徽标，一体的组合面板。
    /// 【合并原因】三者总是一起显示、数据同源（PlayerModel），所以是一个面板，
    /// 经验条和等级徽标只是它的内部元素，不再各自注册成面板。
    ///
    /// 【常驻 HUD】Layer = Hud、JoinBackStack = false；
    /// 订阅在 Init 里（跟随 Model），OnShow 拉一次当前值。
    ///
    /// 经验条两种画法自动适配：
    ///   A. Image Type = Filled → fillAmount 裁剪（方向由 Fill Method / Origin 决定）
    ///   B. 其他类型           → 按宽度/高度缩放（方向由 _vertical 决定）
    /// </summary>
    public class AvatarHudView : UIBase
    {
        [Header("经验条")]
        [SerializeField] Image _expFill;          // 经验填充条
        [SerializeField] Text _expLabel;          // 可选：显示 "3 / 10"
        [SerializeField] bool _vertical = false;  // 竖向经验条才勾（仅非 Filled 时生效）

        [Header("等级徽标")]
        [SerializeField] Text _levelText;

        PlayerModel _player;
        bool _useFillAmount;

        public override UILayer Layer => UILayer.Hud;
        public override bool JoinBackStack => false;

        // ---------------------------------------------------------------- 框架生命周期

        protected override void OnCreate()
        {
            if (_expFill == null)
            {
                Debug.LogError("[AvatarHudView] 忘了把经验填充条拖到 _expFill", this);
                return;
            }
            _useFillAmount = (_expFill.type == Image.Type.Filled);
        }

        protected override void OnShow()
        {
            if (_player != null) Refresh();
        }

        // ---------------------------------------------------------------- 依赖注入（Bootstrap 调一次）

        public void Init(PlayerModel player)
        {
            if (player == null) { Debug.LogError("[AvatarHudView] Init 传了 null", this); return; }
            if (_player == player) return;               // 重复 Init 不重复订阅

            if (_player != null)                         // 换 Model 先解绑旧的
            {
                _player.OnExpChanged -= Refresh;
                _player.OnLevelChanged -= Refresh;
            }

            _player = player;
            _player.OnExpChanged += Refresh;
            _player.OnLevelChanged += Refresh;
            Refresh();                                   // 首次填充
        }

        void OnDestroy()
        {
            if (_player == null) return;
            _player.OnExpChanged -= Refresh;             // ★ 订阅 / 取消必须配对
            _player.OnLevelChanged -= Refresh;
        }

        // ---------------------------------------------------------------- 绘制

        void Refresh()
        {
            if (_player == null) return;
            RefreshExp();
            RefreshLevel();
        }

        void RefreshExp()
        {
            if (_expFill == null) return;

            int need = LevelSystem.ExpToNext(_player.Level);
            float ratio = need <= 0 ? 0f : (float)_player.Exp / need;

            if (_useFillAmount)
                _expFill.fillAmount = ratio;
            else if (_vertical)
                _expFill.rectTransform.localScale = new Vector3(1f, Mathf.Max(ratio, 0.0001f), 1f);
            else
                _expFill.rectTransform.localScale = new Vector3(Mathf.Max(ratio, 0.0001f), 1f, 1f);

            if (_expLabel != null)
                _expLabel.text = $"{_player.Exp} / {need}";
        }

        void RefreshLevel()
        {
            if (_levelText != null)
                _levelText.text = _player.Level.ToString();
        }
    }
}
