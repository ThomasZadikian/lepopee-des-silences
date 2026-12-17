using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.PalaceLaws;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Application.Runs.ChangeRunEquipment;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using MediatR;
using Leds.SharedBuildingBlocks.Time;

namespace Leds.GameEngine.Application.Runs.ConfirmRoomExit;

/// <summary>
/// "Valider la sortie" — replaces the old EnterInterlude + MoveToNextRoom pair. Walking onto
/// an Exit node (see NodeEventType.Exit) and confirming it generates the destination room —
/// lazily, only now, never at the moment the current room's exits were fixed — and performs
/// the transition. At the first Hall door the same interaction opens its guard encounter first.
/// </summary>
public sealed class ConfirmRoomExitCommandHandler
    : IRequestHandler<ConfirmRoomExitCommand, ConfirmRoomExitResponse>
{
    private readonly IRunRepository _runRepository;
    private readonly IRunGenerator _runGenerator;
    private readonly ICatalogContentGateway _catalogContentGateway;
    private readonly IAmbientPalaceLawPromulgator _palaceLawPromulgator;
    private readonly HallExitGuardEncounter? _hallGuard;

    public ConfirmRoomExitCommandHandler(
        IRunRepository runRepository,
        IRunGenerator runGenerator,
        ICatalogContentGateway catalogContentGateway,
        IAmbientPalaceLawPromulgator palaceLawPromulgator,
        IClock? clock = null,
        HallExitGuardEncounter? hallGuard = null)
    {
        _runRepository = runRepository;
        _runGenerator = runGenerator;
        _catalogContentGateway = catalogContentGateway;
        _palaceLawPromulgator = palaceLawPromulgator;
        _hallGuard = hallGuard;
    }

    public async Task<ConfirmRoomExitResponse> Handle(
        ConfirmRoomExitCommand request,
        CancellationToken cancellationToken)
    {
        var runId = new RunId(request.RunId);

        var run = await _runRepository.GetByIdAsync(runId, cancellationToken);

        if (run is null)
        {
            throw new NotFoundException("Run", request.RunId);
        }

        var exitNodeId = new NodeId(request.NodeId);
        CombatId? completedDuelId = request.CompletedDuelId is { } acknowledged ? new CombatId(acknowledged) : null;
        if (completedDuelId is { } duelId)
        {
            if (run.HasAcknowledgedHallDuelOutro(exitNodeId, duelId))
                return new ConfirmRoomExitResponse(RunDto.FromDomain(run));
            run.EnsureCanAcknowledgeHallDuelOutro(exitNodeId, duelId);
        }

        var leftRoom = run.CurrentRoom;
        var exitNode = leftRoom.GetNode(exitNodeId);

        if (exitNode.EventType != NodeEventType.Exit)
        {
            throw new DomainException("This node is not an exit.");
        }

        if (run.MustDefeatHallExitGuard && completedDuelId is null)
            return await (_hallGuard ?? throw new InvalidOperationException("Hall exit guard is not configured."))
                .OpenAsync(run, exitNode.Id, cancellationToken);

        // Valider avant de générer la pièce suivante, y compris si un butin reste à valider.
        if (completedDuelId is null
            && (run.HasActiveCombat || run.HasPendingRewardOffer || !leftRoom.AvailableNodes.Contains(exitNode)))
            throw new DomainException("Cette sortie n’est pas encore accessible.");

        // Re-resolve fresh rather than trusting a possibly-stale cached definition — the
        // catalog can change between when this exit was placed and when it's confirmed.
        var destination = await ResolveDestinationAsync(run, exitNode, cancellationToken);

        var nextRoom = await _runGenerator.GenerateSpecificRoomAsync(run, destination, cancellationToken);

        var previousRoomLawKeys = AmbientPalaceLawPromulgator.CaptureDepartureKeys(run);
        var leftWithoutCombat = !HasResolvedCombatNode(leftRoom);
        run.ConfirmRoomExit(exitNode.Id, nextRoom, applyRoomTraversalDrain: leftWithoutCombat, completedDuelId: completedDuelId);
        run.AssignAmbientWeatherForCurrentRoom();

        await _palaceLawPromulgator.PromulgateForRoomTransitionAsync(
            run, nextRoom, previousRoomLawKeys, cancellationToken);

        if (completedDuelId is null && !leftWithoutCombat && run.Mode == RunMode.Normal && run.GeneratorVersion == Room.InfiniteWayLayout
            && leftRoom.CatalogBinding is { Key: "room.halldentree" } hall
            && (run.RunItems.FirstOrDefault(item => item.DefinitionKey == PalaceEquipmentUpgrade.MaterialKey)
                ?.CanAddQuantity(1) ?? true))
        {
            var shard = await _catalogContentGateway.GetItemDefinitionByKeyAsync(
                PalaceEquipmentUpgrade.MaterialKey, cancellationToken);
            if (shard.IsSuccess)
                run.AddRunItem(CatalogRunItemMapper.Create(shard.Value, 1),
                    new RunItemOrigin(RunItemOriginKind.Exploration, hall.DisplayName));
        }

        run.CaptureRoomEntryState();
        await _runRepository.UpdateAsync(run, cancellationToken);

        return new ConfirmRoomExitResponse(RunDto.FromDomain(run));
    }

    private async Task<CatalogRoomDefinition?> ResolveDestinationAsync(
        Run run, MapNode exitNode, CancellationToken cancellationToken)
    {
        if (exitNode.ExitDestinationRoomKey is null)
        {
            // Legacy exit (no reachability graph at placement time) — GenerateSpecificRoomAsync
            // resolves this itself via the old per-theme weighted roll.
            return null;
        }

        var definitions = await _catalogContentGateway.ListRoomDefinitionsAsync(cancellationToken);
        var destination = definitions.FirstOrDefault(d =>
            string.Equals(d.Key, exitNode.ExitDestinationRoomKey, StringComparison.OrdinalIgnoreCase));

        // Old saves already contain the placeholder Hall → Hall node. Migrate
        // only that first Hall's passage, after verifying the scripted duel or
        // the actual exit state, not the saved graph or the party resources.
        if (run.HasHallExitGuard && destination is { Key: Room.HallCatalogKey }
            && destination.ReachableRoomKeys.Contains(Room.PalierCatalogKey))
        {
            var nextDepth = run.CurrentDepth + 1;
            var palier = definitions.FirstOrDefault(definition => definition.Key == Room.PalierCatalogKey
                && definition.MinDepth <= nextDepth && nextDepth <= definition.MaxDepth);
            if (palier is not null)
                return palier;
        }

        return destination
            ?? throw new DomainException(
                "This exit no longer leads anywhere — the catalog room it pointed to is gone.");
    }

    private static bool HasResolvedCombatNode(Room room)
    {
        return room.HallExitGuardDefeated || room.Nodes.Any(node =>
            node.State == NodeState.Resolved &&
            node.EventType is NodeEventType.Combat or NodeEventType.Elite
                or NodeEventType.RoomBoss or NodeEventType.FinalBoss);
    }
}
