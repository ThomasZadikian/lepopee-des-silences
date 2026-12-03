using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Abstractions;

public interface IRunGenerator
{
    string GeneratorVersion { get; }

    string MarkovMatrixVersion { get; }

    string GenerateSeed();

    Task<Room> GenerateInitialRoomAsync(
        string seed,
        CancellationToken cancellationToken = default);

    Task<Room> GenerateInitialRoomForWorldAsync(
        string seed,
        string worldKey,
        CancellationToken cancellationToken = default);

    Task<Room> GenerateNextRoomAsync(Run run, CancellationToken cancellationToken = default);

    /// <summary>Builds the graph for the named destination, or resolves an unnamed exit.</summary>
    Task<Room> GenerateSpecificRoomAsync(
        Run run,
        CatalogRoomDefinition? destination,
        CancellationToken cancellationToken = default);

    /// <summary>Previews a deterministic continuation without committing the player's choices.</summary>
    Task<IReadOnlyList<UpcomingRoomPreview>> PreviewUpcomingRoomNamesAsync(
        Run run,
        CancellationToken cancellationToken = default);
}

/// <summary>One forecasted room slot for the rest of the current floor.</summary>
public sealed record UpcomingRoomPreview(int RoomIndex, string? Key, string? DisplayName);
