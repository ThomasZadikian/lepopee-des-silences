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
        if (!SideBattleRanks.TryParse(request.Rank, out var rank))
            throw new ConflictException("Rang inconnu : avant, milieu ou arrière attendu.");

        var run = await runs.GetByIdAsync(new RunId(request.RunId), cancellationToken)
            ?? throw new NotFoundException("Run", request.RunId);
        var combat = run.RequireActiveTacticalCombat();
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
        CombatDamageRecorder.Record(combat, following.Events, now.UtcDateTime);
        var reward = await resolution.ApplyOutcomeAsync(run, combat, now, cancellationToken);
        await runs.UpdateAsync(run, cancellationToken);
        if (reward is not null)
            await rewards.AddAsync(run.Id, reward, cancellationToken);

        var movement = new CombatLogEntryDto(now.UtcDateTime, "TacticalMove",
            $"{actor.DisplayName} change de rang.",
            request.ActorId, null, []);
        return new TacticalCombatResponse(
            RunDto.FromDomain(run),
            TacticalCombatRuntimeDto.FromDomain(combat, CombatItemHelper.GetUsableBattleItems(run, combat), run),
            [movement, .. following.LogEntries],
            [TacticalCombatEventDto.Move(request.ActorId, actor.DisplayName, rank, previousRank), .. following.Events]);
    }
}
