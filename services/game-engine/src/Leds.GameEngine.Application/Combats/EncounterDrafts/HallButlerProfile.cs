using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Combats.EncounterDrafts;

public static class HallButlerProfile
{
    public static CampaignEnemyProfile Create() => new()
    {
        EnemyKey = TacticalCombat.ButlerKey, MaxVitality = 145, StartingGuard = 10, StartingEvasion = 5,
        InitialRank = SideBattleRank.Back,
        Bands = [new(0, 5, 1, 7)],
        Innate = new("Révérence", "Soigne chaque allié vivant de 5 % de ses PV max et lui donne +15 % de dégâts infligés pendant 3 tours. 15 mana. Recharge : 4 tours.", [TacticalCombat.ButlerBow]),
        Branches = [new("Service du Palais",
        [
            new("Révérence d’effroi", "Révérence touche aussi tous les héros : dégâts magiques d’Effroi, puissance 16.", [TacticalCombat.ButlerFearBow], [TacticalCombat.ButlerBow]),
            new("Entourage", "Chaque allié vivant réduit les dégâts subis par le Majordome de 15 %. Chaque allié qui meurt lui fait subir +5 % de dégâts jusqu’à la fin du combat. Si cet allié meurt sous Révérence, le Majordome gagne aussi +5 % d’attaque physique et magique. Les bonus et malus de mort sont cumulables."),
            new("Appel du Hall", "Invoque jusqu’à deux Porteurs de Plateau communs, dans les places libres, au niveau du Majordome −1 (min. 1). 0 mana. Recharge : 4 tours.", [TacticalCombat.ButlerCall]),
            new("En retrait", "Le Majordome reste à l’Arrière tant qu’au moins un autre allié est vivant."),
            new("Un peu de thé ?", "Soigne un allié de 25 % de ses PV max et augmente son attaque physique et magique de 10 %, ou inflige des dégâts magiques de Déni (puissance 25) à un héros et augmente de 10 % les dégâts qu’il subit. Bonus et malus : 3 tours. 25 mana. Recharge : 5 tours.", [TacticalCombat.ButlerTea]),
        ], new("Bienvenue", "Les héros infligent 15 % de dégâts supplémentaires et en subissent 25 % de plus jusqu’à la fin du combat."))],
    };
}
