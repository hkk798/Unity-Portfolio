using Game.Model;
using Game.System;
using NUnit.Framework;

public class RelicSystemTests
{
    PlayerModel player;
    EquipmentSystem gear;
    CombatSystem combat;
    RelicSystem state;

    [SetUp]
    public void Setup()
    {
        player=new PlayerModel(new PlayerStats());
        player.AddGold(2000);
        var items=new EquipmentCatalog.Item[11];
        for(int i=0;i<items.Length;i++)
            items[i]=new EquipmentCatalog.Item{price=10,passive=(Relic)(i==10?1:i)};
        gear=new EquipmentSystem(player,items);
        state=gear.Relics;
        combat=new CombatSystem(player,new LevelSystem(player),state);
    }

    void Wear(params Relic[] items)
    {
        foreach(var item in items) Assert.IsTrue(gear.Buy((int)item));
    }

    [Test]
    public void StormChangesAfterBuySellAndAugment()
    {
        Assert.AreEqual(0,state.Jumps(Relic.Prism));
        Wear(Relic.Prism);
        Assert.AreEqual(1,state.Jumps(Relic.Prism));
        Wear(Relic.Coil,Relic.Conductor);
        Assert.IsTrue(state.Overload);
        var card=new AugmentData("Q","Q","",AugmentRarity.Gold,SkillMorph.Prism);
        new AugmentSystem(player,new[]{card}).Apply(card);
        Assert.AreEqual(3,state.Jumps(Relic.Prism));
        Assert.AreEqual(2,state.Jumps(Relic.Coil));
        gear.Sell(0);
        Assert.IsFalse(state.Overload);
        Assert.AreEqual(0,state.Jumps(Relic.Prism));
    }

    [Test]
    public void SamePassiveIsOneDistinctPiece()
    {
        Wear(Relic.Coil);
        Assert.IsTrue(gear.Buy(10));
        Assert.AreEqual(1,state.Pieces(RelicSet.Storm));
        Assert.AreEqual(1,state.Jumps(Relic.Coil));
    }

    [Test]
    public void ForcedCriticalIsSingleUseAndPauses()
    {
        Wear(Relic.Windup);
        state.Dash();
        state.Tick(0);
        Assert.AreEqual(4,state.ForcedCritTime);
        Assert.IsTrue(state.ResolveCrit(false,false));
        Assert.IsFalse(state.ResolveCrit(false,false));
        state.Dash();
        state.Tick(4);
        Assert.IsFalse(state.ResolveCrit(false,false));
        state.Dash();
        gear.Sell(0);
        Assert.IsFalse(state.ResolveCrit(false,false));
    }

    [Test]
    public void PoweredShotPreservesDashAndSetFallsOff()
    {
        Wear(Relic.Split,Relic.Windup,Relic.Ignite);
        state.Dash();
        Assert.IsTrue(state.ResolveCrit(true,false));
        Assert.IsTrue(state.ResolveCrit(false,false));
        Assert.AreEqual(3,state.MeteorShards(false));
        Assert.AreEqual(1,state.MeteorShards(true));
        gear.Sell(0);
        Assert.AreEqual(0,state.MeteorShards(false));
        Assert.IsTrue(state.ResolveCrit(true,false));
        gear.Sell(1);
        Assert.IsFalse(state.ResolveCrit(true,false));
    }

    [Test]
    public void ArmorBeforeRescueAndNoCooldownResetOnBuy()
    {
        player.Stats.SetBase(StatType.Armor,100);
        Wear(Relic.LastStand);
        Assert.IsFalse(combat.DamagePlayer(100));
        Assert.AreEqual(50,player.Hp);
        Assert.IsTrue(combat.DamagePlayer(100));
        Assert.AreEqual(50,player.Hp);
        Assert.AreEqual(45,state.RescueCooldown);
        combat.DamagePlayer(999);
        Assert.IsFalse(player.IsDead);
        gear.Sell(0);
        Wear(Relic.LastStand);
        Assert.AreEqual(0,state.Protection);
        Assert.AreEqual(45,state.RescueCooldown);
        combat.DamagePlayer(999);
        Assert.IsTrue(player.IsDead);
    }

    [Test]
    public void GuardHasPriorityAndRescueUsesScaledTime()
    {
        Wear(Relic.LastStand);
        combat.Skills.TryCast(Skill.Guard);
        Assert.IsFalse(combat.DamagePlayer(900));
        Assert.AreEqual(0,state.RescueCooldown);
        combat.Skills.Tick(2);
        Assert.IsTrue(combat.DamagePlayer(100));
        state.Tick(0);
        Assert.AreEqual(1.6f,state.Protection);
        state.Tick(45);
        Assert.IsTrue(combat.DamagePlayer(100));
    }

    [Test]
    public void GroveEchoHealsAndAdvancesCooldownTwice()
    {
        Wear(Relic.LastStand,Relic.Remedy,Relic.Drain);
        player.TakeDamage(50);
        combat.DamagePlayer(90);
        state.GuardPulse();
        state.GuardPulse();
        Assert.IsTrue(state.Thorns);
        Assert.AreEqual(62,player.Hp,.001f);
        Assert.AreEqual(29,state.RescueCooldown);
        gear.Sell(1);
        state.GuardPulse();
        Assert.AreEqual(62,player.Hp,.001f);
        Assert.AreEqual(29,state.RescueCooldown);
    }

    [Test]
    public void DrainUsesActualLossOnlyOnPrimarySkill()
    {
        Wear(Relic.Drain);
        player.TakeDamage(40);
        combat.Hit(new MonsterModel(4,0),3,ability:true);
        Assert.AreEqual(60.2f,player.Hp,.001f);
        var mob=new MonsterModel(4,0,7);
        combat.Secondary(mob,3);
        combat.Secondary(mob,3);
        Assert.AreEqual(60.2f,player.Hp,.001f);
        Assert.AreEqual(1997,player.Gold);
    }

    [Test]
    public void MixedBuildHasIndependentThresholds()
    {
        Wear(Relic.Coil,Relic.Conductor,Relic.Split,Relic.Ignite,Relic.LastStand,Relic.Remedy);
        Assert.IsTrue(state.Thorns);
        Assert.IsFalse(state.Overload);
        Assert.IsTrue(state.ResolveCrit(true,false));
        Assert.AreEqual(2,state.Jumps(Relic.Coil));
        Assert.AreEqual(0,state.MeteorShards(false));
    }
}
