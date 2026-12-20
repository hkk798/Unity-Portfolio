namespace Game.Model
{
    public enum StatType
    {
        // ===== 和 LOL 属性面板一一对应（顺序也照 LOL）=====
        Attack = 0,       // 攻击力
        AbilityPower,     // 法术强度
        Armor,            // 护甲
        MagicResist,      // 魔法抗性
        AttackSpeed,      // 攻击速度
        AbilityHaste,     // 技能急速
        CritChance,       // 暴击率
        MoveSpeed,        // 移动速度


        LifeSteal,        // 生命偷取
        Tenacity,         // 韧性

        // ===== LOL 面板不显示，但你游戏必须有的 =====
        MaxHp,            // 最大生命（血条要用）
        CritDamage,       // 暴击伤害
        PickupRange,      // 拾取范围（生存者玩法）
        Luck,             // 幸运
        HpRegen,          // 生命回复

        Count             // 哨兵，永远最后
    }
}