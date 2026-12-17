using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.UnitTests.Common;

public sealed class StubRunRepository : IRunRepository
{
    private readonly Dictionary<Guid, Run> _runs = new();

    public Task AddAsync(Run run, CancellationToken cancellationToken)
    {
        _runs[run.Id.Value] = run;
        return Task.CompletedTask;
    }

    public Task<Run?> GetByIdAsync(RunId runId, CancellationToken cancellationToken)
    {
        _runs.TryGetValue(runId.Value, out var run);
        return Task.FromResult(run);
    }

    public Task<Run?> GetOpenByPlayerIdAsync(
        Guid playerId,
        CancellationToken cancellationToken) =>
        GetOpenByPlayerIdAsync(playerId, RunMode.Normal, cancellationToken);

    public Task<Run?> GetOpenByPlayerIdAsync(
        Guid playerId,
        RunMode mode,
        CancellationToken cancellationToken)
    {
        var run = _runs.Values.SingleOrDefault(candidate =>
            candidate.PlayerId == playerId &&
            candidate.Mode == mode &&
            candidate.Status is RunStatus.Active or RunStatus.Suspended);
        return Task.FromResult(run);
    }

    public Task<bool> HasActiveOrSuspendedAsync(
        Guid playerId,
        CancellationToken cancellationToken) =>
        HasActiveOrSuspendedAsync(playerId, RunMode.Normal, cancellationToken);

    public Task<bool> HasActiveOrSuspendedAsync(
        Guid playerId,
        RunMode mode,
        CancellationToken cancellationToken)
    {
        var exists = _runs.Values.Any(run =>
            run.PlayerId == playerId &&
            run.Mode == mode &&
            run.Status is RunStatus.Active or RunStatus.Suspended);
        return Task.FromResult(exists);
    }

    public Task<PalaceWardrobeSnapshot?> GetLastPalaceWardrobeAsync(Guid playerId, CancellationToken cancellationToken) =>
        Task.FromResult<PalaceWardrobeSnapshot?>(null);

    public Task UpdateAsync(Run run, CancellationToken cancellationToken)
    {
        _runs[run.Id.Value] = run;
        return Task.CompletedTask;
    }

    public Task UpdateWithRewardAsync(Run run, Leds.GameEngine.Domain.Rewards.RewardOffer offer,
        CancellationToken cancellationToken) => UpdateAsync(run, cancellationToken);

    public Task UpdateActiveCombatStateAsync(Run run, CancellationToken cancellationToken)
    {
        _runs[run.Id.Value] = run;
        return Task.CompletedTask;
    }
}
