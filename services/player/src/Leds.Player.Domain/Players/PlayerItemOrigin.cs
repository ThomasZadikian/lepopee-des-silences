namespace Leds.Player.Domain.Players;

public sealed record PlayerItemOrigin(string Kind, string? RoomName = null, string? ActorName = null);
