using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.DevTools;
using Battle = Leds.GameEngine.Domain.Combats.Tactical.TacticalCombat;
using Leds.GameEngine.Domain.Runs;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Leds.GameEngine.Application.Runs.TacticalCombat;

public sealed class GetCurrentTacticalCombatQueryHandler
    : IRequestHandler<GetCurrentTacticalCombatQuery, TacticalCombatRuntimeDto>
{
    private readonly IRunRepository _runRepository;
    private readonly ICatalogContentGateway _catalog;
    private readonly ILogger<GetCurrentTacticalCombatQueryHandler> _logger;

    public GetCurrentTacticalCombatQueryHandler(IRunRepository runRepository, ICatalogContentGateway catalog,
        ILogger<GetCurrentTacticalCombatQueryHandler> logger)
    {
        _runRepository = runRepository;
        _catalog = catalog;
        _logger = logger;
    }

    public async Task<TacticalCombatRuntimeDto> Handle(
        GetCurrentTacticalCombatQuery request,
        CancellationToken cancellationToken)
    {
        var run = await _runRepository.GetByIdAsync(
            new RunId(request.RunId), cancellationToken);

        if (run is null)
            throw new NotFoundException("Run", request.RunId);

        if (run.ActiveTacticalCombat is null)
            throw new NotFoundException(
                $"No active tactical combat was found for run '{request.RunId}'.");

        var combat = run.ActiveTacticalCombat;
        var snapshot = TacticalCombatRuntimeDto.FromDomain(combat, CombatItemHelper.GetUsableBattleItems(run, combat));
        var keys = combat.Allies.Concat(combat.Enemies).SelectMany(unit => unit.Skills)
            .Select(skill => skill.Key).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (keys.Length == 0)
            return snapshot;

        if (DeveloperCombatTraining.IsTraining(run))
        {
            var descriptions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (keys.Contains(Battle.TrainingReferenceHeal))
                descriptions.Add(Battle.TrainingReferenceHeal,
                    "Rend 20 % des PV max à un allié. Indisponible à la prochaine activation du lanceur.");
            if (keys.Contains(Battle.TrainingOpeningStrike))
                descriptions.Add(Battle.TrainingOpeningStrike,
                    "Frappe le Grand mannequin uniquement à l’avant, quand son talent Faiblesse est déverrouillé. Contribue aux dégâts cumulés de l’ouverture.");
            return descriptions.Count == 0 ? snapshot : snapshot with { SkillDescriptions = descriptions };
        }

        // Descriptions are optional presentation data: a slow Catalog must not block resuming a fight.
        using var descriptionTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        descriptionTimeout.CancelAfter(TimeSpan.FromMilliseconds(400));
        try
        {
            var definitions = await _catalog.ListSkillDefinitionsByKeysAsync(keys, descriptionTimeout.Token);
            return snapshot with { SkillDescriptions = BattleSkillDescriptions.FromCatalog(definitions, keys) };
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogDebug(ex, "Could not load optional skill descriptions for combat {CombatId}.", snapshot.Id);
            return snapshot;
        }
    }
}
