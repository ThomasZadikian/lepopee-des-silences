using Leds.Catalog.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Leds.Catalog.Infrastructure.Persistence;

/// <summary>Publishes the Hall entry and its canonical combat-only bestiary, not the historical catalogue.</summary>
public static class CatalogHallCombatLoopBootstrap
{
    internal const string HallKey = "room.halldentree";
    internal const string WorldKey = "palais";

    public static async Task ApplyAsync(CatalogDbContext context, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var hall = await context.RoomDefinitions.SingleOrDefaultAsync(room => room.Key == HallKey, ct);
        if (hall is null)
        {
            hall = new RoomDefinitionEntity
            {
                Id = Guid.NewGuid(), Key = HallKey, DisplayName = "Hall du Palais",
                Description = "Les voies du Hall convergent vers une porte qui ramène au Hall.",
                RoomFamily = "Palais intérieur", RoomRarity = "Common", Theme = "Welcome",
                MinDepth = 0, MaxDepth = null, BaseWeight = 1, ReachabilityMode = "Explicit",
                Version = "hall-combat-loop-1", Status = "Active", CreatedAtUtc = now, UpdatedAtUtc = now
            };
            context.RoomDefinitions.Add(hall);
        }

        var world = await context.WorldDefinitions.SingleOrDefaultAsync(w => w.Key == WorldKey, ct);
        if (world is null)
        {
            world = new WorldDefinitionEntity
            {
                Id = Guid.NewGuid(), Key = WorldKey, DisplayName = "Palais", EntryRoomDefinition = hall,
                Version = "hall-combat-loop-1", Status = "Active", CreatedAtUtc = now, UpdatedAtUtc = now
            };
            context.WorldDefinitions.Add(world);
        }
        // Keep the content of existing rows intact. The game generator specifically
        // controls the temporary Hall -> Hall route; there is no duplicated reachability edge.
        await context.SaveChangesAsync(ct);
        // The entry-world link and the room's world membership are distinct
        // foreign keys; assign membership after the entry and world exist.
        if (hall.WorldDefinitionId is null && world.EntryRoomDefinitionId == hall.Id)
        {
            hall.WorldDefinitionId = world.Id;
            await context.SaveChangesAsync(ct);
        }
        await CatalogDraftBootstrap.EnsureCharacterArchetypeAsync(context, ct);
        await CatalogHallResidentsBootstrap.ApplyAsync(context, ct);
        await CatalogHallWatcherBootstrap.ApplyAsync(context, ct);
        await CatalogHallStartingPartyBootstrap.ApplyAsync(context, ct);
        await CatalogHallStarterEquipmentBootstrap.ApplyAsync(context, ct);
    }
}
