using NUnit.Framework;
using Game.Model;
using Game.System;

public class CombatSystemTests
{
    static (PlayerModel player, CombatSystem combat) Make(float armor)
    {
        var stats = new PlayerStats();
        stats.SetBase(StatType.Armor, armor);
        var player = new PlayerModel(stats);
        var level = new LevelSystem(player);
        return (player, new CombatSystem(player, level));
    }

    // ==================== 怪物 → 玩家（减伤）====================

    [Test]
    public void 无护甲时受到全额伤害()
    {
        var (player, combat) = Make(0f);
        combat.DamagePlayer(20f);
        Assert.AreEqual(80f, player.Hp, 1e-4f);
    }

    [Test]
    public void 护甲100时伤害减半()
    {
        var (player, combat) = Make(100f);
        combat.DamagePlayer(20f);                 // 20 * 100/(100+100) = 10
        Assert.AreEqual(90f, player.Hp, 1e-4f);
    }

    [Test]
    public void 护甲越高伤害越低()
    {
        var (p1, c1) = Make(0f);
        var (p2, c2) = Make(300f);

        c1.DamagePlayer(40f);
        c2.DamagePlayer(40f);

        Assert.Less(p2.Hp, 100f);      // 有扣血
        Assert.Greater(p2.Hp, p1.Hp);  // 但比没护甲时扣得少
    }

    // ==================== 玩家 → 怪物（攻击）====================

    [Test]
    public void 点击造成攻击力数值的伤害()
    {
        var stats = new PlayerStats();
        stats.SetBase(StatType.Attack, 10f);
        var player = new PlayerModel(stats);
        var level = new LevelSystem(player);
        var combat = new CombatSystem(player, level);

        var monster = new MonsterModel(20f, 5);
        combat.Hit(monster);

        Assert.AreEqual(10f, monster.Hp, 1e-4f);
    }

    [Test]
    public void 打死怪物给经验且只给一次()
    {
        var stats = new PlayerStats();
        stats.SetBase(StatType.Attack, 999f);
        var player = new PlayerModel(stats);
        var level = new LevelSystem(player);
        var combat = new CombatSystem(player, level);

        var monster = new MonsterModel(10f, 7);

        // 第 1 下：打死 → 拿到 7 经验
        // Lv1 升 Lv2 需要 5 → 升级，剩 2 经验
        combat.Hit(monster);
        Assert.AreEqual(2, player.Level);
        Assert.AreEqual(2, player.Exp);

        // 第 2 下：已经死了，不该再给经验
        combat.Hit(monster);
        Assert.AreEqual(2, player.Level);
        Assert.AreEqual(2, player.Exp);
    }

    [Test]
    public void 打死怪物给金币且只给一次()
    {
        var stats = new PlayerStats();
        stats.SetBase(StatType.Attack, 999f);
        var player = new PlayerModel(stats);
        var level = new LevelSystem(player);
        var combat = new CombatSystem(player, level);

        var monster = new MonsterModel(10f, expReward: 5, goldReward: 25);

        combat.Hit(monster);                       // 打死 → 拿 25 金币
        Assert.AreEqual(25, player.Gold);

        combat.Hit(monster);                       // 已经死了，不该再给
        Assert.AreEqual(25, player.Gold);
    }

    [Test]
    public void 升级按新上限治疗且保留已损生命()
    {
        var player = new PlayerModel(new PlayerStats());
        player.TakeDamage(60);
        new LevelSystem(player).GainExp(5);
        Assert.AreEqual(110f, player.MaxHp);
        Assert.AreEqual(56.6f, player.Hp, .001f);
    }

    [Test]
    public void 连升两级分段回血且不超过新上限()
    {
        var player = new PlayerModel(new PlayerStats());
        var level = new LevelSystem(player);
        player.TakeDamage(50);
        level.GainExp(15);
        Assert.AreEqual(83.8f, player.Hp, .001f);
        player.Heal(100);
        level.GainExp(15);
        Assert.AreEqual(130f, player.Hp, .001f);
    }
}
