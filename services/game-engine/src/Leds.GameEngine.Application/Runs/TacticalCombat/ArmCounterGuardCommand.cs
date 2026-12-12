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
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;
using MediatR;
using Leds.GameEngine.Domain.Combats.Tactical;
using FormationCombat = Leds.GameEngine.Domain.Combats.Tactical.TacticalCombat;

namespace Leds.GameEngine.Application.Runs.TacticalCombat;

public sealed record ArmCounterGuardCommand(Guid RunId, Guid PlayerId, Guid ActorId, Guid? ProtectedId = null, string? DestinationRank = null)
    : IRequest<TacticalCombatResponse>;

public sealed class ArmCounterGuardCommandHandler(
    IRunRepository runs,
    ITacticalEnemyTurnDriver enemies,
    ICombatResolutionService outcomes,
    IRewardOfferRepository rewards,
    IClock clock) : IRequestHandler<ArmCounterGuardCommand, TacticalCombatResponse>
{
    public async Task<TacticalCombatResponse> Handle(ArmCounterGuardCommand request, CancellationToken cancellationToken)
    {
        var run = await runs.GetByIdAsync(new RunId(request.RunId), cancellationToken);
        if (run is null || run.PlayerId != request.PlayerId)
            throw new NotFoundException("Run", request.RunId);

        var combat = run.RequireActiveTacticalCombat();
        SideBattleRank oldRank;
        SideBattleRank? destination = null;
        if (request.DestinationRank is { } value)
        {
            if (!SideBattleRanks.TryParse(value, out var rank))
                throw new ConflictException("Choisis un rang valide.");
            destination = rank;
        }
        Combatant porteur;
        try
        {
            oldRank = combat.PositionOf(request.ActorId).Rank;
            porteur = combat.ArmCounterGuard(request.ActorId, request.ProtectedId, destination);
        }
        catch (DomainException exception)
        {
            throw new ConflictException(exception.Message);
        }

        var ready = TacticalCombatEventDto.Skill(porteur.Id.Value, porteur.DisplayName,
            FormationCombat.CounterGuardSkillKey, FormationCombat.CounterGuardName, porteur.Id.Value, [],
            visual: TacticalActionVisual.Guard);
        var movement = oldRank != combat.RankOf(porteur)
            ? TacticalCombatEventDto.Move(porteur.Id.Value, porteur.DisplayName, combat.RankOf(porteur), oldRank)
                with { HeroicCues = [new("HeroicMobile", porteur.Id.Value)] }
            : null;
        var log = new CombatLogEntryDto(clock.UtcNow.UtcDateTime, "CounterGuardArmed",
            $"{porteur.DisplayName} se tient prêt à intercepter.", porteur.Id.Value,
            FormationCombat.CounterGuardSkillKey, [porteur.Id.Value]);
        var following = SideBattleTurn.Apply(combat, enemies);

        CombatDamageRecorder.Record(combat, following.Events, clock.UtcNow.UtcDateTime);
        run.SyncProtagonistCombatResources(porteur);
        var offer = await outcomes.ApplyOutcomeAsync(run, combat, clock.UtcNow, cancellationToken);
        await runs.UpdateAsync(run, cancellationToken);
        if (offer is not null)
            await rewards.AddAsync(run.Id, offer, cancellationToken);

        return new TacticalCombatResponse(RunDto.FromDomain(run),
            TacticalCombatRuntimeDto.FromDomain(combat, CombatItemHelper.GetUsableBattleItems(run, combat), run),
            [log, .. following.LogEntries], movement is null ? [ready, .. following.Events] : [movement, ready, .. following.Events]);
    }
}
