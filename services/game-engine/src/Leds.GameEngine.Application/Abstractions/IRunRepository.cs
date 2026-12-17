using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Abstractions;

public interface IRunRepository
{
    Task AddAsync(Run run, CancellationToken cancellationToken);

    Task<Run?> GetByIdAsync(RunId runId, CancellationToken cancellationToken);

    Task<Run?> GetOpenByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken);

    Task<Run?> GetOpenByPlayerIdAsync(Guid playerId, RunMode mode, CancellationToken cancellationToken);

    Task<bool> HasActiveOrSuspendedAsync(Guid playerId, CancellationToken cancellationToken);

    Task<bool> HasActiveOrSuspendedAsync(Guid playerId, RunMode mode, CancellationToken cancellationToken);

    Task<PalaceWardrobeSnapshot?> GetLastPalaceWardrobeAsync(Guid playerId, CancellationToken cancellationToken);

    Task UpdateAsync(Run run, CancellationToken cancellationToken);

    Task UpdateWithRewardAsync(Run run, Domain.Rewards.RewardOffer offer, CancellationToken cancellationToken);
}


// Only equipment and forge materials cross a normal Hall traversal boundary.
public sealed record PalaceWardrobeSnapshot(IReadOnlyCollection<RunItem> Items,
    IReadOnlyCollection<PalaceWardrobeMember> Members, PalaceForgeReserve? Reserve,
    IReadOnlyCollection<PalaceForgeReserve>? ChromaticReserves = null);

public sealed record PalaceWardrobeMember(string DefinitionKey, IReadOnlyCollection<RunEquipmentAssignment> Assignments);

public sealed record PalaceForgeReserve(int Quantity, RunItemOrigin? Origin);
