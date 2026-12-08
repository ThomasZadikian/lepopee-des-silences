namespace Leds.GameEngine.Application.Players.Ports;

public interface IPlayerRunSnapshotGateway
{
    Task<PlayerRunSnapshot> GetRunSnapshotAsync(Guid playerId, CancellationToken cancellationToken);

    /// <summary>Reads character ownership for development training, where skills are fixture-provided.</summary>
    Task<PlayerRunSnapshot> GetTrainingRunSnapshotAsync(Guid playerId, CancellationToken cancellationToken)
        => GetRunSnapshotAsync(playerId, cancellationToken);
}