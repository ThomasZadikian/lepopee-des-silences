using System.Text.Json.Serialization;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Events.ChooseEventOption;
using Leds.GameEngine.Application.Runs.AbandonRun;
using Leds.GameEngine.Application.Runs.AdvanceRoomActors;
using Leds.GameEngine.Application.Runs.ChooseRoomNpcDialogueChoice;
using Leds.GameEngine.Application.Runs.ConfirmPermanentItemSelection;
using Leds.GameEngine.Application.Runs.EmptyRunItemContainer;
using Leds.GameEngine.Application.Runs.EnterGridNode;
using Leds.GameEngine.Application.Runs.ExitMidRoom;
using Leds.GameEngine.Application.Runs.GetPermanentItemCandidates;
using Leds.GameEngine.Application.Runs.GetRunById;
using Leds.GameEngine.Application.Runs.GetOpenRunForPlayer;
using Leds.GameEngine.Application.Runs.GetRunInventory;
using Leds.GameEngine.Application.Runs.GetRunReputation;
using Leds.GameEngine.Application.Runs.GetUpcomingRooms;
using Leds.GameEngine.Application.Runs.MoveParty;
using Leds.GameEngine.Application.Runs.InteractWithRoomNpc;
using Leds.GameEngine.Application.Runs.SwapGroundItem;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Application.Runs.Search;
using Leds.GameEngine.Application.Runs.ConfirmRoomExit;
using Leds.GameEngine.Application.Runs.PourRunItemLiquid;
using Leds.GameEngine.Application.Runs.ProgressRun;
using Leds.GameEngine.Application.Runs.RaiseNodeRisk;
using Leds.GameEngine.Application.Runs.RemovePalaceLaw;
using Leds.GameEngine.Application.Runs.UseCaliceInfini;
using Leds.GameEngine.Application.Runs.ResolveCurrentEvent;
using Leds.GameEngine.Application.Runs.ResumeRun;
using Leds.GameEngine.Application.Runs.SaveAndExitRun;
using Leds.GameEngine.Application.Runs.SetRoomRiskTier;
using Leds.GameEngine.Application.Runs.StartRun;
using Leds.GameEngine.Application.Runs.SyncPartySkills;
using Leds.GameEngine.Application.Runs.SyncPartyStats;
using Leds.GameEngine.Application.Runs.UseRunItem;
using Leds.GameEngine.Application.Runs.UseGrimoire;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Rooms;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Leds.GameEngine.Api.Controllers;

[ApiController]
[Route("api/v2/runs")]
public sealed class RunsController : ControllerBase
{
    private readonly ISender _sender;

    public RunsController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPost]
    [ProducesResponseType(typeof(StartRunResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<StartRunResponse>> StartRun(
        [FromBody] StartRunRequest request,
        CancellationToken cancellationToken)
    {
        var command = new StartRunCommand(
            request.PlayerId,
            request.DifficultyLevel,
            request.CharacterId);

        var response = await _sender.Send(command, cancellationToken);

        return CreatedAtAction(
            nameof(GetRunById),
            new { runId = response.Run.Id },
            response);
    }

    [HttpGet("{runId:guid}")]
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

    [HttpGet("open")]
    [ProducesResponseType(typeof(GetOpenRunForPlayerResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<GetOpenRunForPlayerResponse>> GetOpenRunForPlayer(
        [FromQuery] Guid playerId,
        CancellationToken cancellationToken)
    {
        var response = await _sender.Send(
            new GetOpenRunForPlayerQuery(playerId),
            cancellationToken);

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
        CancellationToken cancellationToken)
    {
        var command = new ConfirmRoomExitCommand(runId, nodeId);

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
        var command = new ChooseCurrentEventOptionCommand(
            runId,
            request.ChoiceId);

        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpGet("{runId:guid}/inventory")]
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
    [ProducesResponseType(typeof(UseRunItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UseRunItemResponse>> UseRunItem(
    Guid runId,
    Guid itemId,
    CancellationToken cancellationToken)
    {
        var command = new UseRunItemCommand(runId, itemId);
        var response = await _sender.Send(command, cancellationToken);
        return Ok(response);
    }

    [HttpPost("{runId:guid}/inventory/{itemId:guid}/read-grimoire")]
    [ProducesResponseType(typeof(UseGrimoireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UseGrimoireResponse>> UseGrimoire(
        Guid runId,
        Guid itemId,
        [FromBody] UseGrimoireRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _sender.Send(
            new UseGrimoireCommand(runId, itemId, request.CharacterId),
            cancellationToken);
        return Ok(response);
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

    [HttpGet("{runId:guid}/reputation")]
    [ProducesResponseType(typeof(GetRunReputationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GetRunReputationResponse>> GetRunReputation(
        Guid runId,
        CancellationToken cancellationToken)
    {
        var query = new GetRunReputationQuery(runId);
        var response = await _sender.Send(query, cancellationToken);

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

    [HttpPost("{runId:guid}/nodes/{nodeId:guid}/wager")]
    [ProducesResponseType(typeof(RaiseNodeRiskResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RaiseNodeRiskResponse>> RaiseNodeRisk(
        Guid runId,
        Guid nodeId,
        CancellationToken cancellationToken)
    {
        var command = new RaiseNodeRiskCommand(runId, nodeId);
        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    /// <summary>Room-wide difficulty selector: sets every still-available combat-flavored
    /// node in the current room to the chosen tier at once.</summary>
    [HttpPost("{runId:guid}/rooms/current/risk-tier")]
    [ProducesResponseType(typeof(SetRoomRiskTierResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SetRoomRiskTierResponse>> SetRoomRiskTier(
        Guid runId,
        [FromBody] SetRoomRiskTierRequest request,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<RiskTier>(request.Tier, ignoreCase: true, out var tier))
        {
            return BadRequest($"Unknown risk tier '{request.Tier}'.");
        }

        var command = new SetRoomRiskTierCommand(runId, tier);
        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/party/move")]
    [ProducesResponseType(typeof(MovePartyResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MovePartyResponse>> MoveParty(
        Guid runId,
        [FromBody] MovePartyRequest request,
        CancellationToken cancellationToken)
    {
        var command = new MovePartyCommand(runId, request.TargetX, request.TargetY);
        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/rooms/current/actors/advance")]
    [ProducesResponseType(typeof(AdvanceRoomActorsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdvanceRoomActorsResponse>> AdvanceRoomActors(
        Guid runId,
        [FromBody] AdvanceRoomActorsRequest request,
        CancellationToken cancellationToken)
    {
        if (!Enum.GetNames<ActorAdvanceMode>()
                .Contains(request.Mode, StringComparer.OrdinalIgnoreCase)
            || !Enum.TryParse<ActorAdvanceMode>(request.Mode, ignoreCase: true, out var mode))
        {
            return BadRequest($"Unknown actor advance mode '{request.Mode}'.");
        }

        var response = await _sender.Send(
            new AdvanceRoomActorsCommand(runId, mode),
            cancellationToken);
        return Ok(response);
    }

    [HttpPost("{runId:guid}/rooms/current/npcs/{roomNpcId:guid}/interact")]
    [ProducesResponseType(typeof(InteractWithRoomNpcResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InteractWithRoomNpcResponse>> InteractWithRoomNpc(
        Guid runId,
        Guid roomNpcId,
        CancellationToken cancellationToken)
    {
        var response = await _sender.Send(
            new InteractWithRoomNpcCommand(runId, roomNpcId),
            cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/rooms/current/npcs/{roomNpcId:guid}/dialogue/choices")]
    [ProducesResponseType(typeof(ChooseCurrentEventOptionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ChooseCurrentEventOptionResponse>> ChooseRoomNpcDialogueChoice(
        Guid runId,
        Guid roomNpcId,
        [FromBody] RoomNpcDialogueChoiceRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _sender.Send(
            new ChooseRoomNpcDialogueChoiceCommand(runId, roomNpcId, request.ChoiceId),
            cancellationToken);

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
    /// Searches the ground around the party for hidden nodes, spending movement budget.
    /// No body: the party can only ever search where it already stands.
    /// </summary>
    [HttpPost("{runId:guid}/party/search")]
    [ProducesResponseType(typeof(SearchResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SearchResponse>> Search(
        Guid runId,
        CancellationToken cancellationToken)
    {
        var command = new SearchCommand(runId);
        var response = await _sender.Send(command, cancellationToken);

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
    /// Déplace le combattant tactique actif sans consommer son action.
    /// </summary>
    [HttpPost("{runId:guid}/tactical-combat/move")]
    [ProducesResponseType(typeof(TacticalCombatResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TacticalCombatResponse>> MoveTacticalCombatant(
        Guid runId,
        [FromBody] MoveTacticalCombatantRequest request,
        CancellationToken cancellationToken)
    {
        var command = new MoveTacticalCombatantCommand(runId, request.TargetX, request.TargetY);
        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Fait agir le combattant tactique actif sur une case. Ne consomme pas son déplacement.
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
            request.TargetX,
            request.TargetY,
            request.ConfirmVitalitySacrifice);
        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Utilise un objet de l'inventaire partagé. L'objet consomme l'action, jamais le déplacement.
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
            request.TargetX,
            request.TargetY,
            request.TargetCombatantId), cancellationToken);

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
        CancellationToken cancellationToken)
    {
        var response = await _sender.Send(new EndTacticalTurnCommand(runId), cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/nodes/{nodeId:guid}/enter")]
    [ProducesResponseType(typeof(EnterGridNodeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EnterGridNodeResponse>> EnterGridNode(
        Guid runId,
        Guid nodeId,
        CancellationToken cancellationToken)
    {
        var command = new EnterGridNodeCommand(runId, nodeId);
        var response = await _sender.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{runId:guid}/sync-skills")]
    [ProducesResponseType(typeof(SyncPartySkillsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SyncPartySkillsResponse>> SyncPartySkills(
        Guid runId,
        CancellationToken cancellationToken)
    {
        var command = new SyncPartySkillsCommand(runId);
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

public sealed record MovePartyRequest(
    [property: JsonRequired] int TargetX,
    [property: JsonRequired] int TargetY);
public sealed record AdvanceRoomActorsRequest(string Mode);
public sealed record RoomNpcDialogueChoiceRequest(string ChoiceId);
public sealed record SwapGroundItemRequest([property: JsonRequired] Guid HeldItemId);
public sealed record SetRoomRiskTierRequest(string Tier);

public sealed record MoveTacticalCombatantRequest(
    [property: JsonRequired] int TargetX,
    [property: JsonRequired] int TargetY);

public sealed record UseTacticalSkillRequest(
    string SkillKey,
    [property: JsonRequired] int TargetX,
    [property: JsonRequired] int TargetY,
    bool ConfirmVitalitySacrifice = false);

public sealed record UseTacticalItemRequest(
    [property: JsonRequired] Guid ItemId,
    [property: JsonRequired] int TargetX,
    [property: JsonRequired] int TargetY,
    Guid? TargetCombatantId = null);

public sealed record UseGrimoireRequest([property: JsonRequired] Guid CharacterId);

public sealed record UseCaliceInfiniRequest(Guid? TargetCombatantId);

public sealed record ConfirmPermanentItemSelectionRequest(
    IReadOnlyCollection<string> ItemDefinitionKeys, Guid? CharacterId = null);

public sealed record PourRunItemLiquidRequest([property: JsonRequired] Guid LiquidItemId);
