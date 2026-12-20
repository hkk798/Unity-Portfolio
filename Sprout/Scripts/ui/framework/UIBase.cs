using UnityEngine;

namespace Game.UI.Framework
{
    /// <summary>
    /// 所有 UI 面板的基类。
    ///
    /// 生命周期（由 UIManager 统一调用，子类和外部都不要直接调）：
    ///   OnCreate —— 一生中只调一次（Instantiate 之后）：缓存组件引用、绑定按钮事件
    ///   OnShow   —— 每次打开都调：刷新数据、播出场动画
    ///   OnHide   —— 每次关闭都调：取消临时订阅、回收临时对象
    ///
    /// 子类只重写这三个虚方法，不要在面板里写 Awake/Start 做初始化，
    /// 也不要在别的面板里直接 SetActive 开关它。
    /// </summary>
    public abstract class UIBase : MonoBehaviour
    {
        /// <summary>这个面板打开时是否暂停游戏（Time.timeScale = 0）。默认否。</summary>
        public virtual bool PauseWhenOpen => false;

        /// <summary>是否加入返回栈（CloseTop/返回键会关栈顶）。常驻 HUD（血条、金币栏）重写为 false。</summary>
        public virtual bool JoinBackStack => true;

        /// <summary>这个面板属于哪一层（决定放进哪个层容器、叠放顺序）。默认普通面板层。</summary>
        public virtual UILayer Layer => UILayer.Normal;

        /// <summary>当前是否处于打开状态</summary>
        public bool IsOpen { get; private set; }

        bool _created;

        // ---------------------------------------------------------------- 由 UIManager 调用
        internal void Create()
        {
            if (_created) return;
            _created = true;
            OnCreate();
        }

        internal void Show()
        {
            gameObject.SetActive(true);
            IsOpen = true;
            OnShow();
        }

        internal void Hide()
        {
            if (!IsOpen) return;
            OnHide();
            IsOpen = false;
            gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- 子类重写
        /// <summary>只做一次：GetComponent 缓存、按钮 AddListener。</summary>
        protected virtual void OnCreate() { }

        /// <summary>每次打开：刷新显示数据。注意此时可能 timeScale = 0，动画请用 unscaledTime。</summary>
        protected virtual void OnShow() { }

        /// <summary>每次关闭：清理 OnShow 里产生的临时状态。</summary>
        protected virtual void OnHide() { }
    }
}
