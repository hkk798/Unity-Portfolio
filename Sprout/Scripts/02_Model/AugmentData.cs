using System;

namespace Game.Model
{
    /// <summary>海克斯稀有度（决定卡片边框颜色）</summary>
    public enum AugmentRarity
    {
        Silver,     // 银
        Gold,       // 金
        Prismatic,  // 棱彩
    }

    /// <summary>
    /// 一条属性加成（可序列化版）。
    /// 注意：StatModifier 是 readonly struct，Unity 序列化不了，
    /// 所以配置里用这个，运行时再转成 StatModifier。
    /// </summary>
    [Serializable]
    public struct StatBonus
    {
        public StatType Stat;
        public float Add;      // 加法
        public float Mul;      // 乘法（0.3 表示 +30%）

        public StatBonus(StatType stat, float add = 0f, float mul = 0f)
        {
            Stat = stat; Add = add; Mul = mul;
        }

        public StatModifier ToModifier() => new StatModifier(Stat, Add, Mul);
    }

    /// <summary>
    /// 技能变形，可叠加。值会序列化到 HexDeck.asset。
    /// </summary>
    [Flags]
    public enum SkillMorph { None=0, Prism=1, Echo=2, Rift=4, Meteor=8 }

    public class AugmentData
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly string Description;
        public readonly AugmentRarity Rarity;
        public readonly StatBonus[] Bonuses;
        public readonly SkillMorph Morph;

        public AugmentData(string id,string name,string description,AugmentRarity rarity,
                           SkillMorph morph,params StatBonus[] bonuses)
            : this(id,name,description,rarity,bonuses) => Morph=morph;

        public AugmentData(string id, string displayName, string description,
                           AugmentRarity rarity, params StatBonus[] bonuses)
        {
            Id = id;
            DisplayName = displayName;
            Description = description;
            Rarity = rarity;
            Bonuses = bonuses ?? Array.Empty<StatBonus>();
        }
    }

    /// <summary>
    /// 无配置时的基础属性池。正式场景使用 BattleDeck 资产。
    /// </summary>
    public static class AugmentCatalog
    {
        public static AugmentData[] CreateDefault()
        {
            return new[]
            {
                new AugmentData("hp_big", "巨无霸", "最大生命 +30%", AugmentRarity.Silver,
                    new StatBonus(StatType.MaxHp, mul: 0.30f)),

                new AugmentData("atk_flat", "狂战士", "攻击力 +6", AugmentRarity.Silver,
                    new StatBonus(StatType.Attack, add: 6f)),

                new AugmentData("move_fast", "疾风步", "移动速度 +20%", AugmentRarity.Silver,
                    new StatBonus(StatType.MoveSpeed, mul: 0.20f)),

                new AugmentData("as_fast", "迅捷", "攻击速度 +25%", AugmentRarity.Silver,
                    new StatBonus(StatType.AttackSpeed, mul: 0.25f)),

                new AugmentData("crit_up", "精准打击", "暴击率 +20%", AugmentRarity.Gold,
                    new StatBonus(StatType.CritChance, add: 0.20f)),

                new AugmentData("crit_dmg", "致命一击", "暴击伤害 +50%", AugmentRarity.Gold,
                    new StatBonus(StatType.CritDamage, add: 0.50f)),

                new AugmentData("lifesteal", "生命汲取", "生命偷取 +4%", AugmentRarity.Gold,
                    new StatBonus(StatType.LifeSteal, add: 0.04f)),

                new AugmentData("glass_cannon", "玻璃大炮", "攻击力 +30%，最大生命 -20%",
                    AugmentRarity.Prismatic,
                    new StatBonus(StatType.Attack, mul: 0.30f),
                    new StatBonus(StatType.MaxHp, mul: -0.20f)),
            };
        }
    }
}
