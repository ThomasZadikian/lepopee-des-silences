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

    Task UpdateAsync(Run run, CancellationToken cancellationToken);

    Task ReplaceOpenMapPlaytestAsync(Run run, CancellationToken cancellationToken);

    Task<Guid?> GetMapPlaytestOwnerAsync(RunId runId, CancellationToken cancellationToken);

}
