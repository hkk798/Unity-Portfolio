using NUnit.Framework;
using Game.Model;

public class PlayerStatsTests
{
    [Test]
    public void 无加成时返回基础值()
    {
        var s = new PlayerStats();
        s.SetBase(StatType.Attack, 10f);
        Assert.AreEqual(10f, s.Get(StatType.Attack), 1e-4f);
    }

    [Test]
    public void 加法加成正确累加()
    {
        var s = new PlayerStats();
        s.SetBase(StatType.Attack, 10f);
        s.AddModifier(new StatModifier(StatType.Attack, add: 5f));
        Assert.AreEqual(15f, s.Get(StatType.Attack), 1e-4f);
    }

    [Test]
    public void 乘法在加法之后应用()
    {
        var s = new PlayerStats();
        s.SetBase(StatType.Attack, 10f);
        s.AddModifier(new StatModifier(StatType.Attack, add: 5f));
        s.AddModifier(new StatModifier(StatType.Attack, mul: 0.5f));
        Assert.AreEqual(22.5f, s.Get(StatType.Attack), 1e-4f);   // (10+5)*1.5
    }

    [Test]
    public void 多个乘法相加而非连乘()
    {
        var s = new PlayerStats();
        s.SetBase(StatType.Attack, 100f);
        s.AddModifier(new StatModifier(StatType.Attack, mul: 0.1f));
        s.AddModifier(new StatModifier(StatType.Attack, mul: 0.2f));
        Assert.AreEqual(130f, s.Get(StatType.Attack), 1e-4f);    // 100*(1+0.1+0.2)
    }

    [Test]
    public void 移除加成后恢复原值()
    {
        var s = new PlayerStats();
        s.SetBase(StatType.Attack, 10f);
        var m = new StatModifier(StatType.Attack, add: 5f);
        s.AddModifier(m);
        Assert.AreEqual(15f, s.Get(StatType.Attack), 1e-4f);
        s.RemoveModifier(m);
        Assert.AreEqual(10f, s.Get(StatType.Attack), 1e-4f);
    }

    [Test]
    public void 加成变化时触发事件()
    {
        var s = new PlayerStats();
        int fired = 0;
        s.OnStatsChanged += () => fired++;
        s.AddModifier(new StatModifier(StatType.Attack, add: 1f));
        Assert.AreEqual(1, fired);
    }
}
