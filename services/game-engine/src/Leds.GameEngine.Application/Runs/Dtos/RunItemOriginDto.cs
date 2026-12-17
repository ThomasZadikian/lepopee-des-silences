using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Runs.Dtos;

public sealed record RunItemOriginDto(string Kind, string? RoomName, string? ActorName)
{
    public static RunItemOriginDto? FromDomain(RunItemOrigin? origin) =>
        origin is null ? null : new(origin.Kind.ToString(), origin.RoomName, origin.ActorName);

    public RunItemOrigin? ToDomain() =>
        Enum.TryParse<RunItemOriginKind>(Kind, out var kind) && Enum.IsDefined(kind)
            ? new RunItemOrigin(kind, RoomName, ActorName) : null;
}
