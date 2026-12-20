using NUnit.Framework;
using Game.Model;

public class MonsterModelTests
{
    [Test]
    public void 受击扣血()
    {
        var m = new MonsterModel(20f, 5);
        m.TakeDamage(8f);
        Assert.AreEqual(12f, m.Hp, 1e-4f);
    }

    [Test]
    public void 血量不会为负()
    {
        var m = new MonsterModel(20f, 5);
        m.TakeDamage(999f);
        Assert.AreEqual(0f, m.Hp, 1e-4f);
        Assert.IsTrue(m.IsDead);
    }

    [Test]
    public void 死亡事件只触发一次()
    {
        var m = new MonsterModel(20f, 5);
        int died = 0;
        m.OnDied += () => died++;

        m.TakeDamage(15f);   // 5 血
        m.TakeDamage(15f);   // 这一下才是致命伤
        m.TakeDamage(15f);   // 死后不再触发

        Assert.AreEqual(1, died);
    }

    [Test]
    public void 死亡后再受击不再触发血量事件()
    {
        var m = new MonsterModel(20f, 5);
        m.TakeDamage(20f);

        int changed = 0;
        m.OnHpChanged += () => changed++;

        m.TakeDamage(5f);

        Assert.AreEqual(0, changed);
    }
}
