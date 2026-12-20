using System;
using System.Collections.Generic;

namespace Game.Model
{
    /// <summary>
    /// 玩家属性结算中心。
    /// 装备、海克斯卡牌、增益 —— 所有加成统一以 StatModifier 进来，
    /// 在这里算出最终值。
    ///
    /// 脏标记：只有加成变化时才重算，读取时直接用缓存。
    /// </summary>
    public class PlayerStats
    {
        const int StatCount = (int)StatType.Count;

        readonly float[] _base   = new float[StatCount];
        readonly float[] _cache  = new float[StatCount];
        readonly float[] _addSum = new float[StatCount];   // 复用，避免 GC
        readonly float[] _mulSum = new float[StatCount];

        readonly List<StatModifier> _mods = new();
        bool _dirty = true;

        /// <summary>加成变化时触发（UI 属性面板可订阅它刷新）</summary>
        public event Action OnStatsChanged;

        public PlayerStats()
        {
            ApplyDefaultBase();
        }

        // ==================== 基础值 ====================
        //修改基础属性
        public void SetBase(StatType stat, float value)
        {
            _base[(int)stat] = value;
            MarkDirty();
        }
        //获取基础属性
        public float GetBase(StatType stat) => _base[(int)stat];

        // ==================== 加成 ====================
        //添加一条属性加成
        public void AddModifier(StatModifier mod)
        {
            _mods.Add(mod);
            MarkDirty();
        }
        //添加多条属性加成
        public void AddModifiers(IEnumerable<StatModifier> mods)
        {
            if (mods == null) return;
            foreach (var m in mods) _mods.Add(m);
            MarkDirty();
        }
        //移除一条加成
        public bool RemoveModifier(StatModifier mod)
        {
            if (!_mods.Remove(mod)) return false;
            MarkDirty();
            return true;
        }
        ///清空全部加成
        public void ClearModifiers()
        {
            if (_mods.Count == 0) return;
            _mods.Clear();
            MarkDirty();
        }

        public int ModifierCount => _mods.Count;

        // ==================== 读取 ====================

        public float Get(StatType stat)
        {
            if (_dirty) Recalculate();
            return _cache[(int)stat];
        }

        public int GetInt(StatType stat)
            => (int)Math.Round(Get(stat), MidpointRounding.AwayFromZero);

        /// <summary>调试用：显示某个属性的加成构成</summary>
        public string Describe(StatType stat)
        {
            float add = 0f, mul = 0f;
            int count = 0;
            for (int i = 0; i < _mods.Count; i++)
            {
                if (_mods[i].Stat != stat) continue;
                add += _mods[i].Add;
                mul += _mods[i].Mul;
                count++;
            }
            float b = _base[(int)stat];
            return $"{stat}: 基础 {b} + 加法 {add} = {b + add}" +
                   $" × (1 + {mul:P0}) = {(b + add) * (1f + mul)}  【{count} 条加成】";
        }

        // ==================== 内部 ====================

        void MarkDirty()
        {
            _dirty = true;
            OnStatsChanged?.Invoke();
        }

        void Recalculate()
        {
            // 复用数组 + 清零，而不是 new（避免 GC）
            Array.Clear(_addSum, 0, StatCount);
            Array.Clear(_mulSum, 0, StatCount);

            // 一次遍历汇总所有加成
            for (int i = 0; i < _mods.Count; i++)
            {
                int idx = (int)_mods[i].Stat;
                _addSum[idx] += _mods[i].Add;
                _mulSum[idx] += _mods[i].Mul;
            }

            // 逐个属性算最终值
            for (int i = 0; i < StatCount; i++)
                _cache[i] = (_base[i] + _addSum[i]) * (1f + _mulSum[i]);

            _dirty = false;
        }

        void ApplyDefaultBase()
        {
            // ---------- 和 LOL 面板一致的 10 项 ----------
            _base[(int)StatType.Attack] = 10f;
            _base[(int)StatType.AbilityPower] = 0f;
            _base[(int)StatType.Armor] = 0f;
            _base[(int)StatType.MagicResist] = 0f;
            _base[(int)StatType.AttackSpeed] = 1f;
            _base[(int)StatType.AbilityHaste] = 0f;
            _base[(int)StatType.CritChance] = 0.05f;
            _base[(int)StatType.MoveSpeed] = 5f;
            _base[(int)StatType.LifeSteal] = 0f;
            _base[(int)StatType.Tenacity] = 0f;

            // ---------- 本游戏额外的 5 项 ----------
            _base[(int)StatType.MaxHp] = 100f;
            _base[(int)StatType.CritDamage] = 1.5f;
            _base[(int)StatType.PickupRange] = 1.5f;
            _base[(int)StatType.Luck] = 0f;
            _base[(int)StatType.HpRegen] = 0f;
        }
    }
}
