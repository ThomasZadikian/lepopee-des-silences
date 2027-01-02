using FluentAssertions;
using Leds.Catalog.Domain.Items;

namespace Leds.Catalog.UnitTests.Domain.Items;

public sealed class NoOoluthEquipmentTests
{
    [Fact]
    public void PrologueKit_ContainsSixDescribedCommonPiecesIndependentOfForestGift()
    {
        var kit = NoOoluthEquipment.PrologueKit().ToArray();
        kit.Should().HaveCount(6).And.OnlyHaveUniqueItems(d=>d.Slot);
        kit.Should().OnlyContain(d=>d.Rarity=="Common" && d.Owner==null && d.Description!=null && d.Bonuses!=default);
        kit.Select(d=>d.Slot.ToString()).Should().BeEquivalentTo(["Torso","Belt","Legs","Feet","Hand","Ring"]);
        NoOoluthEquipment.ExplorerKit("porteur").Should().NotContain(d=>d.Key.StartsWith("prologue-"));
        Enum.GetValues<ForestShop>().SelectMany(NoOoluthEquipment.Stock).Should().NotContain(d=>d.Key.StartsWith("prologue-"));
    }

    [Theory]
    [InlineData("porteur", "Lanterne", 12, 20)]
    [InlineData("mina", "Ourson", 28, 0)]
    [InlineData("thomas", "Livre", 0, 28)]
    [InlineData("mane", "Sceptre", 0, 26)]
    public void PrologueWeapon_IsPersonalAndWeakerThanTheExplorerGift(
        string hero, string name, int attack, int magicAttack)
    {
        var weapon = NoOoluthEquipment.PrologueWeapon(hero)!;
        weapon.Name.Should().Contain(name);
        weapon.Owner.Should().Be(hero);
        weapon.Slot.Should().Be(ForestSlot.MainWeapon);
        weapon.Rarity.Should().Be("Common");
        weapon.PrologueStarter.Should().BeTrue();
        weapon.Fits("another-hero").Should().BeFalse();
        weapon.Description.Should().NotBeNullOrEmpty();
        weapon.Bonuses.Attack.Should().Be(attack);
        weapon.Bonuses.MagicAttack.Should().Be(magicAttack);
        EquipmentBalanceV3.CoreBudget(weapon.Bonuses).Should().Be(32);
        weapon.Tier.Should().Be(ForestEquipmentTier.Prologue);
        NoOoluthEquipment.Find(weapon.IconKey).Should().BeSameAs(
            NoOoluthEquipment.ExplorerKit(hero).Single(d=>d.Slot==ForestSlot.MainWeapon));
        NoOoluthEquipment.PrologueKit().Should().NotContain(weapon);
        Enum.GetValues<ForestShop>().SelectMany(NoOoluthEquipment.Stock).Should().NotContain(weapon);
    }

    [Fact]
    public void LinedBoots_AreAnArtisanRewardOnly()
    {
        var boots = NoOoluthEquipment.Find(NoOoluthEquipment.LinedBoots)!;
        boots.Slot.Should().Be(ForestSlot.Feet);
        boots.Bonuses.Should().Be(new ForestBonuses(Speed: 23, Defense:8, Evasion: 1));
        boots.Starter.Should().BeFalse();
        Enum.GetValues<ForestShop>().SelectMany(NoOoluthEquipment.Stock).Should().NotContain(boots);
    }

    [Fact]
    public void SeasonedCape_IsTempleRewardAndNeverSold()
    {
        var cape=NoOoluthEquipment.Find(NoOoluthEquipment.SeasonedCape)!;
        cape.Slot.Should().Be(ForestSlot.Cape);
        cape.Bonuses.MagicDefense.Should().Be(20);
        cape.Tier.Should().Be(ForestEquipmentTier.Temple);
        cape.Starter.Should().BeFalse();
        cape.Owner.Should().BeNull();
        Enum.GetValues<ForestShop>().SelectMany(NoOoluthEquipment.Stock).Should().NotContain(cape);
    }

    [Fact]
    public void EmperorTrinket_IsAnUncommonPorteurOnlyQuestReward()
    {
        var item=NoOoluthEquipment.Find(NoOoluthEquipment.EmperorTrinket)!;
        item.Rarity.Should().Be("Uncommon");
        item.Slot.Should().Be(ForestSlot.Relic);
        item.Fits("porteur").Should().BeTrue();
        item.Fits("mina").Should().BeFalse();
        item.Description.Should().NotBeNullOrEmpty();
        item.EffectLabel.Should().Contain("Perce-nuit");
        Enum.GetValues<ForestShop>().SelectMany(NoOoluthEquipment.Stock).Should().NotContain(item);
    }

    [Fact]
    public void Find_ResolvesEveryAuthoredItemByItsExactKey()
    {
        var all = NoOoluthEquipment.All;

        all.Should().NotBeEmpty().And.OnlyHaveUniqueItems(item => item.Key);
        all.Where(item=>item.Key!=NoOoluthEquipment.EmperorTrinket).Should().OnlyContain(item => item.Rarity == "Common");
        NoOoluthEquipment.Find(NoOoluthEquipment.EmperorTrinket)!.Rarity.Should().Be("Uncommon");
        foreach (var item in all)
            NoOoluthEquipment.Find(item.Key).Should().BeSameAs(item);

        NoOoluthEquipment.Find(null).Should().BeNull();
        NoOoluthEquipment.Find("missing-item").Should().BeNull();
        NoOoluthEquipment.Find("STARTER-MINA").Should().BeNull();
    }

    [Theory]
    [InlineData("porteur", 16, 27)]
    [InlineData("mina", 36, 0)]
    [InlineData("thomas", 0, 36)]
    [InlineData("mane", 0, 34)]
    public void ExplorerKit_ContainsOneCommonStarterPerSlotWithTheHeroOwnWeapon(
        string hero, int weaponAttack, int weaponMagicAttack)
    {
        var kit = NoOoluthEquipment.ExplorerKit(hero).ToArray();

        kit.Should().HaveCount(10).And.OnlyHaveUniqueItems(item => item.Slot);
        kit.Select(item => item.Slot).Should().BeEquivalentTo(Enum.GetValues<ForestSlot>().Where(slot=>slot is not ForestSlot.Torso and not ForestSlot.Belt));
        kit.Should().OnlyContain(item => item.Starter && item.Rarity == "Common" && item.Fits(hero));

        var weapon = kit.Should().ContainSingle(item => item.Slot == ForestSlot.MainWeapon).Which;
        weapon.Key.Should().Be($"starter-{hero}");
        weapon.Owner.Should().Be(hero);
        weapon.Bonuses.Attack.Should().Be(weaponAttack);
        weapon.Bonuses.MagicAttack.Should().Be(weaponMagicAttack);
        EquipmentBalanceV3.CoreBudget(weapon.Bonuses).Should().Be(43);
        weapon.Fits("another-hero").Should().BeFalse();

        kit.Where(item => item.Slot != ForestSlot.MainWeapon).Should()
            .OnlyContain(item => item.Owner == null && item.Fits("another-hero"));
    }

    [Fact]
    public void Stock_SeparatesEquipmentByMerchantAndDoesNotSellStarterItems()
    {
        var weapons = NoOoluthEquipment.Stock(ForestShop.Weapons).ToArray();
        var armor = NoOoluthEquipment.Stock(ForestShop.Armor).ToArray();
        var accessories = NoOoluthEquipment.Stock(ForestShop.Accessories).ToArray();

        weapons.Should().NotBeEmpty().And.OnlyContain(item => item.Slot == ForestSlot.MainWeapon);
        armor.Should().NotBeEmpty().And.OnlyContain(item => item.Slot == ForestSlot.Head ||
            item.Slot == ForestSlot.Cape || item.Slot == ForestSlot.Wrist || item.Slot == ForestSlot.Hand ||
            item.Slot == ForestSlot.Legs || item.Slot == ForestSlot.Feet);
        accessories.Should().NotBeEmpty().And.OnlyContain(item => item.Slot == ForestSlot.Neck ||
            item.Slot == ForestSlot.Ring || item.Slot == ForestSlot.Relic);

        weapons.Concat(armor).Concat(accessories).Should()
            .BeEquivalentTo(NoOoluthEquipment.All.Where(item => !item.Starter && !item.PrologueStarter && !item.EncounterOnly));
        NoOoluthEquipment.Stock(ForestShop.Consumables).Should().BeEmpty();
    }

    [Theory]
    [InlineData("porteur", "Lanterne", 21, 34)]
    [InlineData("mina", "Ourson", 46, 0)]
    [InlineData("thomas", "Livre", 0, 46)]
    [InlineData("mane", "Sceptre", 0, 43)]
    public void MerchantWeapon_IsAnUpgradeOnlyForTheIntendedHero(
        string hero, string nameFragment, int weaponAttack, int weaponMagicAttack)
    {
        var weapon = NoOoluthEquipment.Stock(ForestShop.Weapons)
            .Should().ContainSingle(item => item.Key == $"shop-{hero}").Which;

        weapon.Key.Should().Be($"shop-{hero}");
        weapon.Name.Should().Contain(nameFragment);
        weapon.Owner.Should().Be(hero);
        weapon.Bonuses.Attack.Should().Be(weaponAttack);
        weapon.Bonuses.MagicAttack.Should().Be(weaponMagicAttack);
        EquipmentBalanceV3.CoreBudget(weapon.Bonuses).Should().Be(55);
        weapon.Fits(hero).Should().BeTrue();
        weapon.Fits("another-hero").Should().BeFalse();
    }

    [Theory]
    [InlineData("porteur")]
    [InlineData("mina")]
    [InlineData("thomas")]
    [InlineData("mane")]
    public void AcquisitionPalierAndRarityAreIndependent(string hero)
    {
        var starter=NoOoluthEquipment.PrologueKit().Append(NoOoluthEquipment.PrologueWeapon(hero)!).Aggregate(new ForestBonuses(),(b,d)=>b+d.Bonuses);
        EquipmentBalanceV3.CoreBudget(starter).Should().Be(152);
        starter.Pv.Should().Be(100);starter.Pm.Should().Be(45);
        var arrival=NoOoluthEquipment.Find("starter-"+hero)!;
        var market=NoOoluthEquipment.Find("shop-"+hero)!;
        arrival.Rarity.Should().Be("Common");market.Rarity.Should().Be("Common");
        arrival.Tier.Should().Be(ForestEquipmentTier.JungleArrival);market.Tier.Should().Be(ForestEquipmentTier.JungleMarket);
        EquipmentBalanceV3.CoreBudget(arrival.Bonuses).Should().BeGreaterThan(32);
        EquipmentBalanceV3.CoreBudget(market.Bonuses).Should().BeGreaterThan(EquipmentBalanceV3.CoreBudget(arrival.Bonuses));
        NoOoluthEquipment.LegacyBonuses("prologue-torso").Should().Be(new ForestBonuses(Defense:1));
    }

    [Fact]
    public void ForestBonuses_AddsEachStatIndependentlyAndZeroIsNeutral()
    {
        var first = new ForestBonuses(1, 2, 3, 4, 5, 6, 7, 8, 9, 10);
        var second = new ForestBonuses(10, -2, 30, -4, 50, -6, 70, -8, 90, -10);
        var expected = new ForestBonuses(11, 0, 33, 0, 55, 0, 77, 0, 99, 0);

        (first + second).Should().Be(expected);
        (second + first).Should().Be(expected);
        (first + new ForestBonuses()).Should().Be(first);
    }

    [Fact]
    public void ForestBonuses_LabelOmitsZerosAndPreservesAllStatNamesAndSigns()
    {
        new ForestBonuses().Label.Should().BeEmpty();
        new ForestBonuses(Attack: 2, Pm: -1).Label.Should().Be("-1 PM · +2 att. phys.");
        new ForestBonuses(1, 2, 3, 4, 5, 6, 7, 8, 9, 10).Label.Should().Be(
            "+1 PV · +2 PM · +3 att. phys. · +4 déf. phys. · +5 att. mag. · +6 déf. mag. · " +
            "+7 vitesse · +8 focus · +9 garde · +10 esquive");
    }
    [Fact]
    public void ExplorationEnduranceBonusCombinesWithoutChangingCombatStats()
    {
        var bonus=new ForestBonuses(Attack:5,Endurance:20)+new ForestBonuses(Endurance:10);
        bonus.Endurance.Should().Be(30);
        bonus.Attack.Should().Be(5);
        bonus.Label.Should().Contain("+30 endurance");
    }
}
