namespace Leds.GameEngine.Infrastructure.Players;

public sealed class PlayerGatewayOptions
{
    public const string SectionName = "PlayerGateway";

    public string BaseUrl { get; init; } = "http://localhost:5189";

    public string? InternalServiceKey { get; init; }

    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(5);
}
