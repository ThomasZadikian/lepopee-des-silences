namespace Leds.GameEngine.Application.DevTools;

/// <summary>
/// Historical combat implementations remain callable by the archive regression
/// harness, not by a deployed gameplay service. This is deliberately not a
/// configuration flag: normal service startup always registers the retired mode.
/// </summary>
public sealed record LegacyPalaceArchiveExecution(bool Enabled = false);
