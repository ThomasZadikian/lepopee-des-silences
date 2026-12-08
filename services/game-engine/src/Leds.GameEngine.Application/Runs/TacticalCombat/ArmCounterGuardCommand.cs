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
using FormationCombat = Leds.GameEngine.Domain.Combats.Tactical.TacticalCombat;

namespace Leds.GameEngine.Application.Runs.TacticalCombat;

public sealed record ArmCounterGuardCommand(Guid RunId, Guid PlayerId, Guid ActorId, Guid? ProtectedId = null)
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
        Combatant porteur;
        try
        {
            porteur = combat.ArmCounterGuard(request.ActorId, request.ProtectedId);
        }
        catch (DomainException exception)
        {
            throw new ConflictException(exception.Message);
        }

        var ready = TacticalCombatEventDto.Skill(porteur.Id.Value, porteur.DisplayName,
            FormationCombat.CounterGuardSkillKey, FormationCombat.CounterGuardName, request.ProtectedId ?? porteur.Id.Value, [],
            visual: TacticalActionVisual.Guard);
        var log = new CombatLogEntryDto(clock.UtcNow.UtcDateTime, "CounterGuardArmed",
            $"{porteur.DisplayName} se tient prêt à intercepter.", porteur.Id.Value,
            FormationCombat.CounterGuardSkillKey, [porteur.Id.Value]);
        var following = SideBattleTurn.Apply(combat, enemies);

        run.PlayerState.SyncFromCombat(porteur.CurrentVitality, porteur.Guard, porteur.Mana, 0);
        var offer = await outcomes.ApplyOutcomeAsync(run, combat, clock.UtcNow, cancellationToken);
        await runs.UpdateAsync(run, cancellationToken);
        if (offer is not null)
            await rewards.AddAsync(run.Id, offer, cancellationToken);

        return new TacticalCombatResponse(RunDto.FromDomain(run),
            TacticalCombatRuntimeDto.FromDomain(combat, CombatItemHelper.GetUsableBattleItems(run, combat)),
            [log, .. following.LogEntries], [ready, .. following.Events]);
    }
}
