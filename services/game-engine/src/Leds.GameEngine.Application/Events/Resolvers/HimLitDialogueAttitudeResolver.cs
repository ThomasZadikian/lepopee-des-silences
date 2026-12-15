namespace Leds.GameEngine.Application.Events.Resolvers;

/// <summary>Le dialogue de Him’Lit suit le nombre de rencontres, pas l’état des pièces.</summary>
public static class HimLitDialogueAttitudeResolver
{
    public static string ResolveNodeKey(int timesMet)
    {
        var palier = timesMet switch { <= 1 => 1, <= 4 => 2, _ => 3 };
        return $"rencontre-p{palier}-calme";
    }
}
