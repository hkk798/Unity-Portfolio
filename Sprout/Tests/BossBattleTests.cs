using NUnit.Framework;
using UnityEngine;
using Game.Model;
using Game.System;
using Game.View;

public class BossBattleTests
{
    [Test]
    public void RingHasSafeCentreAndClosedBoundaries()
    {
        var ring=new DangerZone(Vector2.zero,Vector2.zero,5,2);
        Assert.IsFalse(ring.Contains(Vector2.zero));
        Assert.IsTrue(ring.Contains(new Vector2(2,0)));
        Assert.IsTrue(ring.Contains(new Vector2(0,-5)));
        Assert.IsFalse(ring.Contains(new Vector2(5.01f,0)));
    }

    [Test]
    public void ChargeIncludesRoundCapsButNotExtendedLine()
    {
        var lane=new DangerZone(Vector2.zero,new Vector2(4,0),1);
        Assert.IsTrue(lane.Contains(new Vector2(2,1)));
        Assert.IsTrue(lane.Contains(new Vector2(5,0)));
        Assert.IsFalse(lane.Contains(new Vector2(5,.3f)));
        Assert.IsFalse(lane.Contains(new Vector2(2,1.1f)));
    }

    [Test]
    public void DamageBucketsAreExclusiveAndCappedAtActualLoss()
    {
        var p=new PlayerModel(new PlayerStats());
        var c=new CombatSystem(p,new LevelSystem(p));
        var m=new MonsterModel(39,0,7);
        c.Hit(m,critical:true);
        c.Hit(m,ability:true);
        c.AugmentHit(m,1);
        c.Secondary(m,100);
        c.Hit(m,critical:true);
        Assert.AreEqual(15,p.Battle.Damage(DamageSource.Shot));
        Assert.AreEqual(10,p.Battle.Damage(DamageSource.Skill));
        Assert.AreEqual(10,p.Battle.Damage(DamageSource.Augment));
        Assert.AreEqual(4,p.Battle.Damage(DamageSource.Equipment));
        Assert.AreEqual(39,p.Battle.Total);
        Assert.AreEqual(1,p.Battle.Kills);
        Assert.AreEqual(1,p.Battle.Crits);
        Assert.AreEqual(7,p.Battle.Loot);
    }

    [Test]
    public void DamageIsRecordedBeforeDeathAndHealingCannotRevive()
    {
        var p=new PlayerModel(new PlayerStats());
        float final=0;
        p.OnDied+=()=>final=p.Battle.Taken;
        p.TakeDamage(35);
        p.Heal(999);
        p.TakeDamage(999);
        p.Heal(100);
        Assert.AreEqual(135,final);
        Assert.AreEqual(35,p.Battle.Healing);
        Assert.AreEqual(0,p.Hp);
    }

    [Test]
    public void MaxHpBonusAndGoldRefundAreNotLootOrHealing()
    {
        var p=new PlayerModel(new PlayerStats());
        p.AddGold(100);
        p.Stats.SetBase(StatType.MaxHp,130);
        p.Battle.Tick(2);
        p.Battle.Tick(0);
        Assert.AreEqual(0,p.Battle.Loot);
        Assert.AreEqual(0,p.Battle.Healing);
        Assert.AreEqual(2,p.Battle.Seconds);
        Assert.AreEqual(0,new PlayerModel(new PlayerStats()).Battle.Total);
    }

    [Test]
    public void LastStandBlocksLossAndCountsASave()
    {
        var p=new PlayerModel(new PlayerStats());
        p.AddGold(40);
        var g=new EquipmentSystem(p,new[]{new EquipmentCatalog.Item{price=40,passive=Relic.LastStand}});
        Assert.IsTrue(g.Buy(0));
        var c=new CombatSystem(p,new LevelSystem(p),g.Relics);
        Assert.IsTrue(c.DamagePlayer(150));
        c.DamagePlayer(150);
        Assert.AreEqual(1,p.Battle.Saves);
        Assert.AreEqual(0,p.Battle.Taken);
    }
}
