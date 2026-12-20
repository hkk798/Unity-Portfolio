using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 通用对象池：复用 GameObject，避免频繁 Instantiate / Destroy 造成的卡顿和 GC。
    /// 【Core 层】和玩法无关，任何"大量重复出现的物体"都能用：怪物、子弹、伤害飘字。
    ///
    /// 用法：
    ///   var pool = new ObjectPool&lt;MonsterView&gt;(prefab, parent, prewarm: 10);
    ///   var mv = pool.Get(pos);      // 取一个（不够就新建）
    ///   pool.Release(mv);            // 还回去（不是销毁，只是失活）
    /// </summary>
    public class ObjectPool<T> where T : Component
    {
        readonly T _prefab;
        readonly Transform _parent;
        readonly Stack<T> _idle = new Stack<T>();

        /// <summary>池子一共造过多少个（含活跃 + 空闲），用来观察"是否真的在复用"</summary>
        public int TotalCreated { get; private set; }

        /// <summary>当前空闲多少个</summary>
        public int IdleCount => _idle.Count;

        public ObjectPool(T prefab, Transform parent, int prewarm = 0)
        {
            _prefab = prefab;
            _parent = parent;

            // 预热：开局就把 N 个造好并失活，避免运行中第一次刷怪卡一下
            for (int i = 0; i < prewarm; i++)
                _idle.Push(Create());
        }

        public T Get(Vector3 position)
        {
            T item = _idle.Count > 0 ? _idle.Pop() : Create();

            item.transform.position = position;
            item.gameObject.SetActive(true);
            return item;
        }

        public void Release(T item)
        {
            if (item == null) return;
            if (!item.gameObject.activeSelf) return;   // 已经在池里了，防止重复归还导致同一个物体被取两次

            item.gameObject.SetActive(false);
            _idle.Push(item);
        }

        T Create()
        {
            T item = Object.Instantiate(_prefab, _parent);
            item.gameObject.SetActive(false);
            TotalCreated++;
            return item;
        }
    }
}
