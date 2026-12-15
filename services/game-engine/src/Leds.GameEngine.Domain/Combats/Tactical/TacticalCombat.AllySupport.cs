namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    // Historical save fields, read only by the persistence mapper. Not a combat mechanic.
    public sealed record Interception(Guid ProtectedId, Guid ProtectorId);

    public bool AllySupportGranted { get; private set; }
    public bool AllySupportUsed { get; private set; }
    public Interception? ActiveInterception { get; private set; }
}
