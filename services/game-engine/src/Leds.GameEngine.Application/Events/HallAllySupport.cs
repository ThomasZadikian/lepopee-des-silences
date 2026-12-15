namespace Leds.GameEngine.Application.Events;

/// <summary>Recognizes the retired option so legacy requests retain their ownership check.</summary>
public static class HallAllySupport
{
    private const string ChoiceKey = "run-action.request-hall-support";

    public static bool IsRequestChoice(string choiceId) =>
        string.Equals(choiceId, ChoiceKey, StringComparison.OrdinalIgnoreCase);
}
