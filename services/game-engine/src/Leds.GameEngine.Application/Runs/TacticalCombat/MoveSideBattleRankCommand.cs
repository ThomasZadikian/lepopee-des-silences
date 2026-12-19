using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;
using MediatR;

namespace Leds.GameEngine.Application.Runs.TacticalCombat;

public sealed record MoveSideBattleRankCommand(Guid RunId, string Rank, Guid ActorId)
    : IRequest<TacticalCombatResponse>;

public sealed class MoveSideBattleRankCommandHandler(
    IRunRepository runs,
    ITacticalEnemyTurnDriver enemyTurns,
    ICombatResolutionService resolution,
    IRewardOfferRepository rewards,
    IClock clock) : IRequestHandler<MoveSideBattleRankCommand, TacticalCombatResponse>
{
    public async Task<TacticalCombatResponse> Handle(
        MoveSideBattleRankCommand request, CancellationToken cancellationToken)
    {
        _ = ParseRank(request.Rank);
        var run = await runs.GetByIdAsync(new RunId(request.RunId), cancellationToken)
            ?? throw new NotFoundException("Run", request.RunId);
        var combat = run.RequireActiveTacticalCombat();
        var (reward, logs, events) = await ExecuteAsync(run, combat, request, cancellationToken);
        await runs.SaveTacticalOutcomeAsync(rewards, run, reward, cancellationToken);
        return new TacticalCombatResponse(
            RunDto.FromDomain(run),
            TacticalCombatRuntimeDto.FromDomain(combat, CombatItemHelper.GetUsableBattleItems(run, combat), run),
            logs, events);
    }

    internal async Task<(Domain.Rewards.RewardOffer? Reward, IReadOnlyCollection<CombatLogEntryDto> Logs,
        IReadOnlyList<TacticalCombatEventDto> Events)> ExecuteAsync(Run run,
        Domain.Combats.Tactical.TacticalCombat combat, MoveSideBattleRankCommand request, CancellationToken cancellationToken)
    {
        var rank = ParseRank(request.Rank);
        var actor = combat.Allies.FirstOrDefault(ally => ally.Id.Value == request.ActorId);

        if (combat.ActiveCombatantId != request.ActorId || actor is null || actor.IsDefeated)
            throw new ConflictException("Ce combattant ne peut pas se déplacer maintenant.");

        var previousRank = combat.RankOf(actor);
        combat.MoveActiveCombatantToRank(rank);
        var following = SideBattleTurn.Apply(combat, enemyTurns);
        var protagonist = combat.Protagonist;
        if (protagonist is not null)
            run.SyncProtagonistCombatResources(protagonist);

        var now = clock.UtcNow;
        CombatDamageRecorder.Record(combat, following.Events);
        var reward = await resolution.ApplyOutcomeAsync(run, combat, now, cancellationToken);

        var movement = new CombatLogEntryDto(now.UtcDateTime, "TacticalMove",
            $"{actor.DisplayName} change de rang.",
            request.ActorId, null, []);
        return (reward, [movement, .. following.LogEntries],
            [TacticalCombatEventDto.Move(request.ActorId, actor.DisplayName, rank, previousRank), .. following.Events]);
    }
    private static SideBattleRank ParseRank(string value) =>
        SideBattleRanks.TryParse(value, out var rank) ? rank
            : throw new ConflictException("Rang inconnu : avant, milieu ou arrière attendu.");
}
