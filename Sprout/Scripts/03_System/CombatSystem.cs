using Game.Model;

namespace Game.System
{
    /// <summary>
    /// 战斗规则：受击减伤、治疗、攻击、死亡给经验。
    /// 【System 层】纯 C#，唯一有权修改 Model 的地方。
    /// 一个 System 管所有"打来打去"的规则，不碰鼠标、不碰物理、不碰 Transform。
    /// </summary>
    public class CombatSystem
    {
        readonly PlayerModel _player;
        readonly LevelSystem _level;
        public SkillSystem Skills { get; }
        public RelicSystem Relics { get; }


        public CombatSystem(PlayerModel player, LevelSystem level, RelicSystem relics=null)
        {
            _player = player;
            _level = level;
            Skills = new SkillSystem(player);
            Relics = relics ?? new RelicSystem(player);
        }

        // ==================== 怪物 → 玩家 ====================

        /// <summary>有人对玩家造成原始伤害时调用（由 View 上报）</summary>
        public bool DamagePlayer(float rawDamage)
        {
            if (rawDamage <= 0f || Skills.GuardTime > 0f || Relics.Protection>0 || _player.IsDead) return false;

            float armor = _player.Stats.Get(StatType.Armor);
            if (armor < 0f) armor = 0f;

            float reduced = rawDamage * (100f / (100f + armor));
            if (Relics.PreventLethal(reduced))
            {
                _player.Battle.Rescue();
                return true;
            }
            _player.TakeDamage(reduced);
            return false;
        }

        public void HealPlayer(float amount)
        {
            _player.Heal(amount);
        }

        public float GetPlayerHp()
        {
            return _player.Hp;
        }

        // ==================== 玩家 → 怪物 ====================

        /// <summary>玩家对指定怪物造成一次伤害（目标由 View 点选后传进来）</summary>
        public void Hit(MonsterModel target, float multiplier = 1f, bool critical = false, bool ability = false)
        {
            Resolve(target,multiplier,critical,ability ? DamageSource.Skill : DamageSource.Shot);
        }

        public void AugmentHit(MonsterModel target,float multiplier)
        {
            Resolve(target,multiplier,false,DamageSource.Augment);
        }

        // 装备追加伤害仍可击杀并正常结算，禁止吸血、暴击及递归触发。
        public void Secondary(MonsterModel target,float multiplier)
        {
            Resolve(target,multiplier,false,DamageSource.Equipment);
        }

        void Resolve(MonsterModel target,float multiplier,bool critical,DamageSource source)
        {
            if (target == null) return;
            if (target.IsDead) return;

            float damage = _player.Stats.Get(StatType.Attack);
            if (source!=DamageSource.Shot) damage += _player.Stats.Get(StatType.AbilityPower) * .5f;
            if (critical) damage *= _player.Stats.Get(StatType.CritDamage);
            float before = target.Hp;
            target.TakeDamage(damage * multiplier, critical);
            _player.Battle.Record(source,before-target.Hp,critical,target);
            if (source==DamageSource.Shot) HealPlayer((before - target.Hp) * _player.Stats.Get(StatType.LifeSteal));
            else if (source!=DamageSource.Equipment && Relics.Has(Relic.Drain)) HealPlayer((before-target.Hp)*.05f);

            if (target.IsDead)
            {
                _level.GainExp(target.ExpReward);        // 打死 → 给经验
                _player.AddGold(target.GoldReward);      // 打死 → 给金币
            }

        }
    }
}
