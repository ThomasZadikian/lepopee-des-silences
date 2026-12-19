using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Runs.ConfirmRoomExit;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;

namespace Leds.GameEngine.Application.Runs.Spatial;

public interface ISpatialHallHimlitCombatPreparation
{
    Task<SpatialHallPreparedBattle> PrepareAsync(Run run, NodeId site, CancellationToken ct);
}

/// <summary>Builds and attaches the authored duel. The caller owns authority, receipts and commit.</summary>
public sealed class SpatialHallHimlitCombatPreparation(
    ICombatFactory combatFactory, ICatalogContentGateway catalog, ITacticalCombatFactory tacticalFactory,
    ITacticalEnemyTurnDriver enemyTurns, IClock clock) : ISpatialHallHimlitCombatPreparation
{
    public async Task<SpatialHallPreparedBattle> PrepareAsync(Run run, NodeId site, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(run);
        run.EnsureCanStartSpatialHallHimlit(site);
        var (duel, events) = await HallHimlitBattlePreparation.BuildAsync(run, site, spatial: true,
            combatFactory, catalog, tacticalFactory, enemyTurns, clock, ct);
        return new(duel, events);
    }
}
