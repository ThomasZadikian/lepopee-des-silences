using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Events;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;
using MediatR;

namespace Leds.GameEngine.Application.Runs.TacticalCombat;

public sealed record CallAllySupportCommand(Guid RunId, Guid PlayerId, Guid ActorId, Guid TargetId)
    : IRequest<TacticalCombatResponse>;

public sealed class CallAllySupportCommandHandler(
    IRunRepository runs,
    ITacticalEnemyTurnDriver enemies,
    ICombatResolutionService outcomes,
    IRewardOfferRepository rewards,
    IClock clock) : IRequestHandler<CallAllySupportCommand, TacticalCombatResponse>
{
    public async Task<TacticalCombatResponse> Handle(CallAllySupportCommand request, CancellationToken ct)
    {
        var run = await runs.GetByIdAsync(new RunId(request.RunId), ct);
        if (run is null || run.PlayerId != request.PlayerId)
            throw new NotFoundException("Run", request.RunId);

        var combat = run.RequireActiveTacticalCombat();
        Domain.Combats.Tactical.TacticalCombat.Interception ward;
        try
        {
            ward = combat.CallAllySupport(request.ActorId, request.TargetId);
        }
        catch (DomainException exception)
        {
            throw new ConflictException(exception.Message);
        }
        var actor = combat.Allies.Single(ally => ally.Id.Value == request.ActorId);
        var target = combat.Allies.Single(ally => ally.Id.Value == ward.ProtectedId);
        var protector = combat.Allies.Single(ally => ally.Id.Value == ward.ProtectorId);
        var support = TacticalCombatEventDto.Ally(actor.Id.Value, actor.DisplayName,
            HallAllySupport.DisplayName, target.Id.Value, protector.Id.Value);
        var supportLog = new CombatLogEntryDto(clock.UtcNow.UtcDateTime, "AllyCalled",
            $"{actor.DisplayName} appelle la Gardienne du seuil : {protector.DisplayName} couvre {target.DisplayName}.",
            actor.Id.Value, null, [target.Id.Value, protector.Id.Value]);
        var following = SideBattleTurn.Apply(combat, enemies);

        CombatDamageRecorder.Record(combat, following.Events, clock.UtcNow.UtcDateTime);
        if (combat.Protagonist is { } protagonist)
            run.SyncProtagonistCombatResources(protagonist);

        var offer = await outcomes.ApplyOutcomeAsync(run, combat, clock.UtcNow, ct);
        await runs.UpdateAsync(run, ct);
        if (offer is not null)
            await rewards.AddAsync(run.Id, offer, ct);

        return new TacticalCombatResponse(RunDto.FromDomain(run),
            TacticalCombatRuntimeDto.FromDomain(combat, CombatItemHelper.GetUsableBattleItems(run, combat), run),
            [supportLog, .. following.LogEntries], [support, .. following.Events]);
    }
}
