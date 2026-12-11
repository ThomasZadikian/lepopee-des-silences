using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.EncounterComposition;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Infrastructure.Combats.EncounterDrafts;

public sealed class CombatEncounterDraftGenerator : ICombatEncounterDraftGenerator, IHallEncounterPreviewProvider
{
    // BALANCE KNOB — stat bonus applied ONLY to the Elite/Rare "preferred" enemy pick
    // (EncounterCompositionResult.PreferredEnemyKey), multiplicatively on top of the base
    // per-tier DifficultyMultiplier every enemy already gets. An Elite's escort (if any) —
    // always a strictly weaker enemy, see EncounterCompositionPolicy.SelectEliteEnemies —
    // never receives this bonus, only the preferred pick does.
    private const double EliteStatMultiplier = 1.5;
    private const double RareStatMultiplier = 1.25;

    // BALANCE KNOB — diversifier la composition des combats (plan d'intégration Claude Design,
    // Chantier 6) : à effectif égal augmenté (voir EncounterCompositionPolicy), chaque ennemi
    // individuel est affaibli en proportion, pour que « plus d'ennemis » ne se traduise pas en
    // « combat plus dur » mais en « combat plus varié ». Solo (le cas le plus fréquent — la
    // plupart des combats à faible risque, tout Elite/Rare/Boss) n'est jamais affecté : le
    // multiplicateur ne s'active qu'à partir de deux ennemis engagés ensemble.
    private static readonly IReadOnlyDictionary<int, double> GroupSizeStatMultiplierByCount =
        new Dictionary<int, double>
        {
            [1] = 1.00,
            [2] = 0.92,
            [3] = 0.85,
            [4] = 0.78,
            [5] = 0.72,
            [6] = 0.67,
            [7] = 0.62,
        };

    private readonly ICatalogContentGateway _catalogContentGateway;
    private readonly IEncounterCompositionPolicy _compositionPolicy;
    private readonly ICombatRiskProfileResolver _riskProfileResolver;
    private readonly CampaignEnemyProfiles? _campaignProfiles;

    public CombatEncounterDraftGenerator(
        ICatalogContentGateway catalogContentGateway,
        IEncounterCompositionPolicy compositionPolicy,
        ICombatRiskProfileResolver riskProfileResolver,
        CampaignEnemyProfiles? campaignProfiles = null)
    {
        _catalogContentGateway = catalogContentGateway;
        _compositionPolicy = compositionPolicy;
        _riskProfileResolver = riskProfileResolver;
        _campaignProfiles = campaignProfiles;
    }

    public async Task<CombatEncounterDraft> GenerateAsync(
        CombatEncounterDraftContext context,
        CancellationToken cancellationToken = default)
    {
        // For Infinite Way we need the actual room's residents even when the
        // legacy scaffold or selected risk would hide them from the compatible endpoint.
        var infiniteWayRoll = context.InfiniteWayEncounterSeed is { } seed
            ? new InfiniteWayEncounterRoll(seed, context.RunId, context.NodeId)
            : null;
        var encounterType = infiniteWayRoll is not null && context.EncounterType is "Rare" or "Elite"
            ? "Combat" : context.EncounterType;
        var encounterRisk = infiniteWayRoll is not null ? (int)RiskTier.Unrated : context.RiskLevel;
        // Unrated boss encounters still use the authored boss pool. The legacy catalogue
        // endpoint filters that pool with a category-specific lookup value, not node risk.
        var selectionLevel = encounterRisk == (int)RiskTier.Unrated && infiniteWayRoll is null
            ? (int)RiskTier.Fatal : encounterRisk;
        var availableEnemies = infiniteWayRoll is not null
            ? await _catalogContentGateway.ListActiveEnemyDefinitionsAsync(cancellationToken)
            : await _catalogContentGateway.ListCompatibleEnemyDefinitionsAsync(
                context.RoomType, selectionLevel, cancellationToken);

        var compositionResult = Compose(context, availableEnemies, selectionLevel, encounterType, infiniteWayRoll);

        var selected = compositionResult.SelectedEnemies;
        var butlerBuild = infiniteWayRoll is not null
            && selected.FirstOrDefault() is { Key: TacticalCombat.ButlerKey } butler
                ? _campaignProfiles?.Select(butler.Key, butler.SkillKeys, encounterRisk, infiniteWayRoll.Seed,
                    context.RunId, context.NodeId, 0, context.HeroLevel)
                : null;
        var roomRarities = infiniteWayRoll is null ? null : ResolveRarities(infiniteWayRoll.Seed, context, selected);

        var skillKeys = selected
            .SelectMany(e => e.SkillKeys)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var skillDefinitions = await _catalogContentGateway
            .ListSkillDefinitionsByKeysAsync(skillKeys, cancellationToken);

        var skillLookup = skillDefinitions
            .ToDictionary(s => s.Key, StringComparer.OrdinalIgnoreCase);

        var missingKeys = skillKeys
            .Where(k => !skillLookup.ContainsKey(k))
            .ToArray();

        if (missingKeys.Length > 0)
        {
            throw new InvalidOperationException(
                $"Missing skill definitions for keys: {string.Join(", ", missingKeys)}");
        }

        var groupSizeMultiplier = GroupSizeStatMultiplierByCount.GetValueOrDefault(
            Math.Clamp(selected.Count, 1, 7), 0.62);

        var enemies = selected
            .Select((e, index) =>
            {
                // Only the Elite/Rare "preferred" pick gets a stat bonus — never its escort.
                var preferredBonus = infiniteWayRoll is null && e.Key == compositionResult.PreferredEnemyKey
                    ? encounterType switch
                    {
                        "Elite" => EliteStatMultiplier,
                        "Rare" => RareStatMultiplier,
                        _ => 1.0,
                    }
                    : 1.0;

                // Reconstructed canonical keys may still exist in old catalogues with
                // incompatible skills. Only the published definitions opt into these recipes.
                var hasAuthoredKit = e.Key switch
                {
                    TacticalCombat.WatcherKey => e.Tags.Contains("unique-escort", StringComparer.OrdinalIgnoreCase),
                    TacticalCombat.PlateauDefinition or TacticalCombat.SentinelSourceKey =>
                        e.Tags.Contains("hall-campaign", StringComparer.OrdinalIgnoreCase),
                    _ => true,
                };
                var build = index == 0 && butlerBuild is not null ? butlerBuild
                    : infiniteWayRoll is null || !hasAuthoredKit ? null : _campaignProfiles?.Select(
                    e.Key, e.SkillKeys, encounterRisk, infiniteWayRoll.Seed, context.RunId, context.NodeId, index,
                    context.HeroLevel, butlerBuild is null ? null : butlerBuild.Talents.Progression.Level - 2);
                var statMultiplier = build is null ? preferredBonus * groupSizeMultiplier : 1.0;
                var activeSkillKeys = build?.SkillKeys ?? e.SkillKeys;

                return new CombatEncounterDraftEnemy(
                    EnemyKey: e.Key,
                    DisplayName: e.DisplayName,
                    Description: e.Description,
                    Archetype: e.Archetype,
                    BaseDifficulty: e.BaseDifficulty,
                    MinRiskLevel: e.MinRiskLevel,
                    MaxRiskLevel: e.MaxRiskLevel,
                    Tags: e.Tags,
                    SkillKeys: activeSkillKeys,
                    AttackPower: ScaleStat(e.AttackPower, statMultiplier),
                    Defense: ScaleStat(e.Defense, statMultiplier),
                    Speed: e.Speed,
                    Focus: e.Focus,
                    MagicAttack: ScaleStat(e.MagicAttack, statMultiplier),
                    MagicDefense: ScaleStat(e.MagicDefense, statMultiplier),
                    Mana: e.Mana,
                    Movement: e.Movement,
                    Rarity: roomRarities?[index] ?? e.Rarity,
                    EmotionalRegister: EmotionalTypeCode.NormalizeRequired(
                        e.Registre,
                        $"Enemy '{e.Key}' Registre"),
                    CampaignBuild: build,
                    Skills: activeSkillKeys
                        .Select(sk => skillLookup.GetValueOrDefault(sk))
                        .Where(s => s is not null)
                        .Select(s => new CombatEncounterDraftSkill(
                            Key: s!.Key,
                            DisplayName: s.DisplayName,
                            Description: s.Description,
                            SkillType: s.SkillType,
                            TargetingType: s.TargetingType,
                            EffectType: s.EffectType,
                            ManaCost: s.ManaCost,
                            ChargeCost: s.ChargeCost,
                            BasePower: s.BasePower,
                            Tags: s.Tags,
                            Category: s.Category,
                            BasePowerIsPercentOfMaxVitality: s.BasePowerIsPercentOfMaxVitality,
                            TacticalRange: s.TacticalRange,
                            TacticalAreaShape: s.TacticalAreaShape,
                            RequiresLineOfSight: s.RequiresLineOfSight,
                            Cooldown: s.Cooldown,
                            IsUltimate: s.IsUltimate,
                            EmotionalRegister: s.EmotionalRegister))
                        .ToArray());
            })
            .ToArray();

        if (context.PartyAllies is not { Count: > 0 })
        {
            throw new InvalidOperationException(
                "Combat draft context must contain the run's snapshotted party.");
        }

        var allies = context.PartyAllies.ToArray();

        var riskProfile = _riskProfileResolver.Resolve(
            Enum.Parse<Leds.GameEngine.Domain.Nodes.NodeEventType>(encounterType),
            encounterRisk);

        var draft = new CombatEncounterDraft(
            RunId: context.RunId,
            RoomId: context.RoomId,
            NodeId: context.NodeId,
            RoomType: context.RoomType,
            RoomIndex: context.RoomIndex,
            RiskLevel: encounterRisk,
            EncounterType: encounterType,
            Enemies: enemies,
            Allies: allies,
            DifficultyMultiplier: riskProfile.DifficultyMultiplier,
            RoomKey: context.RoomKey,
            CompletedRooms: context.CompletedRooms);

        CombatEncounterDraftValidator.Validate(draft);
        return draft;
    }

    public async Task<IReadOnlyCollection<HallEncounterPreview>> GetPreviewsAsync(Run run,
        CancellationToken cancellationToken)
    {
        var room = run.CurrentRoom;
        if (run.Mode != RunMode.Normal || !room.IsEntranceHall) return [];
        var available = await _catalogContentGateway.ListActiveEnemyDefinitionsAsync(cancellationToken);
        if (available.Count == 0) return [];
        var result = new List<HallEncounterPreview>();
        foreach (var node in room.Nodes.Where(node => CampaignCombatEvent.Normalize(node.EventType) == NodeEventType.Combat))
        {
            var context = new CombatEncounterDraftContext(run.Id.Value, room.Id.Value, node.Id.Value,
                room.RoomType.ToString(), room.Depth, (int)RiskTier.Unrated, nameof(NodeEventType.Combat), 1,
                NodeDepth: node.Row, ActivePalaceLaws: run.ActivePalaceLaws, PalaceRoomState: room.PalaceState,
                RoomKey: room.CatalogBinding?.Key, InfiniteWayEncounterSeed: run.Seed,
                IsHallButlerEncounter: HallEncounterPlacement.IsButlerRow(run, room, node.Row));
            var selected = Compose(context, available, context.RiskLevel, context.EncounterType,
                new InfiniteWayEncounterRoll(run.Seed, context.RunId, context.NodeId)).SelectedEnemies;
            var rarities = ResolveRarities(run.Seed, context, selected);
            // Equal rarities follow the real formation order, not a second roll.
            var index = Enumerable.Range(0, selected.Count).MaxBy(slot => CampaignRoomRarity.Priority(rarities[slot]));
            var leader = selected.ElementAt(index);
            result.Add(new(node.Id.Value, leader.Key, leader.DisplayName, rarities[index]));
        }
        return result;
    }

    private EncounterCompositionResult Compose(CombatEncounterDraftContext context,
        IReadOnlyCollection<CatalogEnemyDefinition> available, int selectionLevel, string encounterType,
        InfiniteWayEncounterRoll? roll) => _compositionPolicy.Compose(new(
            RoomType: context.RoomType, RoomIndex: context.RoomIndex, RiskLevel: selectionLevel,
            EncounterType: encounterType, AvailableEnemies: available, NodeDepth: context.NodeDepth,
            ActivePalaceLaws: context.ActivePalaceLaws, PalaceRoomState: context.PalaceRoomState,
            RoomClimate: context.RoomClimate, RoomKey: context.RoomKey, InfiniteWayRoll: roll,
            IsHallButlerEncounter: context.IsHallButlerEncounter));

    private static string[] ResolveRarities(string seed, CombatEncounterDraftContext context,
        IReadOnlyCollection<CatalogEnemyDefinition> selected) =>
        selected.FirstOrDefault()?.Key == TacticalCombat.ButlerKey
            ? selected.Select(enemy => enemy.Key == TacticalCombat.ButlerKey ? "Rare" : "Common").ToArray()
            : CampaignRoomRarity.Assign(seed, context.RunId, context.NodeId, selected.Count);

    private static int ScaleStat(int baseValue, double multiplier) =>
        Math.Abs(multiplier - 1.0) < 1e-12 ? baseValue : (int)Math.Ceiling(baseValue * multiplier);
}
