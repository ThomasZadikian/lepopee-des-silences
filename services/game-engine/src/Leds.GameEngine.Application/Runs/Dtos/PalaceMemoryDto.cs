using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Runs.Dtos;

public sealed record PalaceMemoryDto(string Label, string Description)
{
    internal static PalaceMemoryDto? FromDomain(Run run)
    {
        if (!run.PalaceMemoryAvailable) return null;
        return run.PalaceMemory switch
        {
            PalaceMemoryState.RemembersFront => new("Formation repérée",
                "La Sentinelle privilégie l’Avant pour son Sceau. Tu peux quitter le rang marqué avant l’impact ou leurrer la Sentinelle avec un seul héros."),
            PalaceMemoryState.NoticingFront => new("Le Palais observe",
                "Le Palais a remarqué tes regroupements à l’Avant. Espace tes héros pour que le Palais oublie cette habitude."),
            _ => new("Le Palais écoute",
                "Il retient la formation de ton équipe au fil des combats. Aucune adaptation active."),
        };
    }
}
