using System;

namespace Game.Model
{
    /// <summary>
    /// 玩家的状态：血量、金币、等级、经验。
    /// 【Model 层】纯 C#，不引用 UnityEngine。
    /// 只负责"存"和"改自己"，谁在看、怎么显示一概不知道。
    /// </summary>
    public class PlayerModel
    {
        readonly PlayerStats _stats;

        float _lastMaxHp;        // 上一次的最大生命（用来判断 MaxHp 有没有变）

        public SkillMorph Morphs { get; private set; }
        public bool Has(SkillMorph morph) => (Morphs & morph)!=0;
        internal void Unlock(SkillMorph morph) => Morphs |= morph;

        public BattleStats Battle { get; } = new BattleStats();
        public PlayerStats Stats => _stats;      // 属性系统（攻击/暴击/护甲…）

        public float Hp { get; private set; }
        public int Gold { get; private set; }
        public int Level { get; private set; } = 1;
        public int Exp { get; private set; }

        /// <summary>最大血量 = 属性系统算出来的（装备、卡牌都会影响它）</summary>
        public float MaxHp => _stats.Get(StatType.MaxHp);

        // 三个原生 event：有归属（"谁的"血量变了），所以不用 EventBus
        public event Action OnHpChanged;
        public event Action OnGoldChanged;
        public event Action OnLevelChanged;
        public event Action OnExpChanged;
        public event Action OnDied;

        bool _dead;
        public bool IsDead => _dead;

        public PlayerModel(PlayerStats stats)
        {
            _stats = stats;
            _lastMaxHp = MaxHp;
            Hp = MaxHp;          // 出生满血

            // ★ 最大生命会变（升级成长 / 海克斯 / 装备），变了当前血量要跟着调
            _stats.OnStatsChanged += OnStatsChanged;
        }

        // ==================== 属性变化 → 血量同步 ====================

        /// <summary>
        /// 属性变了。如果变的是"最大生命"：
        ///   上限涨了 → 当前血量涨同样的数值（LOL 的做法：买生命装备会同步加当前血）
        ///   上限掉了 → 当前血量按新上限截断
        /// 然后触发 OnHpChanged，血条会立刻刷新。
        /// </summary>
        void OnStatsChanged()
        {
            float newMax = MaxHp;
            float delta = newMax - _lastMaxHp;

            // 不是 MaxHp 变化（比如只是攻击力变了）→ 什么都不做
            if (delta > -0.0001f && delta < 0.0001f) return;

            _lastMaxHp = newMax;

            if (delta > 0f) Hp += delta;      // 上限涨了 → 当前血量也涨
            if (Hp > newMax) Hp = newMax;     // 上限掉了 → 不能超过
            if (Hp < 0f) Hp = 0f;

            OnHpChanged?.Invoke();            // ★ 通知血条立刻刷新
        }

        // ==================== 改数据的方法 ====================

        public void TakeDamage(float damage)
        {
            if (damage <= 0f) return;
            if (_dead) return;                     // 已经死了

            float before = Hp;
            Hp = Math.Max(0f, Hp - damage);
            Battle.Hurt(before - Hp);
            OnHpChanged?.Invoke();                 // 改完喊一嗓子

            if (Hp <= 0f)
            {
                _dead = true;
                OnDied?.Invoke();                  // ★ 死亡只触发一次
            }
        }

        public void Heal(float amount)
        {
            if (amount <= 0f) return;
            if (_dead || Hp >= MaxHp) return;
            float before = Hp;

            Hp = Math.Min(MaxHp, Hp + amount);
            Battle.Restore(Hp - before);
            OnHpChanged?.Invoke();
        }

        public void AddGold(int amount)
        {
            if (amount == 0) return;
            Gold += amount;
            OnGoldChanged?.Invoke();
        }

        /// <summary>只负责升级这个动作；"多少经验能升级"是规则，由 Controller 判断</summary>
        public void LevelUp()
        {
            Level++;
            OnLevelChanged?.Invoke();
        }

        public void AddExp(int amount)
        {
            if (amount <= 0) return;
            Exp += amount;
            OnExpChanged?.Invoke();          // ← 通知经验条
        }

        public bool TrySpendExp(int amount)
        {
            if (amount <= 0) return true;
            if (Exp < amount) return false;

            Exp -= amount;
            OnExpChanged?.Invoke();
            return true;
        }
    }
}
