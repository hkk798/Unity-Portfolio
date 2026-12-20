using NUnit.Framework;
using Game.Model;

public class PlayerModelTests
{
    [Test]
    public void 出生时满血()
    {
        var m = new PlayerModel(new PlayerStats());
        Assert.AreEqual(100f, m.Hp, 1e-4f);
    }

    [Test]
    public void 受击后扣血()
    {
        var m = new PlayerModel(new PlayerStats());
        m.TakeDamage(30f);
        Assert.AreEqual(70f, m.Hp, 1e-4f);
    }

    [Test]
    public void 血量不会变成负数()
    {
        var m = new PlayerModel(new PlayerStats());
        m.TakeDamage(999f);
        Assert.AreEqual(0f, m.Hp, 1e-4f);
    }

    [Test]
    public void 治疗不会超过最大血量()
    {
        var m = new PlayerModel(new PlayerStats());
        m.TakeDamage(50f);
        m.Heal(999f);
        Assert.AreEqual(100f, m.Hp, 1e-4f);
    }

    [Test]
    public void 血量变化时触发事件()
    {
        var m = new PlayerModel(new PlayerStats());
        int fired = 0;
        m.OnHpChanged += () => fired++;

        m.TakeDamage(10f);

        Assert.AreEqual(1, fired);
    }

    // ==================== 最大生命变化 → 当前血量同步 ====================

    [Test]
    public void 最大生命增加时当前血量同步增加()
    {
        var stats = new PlayerStats();
        var m = new PlayerModel(stats);

        Assert.AreEqual(100f, m.Hp, 1e-4f);       // 出生 100/100

        stats.SetBase(StatType.MaxHp, 120f);      // 上限 +20

        Assert.AreEqual(120f, m.MaxHp, 1e-4f);
        Assert.AreEqual(120f, m.Hp, 1e-4f);       // ★ 当前血量也涨 20（不是 100/120）
    }

    [Test]
    public void 最大生命减少时当前血量被截断()
    {
        var stats = new PlayerStats();
        var m = new PlayerModel(stats);           // 100/100

        stats.SetBase(StatType.MaxHp, 80f);       // 上限 -20

        Assert.AreEqual(80f, m.MaxHp, 1e-4f);
        Assert.AreEqual(80f, m.Hp, 1e-4f);        // ★ 被截断到 80，不会变成 100/80
    }

    [Test]
    public void 最大生命变化会触发血量事件()
    {
        var stats = new PlayerStats();
        var m = new PlayerModel(stats);

        int fired = 0;
        m.OnHpChanged += () => fired++;

        stats.SetBase(StatType.MaxHp, 150f);      // 只改上限，没受伤

        Assert.AreEqual(1, fired);                // ★ 血条要能收到通知
    }
}
