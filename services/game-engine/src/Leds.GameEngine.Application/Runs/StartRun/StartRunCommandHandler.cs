using Leds.GameEngine.Application.Abstractions;
using Leds.SharedBuildingBlocks.Time;
using Leds.GameEngine.Application.PalaceLaws;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Combats.Typing;
using Leds.GameEngine.Application.Players;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Common;
using MediatR;

namespace Leds.GameEngine.Application.Runs.StartRun;

public sealed class StartRunCommandHandler : IRequestHandler<StartRunCommand, StartRunResponse>
{
    private const string DeveloperSandboxSeed = "developer-island-v1";

    private readonly IRunGenerator _runGenerator;
    private readonly IRunRepository _runRepository;
    private readonly IPlayerRunSnapshotGateway _playerGateway;
    private readonly IPlayerProfileGateway _playerProfileGateway;
    private readonly IAmbientPalaceLawPromulgator _palaceLawPromulgator;
    private readonly PlayerSkillMerger _skillMerger;
    private readonly PlayerStatMerger _statMerger;
    private readonly IClock _clock;
    private readonly ICatalogContentGateway _catalogContentGateway;

    public StartRunCommandHandler(
        IRunGenerator runGenerator,
        IRunRepository runRepository,
        IPlayerRunSnapshotGateway playerGateway,
        IPlayerProfileGateway playerProfileGateway,
        IAmbientPalaceLawPromulgator palaceLawPromulgator,
        PlayerSkillMerger skillMerger,
        PlayerStatMerger statMerger,
        IClock clock,
        ICatalogContentGateway catalogContentGateway)
    {
        _runGenerator = runGenerator;
        _runRepository = runRepository;
        _playerGateway = playerGateway;
        _playerProfileGateway = playerProfileGateway;
        _palaceLawPromulgator = palaceLawPromulgator;
        _skillMerger = skillMerger;
        _statMerger = statMerger;
        _clock = clock;
        _catalogContentGateway = catalogContentGateway;
    }

    public async Task<StartRunResponse> Handle(
        StartRunCommand request,
        CancellationToken cancellationToken)
    {
        var hasOpenRun = request.Mode == RunMode.Normal
            ? await _runRepository.HasActiveOrSuspendedAsync(request.PlayerId, cancellationToken)
            : await _runRepository.HasActiveOrSuspendedAsync(request.PlayerId, request.Mode, cancellationToken);
        if (hasOpenRun)
        {
            throw new DomainException(
                "The account already has an active or suspended run.");
        }

        var snapshot = await _playerGateway.GetRunSnapshotAsync(request.PlayerId, cancellationToken);

        var profile = await _playerProfileGateway.GetProfileAsync(request.PlayerId, cancellationToken);
        var partyCharacters = RunPartySelectionPolicy.Resolve(
            snapshot.Characters,
            profile.Characters,
            request.CharacterId);
        var progressionSelection = request.Mode != RunMode.Normal
            ? new RunProgressionSelection(RunProgressionMode.Standard, DifficultyLevel.Create(1), null)
            : RunProgressionSelectionPolicy.Resolve(profile.MainStory, request.DifficultyLevel);
        var permanentItemKeys = (profile.PermanentItems ?? [])
            .Select(item => item.ItemDefinitionKey)
            .ToArray();
        var permanentItemDefinitions = await _skillMerger.ResolveEquippedItemsAsync(
            permanentItemKeys, cancellationToken);
        var permanentBehaviors = permanentItemDefinitions
            .SelectMany(item => item.EquipmentEffects ?? [])
            .Where(effect => string.Equals(effect.Kind, "RuntimeBehavior", StringComparison.OrdinalIgnoreCase))
            .Select(effect => effect.BehaviorCode)
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var journalEnabled = permanentBehaviors.Contains("run-journal");
        var lawDenialEnabled = permanentBehaviors.Contains("deny-palace-law");
        var himLitProtectionEnabled = permanentBehaviors.Contains("himlit-protection");
        var caliceInfiniEnabled = permanentBehaviors.Contains("infinite-chalice");

        var seed = request.Mode == RunMode.DeveloperSandbox
            ? DeveloperSandboxSeed
            : _runGenerator.GenerateSeed();
        var initialRoom = request.Mode == RunMode.DeveloperSandbox
            ? await _runGenerator.GenerateInitialRoomForWorldAsync(seed, "developer-island", cancellationToken)
            : await _runGenerator.GenerateInitialRoomAsync(seed, cancellationToken);
        if (request.Mode == RunMode.Normal
            && (request.ExplorationMode != ExplorationMode.Spatial || initialRoom.TotalNodeCount != 0
                || !initialRoom.IsEntranceHall || initialRoom.CatalogBinding?.Key != Room.HallCatalogKey
                || _runGenerator.GeneratorVersion != Room.InfiniteWayLayout))
            throw new ConflictException("Le Hall libre n’est pas disponible dans cette configuration du Catalogue.");
        var emotionalAffinityMatrix = EmotionalAffinityMatrixProjection.ToDomain(
            await _catalogContentGateway.GetEmotionalAffinityMatrixAsync(cancellationToken));
        var characterDefinitions = (await _catalogContentGateway
                .ListCharacterCombatDefinitionsAsync(cancellationToken))
            .ToDictionary(definition => definition.DefinitionKey, StringComparer.OrdinalIgnoreCase);

        if (request.Mode == RunMode.Normal && partyCharacters.Count > 0
            && characterDefinitions.Values.Any(definition => definition.Kind == "Companion"))
        {
            partyCharacters = HallStartingParty.Fill(
                partyCharacters,
                await _catalogContentGateway.ListNpcDefinitionsAsync(cancellationToken),
                characterDefinitions.Keys);
        }

        var mainCharacter = partyCharacters.FirstOrDefault()
            ?? throw new InvalidOperationException("Player snapshot has no available characters.");

        RunItem? hallForgeReserve = null;
        RunItemOrigin? forgeReserveOrigin = null;
        var hallChromaticReserves = new List<(RunItem Item, RunItemOrigin? Origin)>();
        IReadOnlyCollection<RunItem> carriedEquipment = [];
        IReadOnlyDictionary<Guid, HallStartingEquipment.Loadout> hallLoadouts =
            new Dictionary<Guid, HallStartingEquipment.Loadout>();
        if (request.Mode == RunMode.Normal && initialRoom.CatalogBinding is { Key: "room.halldentree" } hall
            && HallStartingEquipment.IsCanonicalParty(partyCharacters))
        {
            var items = await _catalogContentGateway.ListActiveItemDefinitionsAsync(cancellationToken);
            var previous = await _runRepository.GetLastPalaceWardrobeAsync(request.PlayerId, cancellationToken);
            hallLoadouts = previous is null
                ? HallStartingEquipment.Create(partyCharacters, items, hall.DisplayName)
                : HallStartingEquipment.Restore(partyCharacters, items, previous, hall.DisplayName, out carriedEquipment);
            var reserve = previous is null ? RunItem.PalaceForgeShardStackLimit : previous.Reserve?.Quantity ?? 0;
            var shard = items.SingleOrDefault(item => item.Key == RunItem.PalaceForgeShardKey);
            if (shard is not { Category: "Consumable", IsPermanentEligible: false,
                    IsUsableInCombat: false, IsUsableOutsideCombat: false, MaxStack: RunItem.PalaceForgeShardStackLimit })
                throw new InvalidOperationException("The Hall forge reserve is not published by Catalog.");
            if (reserve > 0)
            {
                hallForgeReserve = CatalogRunItemMapper.Create(shard, reserve);
                forgeReserveOrigin = previous?.Reserve?.Origin
                    ?? new RunItemOrigin(RunItemOriginKind.Starter, hall.DisplayName);
            }

            if (previous?.ChromaticReserves is { Count: > 0 } chromatic)
            {
                var chromaticShard = items.SingleOrDefault(item => item.Key == RunItem.PalaceChromaticShardKey);
                if (chromaticShard is not { Category: "Consumable", IsPermanentEligible: false,
                        IsUsableInCombat: false, IsUsableOutsideCombat: false, MaxStack: RunItem.CanonicalConsumableStackLimit })
                    throw new InvalidOperationException("The Hall Chromatic material is not published by Catalog.");
                hallChromaticReserves.AddRange(chromatic.Select(stack =>
                    (CatalogRunItemMapper.Create(chromaticShard, stack.Quantity), stack.Origin)));
            }
        }

        var equippedDefinitions = hallLoadouts.GetValueOrDefault(mainCharacter.CharacterId)?.Definitions
            ?? await _skillMerger.ResolveEquippedItemsAsync(mainCharacter.EquippedItems, cancellationToken);
        var equipmentEffects = equippedDefinitions
            .SelectMany(item => (item.EquipmentEffects ?? [])
                .Select(effect => effect with { SourceDefinitionKey = item.Key }))
            .ToArray();
        var equippedWeapon = equippedDefinitions.FirstOrDefault(item =>
            string.Equals(item.Category, "Weapon", StringComparison.OrdinalIgnoreCase));

        var effectiveStats = _statMerger.ComputeEffectiveStats(mainCharacter.Stats, equipmentEffects);

        var typedDamageReductions = equipmentEffects
            .Where(e => string.Equals(e.Kind, "DamageReductionByType", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(e.AffinityRegister)
                && e.Amount is not null)
            .GroupBy(e => e.AffinityRegister!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => Math.Min(100, g.Sum(e => e.Amount!.Value)), StringComparer.OrdinalIgnoreCase);

        var hitChanceBonusPercent = equipmentEffects
            .Where(e => string.Equals(e.Kind, "HitChanceBonus", StringComparison.OrdinalIgnoreCase)
                && e.Amount is not null)
            .Sum(e => e.Amount!.Value);

        var dotDurationReductionPercent = Math.Min(100, equipmentEffects
            .Where(e => string.Equals(e.Kind, "DotDurationReduction", StringComparison.OrdinalIgnoreCase)
                && e.Amount is not null)
            .Sum(e => e.Amount!.Value));

        var dotDamageReductionPercent = Math.Min(100, equipmentEffects
            .Where(e => string.Equals(e.Kind, "DotDamageReduction", StringComparison.OrdinalIgnoreCase)
                && e.Amount is not null)
            .Sum(e => e.Amount!.Value));

        var dotDamageBonusPercent = equipmentEffects
            .Where(e => string.Equals(e.Kind, "DotDamageBonusPercent", StringComparison.OrdinalIgnoreCase)
                && e.Amount is not null)
            .Sum(e => e.Amount!.Value);

        var magicDamageBonusPercent = equipmentEffects
            .Where(e => string.Equals(e.Kind, "MagicDamageBonusPercent", StringComparison.OrdinalIgnoreCase)
                && e.Amount is not null)
            .Sum(e => e.Amount!.Value);

        var magicDamageReductionPercent = Math.Min(100, equipmentEffects
            .Where(e => string.Equals(e.Kind, "MagicDamageReductionPercent", StringComparison.OrdinalIgnoreCase)
                && e.Amount is not null)
            .Sum(e => e.Amount!.Value));

        var criticalChanceBonusPercent = equipmentEffects
            .Where(e => string.Equals(e.Kind, "CriticalChanceBonusPercent", StringComparison.OrdinalIgnoreCase)
                && e.Amount is not null)
            .Sum(e => e.Amount!.Value);

        // e.g. Majordome's legendary "La tasse du majordome": +15% to all healing effects.
        var healingBonusPercent = equipmentEffects
            .Where(e => string.Equals(e.Kind, "HealingBonusPercent", StringComparison.OrdinalIgnoreCase)
                && e.Amount is not null)
            .Sum(e => e.Amount!.Value);

        var mergedSkills = await _skillMerger.MergeSkillsAsync(
            mainCharacter,
            equipmentEffects,
            cancellationToken,
            equippedWeapon);

        var playerSkills = mergedSkills
            .Select(s => PlayerRuntimeSkill.Create(
                key: s.Key,
                displayName: s.DisplayName,
                skillType: s.SkillType,
                targetingType: s.TargetingType,
                effectType: s.EffectType,
                manaCost: s.ManaCost,
                chargeCost: s.ChargeCost,
                basePower: s.BasePower,
                category: s.Category,
                basePowerIsPercentOfMaxVitality: s.BasePowerIsPercentOfMaxVitality,
                tacticalRange: s.TacticalRange,
                tacticalAreaShape: s.TacticalAreaShape,
                requiresLineOfSight: s.RequiresLineOfSight,
                cooldown: s.Cooldown,
                isUltimate: s.IsUltimate,
                emotionalRegister: s.EmotionalRegister))
            .ToArray();

        var run = Run.StartNew(
            request.PlayerId,
            seed,
            _runGenerator.GeneratorVersion,
            _runGenerator.MarkovMatrixVersion,
            initialRoom,
            _clock.UtcNow,
            maxHp: effectiveStats.MaxVitality,
            currentHp: effectiveStats.MaxVitality,
            attack: effectiveStats.AttackPower,
            defense: effectiveStats.Defense,
            speed: effectiveStats.Speed,
            focus: effectiveStats.Focus,
            magicAttack: effectiveStats.MagicAttack,
            magicDefense: effectiveStats.MagicDefense,
            mana: effectiveStats.Mana,
            maxMana: effectiveStats.Mana,
            charge: effectiveStats.Charge,
            playerSkills: playerSkills,
            runItemCapacity: effectiveStats.RunItemCapacity,
            typedDamageReductions: typedDamageReductions,
            hitChanceBonusPercent: hitChanceBonusPercent,
            dotDurationReductionPercent: dotDurationReductionPercent,
            dotDamageReductionPercent: dotDamageReductionPercent,
            dotDamageBonusPercent: dotDamageBonusPercent,
            magicDamageBonusPercent: magicDamageBonusPercent,
            magicDamageReductionPercent: magicDamageReductionPercent,
            criticalChanceBonusPercent: criticalChanceBonusPercent,
            guardBonusPercent: effectiveStats.GuardBonusPercent,
            journalEnabled: journalEnabled,
            lawDenialEnabled: lawDenialEnabled,
            himLitProtectionEnabled: himLitProtectionEnabled,
            healingBonusPercent: healingBonusPercent,
            caliceInfiniEnabled: caliceInfiniEnabled,
            emotionalAffinityMatrix: emotionalAffinityMatrix,
            mode: request.Mode,
            explorationMode: request.ExplorationMode);

        if (progressionSelection.Mode == RunProgressionMode.Story)
        {
            run.ConfigureStoryRun(progressionSelection.StoryOverlay!);
        }
        else
        {
            run.ConfigureDifficultyRun(progressionSelection.DifficultyLevel!.Value);
        }

        foreach (var effect in equipmentEffects.Where(effect =>
                     string.Equals(effect.Kind, "GrantAffinity", StringComparison.OrdinalIgnoreCase)))
        {
            var register = EmotionalTypeCode.ParseRequired(
                effect.AffinityRegister,
                "GrantAffinity equipment effect AffinityRegister");
            run.AddRunModifier(RunModifier.Create(
                RunModifierType.AttackTypeOverride,
                (int)register,
                RunModifierDuration.UntilRunEnds,
                "Equipment",
                effect.SourceDefinitionKey ?? "equipped-item"));
        }

        // A new run enters its first room without going through ConfirmRoomExit.
        run.AssignAmbientWeatherForCurrentRoom();
        await _palaceLawPromulgator.PromulgateForRoomTransitionAsync(run, run.CurrentRoom, cancellationToken);

        // Plafond d'équipe (SFD v2, §5) : le porteur et au plus trois compagnons. Le roster
        // permanent n'est pas plafonné — le joueur recrute autant qu'il veut — mais seuls les
        // MaxPartySize premiers partent en run. La sélection explicite du compte place le
        // personnage joué en tête ; les places libres de la traversée normale sont prêtées par le Catalogue.
        var characterSnapshots = new List<RunCharacterSnapshot>();
        foreach (var character in partyCharacters.Take(Run.MaxPartySize))
        {
            if (!characterDefinitions.TryGetValue(character.DefinitionKey, out var characterDefinition))
            {
                throw new InvalidOperationException(
                    $"Catalog has no combat definition for player character '{character.DefinitionKey}'.");
            }

            var hallLoadout = hallLoadouts.GetValueOrDefault(character.CharacterId);
            var definitions = hallLoadout?.Definitions
                ?? (character.CharacterId == mainCharacter.CharacterId
                    ? equippedDefinitions
                    : await _skillMerger.ResolveEquippedItemsAsync(character.EquippedItems, cancellationToken));
            var effects = definitions.SelectMany(item => item.EquipmentEffects ?? []).ToArray();
            var effective = _statMerger.ComputeEffectiveStats(character.Stats, effects);
            var weapon = definitions.FirstOrDefault(item =>
                string.Equals(item.Category, "Weapon", StringComparison.OrdinalIgnoreCase));
            var skills = await _skillMerger.MergeSkillsAsync(
                character, effects, cancellationToken, weapon);

            var statSnapshot = RunCharacterStatSnapshot.Create(
                maxVitality: effective.MaxVitality,
                attackPower: effective.AttackPower,
                defense: effective.Defense,
                startingGuard: effective.StartingGuard,
                speed: effective.Speed,
                initiative: character.Stats.Initiative,
                focus: effective.Focus,
                mana: effective.Mana,
                charge: effective.Charge,
                magicAttack: effective.MagicAttack,
                magicDefense: effective.MagicDefense,
                movement: effective.Movement);

            var skillSnapshots = skills
                .Select(s => RunCharacterSkillSnapshot.Create(
                    skillDefinitionKey: s.Key,
                    displayName: s.DisplayName,
                    skillType: s.SkillType,
                    targetingMode: s.TargetingType,
                    effectType: s.EffectType,
                    manaCost: s.ManaCost,
                    chargeCost: s.ChargeCost,
                    basePower: s.BasePower,
                    category: s.Category,
                    basePowerIsPercentOfMaxVitality: s.BasePowerIsPercentOfMaxVitality,
                    tacticalRange: s.TacticalRange,
                    tacticalAreaShape: s.TacticalAreaShape,
                    requiresLineOfSight: s.RequiresLineOfSight,
                    cooldown: s.Cooldown,
                    isUltimate: s.IsUltimate,
                    emotionalRegister: s.EmotionalRegister))
                .ToArray();

            var member = RunCharacterSnapshot.Create(
                characterId: character.CharacterId,
                definitionKey: character.DefinitionKey,
                displayName: character.DisplayName,
                emotionalRegisterCode: EmotionalTypeCode.ParseRequired(
                    characterDefinition.EmotionalRegister,
                    $"Catalog character '{character.DefinitionKey}' emotional register").ToString(),
                statBlock: statSnapshot,
                skills: skillSnapshots,
                equippedItemKeys: definitions.Select(item => item.Key).ToArray(),
                equipmentLoadout: hallLoadout?.Assignments ?? (character.EquipmentLoadout ?? [])
                    .Select(item => new RunEquipmentAssignment(
                        Guid.NewGuid(), item.ItemInstanceId, item.ItemDefinitionKey, item.Position, item.Origin))
                    .ToArray());

            member.SetEquipmentEvasion(effective.Evasion);
            if (hallLoadout is not null)
            {
                var raw = character.Stats;
                member.SetEquipmentBaseline(new(raw.MaxVitality, raw.AttackPower, raw.Defense, raw.StartingGuard,
                    raw.Speed, raw.Initiative, raw.Focus, raw.Mana, raw.Charge, raw.MagicAttack,
                    raw.MagicDefense, raw.Movement, []));
            }
            characterSnapshots.Add(member);
        }

        var playerSnapshot = RunPlayerSnapshot.Create(
            playerId: snapshot.PlayerId,
            displayName: snapshot.DisplayName,
            characters: characterSnapshots,
            createdAtUtc: _clock.UtcNow);

        run.AttachPlayerSnapshot(playerSnapshot);
        foreach (var loadout in hallLoadouts.Values)
            foreach (var item in loadout.Items)
                run.AddRunItem(item, loadout.Origin);
        foreach (var item in carriedEquipment)
            run.AddRunItem(item);
        if (hallForgeReserve is not null)
            run.AddRunItem(hallForgeReserve, forgeReserveOrigin);
        foreach (var (item, origin) in hallChromaticReserves)
            run.AddRunItem(item, origin);

        Palace.PalaceLife.Initialize(run, profile.PalaceMemories);
        run.CaptureRoomEntryState();
        await _runRepository.AddAsync(run, cancellationToken);

        return new StartRunResponse(RunDto.FromDomain(run));
    }
}
