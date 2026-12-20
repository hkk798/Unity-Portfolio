using System;

namespace Game.Model
{
    /// <summary>
    /// 一只怪物的数据：血量 + 经验奖励。
    /// 【Model 层】纯 C#。
    /// 注意：每只怪物一个实例 —— 所以"血量变了"必须用原生 event（带归属），不能用 EventBus。
    /// </summary>
    public class MonsterModel
    {
        public float MaxHp { get; }
        public float Hp { get; private set; }
        public int ExpReward { get; }
        public int GoldReward { get; }

        public bool IsDead => Hp <= 0f;

        public event Action OnHpChanged;
        public event Action<float, bool> OnDamaged;
        public event Action OnDied;

        public MonsterModel(float maxHp, int expReward, int goldReward = 0)
        {
            MaxHp = maxHp;
            Hp = maxHp;
            ExpReward = expReward;
            GoldReward = goldReward;
        }

        public void TakeDamage(float damage, bool critical = false)
        {
            if (damage <= 0f) return;
            if (IsDead) return;                 // 已经死了，不再扣

            float before = Hp;
            Hp = Math.Max(0f, Hp - damage);
            OnDamaged?.Invoke(before - Hp, critical);
            OnHpChanged?.Invoke();

            if (IsDead) OnDied?.Invoke();       // 只在死亡那一次触发
        }
    }
}
