using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;
using MediatR;

namespace Leds.GameEngine.Application.Runs.TacticalCombat;

/// <summary>
/// Clôt le tour du combattant actif, puis joue les tours ennemis jusqu'à ce qu'un allié
/// reprenne la main.
/// </summary>
/// <remarks>The server settles the handoff and returns a replayable event for each resolved action.</remarks>
public sealed class EndTacticalTurnCommandHandler
    : IRequestHandler<EndTacticalTurnCommand, TacticalCombatResponse>
{
    private readonly IRunRepository _runRepository;
    private readonly ITacticalEnemyTurnDriver _enemyTurns;
    private readonly ICombatResolutionService _combatResolution;
    private readonly IRewardOfferRepository _rewardOfferRepository;
    private readonly IClock _clock;

    public EndTacticalTurnCommandHandler(
        IRunRepository runRepository,
        ITacticalEnemyTurnDriver enemyTurns,
        ICombatResolutionService combatResolution,
        IRewardOfferRepository rewardOfferRepository,
        IClock clock)
    {
        _runRepository = runRepository;
        _enemyTurns = enemyTurns;
        _combatResolution = combatResolution;
        _rewardOfferRepository = rewardOfferRepository;
        _clock = clock;
    }

    public async Task<TacticalCombatResponse> Handle(
        EndTacticalTurnCommand request,
        CancellationToken cancellationToken)
    {
        var run = await _runRepository.GetByIdAsync(new RunId(request.RunId), cancellationToken)
            ?? throw new NotFoundException("Run", request.RunId);

        var combat = run.RequireActiveTacticalCombat();
        var (reward, logs, events) = await ExecuteAsync(run, combat, request, cancellationToken);
        await _runRepository.SaveTacticalOutcomeAsync(_rewardOfferRepository, run, reward, cancellationToken);

        return new TacticalCombatResponse(
            RunDto.FromDomain(run),
            TacticalCombatRuntimeDto.FromDomain(combat, CombatItemHelper.GetUsableBattleItems(run, combat), run),
            logs, events);
    }

    internal async Task<(RewardOffer? Reward, IReadOnlyCollection<CombatLogEntryDto> Logs,
        IReadOnlyList<TacticalCombatEventDto> Events)> ExecuteAsync(Run run,
        Domain.Combats.Tactical.TacticalCombat combat, EndTacticalTurnCommand request, CancellationToken cancellationToken)
    {

        if (combat.Enemies.Any(enemy => enemy.Id.Value == combat.ActiveCombatantId)
            || (request.ActorId is { } actorId && actorId != combat.ActiveCombatantId))
            throw new ConflictException("Ce combattant n’a plus la main.");

        // L'issue se fige à la fin du tour actif. La défaite a priorité si un
        // sacrifice élimine simultanément le dernier allié et le dernier ennemi.
        combat.FailIfAllAlliesDefeated();
        combat.CompleteIfAllEnemiesDefeated();

        IReadOnlyList<TacticalCombatEventDto> handoffTicks = [];
        if (combat.Status == CombatStatus.Active)
        {
            // Older saves can still point at an already-KO ally. The handoff can
            // skip that slot without giving it any action or consuming the next law.
            if (combat.ActiveCombatantId is { } activeId
                && combat.Allies.Any(ally => ally.Id.Value == activeId && !ally.IsDefeated)
                && !combat.TurnStateOf(activeId).HasActed)
            {
                combat.ConsumeBasicAttackRestriction();
            }
            combat.AdvanceToNextCombatant();
            handoffTicks = TacticalImpactRecorder.BuildTickEvents(combat);
        }

        var enemyTurns = combat.Status == CombatStatus.Active
            ? _enemyTurns.PlayWhileEnemyHasInitiative(combat)
            : new TacticalEnemyTurnsResult([], []);

        IReadOnlyList<TacticalCombatEventDto> events = [.. handoffTicks, .. enemyTurns.Events];

        CombatDamageRecorder.Record(combat, events);
        var protagonist = combat.Protagonist;
        if (protagonist is not null)
        {
            run.SyncProtagonistCombatResources(protagonist);
        }

        var rewardOffer = await _combatResolution.ApplyOutcomeAsync(
            run, combat, _clock.UtcNow, cancellationToken);

        return (rewardOffer, enemyTurns.LogEntries, events);
    }
}
