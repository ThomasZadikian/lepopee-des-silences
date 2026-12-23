using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.EnemyTurns.Bossing;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;

// In-process transport for the same application commands as combatApi.ts.
// Only disposable runs use this store. The view consumes snapshots, never mutable units.
internal sealed class SideBattleSession : IBattleSession, IClock, IRunRepository, IRewardOfferRepository
{
    internal static readonly string[] Presets = ["melee", "ranged", "magic", "area"];
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    internal Run Run { get; }
    public TacticalCombatRuntimeDto View { get; private set; }
    public IReadOnlyList<TacticalCombatEventDto> Opening { get; }
    readonly CombatSkillEffectResolver resolver = new();
    readonly TacticalEnemyTurnDriver enemies;
    readonly TrainingCombatResolution outcome = TrainingCombatResolution.Instance;

    internal static SideBattleSession Start(string preset)
    {
        if (preset == ClearingEncounter.Key)
            return new(ClearingEncounter.Start(NativeProfile.DisplayName, DateTimeOffset.UtcNow));
        var player = new PlayerRunSnapshotCharacter(Guid.NewGuid(), "character.player.self", NativeProfile.DisplayName,
            new(100, 12, 6, 0, 24, 0, 0, 8, 0), []);
        return new(DeveloperCombatTraining.Create(Guid.NewGuid(), player.DisplayName, player, preset, DateTimeOffset.UtcNow));
    }

    internal SideBattleSession(Run run)
    {
        if (!DeveloperCombatTraining.IsTraining(run)) throw new ArgumentException("Session de campagne persistante requise.");
        Run = run;
        var fight = run.RequireActiveTacticalCombat();
        enemies = new(resolver, this, typeof(IBossBehavior).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(IBossBehavior).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null)
            .Select(t => (IBossBehavior)Activator.CreateInstance(t)!));
        var opening = DeveloperCombatTraining.Opening(fight);
        var first = enemies.PlayWhileEnemyHasInitiative(fight);
        Opening = opening == null ? first.Events : [opening, .. first.Events];
        CombatDamageRecorder.Record(fight, Opening);
        if (fight.Status != CombatStatus.Active) outcome.ApplyOutcomeAsync(run, fight, UtcNow).GetAwaiter().GetResult();
        View = TacticalCombatRuntimeDto.FromDomain(fight, CombatItemHelper.GetUsableBattleItems(run, fight), run);
    }

    internal record Order(string Key, Guid Actor, Guid? Target = null, string? Rank = null,
        Guid? Item = null, bool Confirm = false, string? Register = null);

    public async Task<TacticalCombatResponse> Send(Order o)
    {
        var id = Run.Id.Value;
        var ct = CancellationToken.None;
        var response = await (o.Key switch
        {
            "pass" => new EndTacticalTurnCommandHandler(this, enemies, outcome, this, this)
                .Handle(new(id, o.Actor), ct),
            "move" => new MoveSideBattleRankCommandHandler(this, enemies, outcome, this, this)
                .Handle(new(id, o.Rank!, o.Actor), ct),
            "flee" => new FleeSideBattleCommandHandler(this, this).Handle(new(id, o.Actor), ct),
            "counter" => new ArmCounterGuardCommandHandler(this, enemies, outcome, this, this)
                .Handle(new(id, Run.PlayerId, o.Actor, o.Target, o.Rank), ct),
            "item" => new UseTacticalItemCommandHandler(this, outcome, this, this, resolver, enemies)
                .Handle(new(id, o.Item!.Value, o.Target, o.Actor), ct),
            _ => new UseTacticalSkillCommandHandler(this, resolver, outcome, this, this, enemies)
                .Handle(new(id, o.Key, o.Target, o.Confirm, o.Actor, o.Register), ct)
        });
        View = response.Combat;
        return response;
    }

    public Task<Run?> GetByIdAsync(RunId id, CancellationToken ct) => Task.FromResult(id == Run.Id ? Run : null);
    public Task UpdateAsync(Run run, CancellationToken ct) => ReferenceEquals(run, Run) ? Task.CompletedTask : throw new InvalidOperationException();
    public Task<Run?> GetOpenByPlayerIdAsync(Guid id, CancellationToken ct) => Task.FromResult(id == Run.PlayerId ? Run : null);
    public Task<Run?> GetOpenByPlayerIdAsync(Guid id, RunMode mode, CancellationToken ct) => Task.FromResult(id == Run.PlayerId && mode == Run.Mode ? Run : null);
    public Task<bool> HasActiveOrSuspendedAsync(Guid id, CancellationToken ct) => Task.FromResult(id == Run.PlayerId && Run.ActiveCombatId.HasValue);
    public Task<bool> HasActiveOrSuspendedAsync(Guid id, RunMode mode, CancellationToken ct) => Task.FromResult(id == Run.PlayerId && mode == Run.Mode && Run.ActiveCombatId.HasValue);
    public Task<PalaceWardrobeSnapshot?> GetLastPalaceWardrobeAsync(Guid id, CancellationToken ct) => Task.FromResult<PalaceWardrobeSnapshot?>(null);
    public Task<RewardOffer?> GetByIdAsync(RewardOfferId id, CancellationToken ct) => Task.FromResult<RewardOffer?>(null);
    public Task AddAsync(Run run, CancellationToken ct) => throw new NotSupportedException();
    public Task UpdateWithRewardAsync(Run run, RewardOffer offer, CancellationToken ct) => throw new NotSupportedException();
    public Task AddAsync(RunId id, RewardOffer offer, CancellationToken ct) => throw new NotSupportedException();
    public Task UpdateAsync(RewardOffer offer, CancellationToken ct) => throw new NotSupportedException();
}
