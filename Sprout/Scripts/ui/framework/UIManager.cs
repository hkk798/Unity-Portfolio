using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.UI.Framework
{
    /// <summary>
    /// UI 管理器：所有面板开关的唯一入口。
    ///
    /// 职责：
    ///   1. 创建与缓存 —— 面板实例只建一次，之后开关都是 SetActive，不反复 Instantiate
    ///   2. 层级       —— 后打开的面自动盖在上层（SetAsLastSibling）
    ///   3. 暂停计数   —— PauseWhenOpen 的面板每开一个计数 +1，全部关完才恢复 timeScale
    ///   4. 返回栈     —— CloseTop() 关掉最上层（安卓返回键 / ESC 用）
    ///
    /// 使用前提：
    ///   场景里 Canvas 下建一个全屏空物体 PanelRoot，把本组件挂在任意常驻物体上，
    ///   Inspector 里把 PanelRoot 拖进 _panelRoot，把所有面板 Prefab 拖进 _panelPrefabs。
    ///
    /// 用法：
    ///   var panel = UIManager.Instance.Open<AugmentPanelView>();
    ///   UIManager.Instance.Close<AugmentPanelView>();
    /// </summary>
    // 执行顺序提前：保证 Instance 在其他脚本的 Awake（如 GameBootstrap）里就已就绪
    [DefaultExecutionOrder(-100)]
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("层容器（Canvas 下的全屏空物体，Hierarchy 顺序 = 从下到上）")]
        [SerializeField] RectTransform _hudRoot;      // 最底：血条、金币栏
        [SerializeField] RectTransform _normalRoot;   // 普通面板
        [SerializeField] RectTransform _popupRoot;    // 弹窗
        [SerializeField] RectTransform _topRoot;      // 最顶：引导、全屏提示

        [Header("面板 Prefab 列表（根节点必须挂对应的 UIBase 子类脚本）")]
        [SerializeField] List<UIBase> _panelPrefabs = new();

        readonly Dictionary<Type, UIBase> _prefabMap = new();   // 类型 → 预制体
        readonly Dictionary<Type, UIBase> _instances = new();   // 类型 → 已创建的实例（缓存）
        readonly List<UIBase> _openStack = new();               // 当前打开的面板，栈顶在最后
        int _pauseCount;                                        // 暂停引用计数

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // 建类型索引：面板 prefab 的根节点脚本类型就是它的"身份证"
            foreach (var prefab in _panelPrefabs)
            {
                if (prefab == null) continue;
                _prefabMap[prefab.GetType()] = prefab;
            }
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                Time.timeScale = 1f;    // 保险：管理器销毁时别把游戏永久暂停
            }
        }

        // ---------------------------------------------------------------- 预加载 / 打开

        /// <summary>
        /// 只创建并缓存面板，不打开、不暂停，用于启动时提前注入依赖。
        /// 如果面板已经打开，不会把它关掉。
        /// </summary>
        public T Preload<T>() where T : UIBase
        {
            var panel = GetOrCreate<T>();
            if (panel != null && !panel.IsOpen)
                panel.gameObject.SetActive(false);
            return panel;
        }

        public T Open<T>() where T : UIBase
        {
            var panel = GetOrCreate<T>();
            if (panel == null) return null;

            if (panel.IsOpen)
            {
                BringToTop(panel);
                return panel;
            }

            // 暂停计数：0 → 1 时才真正暂停
            if (panel.PauseWhenOpen)
            {
                _pauseCount++;
                if (_pauseCount == 1) Time.timeScale = 0f;
            }

            panel.Show();
            BringToTop(panel);
            return panel;
        }

        /// <summary>取得缓存实例；没有则创建并调用一次 OnCreate，但不负责打开。</summary>
        T GetOrCreate<T>() where T : UIBase
        {
            var type = typeof(T);
            if (_instances.TryGetValue(type, out var panel))
                return (T)panel;

            // 第一次创建：Instantiate + OnCreate（只这一次）
            if (!_prefabMap.TryGetValue(type, out var prefab))
            {
                Debug.LogError($"[UIManager] {type.Name} 的 Prefab 没有注册到面板列表");
                return null;
            }
            var root = GetRoot(prefab.Layer);
            if (root == null)
            {
                Debug.LogError($"[UIManager] {type.Name} 对应层的 Root 没拖（Layer = {prefab.Layer}）");
                return null;
            }

            panel = Instantiate(prefab, root);
            panel.name = prefab.name;               // 去掉 "(Clone)"，Hierarchy 里干净些
            _instances[type] = panel;
            panel.Create();
            return (T)panel;
        }

        // ---------------------------------------------------------------- 关闭
        public void Close<T>() where T : UIBase
        {
            if (_instances.TryGetValue(typeof(T), out var panel))
                Close(panel);
        }

        public void Close(UIBase panel)
        {
            if (panel == null || !panel.IsOpen) return;

            if (panel.PauseWhenOpen)
            {
                _pauseCount--;
                if (_pauseCount <= 0)
                {
                    _pauseCount = 0;
                    Time.timeScale = 1f;    // 最后一个暂停面板关掉，恢复游戏
                }
            }

            panel.Hide();
            _openStack.Remove(panel);
        }

        /// <summary>关掉最上层面板（返回键 / ESC）。没有开着的就什么都不做。</summary>
        public void CloseTop()
        {
            if (_openStack.Count == 0) return;
            Close(_openStack[_openStack.Count - 1]);
        }

        // ---------------------------------------------------------------- 查询
        public bool IsOpen<T>() where T : UIBase
            => _instances.TryGetValue(typeof(T), out var p) && p.IsOpen;

        /// <summary>已创建就返回实例（不管开关），没创建过返回 null。</summary>
        public T Get<T>() where T : UIBase
            => _instances.TryGetValue(typeof(T), out var p) ? (T)p : null;

        // ---------------------------------------------------------------- 内部
        RectTransform GetRoot(UILayer layer)
        {
            switch (layer)
            {
                case UILayer.Hud:   return _hudRoot;
                case UILayer.Popup: return _popupRoot;
                case UILayer.Top:   return _topRoot;
                default:            return _normalRoot;
            }
        }

        void BringToTop(UIBase panel)
        {
            panel.transform.SetAsLastSibling();     // 渲染盖在最上层
            if (!panel.JoinBackStack) return;       // 常驻 HUD 不进返回栈，返回键关不到它
            _openStack.Remove(panel);
            _openStack.Add(panel);                  // 同时挪到返回栈栈顶
        }
    }
}
