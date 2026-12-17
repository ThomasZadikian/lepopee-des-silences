using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Combats.EncounterDrafts;

public static class HallWatcherProfile
{
    public static CampaignEnemyProfile Create() => new()
    {
        EnemyKey = TacticalCombat.WatcherKey, MaxVitality = 90, InitialRank = SideBattleRank.Front,
        Innate = new("Regard protecteur", "Le Veilleur encaisse 25 % des dégâts qui auraient retiré des PV à l’allié ciblé, pendant 3 tours. Réappliquer ses marques et brûlures renouvelle leur durée. 15 mana. Recharge : 1 tour.",
            [TacticalCombat.WatcherWard, TacticalCombat.WatcherAttack]),
        Bands = [new(0, 5, 1, 7)],
        Branches =
        [
            new("Vigie",
            [
                new("Regard bienveillant", "Regard protecteur soigne également 5 % des PV maximum de l’allié ciblé."),
                new("Colère de la Vigie", "Quand un allié non protégé subit des dégâts, le Veilleur gagne +2 % de dégâts infligés, cumulable jusqu’à la fin du combat."),
                new("Veille obscure", "Si le Veilleur subit des dégâts pendant qu’il protège un allié, les bougies s’éteignent : −10 points de précision pour les deux camps."),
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
                new("Bouclier réflecteur", "Regard protecteur pose un bouclier de 3 tours. Au premier coup direct qui retire des PV ou de la garde, il renvoie 5 % des dégâts encaissés, puis disparaît."),
                new("Reflet réparateur", "Consommer le bouclier soigne tous les alliés vivants pour 1 % de leurs PV maximum."),
                new("Regard clairvoyant", "Sur un ennemi pendant 3 tours : +4 % de dégâts subis et −10 % de vitesse.",
                    [TacticalCombat.WatcherSight], [TacticalCombat.WatcherAttack]),
                new("À la lumière", "Regard clairvoyant attire immédiatement la cible au premier rang."),
                new("Reflet accusateur", "Le bouclier renvoie 15 % au lieu de 5 % si l’attaquant est sous Regard clairvoyant."),
            ], Final()),
        ],
    };

    private static CampaignEnemyTalent Final() => new("Lanterne du Veilleur",
        "Inflige des dégâts magiques de Déni. Si la cible survit et perd des PV, elle brûle pendant 5 tours : 10 % des PV retirés à l’impact par tour (minimum 1). 20 mana. Recharge : 4 tours.",
        [TacticalCombat.WatcherLantern]);
}
