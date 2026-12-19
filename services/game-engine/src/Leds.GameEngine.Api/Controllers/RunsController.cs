using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Api.Middleware;
using Leds.GameEngine.Application.Runs.Palace;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Application.Runs;
using Leds.GameEngine.Application.Runs.EntranceMerchant;
using Leds.GameEngine.Application.Runs.HallRest;
using Leds.GameEngine.Application.Runs.HallTreasure;
using System.Text.Json.Serialization;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Events;
using Leds.GameEngine.Application.Events.ChooseEventOption;
using Leds.GameEngine.Application.Runs.AbandonRun;
using Leds.GameEngine.Application.Runs.ConfirmPermanentItemSelection;
using Leds.GameEngine.Application.Runs.EmptyRunItemContainer;
using Leds.GameEngine.Application.Runs.SelectNode;
using Leds.GameEngine.Application.Runs.ExitMidRoom;
using Leds.GameEngine.Application.Runs.GetPermanentItemCandidates;
using Leds.GameEngine.Application.Runs.GetRunById;
using Leds.GameEngine.Application.Runs.GetOpenRunForPlayer;
using Leds.GameEngine.Application.Runs.GetRunInventory;
using Leds.GameEngine.Application.Runs.GetUpcomingRooms;
using Leds.GameEngine.Application.Runs.SwapGroundItem;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Application.Runs.ConfirmRoomExit;
using Leds.GameEngine.Application.Runs.PourRunItemLiquid;
using Leds.GameEngine.Application.Runs.ProgressRun;
using Leds.GameEngine.Application.Runs.RemovePalaceLaw;
using Leds.GameEngine.Application.Runs.UseCaliceInfini;
using Leds.GameEngine.Application.Runs.ResolveCurrentEvent;
using Leds.GameEngine.Application.Runs.ResumeRun;
using Leds.GameEngine.Application.Runs.SaveAndExitRun;
using Leds.GameEngine.Application.Runs.StartRun;
using Leds.GameEngine.Application.Runs.SyncPartyStats;
using Leds.GameEngine.Application.Runs.UseRunItem;
using Leds.GameEngine.Application.Runs.ChangeRunEquipment;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Rooms;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.Security.Claims;

namespace Leds.GameEngine.Api.Controllers;

[ApiController]
[Route("api/v2/runs")]
public sealed class RunsController : ControllerBase
{
    private readonly ISender _sender;

    private readonly SpatialRunStartup _spatialStartup;

    public RunsController(ISender sender, SpatialRunStartup spatialStartup)
    {
        _sender = sender;
        _spatialStartup = spatialStartup;
    }

    [HttpPost]
    [ProducesResponseType(typeof(StartRunResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<StartRunResponse>> StartRun(
        [FromBody] StartRunRequest request,
        CancellationToken cancellationToken)
    {
        var exploration = _spatialStartup.MenuStartMode;
        if (exploration == ExplorationMode.Spatial)
        {
            if (User.Identity?.IsAuthenticated != true) return Unauthorized();
            if (!SpatialRunBoundary.IsOwner(User, request.PlayerId)) return NotFound();
        }

        var command = new StartRunCommand(
            request.PlayerId,
            request.DifficultyLevel,
            request.CharacterId,
            ExplorationMode: exploration);

        var response = await _sender.Send(command, cancellationToken);

        return CreatedAtAction(
            nameof(GetRunById),
            new { runId = response.Run.Id },
            response);
    }

    [HttpGet("{runId:guid}")]
    [AllowsSpatialRun]
    [ProducesResponseType(typeof(GetRunByIdResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GetRunByIdResponse>> GetRunById(
        Guid runId,
        CancellationToken cancellationToken)
    {
        var query = new GetRunByIdQuery(runId);

        var response = await _sender.Send(query, cancellationToken);

        return Ok(response);
    }

    [Authorize]
    [HttpGet("{runId:guid}/rooms/{roomId:guid}/encounter-previews")]
    public async Task<ActionResult<HallEncounterPreviewsResponse>> GetEncounterPreviews(
        Guid runId, Guid roomId, CancellationToken cancellationToken)
    {
        var subject = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(subject, out var playerId)) return Unauthorized();
        return Ok(await _sender.Send(new GetHallEncounterPreviews(runId, roomId, playerId), cancellationToken));
    }

    [Authorize]
    [HttpPost("{runId:guid}/rooms/{roomId:guid}/entrance-merchant")]
    public async Task<ActionResult<OpenEntranceMerchantResponse>> OpenEntranceMerchant(
        Guid runId, Guid roomId, CancellationToken cancellationToken)
    {
        var subject = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(subject, out var playerId)) return Unauthorized();
        return Ok(await _sender.Send(new OpenEntranceMerchantCommand(runId, roomId, playerId), cancellationToken));
    }

    [Authorize]
    [HttpPost("{runId:guid}/palace/interactions")]
    public async Task<ActionResult<RunDto>> ResolvePalaceInteraction(
        Guid runId, [FromBody] PalaceDecision decision, CancellationToken cancellationToken)
    {
        var subject = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(subject, out var playerId)) return Unauthorized();
        return Ok(await _sender.Send(new ResolvePalace(runId, playerId, decision), cancellationToken));
    }

    [Authorize]
    [HttpPost("{runId:guid}/rooms/{roomId:guid}/exit-rest")]
    public async Task<ActionResult<RunDto>> UseHallExitRest(
        Guid runId, Guid roomId, CancellationToken cancellationToken)
    {
        var subject = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(subject, out var playerId)) return Unauthorized();
        return Ok(await _sender.Send(new UseHallExitRestCommand(runId, roomId, playerId), cancellationToken));
    }

    [Authorize]
    [HttpPost("{runId:guid}/rooms/{roomId:guid}/treasure/{nodeId:guid}")]
    public async Task<ActionResult<ClaimHallTreasureResponse>> ClaimHallTreasure(
        Guid runId, Guid roomId, Guid nodeId, CancellationToken cancellationToken)
    {
        var subject = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(subject, out var playerId)) return Unauthorized();
        return Ok(await _sender.Send(new ClaimHallTreasureCommand(runId, roomId, nodeId, playerId), cancellationToken));
    }

    [HttpGet("open")]
    [ProducesResponseType(typeof(GetOpenRunForPlayerResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<GetOpenRunForPlayerResponse>> GetOpenRunForPlayer(
        [FromQuery] Guid playerId,
        CancellationToken cancellationToken)
    {
        var response = await _sender.Send(
            new GetOpenRunForPlayerQuery(playerId),
            cancellationToken);

        // This lookup uses a query identity rather than the run id route value.
        if (response.Run is { ExplorationMode: "spatial" } spatial
            && !SpatialRunBoundary.IsOwner(User, spatial.PlayerId))
        {
            return Ok(new GetOpenRunForPlayerResponse(null));
        }

        return Ok(response);
    }

    [HttpPost("{runId:guid}/current-event/resolve")]
    [ProducesResponseType(typeof(ResolveCurrentEventResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ResolveCurrentEventResponse>> ResolveCurrentEvent(
        Guid runId,
        CancellationToken cancellationToken)
    {
        var command = new ResolveCurrentEventCommand(runId);

        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/progress")]
    [ProducesResponseType(typeof(ProgressRunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProgressRunResponse>> ProgressRun(
    Guid runId,
    CancellationToken cancellationToken)
    {
        var command = new ProgressRunCommand(runId);

        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/nodes/{nodeId:guid}/exit")]
    [ProducesResponseType(typeof(ConfirmRoomExitResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConfirmRoomExitResponse>> ConfirmRoomExit(
        Guid runId,
        Guid nodeId,
        CancellationToken cancellationToken,
        [FromQuery] Guid? completedDuelId = null)
    {
        var command = new ConfirmRoomExitCommand(runId, nodeId, completedDuelId);

        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/exit-mid-room")]
    [ProducesResponseType(typeof(ExitMidRoomResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExitMidRoomResponse>> ExitMidRoom(
    Guid runId,
    CancellationToken cancellationToken)
    {
        var command = new ExitMidRoomCommand(runId);

        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/abandon")]
    [AllowsSpatialRun]
    [ProducesResponseType(typeof(AbandonRunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AbandonRunResponse>> AbandonRun(
    Guid runId,
    CancellationToken cancellationToken)
    {
        var command = new AbandonRunCommand(runId);

        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/save-and-exit")]
    [ProducesResponseType(typeof(SaveAndExitRunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SaveAndExitRunResponse>> SaveAndExitRun(
    Guid runId,
    CancellationToken cancellationToken)
    {
        var command = new SaveAndExitRunCommand(runId);

        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/resume")]
    [ProducesResponseType(typeof(ResumeRunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ResumeRunResponse>> ResumeRun(
    Guid runId,
    CancellationToken cancellationToken)
    {
        var command = new ResumeRunCommand(runId);

        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/current-event/choice")]
    [ProducesResponseType(typeof(ChooseCurrentEventOptionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ChooseCurrentEventOptionResponse>> ChooseCurrentEventOption(
    Guid runId,
    [FromBody] ChooseCurrentEventOptionCommand request,
    CancellationToken cancellationToken)
    {
        Guid? authenticatedPlayerId = null;
        if (HallAllySupport.IsRequestChoice(request.ChoiceId))
        {
            var subject = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(subject, out var owner))
                return Unauthorized();
            authenticatedPlayerId = owner;
        }

        var command = new ChooseCurrentEventOptionCommand(
            runId,
            request.ChoiceId,
            authenticatedPlayerId);

        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpGet("{runId:guid}/inventory")]
    [AllowsSpatialRun]
    [ProducesResponseType(typeof(GetRunInventoryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GetRunInventoryResponse>> GetRunInventory(
        Guid runId,
        CancellationToken cancellationToken)
    {
        var query = new GetRunInventoryQuery(runId);

        var response = await _sender.Send(query, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/inventory/{itemId:guid}/use")]
    [Authorize]
    [ProducesResponseType(typeof(UseRunItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UseRunItemResponse>> UseRunItem(
        Guid runId,
        Guid itemId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] UseRunItemRequest? request,
        CancellationToken cancellationToken)
    {
        var subject = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(subject, out var playerId))
            return Unauthorized();

        var command = new UseRunItemCommand(runId, itemId, request?.TargetCharacterId, playerId);
        var response = await _sender.Send(command, cancellationToken);
        return Ok(response);
    }

    [HttpPost("{runId:guid}/party/{characterId:guid}/talents")]
    [Authorize]
    public async Task<ActionResult<ChangeRunTalentsResponse>> ChangeTalents(
        Guid runId, Guid characterId, [FromBody] ChangeRunTalentsRequest request,
        CancellationToken cancellationToken)
    {
        var subject = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(subject, out var playerId))
            return Unauthorized();

        return Ok(await _sender.Send(new ChangeRunTalentsCommand(
            runId, characterId, request.TalentKeys, playerId), cancellationToken));
    }

    [HttpPost("{runId:guid}/party/{characterId:guid}/equipment/{position}")]
    [Authorize]
    public async Task<ActionResult<ChangeRunEquipmentResponse>> ChangeEquipment(
        Guid runId, Guid characterId, string position, [FromBody] ChangeRunEquipmentRequest request,
        CancellationToken cancellationToken)
    {
        var subject = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(subject, out var playerId))
            return Unauthorized();

        return Ok(await _sender.Send(new ChangeRunEquipmentCommand(
            runId, characterId, position, request.ItemId, playerId, request.UpgradeFromKey), cancellationToken));
    }

    [HttpPost("{runId:guid}/inventory/{containerItemId:guid}/pour")]
    [ProducesResponseType(typeof(PourRunItemLiquidResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PourRunItemLiquidResponse>> PourRunItemLiquid(
        Guid runId,
        Guid containerItemId,
        [FromBody] PourRunItemLiquidRequest request,
        CancellationToken cancellationToken)
    {
        var command = new PourRunItemLiquidCommand(runId, containerItemId, request.LiquidItemId);
        var response = await _sender.Send(command, cancellationToken);
        return Ok(response);
    }

    [HttpPost("{runId:guid}/inventory/{containerItemId:guid}/empty")]
    [ProducesResponseType(typeof(EmptyRunItemContainerResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmptyRunItemContainerResponse>> EmptyRunItemContainer(
        Guid runId,
        Guid containerItemId,
        CancellationToken cancellationToken)
    {
        var command = new EmptyRunItemContainerCommand(runId, containerItemId);
        var response = await _sender.Send(command, cancellationToken);
        return Ok(response);
    }

    [HttpGet("{runId:guid}/upcoming-rooms")]
    [ProducesResponseType(typeof(GetUpcomingRoomsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GetUpcomingRoomsResponse>> GetUpcomingRooms(
        Guid runId,
        CancellationToken cancellationToken)
    {
        var query = new GetUpcomingRoomsQuery(runId);
        var response = await _sender.Send(query, cancellationToken);

        return Ok(response);
    }

    [HttpGet("{runId:guid}/permanent-item-candidates")]
    [ProducesResponseType(typeof(GetPermanentItemCandidatesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GetPermanentItemCandidatesResponse>> GetPermanentItemCandidates(
        Guid runId,
        CancellationToken cancellationToken)
    {
        var query = new GetPermanentItemCandidatesQuery(runId);
        var response = await _sender.Send(query, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/permanent-items/confirm")]
    [ProducesResponseType(typeof(ConfirmPermanentItemSelectionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConfirmPermanentItemSelectionResponse>> ConfirmPermanentItemSelection(
        Guid runId,
        [FromBody] ConfirmPermanentItemSelectionRequest request,
        CancellationToken cancellationToken)
    {
        var command = new ConfirmPermanentItemSelectionCommand(
            runId, request.ItemDefinitionKeys, request.CharacterId);
        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/palace-laws/{lawKey}/revoke")]
    [ProducesResponseType(typeof(RemovePalaceLawResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RemovePalaceLawResponse>> RemovePalaceLaw(
        Guid runId,
        string lawKey,
        CancellationToken cancellationToken)
    {
        var command = new RemovePalaceLawCommand(runId, lawKey);
        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/ground-items/{groundItemId:guid}/swap")]
    [ProducesResponseType(typeof(SwapGroundItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SwapGroundItemResponse>> SwapGroundItem(
        Guid runId,
        Guid groundItemId,
        [FromBody] SwapGroundItemRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _sender.Send(
            new SwapGroundItemCommand(runId, groundItemId, request.HeldItemId),
            cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Déplace le combattant tactique actif. Ne consomme pas son action.
    /// </summary>
    [HttpGet("{runId:guid}/tactical-combat")]
    [ProducesResponseType(typeof(TacticalCombatRuntimeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TacticalCombatRuntimeDto>> GetCurrentTacticalCombat(
        Guid runId,
        CancellationToken cancellationToken)
    {
        var response = await _sender.Send(
            new GetCurrentTacticalCombatQuery(runId), cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Tente de fuir depuis le rang arrière.
    /// </summary>
    [HttpPost("{runId:guid}/tactical-combat/flee")]
    [ProducesResponseType(typeof(TacticalCombatResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TacticalCombatResponse>> FleeSideBattle(
        Guid runId,
        [FromBody] FleeSideBattleRequest request,
        CancellationToken cancellationToken)
    {
        var command = new FleeSideBattleCommand(runId, request.ActorId);
        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/tactical-combat/rank")]
    [ProducesResponseType(typeof(TacticalCombatResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TacticalCombatResponse>> MoveSideBattleRank(
        Guid runId, [FromBody] MoveSideBattleRankRequest request, CancellationToken cancellationToken)
    {
        var response = await _sender.Send(new MoveSideBattleRankCommand(
            runId, request.Rank, request.ActorId), cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Utilise une compétence sur la cible choisie.
    /// </summary>
    [HttpPost("{runId:guid}/tactical-combat/skill")]
    [ProducesResponseType(typeof(TacticalCombatResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TacticalCombatResponse>> UseTacticalSkill(
        Guid runId,
        [FromBody] UseTacticalSkillRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UseTacticalSkillCommand(
            runId,
            request.SkillKey,
            request.TargetCombatantId,
            request.ConfirmVitalitySacrifice,
            request.ActorId,
            request.ChosenRegister);
        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/tactical-combat/counter-guard")]
    [Authorize]
    public async Task<ActionResult<TacticalCombatResponse>> ArmCounterGuard(
        Guid runId, [FromBody] ArmCounterGuardRequest request, CancellationToken cancellationToken)
    {
        var subject = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(subject, out var playerId))
            return Unauthorized();

        return Ok(await _sender.Send(new ArmCounterGuardCommand(
            runId, playerId, request.ActorId, request.ProtectedId, request.DestinationRank), cancellationToken));
    }

    /// <summary>
    /// Utilise un objet de l’inventaire partagé et consomme l’action.
    /// </summary>
    [HttpPost("{runId:guid}/tactical-combat/item")]
    [ProducesResponseType(typeof(TacticalCombatResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TacticalCombatResponse>> UseTacticalItem(
        Guid runId,
        [FromBody] UseTacticalItemRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _sender.Send(new UseTacticalItemCommand(
            runId,
            request.ItemId,
            request.TargetCombatantId, request.ActorId), cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Clôt le tour du combattant actif et joue les tours ennemis qui suivent. Sans corps :
    /// passer la main ne demande aucun paramètre.
    /// </summary>
    [HttpPost("{runId:guid}/tactical-combat/end-turn")]
    [ProducesResponseType(typeof(TacticalCombatResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TacticalCombatResponse>> EndTacticalTurn(
        Guid runId,
        CancellationToken cancellationToken,
        [FromQuery] Guid? actorId = null)
    {
        var response = await _sender.Send(new EndTacticalTurnCommand(runId, actorId), cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/nodes/{nodeId:guid}/enter")]
    [ProducesResponseType(typeof(SelectNodeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SelectNodeResponse>> SelectNode(
        Guid runId,
        Guid nodeId,
        CancellationToken cancellationToken)
    {
        var command = new SelectNodeCommand(runId, nodeId);
        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/sync-stats")]
    [ProducesResponseType(typeof(SyncPartyStatsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SyncPartyStatsResponse>> SyncPartyStats(
        Guid runId,
        CancellationToken cancellationToken)
    {
        var command = new SyncPartyStatsCommand(runId);
        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/calice-infini/use")]
    [ProducesResponseType(typeof(UseCaliceInfiniResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UseCaliceInfiniResponse>> UseCaliceInfini(
        Guid runId,
        [FromBody] UseCaliceInfiniRequest? request,
        CancellationToken cancellationToken)
    {
        var command = new UseCaliceInfiniCommand(runId, request?.TargetCombatantId);
        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }
}

/// <summary>
/// Lance une run avec le système de combat tactique.
/// </summary>
public sealed record StartRunRequest(
    [property: JsonRequired] Guid PlayerId,
    int? DifficultyLevel = null,
    Guid? CharacterId = null);


public sealed record SwapGroundItemRequest([property: JsonRequired] Guid HeldItemId);

public sealed record FleeSideBattleRequest(Guid? ActorId = null);

public sealed record MoveSideBattleRankRequest(string Rank, [property: JsonRequired] Guid ActorId);

public sealed record UseTacticalSkillRequest(
    string SkillKey,
    Guid? TargetCombatantId = null,
    bool ConfirmVitalitySacrifice = false,
    Guid? ActorId = null,
    string? ChosenRegister = null);

public sealed record UseTacticalItemRequest(
    [property: JsonRequired] Guid ItemId,
    Guid? TargetCombatantId = null,
    Guid? ActorId = null);

public sealed record UseRunItemRequest(Guid? TargetCharacterId);

public sealed record UseCaliceInfiniRequest(Guid? TargetCombatantId);

public sealed record ConfirmPermanentItemSelectionRequest(
    IReadOnlyCollection<string> ItemDefinitionKeys, Guid? CharacterId = null);

public sealed record PourRunItemLiquidRequest([property: JsonRequired] Guid LiquidItemId);

public sealed record ChangeRunEquipmentRequest(Guid? ItemId, string? UpgradeFromKey = null);
public sealed record ChangeRunTalentsRequest(IReadOnlyCollection<string>? TalentKeys);


public sealed record ArmCounterGuardRequest([property: JsonRequired] Guid ActorId, Guid? ProtectedId = null, string? DestinationRank = null);
