namespace Leds.Player.Infrastructure.Persistence.Entities;

public sealed class PalaceShardDebitEntity
{
    public Guid PurchaseId { get; set; }
    public Guid PlayerId { get; set; }
    public int Amount { get; set; }
    public bool Succeeded { get; set; }
    public int RemainingBalance { get; set; }
    public DateTimeOffset DecidedAtUtc { get; set; }
}
