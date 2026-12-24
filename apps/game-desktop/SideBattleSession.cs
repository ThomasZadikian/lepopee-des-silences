using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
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

    internal static SideBattleSession Start(string preset,RunItem? herb=null)
    {
        if(preset==BattleCharsetReference.Key)return new(BattleCharsetReference.Start(NativeProfile.DisplayName,DateTimeOffset.UtcNow));
        if (preset == ClearingEncounter.Key)
        {
            var authored=ClearingEncounter.Start(NativeProfile.DisplayName,DateTimeOffset.UtcNow,herb);
            return herb is not null ? StartScenario(authored,NativeProfile.Inventory) : new(authored);
        }
        var player = new PlayerRunSnapshotCharacter(Guid.NewGuid(), "character.player.self", NativeProfile.DisplayName,
            new(100, 12, 6, 0, 24, 0, 0, 8, 0), []);
        return new(DeveloperCombatTraining.Create(Guid.NewGuid(), player.DisplayName, player, preset, DateTimeOffset.UtcNow));
    }

    // Explicit entry for authored narrative encounters, before enemy opening
    // turns. The existing clearing precedes the priestess; later scenario
    // encounters use this same entry, whereas training bypasses it.
    internal static SideBattleSession StartScenario(Run run,NativePrologueInventory inventory)
    {
        if(!DeveloperCombatTraining.IsTraining(run))throw new ArgumentException("Session de scénario native attendue.");
        inventory.TransferPriestessBlessing(run.RequireActiveTacticalCombat());
        return new(run);
    }

    internal SideBattleSession(Run run)
    {
        if (!DeveloperCombatTraining.IsTraining(run)) throw new ArgumentException("Session de campagne persistante requise.");
        Run = run;
        var fight = run.RequireActiveTacticalCombat();
        enemies=BattleCommandRouter.CreateEnemyDriver(resolver,this,
            run.Seed==ClearingEncounter.Key?ClearingEncounter.ScriptedEnemyMove:null);
        var opening = DeveloperCombatTraining.Opening(fight);
        var first = enemies.PlayWhileEnemyHasInitiative(fight);
        Opening = opening == null ? first.Events : [opening, .. first.Events];
        CombatDamageRecorder.Record(fight, Opening);
        if (fight.Status != CombatStatus.Active) outcome.ApplyOutcomeAsync(run, fight, UtcNow).GetAwaiter().GetResult();
        View = TacticalCombatRuntimeDto.FromDomain(fight, CombatItemHelper.GetUsableBattleItems(run, fight), run);
    }

    internal record Order(string Key, Guid Actor, Guid? Target = null, string? Rank = null,
        Guid? Item = null, bool Confirm = false, string? Register = null);

    private bool inspectionComplete;
    internal void CompleteClearingInspection()
    {
        if(Run.Seed!=ClearingEncounter.Key||View.RoundNumber!=4||!View.Enemies.Single().CanInspect)
            throw new InvalidOperationException("La fiche n’est pas encore accessible.");
        inspectionComplete=true;
    }

    public async Task<TacticalCombatResponse> Send(Order o)
    {
        bool clearing=Run.Seed==ClearingEncounter.Key;
        if(clearing)
        {
            var required=ClearingEncounter.RequiredAction(View.RoundNumber);
            if(required!=null&&o.Key!=required||View.RoundNumber==4&&!inspectionComplete)
                throw new ConflictException("Suis l’étape du tutoriel avant de poursuivre.");
            if(required=="move" && o.Rank!="back")
                throw new ConflictException("Place le Porteur à l’Arrière.");
            if(required=="item" && (o.Target!=View.Allies.Single().Combatant.Id ||
                !View.UsableBattleItems.Any(i=>i.ItemId==o.Item&&i.DefinitionKey==ClearingEncounter.HerbKey)))
                throw new ConflictException("Utilise l’herbe médicinale sur le Porteur.");
        }
        var response=await BattleCommandRouter.Send(Run,o,this,this,this,resolver,enemies,outcome,CancellationToken.None);
        View = response.Combat;
        if(clearing&&View.Status=="Active"&&View.RoundNumber==4&&!View.Enemies.Single().CanInspect)
        {
            var fight=Run.RequireActiveTacticalCombat();
            ThomasTalents.MarkAnalyzed(fight,fight.Allies.Single(),fight.Enemies.Single(),"Tutoriel");
            View=TacticalCombatRuntimeDto.FromDomain(fight,CombatItemHelper.GetUsableBattleItems(Run,fight),Run);
            response=response with{Combat=View,Run=Leds.GameEngine.Application.Runs.Dtos.RunDto.FromDomain(Run)};
        }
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
