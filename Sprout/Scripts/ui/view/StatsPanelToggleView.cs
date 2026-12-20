using UnityEngine;
using UnityEngine.UI;
using Game.UI.Framework;

namespace Game.UI.View
{
    /// <summary>
    /// 属性面板开关：
    ///   1) 点按钮 → 显示/隐藏属性面板
    ///   2) 可选：按快捷键 C 开关（LOL 的习惯）
    ///   3) 可选：只在不透明像素上响应点击（解决异形按钮透明边误点）
    ///
    /// 纯 UI 状态，不碰游戏数据 → 不需要 Model / System / Bootstrap。
    /// 面板的开关一律走 UIManager，不再直接 SetActive。
    /// </summary>
    public class StatsPanelToggleView : MonoBehaviour
    {
        [Header("快捷键（None = 不启用）")]
        [SerializeField] KeyCode _hotkey = KeyCode.C;

        [Header("不透明区域点击（0 = 关闭；要用需给图片开 Read/Write）")]
        [Range(0f, 1f)]
        [SerializeField] float _alphaThreshold = 0f;

        void Awake()
        {
            // alpha 点击只在 >0 时才设置，默认 0 表示不管它
            if (_alphaThreshold <= 0f) return;

            var img = GetComponent<Image>();
            if (img == null) img = GetComponentInChildren<Image>();

            if (img != null)
                img.alphaHitTestMinimumThreshold = _alphaThreshold;
            else
                Debug.LogWarning("[StatsPanelToggleView] 没找到 Image，alpha 点击被跳过", this);
        }

        void Update()
        {
            if (_hotkey != KeyCode.None && Input.GetKeyDown(_hotkey))
                OnClick();
        }

        /// <summary>绑定到 Button 的 OnClick</summary>
        public void OnClick()
        {
            var ui = UIManager.Instance;
            if (ui == null)
            {
                Debug.LogError("[StatsPanelToggleView] 场景里没有 UIManager");
                return;
            }

            // 开着就关，关着就开（面板实例由 UIManager 缓存，不用我们管）
            if (ui.IsOpen<PlayerStatsPanelView>())
                ui.Close<PlayerStatsPanelView>();
            else
                ui.Open<PlayerStatsPanelView>();
        }
    }
}
