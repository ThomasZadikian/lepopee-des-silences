using Leds.GameEngine.Domain.Common;
using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Players;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Application.Runs.ChangeRunEquipment;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Results;
using Moq;

namespace Leds.GameEngine.UnitTests.Runs.ChangeRunEquipment;

public sealed class ChangeRunEquipmentCommandHandlerTests
{
    [Fact]
    public async Task PalaceUpgradeSpendsOneShardInPlaceRecalculatesAndRejectsStaleOrMaxTier()
    {
        const string key = "item.palace-starter.casque";
        const string materialKey = "item.palace-forge-shard";
        var fixture = new Fixture();
        var origin = new RunItemOrigin(RunItemOriginKind.Starter, "Hall du Palais");
        var helm = fixture.Give(key, "Head", [new("StatBonus", "Defense", 1, null, null)], origin: origin);
        await fixture.Apply(fixture.Hero, "Head", helm.Id.Value);
        fixture.Run.Defense.Should().Be(7);

        var missing = () => fixture.Apply(fixture.Hero, "Head", helm.Id.Value, key);
        await missing.Should().ThrowAsync<ConflictException>().WithMessage("*manque un éclat*");
        var shard = RunItem.Create(materialKey, "Éclat", "", RunItemType.Consumable, RunItemRarity.Common,
            5, RunItemEffectType.None, 0, isUsableOutsideCombat: false);
        fixture.Run.AddRunItem(shard);
        Action attemptUse = () => fixture.Run.UseItem(shard.Id);
        attemptUse.Should().Throw<DomainException>();
        var nextTiers = new[] { ("uncommon", "Uncommon", 3), ("rare", "Rare", 6),
            ("epic", "Epic", 10), ("legendary", "Legendary", 15) };
        var current = key;
        foreach (var (suffix, rarity, bonus) in nextTiers)
        {
            var next = key + "." + suffix;
            fixture.SetDefinition(fixture.Define(next, "Head", [new("StatBonus", "Defense", bonus, null, null)])
                with { FlavorTag = "HallStarter", Rarity = rarity });
            await fixture.Apply(fixture.Hero, "Head", helm.Id.Value, current);
            fixture.Run.Defense.Should().Be(6 + bonus);
            fixture.Hero.EquipmentLoadout.Should().ContainSingle(entry => entry.ItemDefinitionKey == next
                && entry.RunItemId == helm.Id.Value && entry.Origin == origin);
            var stale = () => fixture.Apply(fixture.Hero, "Head", helm.Id.Value, current);
            await stale.Should().ThrowAsync<ConflictException>().WithMessage("*a changé*");
            current = next;
        }
        var capped = () => fixture.Apply(fixture.Hero, "Head", helm.Id.Value, current);
        await capped.Should().ThrowAsync<ConflictException>().WithMessage("*chromatique*");

        shard.Quantity.Should().Be(1);
        var reloaded = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(fixture.Run));
        reloaded.RunItems.Should().ContainSingle(item => item.Id == shard.Id && item.Quantity == 1);
        reloaded.OwnedRunItems.Should().ContainSingle(item => item.Id == helm.Id
            && item.Rarity == RunItemRarity.Legendary && item.Origin == origin);
    }

    [Fact]
    public async Task ChromaticRefinementSpendsItsOwnShardAndKeepsOneSecondaryStatAfterReload()
    {
        const string family = "item.palace-starter.casque";
        const string legendary = family + ".legendary";
        var fixture = new Fixture();
        var origin = new RunItemOrigin(RunItemOriginKind.Starter, "Hall du Palais");
        CatalogItemEquipmentEffect[] primary = [new("StatBonus", "Defense", 15, null, null)];
        var helm = fixture.Give(legendary, "Head", primary, origin: origin, rarity: RunItemRarity.Legendary);
        fixture.SetDefinition(fixture.Define(legendary, "Head", primary)
            with { FlavorTag = "HallStarter", Rarity = "Legendary" });
        await fixture.Apply(fixture.Hero, "Head", helm.Id.Value);
        fixture.Run.Defense.Should().Be(21);
        var attack = fixture.Hero.StatBlock.AttackPower;
        var magicAttack = fixture.Hero.StatBlock.MagicAttack;
        var magicDefense = fixture.Hero.StatBlock.MagicDefense;

        foreach (var stat in new[] { "AttackPower", "MagicAttack", "MagicDefense" })
        {
            var key = family + ".chromatic." + stat.ToLowerInvariant();
            fixture.SetDefinition(fixture.Define(key, "Head", [.. primary, new("StatBonus", stat, 5, null, null)])
                with { FlavorTag = "HallStarter", Rarity = "Chromatic" });
        }

        var forge = RunItem.Create(RunItem.PalaceForgeShardKey, "Forge", "", RunItemType.Consumable, RunItemRarity.Common,
            1, RunItemEffectType.None, 0, isUsableOutsideCombat: false);
        fixture.Run.AddRunItem(forge);
        var missing = () => fixture.Apply(fixture.Hero, "Head", helm.Id.Value, legendary);
        await missing.Should().ThrowAsync<ConflictException>().WithMessage("*manque un éclat chromatique*");

        var shard = RunItem.Create("item.palace-chromatic-shard", "Éclat chromatique", "", RunItemType.Consumable,
            RunItemRarity.Legendary, 2, RunItemEffectType.None, 0, isUsableOutsideCombat: false);
        fixture.Run.AddRunItem(shard);
        await fixture.Apply(fixture.Hero, "Head", helm.Id.Value, legendary);
        var upgraded = fixture.Run.OwnedRunItems.Single(item => item.Id == helm.Id);
        upgraded.Rarity.ToString().Should().Be("Chromatic");
        upgraded.Origin.Should().Be(origin);
        upgraded.DefinitionKey.Should().StartWith(family + ".chromatic.");
        fixture.Run.Defense.Should().Be(21);
        new[] { fixture.Hero.StatBlock.AttackPower - attack, fixture.Hero.StatBlock.MagicAttack - magicAttack,
            fixture.Hero.StatBlock.MagicDefense - magicDefense }.Order().Should().Equal(0, 0, 5);
        forge.Quantity.Should().Be(1);
        shard.Quantity.Should().Be(1);
        await missing.Should().ThrowAsync<ConflictException>().WithMessage("*a changé*");
        var capped = () => fixture.Apply(fixture.Hero, "Head", helm.Id.Value, upgraded.DefinitionKey);
        await capped.Should().ThrowAsync<ConflictException>().WithMessage("*déjà chromatique*");
        shard.Quantity.Should().Be(1);

        var reloaded = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(fixture.Run));
        reloaded.OwnedRunItems.Should().ContainSingle(item => item.Id == helm.Id
            && item.DefinitionKey == upgraded.DefinitionKey && item.Rarity.ToString() == "Chromatic");
        reloaded.PlayerSnapshot!.Characters.First().EquipmentLoadout.Should()
            .ContainSingle(entry => entry.ItemDefinitionKey == upgraded.DefinitionKey && entry.Origin == origin);
    }

    [Fact]
    public async Task StartingGuardBootsTransferThroughTheBagWithoutDuplicatingTheBonusOrOrigin()
    {
        var fixture = new Fixture();
        var origin = new RunItemOrigin(RunItemOriginKind.Starter, "Hall du Palais");
        var boots = fixture.Give("item.palace-starter.pied", "Feet",
            [new("StatBonus", "StartingGuard", 1, null, null)], origin: origin);

        await fixture.Apply(fixture.Hero, "Feet", boots.Id.Value);
        fixture.Hero.StatBlock.StartingGuard.Should().Be(1);
        fixture.Run.RunItems.Should().BeEmpty();

        await fixture.Apply(fixture.Hero, "Feet", null);
        fixture.Hero.StatBlock.StartingGuard.Should().Be(0);
        fixture.Run.RunItems.Should().ContainSingle(item => item.Id == boots.Id && item.Origin == origin);

        await fixture.Apply(fixture.Companion, "Feet", boots.Id.Value);
        fixture.Companion.StatBlock.StartingGuard.Should().Be(1);
        fixture.Companion.EquipmentLoadout.Should().ContainSingle(entry => entry.RunItemId == boots.Id.Value
            && entry.Origin == origin);
        fixture.Run.OwnedRunItems.Should().ContainSingle();
    }

    [Fact]
    public async Task GearOnRunOnlyCompanionChangesStatsAndSurvivesPersistenceWithoutDuplicatingItem()
    {
        var fixture = new Fixture();
        var gantelet = fixture.Give("item.gantelet-trempe", "Hand",
            [new("StatBonusPercent", "AttackPower", 10, null, null)]);
        fixture.Companion.UpdateCurrentResources(23, 4);

        await fixture.Apply(fixture.Companion, "Hand", gantelet.Id.Value);
        fixture.Companion.StatBlock.AttackPower.Should().Be(22);
        fixture.Companion.CurrentVitality.Should().Be(23);
        fixture.Companion.CurrentMana.Should().Be(4);
        fixture.Run.RunItems.Should().NotContain(gantelet);
        fixture.Run.OwnedRunItems.Should().ContainSingle(item => item.Id == gantelet.Id);

        var reloaded = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(fixture.Run));
        fixture.Repository.Setup(repo => repo.GetByIdAsync(fixture.Run.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(reloaded);
        var reloadedCompanion = reloaded.PlayerSnapshot!.Characters.Last();
        reloadedCompanion.EquipmentLoadout.Should().ContainSingle(item => item.RunItemId == gantelet.Id.Value);
        await fixture.Apply(reloadedCompanion, "Hand", null);
        reloadedCompanion.StatBlock.AttackPower.Should().Be(20);
        reloadedCompanion.CurrentVitality.Should().Be(23);
        reloadedCompanion.CurrentMana.Should().Be(4);
        reloaded.RunItems.Should().ContainSingle(item => item.Id == gantelet.Id);
    }

    [Fact]
    public async Task EquipIsOwnerProtectedAndRejectsBadPositionOrAnItemAlreadyWornByAnotherMember()
    {
        var fixture = new Fixture();
        var glove = fixture.Give("item.glove", "Hand");

        var wrongOwner = () => fixture.Handler.Handle(
            new(fixture.Run.Id.Value, fixture.Companion.CharacterId, "Hand", glove.Id.Value, Guid.NewGuid()), default);
        await wrongOwner.Should().ThrowAsync<NotFoundException>();

        var badPosition = () => fixture.Apply(fixture.Companion, "Head", glove.Id.Value);
        await badPosition.Should().ThrowAsync<ConflictException>().WithMessage("*compatible*");

        await fixture.Apply(fixture.Companion, "Hand", glove.Id.Value);

        var duplicate = () => fixture.Apply(fixture.Hero, "Hand", glove.Id.Value);
        await duplicate.Should().ThrowAsync<ConflictException>().WithMessage("*besace*");
        fixture.Companion.EquipmentLoadout.Should().ContainSingle(item => item.RunItemId == glove.Id.Value);
        fixture.Repository.Verify(repo => repo.UpdateAsync(fixture.Run, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ReplacementAndUnequipRestoreProfileWeaponAndKeepTheNewWeaponInRun()
    {
        var fixture = new Fixture();
        var original = new RunEquipmentAssignment(Guid.NewGuid(), Guid.NewGuid(), "item.original", "MainWeapon");
        var oldWeapon = fixture.Define("item.original", "MainWeapon") with
            { Category = "Weapon", BasicAttackPower = 12 };
        fixture.SetDefinition(oldWeapon);
        fixture.Hero.ReplaceEquipmentLoadout([original]);
        fixture.Hero.ReplaceEquippedItemKeys([original.ItemDefinitionKey]);

        var sword = fixture.Give("item.new", "MainWeapon", [new("StatBonus", "AttackPower", 3, null, null)], "Weapon", 17);
        await fixture.Apply(fixture.Hero, "MainWeapon", sword.Id.Value);
        fixture.Hero.Skills.Should().ContainSingle(skill => skill.BasePower == 17);
        fixture.Run.PlayerState.Skills.Should().ContainSingle(skill => skill.BasePower == 17);
        fixture.Run.Attack.Should().Be(23);

        await fixture.Apply(fixture.Hero, "MainWeapon", null);
        fixture.Hero.EquipmentLoadout.Should().ContainSingle(item => item == original);
        fixture.Run.PlayerState.Skills.Should().ContainSingle(skill => skill.BasePower == 12);
        fixture.Run.Attack.Should().Be(20);
        fixture.Run.OwnedRunItems.Should().ContainSingle(item => item.Id == sword.Id);
    }

    [Fact]
    public async Task LearnedSkillOverlappingEquipmentGrantRemainsAfterLaterMutations()
    {
        var fixture = new Fixture();
        var learned = RunCharacterSkillSnapshot.Create("skill.learned", "Sort appris", "Damage", "SingleEnemy", "Damage",
            emotionalRegister: "Neutral");
        fixture.Hero.ReplaceSkills([.. fixture.Hero.Skills, learned]);
        fixture.ProfileSkillKeys.Add(new(learned.SkillDefinitionKey, "", "", "", "", 0, 0, 0));
        var glove = fixture.Give("item.glove", "Hand", [new("GrantSkill", null, null, "skill.learned", null)]);
        var crown = fixture.Give("item.crown", "Head");

        await fixture.Apply(fixture.Hero, "Hand", glove.Id.Value);
        await fixture.Apply(fixture.Hero, "Head", crown.Id.Value);
        await fixture.Apply(fixture.Hero, "Hand", null);
        fixture.Hero.Skills.Should().ContainSingle(s => s.SkillDefinitionKey == learned.SkillDefinitionKey && s.TemporarySlot == "Permanent");
    }

    private sealed class Fixture
    {
        public Run Run { get; } = TestGameEngineFactory.CreateRun();
        public RunCharacterSnapshot Hero { get; }
        public RunCharacterSnapshot Companion { get; }
        public Mock<IRunRepository> Repository { get; } = new();
        public List<PlayerRunSnapshotCharacterSkill> ProfileSkillKeys { get; } = [];
        private Mock<ICatalogContentGateway> Catalog { get; } = new();
        public ChangeRunEquipmentCommandHandler Handler { get; }

        public Fixture()
        {
            Hero = CreateMember("Le Porteur");
            Companion = CreateMember("Mina");
            Run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(Run.PlayerId, "Joueur", [Hero, Companion], DateTimeOffset.UtcNow));
            Repository.Setup(repo => repo.GetByIdAsync(Run.Id, It.IsAny<CancellationToken>())).ReturnsAsync(Run);
            var profile = new Mock<IPlayerRunSnapshotGateway>();
            profile.Setup(g => g.GetRunSnapshotAsync(Run.PlayerId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new PlayerRunSnapshot(Run.PlayerId, "Joueur",
                    [new(Hero.CharacterId, Hero.DefinitionKey, Hero.DisplayName,
                        new(100, 20, 6, 0, 10, 10, 0, 10, 0), ProfileSkillKeys)]));
            Catalog.Setup(c => c.GetSkillDefinitionByKeyAsync("skill.basic.strike", It.IsAny<CancellationToken>()))
                .ReturnsAsync(new CatalogSkillDefinition("skill.basic.strike", "Attaque", "", "Damage", "SingleEnemy",
                    "Damage", 0, 0, 10, [], "Neutral"));
            Handler = new(Repository.Object, profile.Object, new(Catalog.Object), new(),
                Mock.Of<IPlayerProfileGateway>(), Catalog.Object);
        }

        public Task<ChangeRunEquipmentResponse> Apply(RunCharacterSnapshot member, string slot, Guid? item, string? upgradeFrom = null) =>
            Handler.Handle(new(Run.Id.Value, member.CharacterId, slot, item, Run.PlayerId, upgradeFrom), default);

        public CatalogItemDefinitionSnapshot Define(string key, string slot,
            IReadOnlyCollection<CatalogItemEquipmentEffect>? effects = null) =>
            new(key, "1", key, "", null, "Equipment", "Accessory", "Common", "Equip", "RunOnly", "None", 1,
                false, false, EquipmentEffects: effects, AllowedSlots: [slot]);

        public void SetDefinition(CatalogItemDefinitionSnapshot item) =>
            Catalog.Setup(c => c.GetItemDefinitionByKeyAsync(item.Key, It.IsAny<CancellationToken>()))
                .ReturnsAsync(Result<CatalogItemDefinitionSnapshot>.Success(item));

        public RunItem Give(string key, string slot, IReadOnlyCollection<CatalogItemEquipmentEffect>? effects = null,
            string category = "Equipment", int? basicPower = null, RunItemOrigin? origin = null,
            RunItemRarity rarity = RunItemRarity.Common)
        {
            SetDefinition(Define(key, slot, effects) with { Category = category, BasicAttackPower = basicPower });
            var item = RunItem.Create(key, key, key, RunItemType.Equipment, rarity, 1, RunItemEffectType.None, 0, category: category);
            Run.AddRunItem(item, origin);
            return item;
        }

        private static RunCharacterSnapshot CreateMember(string name) =>
            RunCharacterSnapshot.Create(Guid.NewGuid(), "character.test", name,
                RunCharacterStatSnapshot.Create(100, 20, 6, 0, 10, 10, 0, 10, 0),
                [RunCharacterSkillSnapshot.Create("skill.basic.strike", "Attaque", "Damage", "SingleEnemy", "Damage",
                    0, 0, 10, emotionalRegister: "Neutral")], emotionalRegisterCode: "Neutral");
    }
}
