using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;
using MediatR;

namespace Leds.GameEngine.Application.Runs.TacticalCombat;

public sealed record FleeSideBattleCommand(Guid RunId, Guid? ActorId = null)
    : IRequest<TacticalCombatResponse>;

public sealed class FleeSideBattleCommandHandler(IRunRepository runs, IClock clock)
    : IRequestHandler<FleeSideBattleCommand, TacticalCombatResponse>
{
    public async Task<TacticalCombatResponse> Handle(
        FleeSideBattleCommand request, CancellationToken cancellationToken)
    {
        var run = await runs.GetByIdAsync(new RunId(request.RunId), cancellationToken)
            ?? throw new NotFoundException("Run", request.RunId);
        var combat = run.RequireActiveTacticalCombat();
        var logs = Execute(run, combat, request);
        await runs.UpdateAsync(run, cancellationToken);

        return new TacticalCombatResponse(
            RunDto.FromDomain(run),
            TacticalCombatRuntimeDto.FromDomain(combat, CombatItemHelper.GetUsableBattleItems(run, combat), run),
            logs, []);
    }

    internal IReadOnlyCollection<CombatLogEntryDto> Execute(Run run,
        Domain.Combats.Tactical.TacticalCombat combat, FleeSideBattleCommand request)
    {
        var actor = combat.Allies.FirstOrDefault(ally => ally.Id.Value == combat.ActiveCombatantId);
        if (actor is null || actor.IsDefeated || (request.ActorId is { } expected && expected != actor.Id.Value))
            throw new ConflictException("Ce combattant n’a plus la main.");
        if (!combat.CanFlee)
            throw new ConflictException("La fuite n’est possible que depuis le rang arrière d’une rencontre ordinaire.");

        combat.Flee();
        if (combat.Protagonist is { } protagonist)
            run.SyncProtagonistCombatResources(protagonist);
        run.CapturePartyResources(combat.Allies);
        run.EscapeActiveCombat();
        var log = new CombatLogEntryDto(clock.UtcNow.UtcDateTime,
            "TacticalMove", "Le groupe se retire du combat.", actor.Id.Value, null, []);
        return [log];
    }
}
