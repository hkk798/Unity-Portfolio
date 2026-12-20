using Game.Model;
using Game.System;
using NUnit.Framework;

public class SkillSystemTests
{
    PlayerModel player;
    CombatSystem combat;
    SkillSystem skills;

    [SetUp]
    public void SetUp()
    {
        player=new PlayerModel(new PlayerStats());
        combat=new CombatSystem(player,new LevelSystem(player));
        skills=combat.Skills;
    }

    [Test]
    public void HasteAndPausedTime()
    {
        player.Stats.SetBase(StatType.AbilityHaste,100);
        Assert.IsTrue(skills.TryCast(Skill.Volley));
        skills.Tick(0);
        Assert.AreEqual(1.5f,skills.Remaining(Skill.Volley),.001f);
        Assert.IsFalse(skills.TryCast(Skill.Volley));
        skills.Tick(1.5f);
        Assert.IsTrue(skills.TryCast(Skill.Volley));
    }

    [Test]
    public void ChargedShotAndAttackSpeed()
    {
        player.Stats.SetBase(StatType.AttackSpeed,2);
        for(int i=1;i<=6;i++)
        {
            Assert.IsTrue(skills.TryFire(out bool empowered));
            Assert.AreEqual(i%3==0,empowered);
            Assert.IsFalse(skills.TryFire(out _));
            skills.Tick(.23f);
        }
    }

    [Test]
    public void GuardExpiresAndFullHealthDoesNotUseHeal()
    {
        Assert.IsFalse(skills.TryCast(Skill.Heal));
        Assert.IsTrue(skills.TryCast(Skill.Guard));
        combat.DamagePlayer(40);
        Assert.AreEqual(100,player.Hp);
        skills.Tick(1.41f);
        combat.DamagePlayer(40);
        Assert.AreEqual(60,player.Hp);
        Assert.IsTrue(skills.TryCast(Skill.Heal));
    }

    [Test]
    public void CriticalAndLeechUseActualHealthLost()
    {
        combat.DamagePlayer(50);
        player.Stats.SetBase(StatType.LifeSteal,.5f);
        var target=new MonsterModel(12,0,1);
        combat.Hit(target,1,true);
        combat.Hit(target,1,true);
        Assert.AreEqual(56,player.Hp);
        Assert.AreEqual(1,player.Gold);
    }

    [Test]
    public void DeadPlayerCannotCastOrShoot()
    {
        combat.DamagePlayer(200);
        Assert.IsFalse(skills.TryCast(Skill.Guard));
        Assert.IsFalse(skills.TryFire(out _));
    }

    [Test]
    public void RollIncludesAnUnclaimedMutationAndKeepsOtherChoices()
    {
        var prism=new AugmentData("q","prism","",AugmentRarity.Gold,SkillMorph.Prism);
        var echo=new AugmentData("w","echo","",AugmentRarity.Gold,SkillMorph.Echo);
        var flat=new AugmentData("atk","flat","",AugmentRarity.Silver,new StatBonus(StatType.Attack,add:5));
        var deck=new AugmentSystem(player,new[]{prism,echo,flat});
        Assert.AreEqual(3,deck.Roll(3).Count);
        Assert.IsTrue(deck.Apply(prism));
        Assert.IsFalse(deck.Apply(prism));
        Assert.AreSame(echo,deck.Roll(1)[0]);
        Assert.IsTrue(deck.Apply(echo));
        Assert.IsTrue(skills.Has(SkillMorph.Prism));
        Assert.IsTrue(skills.Has(SkillMorph.Echo));
        Assert.AreSame(flat,deck.Roll(1)[0]);
        Assert.IsTrue(deck.Apply(flat));
        Assert.AreEqual(15,player.Stats.Get(StatType.Attack));
        Assert.AreEqual(0,deck.Roll(3).Count);
    }

    [Test]
    public void DamageEventReportsActualLossOnceIncludingCritical()
    {
        var victim=new MonsterModel(6,0);
        int count=0;
        victim.OnDamaged+=(damage,critical)=>{
            count++;
            Assert.IsTrue(critical);
            Assert.AreEqual(6f,damage);
        };
        combat.Hit(victim,10,true);
        combat.Hit(victim);
        Assert.AreEqual(1,count);
    }

    [Test]
    public void SkillTuningIsLocalToTheRun()
    {
        skills.SetCooldown(Skill.Volley,1);
        skills.TryCast(Skill.Volley);
        var other=new SkillSystem(new PlayerModel(new PlayerStats()));
        other.TryCast(Skill.Volley);
        Assert.AreEqual(1,skills.Remaining(Skill.Volley));
        Assert.AreEqual(3,other.Remaining(Skill.Volley));
    }
}
