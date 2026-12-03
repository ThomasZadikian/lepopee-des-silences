using System.Security.Claims;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Api.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Leds.GameEngine.Api.DevTools;

/// <summary>Apply a narrower access policy only to the isolated map playtest runs.</summary>
public sealed class MapPlaytestAccessFilter(
    IRunRepository runs, IWebHostEnvironment environment, IConfiguration configuration) : IAsyncActionFilter
{
    private static readonly HashSet<string> AllowedActions = new(StringComparer.Ordinal)
    {
        nameof(RunsController.GetRunById),
        nameof(RunsController.GetCurrentTacticalCombat),
        nameof(RunsController.MoveParty),
        nameof(RunsController.AdvanceRoomActors),
        nameof(RunsController.EnterGridNode),
        nameof(RunsController.ResolveCurrentEvent),
        nameof(RunsController.ProgressRun),
        nameof(RunsController.ConfirmRoomExit),
        nameof(RunsController.MoveTacticalCombatant),
        nameof(RunsController.UseTacticalSkill),
        nameof(RunsController.EndTacticalTurn),
        nameof(RunsController.AbandonRun)
    };

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!context.ActionArguments.TryGetValue("runId", out var rawId) || rawId is not Guid runId)
        {
            await next();
            return;
        }

        var owner = await runs.GetMapPlaytestOwnerAsync(new RunId(runId), context.HttpContext.RequestAborted);
        if (!owner.HasValue)
        {
            await next();
            return;
        }

        var user = context.HttpContext.User;
        var subject = user.FindFirst("sub")?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!environment.IsDevelopment() ||
            !DevToolsOptions.FromConfiguration(configuration).Enabled ||
            user.Identity?.IsAuthenticated != true ||
            (!user.IsInRole("Developer") && !user.IsInRole("Administrator")) ||
            !Guid.TryParse(subject, out var playerId) || playerId != owner.Value)
        {
            context.Result = new NotFoundResult();
            return;
        }

        if (context.ActionDescriptor is not ControllerActionDescriptor action ||
            action.ControllerTypeInfo.AsType() != typeof(RunsController) ||
            !AllowedActions.Contains(action.MethodInfo.Name))
        {
            context.Result = new BadRequestObjectResult("Cette action n'est pas disponible dans un test de carte.");
            return;
        }
        await next();
    }
}
