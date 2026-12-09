using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Combats.EncounterDrafts;

public static class HallWatcherProfile
{
    public static CampaignEnemyProfile Create() => new()
    {
        EnemyKey = TacticalCombat.WatcherKey, MaxVitality = 90, InitialRank = SideBattleRank.Front,
        Innate = new("Regard protecteur", "Partage 25 % des dégâts de l’allié ciblé pendant 3 tours. Rafraîchit la durée des marques et DoT du Veilleur à chaque réapplication.",
            [TacticalCombat.WatcherWard, TacticalCombat.WatcherAttack]),
        Bands = [new(0, 5, 1, 7)],
        Branches =
        [
            new("Vigie",
            [
                new("Regard bienveillant", "Regard protecteur soigne également 5 % des PV maximum de l’allié ciblé."),
                new("Colère de la Vigie", "Quand un allié non protégé subit des dégâts, le Veilleur gagne +2 % de dégâts infligés, cumulable jusqu’à la fin du combat."),
                new("Veille obscure", "Si le Veilleur subit des dégâts en protégeant un allié, il éteint les bougies du Hall et réduit la précision des deux camps de 10 %."),
                new("Veille éternelle", "Subit +50 % de dégâts pendant 2 tours. S’il meurt sous cet effet, ses alliés subissent 15 % de dégâts en moins jusqu’à la fin du combat.",
                    [TacticalCombat.WatcherVigil], [TacticalCombat.WatcherAttack]),
                new("Dernière vigie", "Pendant Veille éternelle, Regard protecteur transfère 50 % des dégâts au lieu de 25 %. Le malus s’applique à la part du Veilleur."),
            ], Final()),
            new("Inquisition",
            [
                new("Inquisition", "Remplace Regard protecteur par une attaque physique de Déni contre un ennemi.", [TacticalCombat.WatcherInquisition], [TacticalCombat.WatcherWard]),
                new("Mise en accusation", "Une Inquisition réussie augmente les dégâts subis de 3 % par cumul. Chaque nouvelle application renouvelle la durée de 3 tours."),
                new("Inquisition éternelle", "Trois cumuls d’Inquisition se changent en +5 % de dégâts subis jusqu’à la fin du combat. Cumulable."),
                new("Aucun refuge", "Le Veilleur inflige 5 % de dégâts supplémentaires aux cibles sous Inquisition éternelle et peut les atteindre depuis n’importe quel rang."),
                new("Sentence transmise", "Un K.-O. par Inquisition sur une cible sous Inquisition éternelle transmet un cumul permanent à la prochaine autre cible touchée."),
            ], Final()),
            new("Clairvoyance",
            [
                new("Bouclier réflecteur", "Regard protecteur place un bouclier consommé au premier coup reçu ; il renvoie 5 % des dégâts encaissés."),
                new("Reflet réparateur", "Consommer le bouclier soigne tous les alliés vivants pour 1 % de leurs PV maximum."),
                new("Regard clairvoyant", "Révèle un ennemi : dégâts subis +4 %, vitesse −10 % pendant 3 tours.",
                    [TacticalCombat.WatcherSight], [TacticalCombat.WatcherAttack]),
                new("À la lumière", "Regard clairvoyant attire immédiatement la cible au premier rang."),
                new("Reflet accusateur", "Le bouclier renvoie 15 % au lieu de 5 % si l’attaquant est sous Regard clairvoyant."),
            ], Final()),
        ],
    };

    private static CampaignEnemyTalent Final() => new("Lanterne du Veilleur",
        "Une flamme bleue inflige des dégâts magiques de Déni et brûle pendant 5 tours à hauteur de 10 % des dégâts de l’impact par tour.",
        [TacticalCombat.WatcherLantern]);
}
