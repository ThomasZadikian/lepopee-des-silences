using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.PalaceLaws;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.ResolveCurrentEvent;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.PalaceLaws;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using MediatR;

namespace Leds.GameEngine.Application.DevTools;

public sealed class DevToolsRunDebugService : IDevToolsRunDebugService
{
    private const int MaxAdvanceRoomCount = 10;
    /// <summary>Reprend le plafond d'équipe du domaine plutôt que d'en tenir un second, qui a
    /// silencieusement divergé (il valait 5 quand la règle est passée à 4).</summary>
    private const int MaxPartySize = Run.MaxPartySize;
    private const int MaxDebugVitality = 999;
    private const int MaxDebugGuard = 999;
    private const int MaxDebugItemQuantity = 99;

    private readonly IRunRepository _runRepository;
    private readonly IRunGenerator _runGenerator;
    private readonly ICatalogContentGateway _catalogContentGateway;
    private readonly ICombatResolutionService _combatResolution;
    private readonly IRewardOfferRepository _rewardOfferRepository;
    private readonly ISender _sender;
    private readonly IAmbientPalaceLawPromulgator _palaceLawPromulgator;
    private readonly ITacticalEnemyTurnDriver? _enemyTurns;

    public DevToolsRunDebugService(
        IRunRepository runRepository,
        IRunGenerator runGenerator,
        ICatalogContentGateway catalogContentGateway,
        ICombatResolutionService combatResolution,
        IRewardOfferRepository rewardOfferRepository,
        ISender sender,
        IAmbientPalaceLawPromulgator palaceLawPromulgator,
        ITacticalEnemyTurnDriver? enemyTurns = null)
    {
        _runRepository = runRepository;
        _runGenerator = runGenerator;
        _catalogContentGateway = catalogContentGateway;
        _combatResolution = combatResolution;
        _rewardOfferRepository = rewardOfferRepository;
        _sender = sender;
        _palaceLawPromulgator = palaceLawPromulgator;
        _enemyTurns = enemyTurns;
    }

    public async Task<DevToolsCombatScenarioResult> StartCombatScenarioAsync(
        Guid runId,
        CancellationToken cancellationToken = default)
    {
        var run = await GetRunAsync(runId, cancellationToken);
        if (run.HasActiveCombat)
            throw new DomainException("A combat is already active in this run.");
        if (run.HasPendingRewardOffer)
            throw new DomainException("Select or discard the pending reward before starting another combat.");
        if (run.CurrentRoom.State != RoomState.Active)
            throw new DomainException("The current room must be in exploration state before starting a combat scenario.");

        var node = run.CurrentRoom.AvailableNodes.FirstOrDefault(node => node.EventType == NodeEventType.Combat)
            ?? throw new DomainException("The current room has no available standard combat node.");

        run.SelectNode(node.Id.Value);

        await _runRepository.UpdateAsync(run, cancellationToken);

        // Reuse the production event/combat pipeline. The launcher only prepares the selected
        // node; encounter composition, roster, battlefield, initiative and opening AI remain real.
        var resolved = await _sender.Send(new ResolveCurrentEventCommand(runId), cancellationToken);
        var draft = resolved.EncounterDraft
            ?? throw new DomainException("The selected developer scenario did not produce a combat draft.");
        var combat = resolved.TacticalCombat
            ?? throw new DomainException("The selected developer scenario did not start a tactical combat.");

        return new DevToolsCombatScenarioResult(
            "Standard combat started.",
            resolved.Run,
            draft,
            combat,
            resolved.TacticalEvents ?? []);
    }

    public async Task<DevToolsRunDebugResult> AdvanceRoomAsync(
        Guid runId,
        CancellationToken cancellationToken = default)
    {
        return await AdvanceRoomsAsync(runId, 1, cancellationToken);
    }


    public async Task<DevToolsRunDebugResult> AdvanceRoomsAsync(
        Guid runId,
        int count,
        CancellationToken cancellationToken = default)
    {
        if (count is < 1 or > MaxAdvanceRoomCount)
            throw new DomainException($"Room advance count must be between 1 and {MaxAdvanceRoomCount}.");

        var run = await GetRunAsync(runId, cancellationToken);
        var advanced = 0;
        var pathChanged = false;
        string? blocked = null;

        for (var i = 0; i < count; i++)
        {
            // The limit is a batch size, not a limit on the run's depth.
            blocked = IsClosed(run) ? "Cette traversée est terminée."
                : run.HasActiveCombat ? "Termine le combat en cours."
                : run.HasPendingRewardOffer ? "Décide d’abord quoi faire du butin."
                : run.CurrentRoom.State != RoomState.Active ? "Reviens à l’exploration de la salle."
                : null;
            if (blocked is not null)
                break;

            // The authorized developer command skips events, not the graph's links.
            // Use the ordinary room transition after replaying a path with no effects.
            var exitPath = FindExitPath(run.CurrentRoom);
            if (exitPath.Count == 0)
            {
                blocked = "Aucun chemin accessible ne mène à une sortie.";
                break;
            }

            foreach (var node in exitPath.SkipLast(1))
            {
                run.SelectNode(node.Id.Value);
                run.ResolveCurrentEvent();
                run.ProgressCurrentRoom();
                pathChanged = true;
            }
            var exitNode = exitPath[^1];
            if (run.MustDefeatHallExitGuardAt(exitNode))
            {
                blocked = "Him’Lit garde la porte. Termine le combat pour franchir le seuil.";
                break;
            }
            var destination = await ResolveExitDestinationAsync(run, exitNode, cancellationToken);
            var nextRoom = await _runGenerator.GenerateSpecificRoomAsync(run, destination, cancellationToken);
            var previousRoomLawKeys = AmbientPalaceLawPromulgator.CaptureDepartureKeys(run);
            run.ConfirmRoomExit(exitNode.Id, nextRoom);
            if (run.Mode == RunMode.Normal)
            {
                run.AssignAmbientWeatherForCurrentRoom();
                await _palaceLawPromulgator.PromulgateForRoomTransitionAsync(
                    run, nextRoom, previousRoomLawKeys, cancellationToken);
                run.CaptureRoomEntryState();
            }
            advanced++;
        }

        if (advanced > 0 || pathChanged)
            await _runRepository.UpdateAsync(run, cancellationToken);

        var progress = advanced switch
        {
            0 => "Aucune salle franchie.",
            1 => "1 salle franchie.",
            _ => $"{advanced} salles franchies."
        };
        return new DevToolsRunDebugResult(
            blocked is null ? progress : $"{progress} {blocked}",
            RunDto.FromDomain(run));
    }

    private static IReadOnlyList<MapNode> FindExitPath(Room room)
    {
        var pending = new Queue<MapNode[]>(room.AvailableNodes.OrderBy(node => node.Lane)
            .Select(node => new[] { node }));
        var visited = new HashSet<NodeId>();
        MapNode[]? hallSideFallback = null;
        while (pending.TryDequeue(out var path))
        {
            var last = path[^1];
            if (!visited.Add(last.Id))
                continue;
            if (last.EventType == NodeEventType.Exit)
            {
                // DevTools keeps its room-to-room progression instead of taking
                // a shorter loop back to the Hall while the Palier path exists.
                if (!room.IsHallSideExit(last)) return path;
                hallSideFallback ??= path;
                continue;
            }
            foreach (var next in room.Nodes.Where(node => node.State == NodeState.Available
                         && node.ParentNodeIds.Contains(last.Id)).OrderBy(node => node.Lane))
                pending.Enqueue([.. path, next]);
        }

        return hallSideFallback ?? [];
    }

    public async Task<DevToolsRunDebugResult> ForceCurrentRoomClimateAsync(
        Guid runId,
        string climate,
        CancellationToken cancellationToken = default)
    {
        var run = await GetRunAsync(runId, cancellationToken);
        var climateValue = MapClimate(climate);

        run.DebugSetCurrentRoomWeather(climateValue.HasValue ? (RoomClimate)(int)climateValue.Value : null);

        await _runRepository.UpdateAsync(run, cancellationToken);

        return new DevToolsRunDebugResult("Current room climate forced.", RunDto.FromDomain(run));
    }

    public async Task<DevToolsRunDebugResult> ActivatePalaceLawAsync(
        Guid runId,
        string lawKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(lawKey))
            throw new DomainException("Law key is required.");

        var run = await GetRunAsync(runId, cancellationToken);
        var definitionResult = await _catalogContentGateway.GetPalaceLawDefinitionByKeyAsync(
            lawKey.Trim(), cancellationToken);

        if (definitionResult.IsFailure || RetiredPalaceLaws.Contains(definitionResult.Value.Key))
            throw new NotFoundException($"Palace law definition '{lawKey}' was not found.");

        run.ActivatePalaceLaw(PalaceLawMapper.CreatePalaceLaw(definitionResult.Value));

        await _runRepository.UpdateAsync(run, cancellationToken);

        return new DevToolsRunDebugResult("Palace law activated.", RunDto.FromDomain(run));
    }

    public async Task<DevToolsRunDebugResult> ClearPalaceLawsAsync(
        Guid runId,
        CancellationToken cancellationToken = default)
    {
        var run = await GetRunAsync(runId, cancellationToken);
        run.DebugClearActivePalaceLaws();

        await _runRepository.UpdateAsync(run, cancellationToken);
        return new DevToolsRunDebugResult("Active palace laws cleared.", RunDto.FromDomain(run));
    }

    public async Task<DevToolsRunDebugResult> ActivateCurseAsync(
        Guid runId,
        string curseKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(curseKey))
            throw new DomainException("Curse key is required.");

        var run = await GetRunAsync(runId, cancellationToken);
        var definitionResult = await _catalogContentGateway.GetCurseDefinitionByKeyAsync(
            curseKey.Trim(), cancellationToken);

        if (definitionResult.IsFailure)
            throw new NotFoundException($"Curse definition '{curseKey}' was not found.");

        var definition = definitionResult.Value;

        var difficultyDelta = Math.Clamp(definition.Severity / 100.0, 0.01, 0.5);
        var curse = ActiveCurse.Create(
            definition.Key,
            definition.DisplayName,
            definition.Description,
            difficultyDelta,
            DateTime.UtcNow,
            curseDefinitionKey: definition.Key,
            severity: definition.Severity,
            duration: definition.Duration,
            effectSetKey: definition.EffectSetKey);

        run.ApplyCurse(curse);
        run.AddRunModifier(RunModifier.Create(
            RunModifierType.NextCombatDifficultyMultiplier,
            difficultyDelta,
            RunModifierDuration.NextCombatOnly,
            sourceType: "Curse",
            sourceKey: definition.Key));

        await _runRepository.UpdateAsync(run, cancellationToken);
        return new DevToolsRunDebugResult("Curse activated.", RunDto.FromDomain(run));
    }

    public async Task<DevToolsRunDebugResult> ClearCursesAsync(
        Guid runId,
        CancellationToken cancellationToken = default)
    {
        var run = await GetRunAsync(runId, cancellationToken);
        run.DebugClearActiveCurse();

        await _runRepository.UpdateAsync(run, cancellationToken);
        return new DevToolsRunDebugResult("Active curses cleared.", RunDto.FromDomain(run));
    }

    public async Task<DevToolsRunDebugResult> AddDebugAllyAsync(
        Guid runId,
        string companionNpcKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(companionNpcKey))
            throw new DomainException("Companion NPC key is required.");

        var run = await GetRunAsync(runId, cancellationToken);
        var snapshot = run.PlayerSnapshot
            ?? throw new DomainException("Run has no player snapshot to add a companion to.");

        if (snapshot.Characters.Count >= MaxPartySize)
            throw new DomainException($"Party is already at the maximum of {MaxPartySize} characters.");

        var npcs = await _catalogContentGateway.ListNpcDefinitionsAsync(cancellationToken);
        var npc = npcs.FirstOrDefault(n => string.Equals(n.Key, companionNpcKey, StringComparison.OrdinalIgnoreCase))
            ?? throw new NotFoundException("NPC definition", companionNpcKey);

        var offering = (npc.Offerings ?? [])
            .FirstOrDefault(o => string.Equals(o.Kind, "Companion", StringComparison.OrdinalIgnoreCase) && o.CompanionKit is not null)
            ?? throw new DomainException($"NPC '{companionNpcKey}' has no recruitable companion kit.");

        var kit = offering.CompanionKit!;

        var statBlock = RunCharacterStatSnapshot.Create(
            maxVitality: kit.MaxVitality,
            attackPower: kit.AttackPower,
            defense: kit.Defense,
            startingGuard: kit.StartingGuard,
            speed: kit.Speed,
            initiative: kit.Initiative,
            focus: kit.Focus,
            mana: kit.Mana,
            charge: kit.Charge);

        var skillSnapshots = new List<RunCharacterSkillSnapshot>();
        foreach (var skillKey in kit.SkillKeys)
        {
            var skill = await _catalogContentGateway.GetSkillDefinitionByKeyAsync(skillKey, cancellationToken);
            if (skill is null)
                throw new DomainException(
                    $"Companion '{npc.Key}' references missing skill '{skillKey}'.");

            skillSnapshots.Add(RunCharacterSkillSnapshot.Create(
                skillDefinitionKey: skill.Key,
                displayName: skill.DisplayName,
                skillType: skill.SkillType,
                targetingMode: skill.TargetingType,
                effectType: skill.EffectType,
                manaCost: skill.ManaCost,
                chargeCost: skill.ChargeCost,
                basePower: skill.BasePower,
                emotionalRegister: skill.EmotionalRegister));
        }

        if (skillSnapshots.Count == 0)
            throw new DomainException($"Companion '{npc.Key}' has no declared skills.");

        var character = RunCharacterSnapshot.Create(
            characterId: Guid.NewGuid(),
            definitionKey: offering.TargetKey ?? npc.Key,
            displayName: npc.DisplayName,
            statBlock: statBlock,
            skills: skillSnapshots,
            emotionalRegisterCode: npc.EmotionalAffinity);

        snapshot.DebugAddCharacter(character);

        await _runRepository.UpdateAsync(run, cancellationToken);
        return new DevToolsRunDebugResult(
            $"'{npc.DisplayName}' added to the roster (effective next combat).",
            RunDto.FromDomain(run));
    }

    public async Task<DevToolsRunDebugResult> RemoveDebugAllyAsync(
        Guid runId,
        CancellationToken cancellationToken = default)
    {
        var run = await GetRunAsync(runId, cancellationToken);
        var snapshot = run.PlayerSnapshot
            ?? throw new DomainException("Run has no player snapshot.");

        if (!snapshot.DebugRemoveLastCompanion())
            throw new DomainException("No companion to remove (the protagonist cannot be removed).");

        await _runRepository.UpdateAsync(run, cancellationToken);
        return new DevToolsRunDebugResult(
            "Last companion removed from the roster (effective next combat).",
            RunDto.FromDomain(run));
    }

    public async Task<DevToolsRunDebugResult> AddDebugItemAsync(
        Guid runId,
        string itemDefinitionKey,
        int quantity,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(itemDefinitionKey))
            throw new DomainException("Item definition key is required.");
        if (quantity is < 1 or > MaxDebugItemQuantity)
            throw new DomainException($"Item quantity must be between 1 and {MaxDebugItemQuantity}.");

        var run = await GetRunAsync(runId, cancellationToken);

        var itemResult = await _catalogContentGateway.GetItemDefinitionByKeyAsync(
            itemDefinitionKey.Trim(), cancellationToken);
        if (itemResult.IsFailure)
            throw new NotFoundException("Item definition", itemDefinitionKey);

        var itemDef = itemResult.Value;

        // Add only to the current run inventory. This endpoint never writes the player profile,
        // even for an item otherwise eligible for permanent ownership through normal game rules.
        run.AddRunItem(CatalogRunItemMapper.Create(itemDef, quantity),
            new RunItemOrigin(RunItemOriginKind.DevTools));

        await _runRepository.UpdateAsync(run, cancellationToken);
        return new DevToolsRunDebugResult(
            $"'{itemDef.DisplayName}' added to the besace (×{quantity}).",
            RunDto.FromDomain(run));
    }

    public async Task<DevToolsCombatDebugResult> KillAllCurrentCombatEnemiesAsync(
        Guid runId,
        CancellationToken cancellationToken = default)
    {
        var run = await GetRunAsync(runId, cancellationToken);
        var combat = GetActiveCombat(run);

        foreach (var enemy in combat.Enemies.Where(enemy => !enemy.IsDefeated))
        {
            enemy.MarkDefeated();
        }

        combat.CompleteIfAllEnemiesDefeated();
        var rewardOffer = await _combatResolution.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow, cancellationToken);
        await _runRepository.SaveTacticalOutcomeAsync(_rewardOfferRepository, run, rewardOffer, cancellationToken);

        return new DevToolsCombatDebugResult("Enemies killed.", TacticalCombatRuntimeDto.FromDomain(combat));
    }

    public async Task<DevToolsCombatDebugResult> KillCurrentCombatEnemyAsync(
        Guid runId,
        Guid combatantId,
        CancellationToken cancellationToken = default)
    {
        var run = await GetRunAsync(runId, cancellationToken);
        var combat = GetActiveCombat(run);
        var enemy = combat.Enemies.SingleOrDefault(enemy => enemy.Id.Value == combatantId)
            ?? throw new NotFoundException("Enemy combatant", combatantId);

        if (!enemy.IsDefeated)
            enemy.MarkDefeated();

        combat.CompleteIfAllEnemiesDefeated();
        var rewardOffer = await _combatResolution.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow, cancellationToken);
        await _runRepository.SaveTacticalOutcomeAsync(_rewardOfferRepository, run, rewardOffer, cancellationToken);

        return new DevToolsCombatDebugResult("Enemies killed.", TacticalCombatRuntimeDto.FromDomain(combat));
    }

    public async Task<DevToolsCombatDebugResult> SetCurrentCombatantVitalsAsync(
        Guid runId,
        Guid combatantId,
        int vitality,
        int guard,
        CancellationToken cancellationToken = default)
    {
        if (vitality is < 0 or > MaxDebugVitality)
            throw new DomainException($"Vitality must be between 0 and {MaxDebugVitality}.");

        if (guard is < 0 or > MaxDebugGuard)
            throw new DomainException($"Guard must be between 0 and {MaxDebugGuard}.");

        var run = await GetRunAsync(runId, cancellationToken);
        var combat = GetActiveCombat(run);
        var combatant = combat.Allies.Concat(combat.Enemies)
            .SingleOrDefault(combatant => combatant.Id.Value == combatantId)
            ?? throw new NotFoundException("Combatant", combatantId);

        var wasDefeated = combatant.IsDefeated;
        var wasActive = combat.ActiveCombatantId == combatantId;
        combatant.DebugSetVitals(vitality, guard);

        RewardOffer? reward = null;
        if (combatant.IsDefeated && (!wasDefeated || wasActive))
        {
            if (!wasDefeated)
            {
                combat.RegisterCombatantDefeated();
                combat.OnCombatantDefeated(combatantId);
            }
            combat.FailIfAllAlliesDefeated();
            combat.CompleteIfAllEnemiesDefeated();
            if (wasActive && combat.Status == CombatStatus.Active)
                SideBattleTurn.Apply(combat, _enemyTurns);

            if (combat.Protagonist is { } protagonist)
                run.PlayerState.SyncFromCombat(protagonist.CurrentVitality, protagonist.Guard, protagonist.Mana, 0);
            reward = await _combatResolution.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow, cancellationToken);
        }

        await _runRepository.SaveTacticalOutcomeAsync(_rewardOfferRepository, run, reward, cancellationToken);

        return new DevToolsCombatDebugResult("Combatant vitals updated.", TacticalCombatRuntimeDto.FromDomain(combat));
    }

    public async Task<DevToolsCombatDebugResult> ApplyCombatantStatusAsync(
        Guid runId,
        Guid combatantId,
        string statusKey,
        int stacks,
        int durationTicks,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(statusKey))
            throw new DomainException("Status key is required.");

        var run = await GetRunAsync(runId, cancellationToken);
        var combat = GetActiveCombat(run);
        var combatant = combat.Allies.Concat(combat.Enemies)
            .SingleOrDefault(c => c.Id.Value == combatantId)
            ?? throw new NotFoundException("Combatant", combatantId);

        combatant.ApplyStatusEffect(BuildDebugStatus(statusKey, stacks, durationTicks, combat.StatusClockFor(combatantId)));
        combat.CompleteIfAllEnemiesDefeated();
        combat.FailIfAllAlliesDefeated();

        await _runRepository.UpdateAsync(run, cancellationToken);
        return new DevToolsCombatDebugResult($"Status '{statusKey}' applied.", TacticalCombatRuntimeDto.FromDomain(combat));
    }

    // Presets keyed by statusKey so devtools can apply realistic effects by name.
    // Durations/intervals use the combat status clock.
    private static CombatStatusEffect BuildDebugStatus(string statusKey, int stacks, int durationTicks, int currentTick)
    {
        var key = statusKey.Trim().ToLowerInvariant();
        // The devtools UI sends a coarse 1-99 "duration"; scale each unit to ~1000
        // duration units so effects last a meaningful number of activations.
        var dur = durationTicks > 0 ? durationTicks * 1000 : 6000;
        var s = Math.Max(1, stacks);

        return key switch
        {
            "poison" => CombatStatusEffect.Create("poison", "Poison", StatusEffectKind.DamageOverTime, currentTick, dur, magnitude: 8, stacks: s, tickInterval: CombatTime.TicksPerTurn),
            "burn" => CombatStatusEffect.Create("burn", "Brûlure", StatusEffectKind.DamageOverTime, currentTick, dur, magnitude: 12, stacks: s, tickInterval: 3000),
            "regen" => CombatStatusEffect.Create("regen", "Régénération", StatusEffectKind.HealOverTime, currentTick, dur, magnitude: 10, stacks: s, tickInterval: CombatTime.TicksPerTurn),
            "atk-up" => CombatStatusEffect.Create("atk-up", "Attaque +", StatusEffectKind.StatModifier, currentTick, dur, magnitude: 8, stacks: s, stat: CombatStat.AttackPower),
            "atk-down" => CombatStatusEffect.Create("atk-down", "Attaque −", StatusEffectKind.StatModifier, currentTick, dur, magnitude: -8, stacks: s, stat: CombatStat.AttackPower),
            "def-up" => CombatStatusEffect.Create("def-up", "Défense +", StatusEffectKind.StatModifier, currentTick, dur, magnitude: 8, stacks: s, stat: CombatStat.Defense),
            "def-down" => CombatStatusEffect.Create("def-down", "Défense −", StatusEffectKind.StatModifier, currentTick, dur, magnitude: -8, stacks: s, stat: CombatStat.Defense),
            "stun" => CombatStatusEffect.Create("stun", "Étourdi", StatusEffectKind.Stun, currentTick, dur, stacks: s),
            "silence" => CombatStatusEffect.Create("silence", "Silence", StatusEffectKind.Silence, currentTick, dur, stacks: s),
            "slow" => CombatStatusEffect.Create(
                "debug.slow", "Ralentissement", StatusEffectKind.StatModifier, currentTick, dur,
                magnitude: -50, stacks: s, stat: CombatStat.Speed, isMagnitudePercentOfBaseStat: true),
            _ => throw new DomainException(
                $"Unknown debug status '{statusKey}'. Try: poison, burn, regen, atk-up, atk-down, def-up, def-down, stun, silence, slow.")
        };
    }

    private async Task<Run> GetRunAsync(Guid runId, CancellationToken cancellationToken)
    {
        return await _runRepository.GetByIdAsync(new RunId(runId), cancellationToken)
            ?? throw new NotFoundException("Run", runId);
    }

    private static TacticalCombat GetActiveCombat(Run run)
    {
        var combat = run.ActiveTacticalCombat ?? throw new DomainException("Run has no active tactical combat.");
        if (combat.Enemies.Any(TacticalCombat.IsHallHimlit))
            throw new ConflictException("Ce duel scripté ne peut pas être modifié dans les outils de test.");
        // Manual health/status changes are not measured attacks and must not be used as a clean benchmark.
        combat.DamageMeter.MarkPartial();
        return combat;
    }

    private static bool IsClosed(Run run)
    {
        return run.Status is RunStatus.Resolved or RunStatus.Suspended;
    }

    /// <summary>Same resolution as ConfirmRoomExitCommandHandler's — re-read fresh, never trust
    /// a possibly-stale cached definition; null key means the old per-theme roll decides.</summary>
    private async Task<CatalogRoomDefinition?> ResolveExitDestinationAsync(
        Run run, MapNode exitNode, CancellationToken cancellationToken)
    {
        if (exitNode.ExitDestinationRoomKey is null)
        {
            return null;
        }

        var definitions = await _catalogContentGateway.ListRoomDefinitionsAsync(cancellationToken);
        var destination = definitions.FirstOrDefault(d =>
            string.Equals(d.Key, exitNode.ExitDestinationRoomKey, StringComparison.OrdinalIgnoreCase))
            ?? throw new DomainException("This exit no longer leads anywhere.");
        return HallPassage.ResolveRecordedDestination(run, exitNode, destination, definitions);
    }

    private static double? MapClimate(string? climate)
    {
        return climate?.Trim().ToLowerInvariant() switch
        {
            "none" => null,
            "grey" or "grisaille" => (int)RoomClimate.Grey,
            "rain" or "pluie" => (int)RoomClimate.Rain,
            "heatwave" or "canicule" => (int)RoomClimate.Heatwave,
            "hail" or "grêle" or "grele" => (int)RoomClimate.Hail,
            "brume" => (int)RoomClimate.Brume,
            "orage" => (int)RoomClimate.Orage,
            "pluiedecendres" or "pluie-de-cendres" or "pluie de cendres" => (int)RoomClimate.PluieDeCendres,
            "pluieviolacee" or "pluie-violacee" or "pluie violacée" => (int)RoomClimate.PluieViolacee,
            "accalmie" => (int)RoomClimate.Accalmie,
            _ => throw new DomainException($"Unsupported room climate '{climate}'.")
        };
    }

}
