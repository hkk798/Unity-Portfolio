using System.Linq;
using NUnit.Framework;
using Game.System;
using Game.Model;

public class ShopAndOfferTests
{
    PlayerModel player;
    EquipmentSystem shop;
    AugmentSystem augments;

    [SetUp]
    public void Setup()
    {
        player=new PlayerModel(new PlayerStats());
        var items=Enumerable.Range(0,7).Select(index=>new EquipmentCatalog.Item
        {
            price=35,bonus=new StatBonus(StatType.Attack,index+1)
        }).ToArray();
        shop=new EquipmentSystem(player,items);
        var deck=Enumerable.Range(0,8).Select(i=>new AugmentData(i.ToString(),"","",AugmentRarity.Gold)).ToArray();
        augments=new AugmentSystem(player,deck);
    }

    [Test]
    public void NoOverdraftOrDuplicates()
    {
        player.AddGold(34);
        Assert.IsFalse(shop.Buy(0));
        Assert.AreEqual(34,player.Gold);
        player.AddGold(100);
        Assert.IsTrue(shop.Buy(0));
        Assert.IsFalse(shop.Buy(0));
        Assert.AreEqual(99,player.Gold);
        Assert.AreEqual(11,player.Stats.Get(StatType.Attack));
    }

    [Test]
    public void SellRemovesOnlyOneModifierAndReturnsWholeCoins()
    {
        player.Stats.AddModifier(new StatModifier(StatType.Attack,1));
        player.AddGold(35);
        shop.Buy(0);
        Assert.AreEqual(12,player.Stats.Get(StatType.Attack));
        Assert.IsTrue(shop.Sell(0));
        Assert.IsFalse(shop.Sell(0));
        Assert.AreEqual(24,player.Gold);
        Assert.AreEqual(11,player.Stats.Get(StatType.Attack));
    }

    [Test]
    public void FullInventoryAndSlotReuse()
    {
        player.AddGold(500);
        for(int i=0;i<6;i++) Assert.IsTrue(shop.Buy(i));
        Assert.IsFalse(shop.Buy(6));
        Assert.AreEqual(290,player.Gold);
        Assert.IsTrue(shop.Sell(3));
        Assert.IsTrue(shop.Buy(6));
        Assert.AreEqual(6,shop[3]);
    }

    [Test]
    public void CannotPurchaseInsideGoldNotification()
    {
        player.AddGold(300);
        bool bought=true;
        player.OnGoldChanged+=()=>bought=shop.Buy(2);
        shop.Buy(0);
        Assert.IsFalse(bought);
        Assert.AreEqual(265,player.Gold);
    }

    [Test]
    public void RefreshIsLocalAndNeverRepeatsAnOffer()
    {
        var offer=new AugmentOffer(augments,3);
        var original=new[]{offer[0],offer[1],offer[2]};
        Assert.IsTrue(offer.Refresh(1));
        Assert.IsFalse(offer.Refresh(1));
        Assert.AreSame(original[0],offer[0]);
        Assert.AreSame(original[2],offer[2]);
        Assert.IsTrue(offer.Refresh(0));
        Assert.IsTrue(offer.Refresh(2));
        Assert.AreEqual(6,original.Concat(new[]{offer[0],offer[1],offer[2]}).Select(a=>a.Id).Distinct().Count());
        Assert.AreEqual(0,augments.TakenCount);
    }

    [Test]
    public void SelectionClosesOfferAndNextLevelExcludesThePick()
    {
        var first=new AugmentOffer(augments,3);
        first.Refresh(0);
        Assert.IsTrue(first.Pick(0));
        Assert.IsFalse(first.Pick(1));
        Assert.IsFalse(first.Refresh(2));
        var next=new AugmentOffer(augments,3);
        Assert.IsTrue(next.CanRefresh(0));
        for(int i=0;i<3;i++)
        {
            Assert.AreNotEqual(first[0].Id,next[i].Id);
            Assert.IsTrue(next.Refresh(i));
            Assert.AreNotEqual(first[0].Id,next[i].Id);
        }
    }

    [Test]
    public void DuplicateIdAndExhaustion()
    {
        var item=new AugmentData("A","","",AugmentRarity.Silver);
        var system=new AugmentSystem(player,new[]{item,item});
        var offer=new AugmentOffer(system,3);
        Assert.AreEqual(1,offer.Count);
        Assert.IsFalse(offer.Refresh(0));
        Assert.IsTrue(offer.Pick(0));
        Assert.AreEqual(0,new AugmentOffer(system,3).Count);
    }
}
