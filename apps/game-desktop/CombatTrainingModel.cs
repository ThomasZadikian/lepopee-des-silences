using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;

internal sealed class CombatTrainingModel
{
    internal static readonly string[] Scenarios = ["melee", "ranged", "magic", "area"];

    private sealed class TrainingClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UnixEpoch;
    }

    private readonly TrainingClock clock = new();
    private readonly CombatSkillEffectResolver resolver = new();
    private readonly TacticalEnemyTurnDriver enemyTurns;
    private readonly Queue<string> messages = new();

    public string Scenario { get; }
    public Run Session { get; }
    public TacticalCombat Fight { get; }
    public IEnumerable<Combatant> Fighters => Fight.Allies.Concat(Fight.Enemies);
    public Combatant? PlayerTurn => Fight.Status == CombatStatus.Active
        ? Fight.Allies.FirstOrDefault(x => x.Id.Value == Fight.ActiveCombatantId && !x.IsDefeated) : null;
    public IReadOnlyCollection<string> Messages => messages;
    public IReadOnlyList<TacticalCombatEventDto> LastEvents { get; private set; } = [];

    public CombatTrainingModel(string scenario = "melee")
    {
        Scenario = scenario;
        enemyTurns = new(resolver, clock, []);
        if (scenario == ClearingEncounter.Key)
            Session = ClearingEncounter.Start(NativeProfile.DisplayName, clock.UtcNow);
        else
        {
            if (!Scenarios.Contains(scenario, StringComparer.Ordinal))
                throw new ArgumentOutOfRangeException(nameof(scenario));
            var player = new PlayerRunSnapshotCharacter(Guid.NewGuid(), "character.player.self", "Porteur",
                new(100, 12, 6, 0, 24, 0, 0, 8, 0), []);
            Session = DeveloperCombatTraining.Create(Guid.NewGuid(), "Porteur", player, scenario, clock.UtcNow);
        }
        Fight = Session.RequireActiveTacticalCombat();
        Observe(enemyTurns.PlayWhileEnemyHasInitiative(Fight));
    }

    public IReadOnlyCollection<Combatant> AttackTargets => PlayerTurn is { } actor
        ? SideBattleTargeting.LegalCenters(Fight, actor, TacticalBasicAttack.For(actor)).ToArray() : [];
    public IReadOnlyList<SideBattleRank> MoveTargets => PlayerTurn is { } actor
        ? Fight.LegalVoluntaryMoveRanks(actor) : [];

    public bool Attack(Guid target)
    {
        if (PlayerTurn is not { } actor || !AttackTargets.Any(x => x.Id.Value == target)) return false;
        return Use(actor, TacticalBasicAttack.For(actor), target);
    }

    public bool Guard()
    {
        if (PlayerTurn is not { } actor) return false;
        return Use(actor, TacticalBasicGuard.For(actor), actor.Id.Value);
    }

    public bool Move(SideBattleRank rank)
    {
        if (PlayerTurn is not { } actor || !MoveTargets.Contains(rank)) return false;
        Fight.MoveActiveCombatantToRank(rank);
        Add($"{actor.DisplayName} change de rang.");
        Finish();
        return true;
    }

    public bool Pass()
    {
        if (PlayerTurn is null) return false;
        Finish();
        return true;
    }

    // Only the two canonical free actions are exposed in this slice. General spell
    // targeting/confirmation, inventory, talents and room rules remain with the existing
    // application orchestration. Do not copy their validation here.
    private bool Use(Combatant actor, CombatantSkill skill, Guid center)
    {
        if (Fight.TurnStateOf(actor.Id.Value).HasActed ||
            Fight.IsAttackBlockedByTapisPropre(actor, skill) ||
            (Fight.NextActionRestrictedToBasicAttack && !TacticalBasicAttack.IsAnyBasicKey(skill.Key)))
            return false;
        var targets = SideBattleTargeting.ResolveTargets(Fight, actor, skill, center);
        if (targets.Count == 0) return false;

        var observed = Fighters.ToArray();
        var before = TacticalImpactRecorder.Capture(observed, includeStateEffects: true, combat: Fight);
        if (Fight.NextActionRestrictedToBasicAttack) Fight.ConsumeBasicAttackRestriction();
        var result = resolver.Resolve(Fight, actor, skill, targets);
        var impacts = result.PrimaryImpacts ?? TacticalImpactRecorder.Diff(before, observed, result.LogEntries, Fight);
        var events = result.PrimaryEvents?.ToList() ??
            [TacticalCombatEventDto.Skill(actor.Id.Value, actor.DisplayName, skill.Key, skill.DisplayName, center,
                impacts, allyRedirects: result.AllyRedirects, visual: TacticalActionVisual.ForSkill(skill))];
        var charged = (result.PrimaryEvents?.SelectMany(x => x.Impacts) ?? impacts)
            .Where(i => targets.Any(x => x.Id.Value == i.CombatantId)).GroupBy(x => x.CombatantId)
            .Select(g => g.Last() with { VitalityDelta = g.Sum(x => x.VitalityDelta) }).ToArray();
        TacticalChargeRules.AwardUsefulAction(actor, targets, charged);
        if (result.FollowUpEvents is { } following) events.AddRange(following);
        Fight.MarkActiveCombatantActed(skill);
        if (Scenario != ClearingEncounter.Key)
        {
            Add($"{actor.DisplayName} · {skill.DisplayName}");
            Add(result.LogEntries);
        }
        Finish(events);
        return true;
    }

    private void Finish(IReadOnlyCollection<TacticalCombatEventDto>? direct = null)
    {
        clock.UtcNow = clock.UtcNow.AddSeconds(1);
        var following = SideBattleTurn.Apply(Fight, enemyTurns);
        LastEvents = [.. direct ?? [], .. following.Events];
        CombatDamageRecorder.Record(Fight, LastEvents);
        Journal(following.LogEntries);
    }

    private void Observe(TacticalEnemyTurnsResult result)
    {
        LastEvents = result.Events;
        Journal(result.LogEntries);
    }

    private void Journal(IEnumerable<CombatLogEntryDto> logs)
    {
        if (Scenario != ClearingEncounter.Key) { Add(logs); return; }
        foreach (var cue in LastEvents.Where(e => e.SkillKey != null))
        {
            var action = $"{cue.ActorName} · {cue.SkillName}";
            if (cue.Impacts.Count == 0) Add(action);
            foreach (var hit in cue.Impacts)
            {
                var name = Fighters.FirstOrDefault(u => u.Id.Value == hit.CombatantId)?.DisplayName;
                var effect = hit.Missed ? "Raté" : hit.GuardGranted > 0 ? $"+{hit.GuardGranted} de garde"
                    : $"{name} −{hit.VitalityDelta} PV";
                if (hit.GuardAbsorbed > 0) effect += $" ({hit.GuardAbsorbed} absorbés)";
                Add($"{action} · {effect}");
            }
        }
    }

    private void Add(IEnumerable<CombatLogEntryDto> entries)
    {
        foreach (var entry in entries) Add(entry.Message);
    }

    private void Add(string message)
    {
        messages.Enqueue(message);
        while (messages.Count > 4) messages.Dequeue();
    }

    public static void Smoke()
    {
        foreach (var scenario in Scenarios)
        {
            var model = new CombatTrainingModel(scenario);
            var active = model.PlayerTurn ?? throw new Exception("Le joueur devrait ouvrir.");
            var enemy = model.AttackTargets.First();
            var before = enemy.CurrentVitality;
            if (model.Attack(Guid.Empty) || enemy.CurrentVitality != before)
                throw new Exception("Une cible inexistante ne doit pas consommer l'action.");
            if (!model.Attack(enemy.Id.Value))
                throw new Exception("L'attaque basique légale a été refusée.");
            var resolved = model.LastEvents.FirstOrDefault(e => e.ActorId == active.Id.Value && e.SkillKey == TacticalBasicAttack.Key)
                ?? throw new Exception("Il manque l'événement autoritaire de l'attaque.");
            var delta = resolved.Impacts.Single(e => e.CombatantId == enemy.Id.Value).VitalityDelta;
            if (delta != TacticalBasicAttack.Power(active) || before - enemy.CurrentVitality != delta)
                throw new Exception($"Le delta de vitalité n'est pas celui du noyau : {delta}.");
            if (model.PlayerTurn is null && model.Fight.Status == CombatStatus.Active)
                throw new Exception("L'IA n'a pas rendu la main au joueur.");
        }
        var moves = new CombatTrainingModel();
        var porter = moves.PlayerTurn!;
        if (!moves.Move(SideBattleRank.Back) || moves.Fight.RankOf(porter) != SideBattleRank.Back)
            throw new Exception("Le changement de rang n'a pas été appliqué.");
        var guard = new CombatTrainingModel();
        if (!guard.Guard()) throw new Exception("La garde basique n'a pas été appliquée.");
        if (!guard.LastEvents.Any(x => x.SkillKey == TacticalBasicGuard.Key) || guard.PlayerTurn is null)
            throw new Exception("La garde n'a pas produit d'événement ou l'IA n'a pas rendu la main.");
    }
}
