using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// 全局事件中心：模块之间靠它通信，不直接互相引用。
    /// 用法：
    ///   EventBus.Subscribe&lt;PlayerHpChanged&gt;(OnHpChanged);
    ///   EventBus.Publish(new PlayerHpChanged(50, 100));
    ///   EventBus.Unsubscribe&lt;PlayerHpChanged&gt;(OnHpChanged);
    /// </summary>
    public static class EventBus
    {
        static readonly Dictionary<Type, Delegate> _handlers = new();

        public static void Subscribe<T>(Action<T> handler) where T : struct
        {
            var type = typeof(T);   
            if (_handlers.TryGetValue(type, out var d))
                _handlers[type] = Delegate.Combine(d, handler);
            else
                _handlers[type] = handler;
        }

        public static void Unsubscribe<T>(Action<T> handler) where T : struct
        {
            var type = typeof(T);
            if (!_handlers.TryGetValue(type, out var d)) return;

            var result = Delegate.Remove(d, handler);
            if (result == null) _handlers.Remove(type);
            else                _handlers[type] = result;
        }

        public static void Publish<T>(T evt) where T : struct
        {
            if (!_handlers.TryGetValue(typeof(T), out var d)) return;

            // 取快照：避免"遍历中订阅/取消"导致集合被修改
            var list = d.GetInvocationList();
            for (int i = 0; i < list.Length; i++)
            {
                // 一个订阅者抛异常，不影响其他订阅者
                try { ((Action<T>)list[i]).Invoke(evt); }
                catch (Exception e) { UnityEngine.Debug.LogException(e); }
            }
        }

        /// <summary>场景切换 / 重开时调用，清掉残留订阅（防内存泄漏）</summary>
        public static void Clear() => _handlers.Clear();
    }
}

