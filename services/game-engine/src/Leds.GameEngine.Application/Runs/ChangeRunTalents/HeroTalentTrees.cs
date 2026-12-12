using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Runs.ChangeRunTalents;

public sealed record HeroTalentNode(string Key, string Name, string Description);
public sealed record HeroTalentBranch(string Name, IReadOnlyList<HeroTalentNode> Talents);
public sealed record HeroTalentTree(HeroTalentNode Innate, IReadOnlyList<HeroTalentBranch> Branches, HeroTalentNode? Capstone, HeroTalentNode? Heroic = null, IReadOnlyList<HeroTalentNode>? HeroicContinuation = null)
{
    public IReadOnlyCollection<string> ValidateSelection(IReadOnlyCollection<string>? requested)
    {
        if (requested is null || requested.Count > 6 + (Heroic is null ? 0 : 1 + (HeroicContinuation?.Count ?? 0)) || requested.Any(string.IsNullOrWhiteSpace))
            throw InvalidSelection();
        var keys = requested.ToHashSet(StringComparer.Ordinal);
        if (keys.Count != requested.Count)
            throw InvalidSelection();
        var hasCapstone = Capstone is { } capstone && keys.Remove(capstone.Key);
        var hasHeroic = Heroic is { } heroic && keys.Remove(heroic.Key);
        var heroicPrefix = new List<string>();
        foreach (var node in HeroicContinuation ?? [])
        {
            if (!keys.Remove(node.Key)) break;
            heroicPrefix.Add(node.Key);
        }
        if ((hasHeroic && !hasCapstone) || (heroicPrefix.Count > 0 && !hasHeroic))
            throw InvalidSelection();
        if (keys.Count == 0 && !hasCapstone)
            return [];
        foreach (var branch in Branches)
        {
            var prefix = branch.Talents.Take(keys.Count).Select(node => node.Key).ToArray();
            if (keys.SetEquals(prefix) && (!hasCapstone || prefix.Length == branch.Talents.Count))
                return hasHeroic ? [.. prefix, Capstone!.Key, Heroic!.Key, .. heroicPrefix]
                    : hasCapstone ? [.. prefix, Capstone!.Key] : prefix;
        }
        throw InvalidSelection();
    }

    private static ConflictException InvalidSelection() =>
        new("Choisis les talents d’une seule branche, dans l’ordre. Le talent final nécessite les cinq talents de la branche. Les talents héroïques se suivent dans l’ordre et nécessitent le talent final.");
}

public static class HeroTalentTrees
{
    private static HeroTalentBranch Branch(string name, string key, params (string Name, string Description)[] talents) =>
        new(name, talents.Select((talent, index) => new HeroTalentNode(
            $"{key}.{index + 1}", talent.Name, talent.Description)).ToArray());

    public static HeroTalentTree? For(string definitionKey) => definitionKey.ToLowerInvariant() switch
    {
        "character.mane" => Mane,
        "character.mina" => Mina,
        "character.thomas" => Thomas,
        "character.player.self" or "archetype.porteur" => Porteur,
        _ => null
    };

    public static CounterGuardTalents CounterGuardFor(IEnumerable<string> keys)
    {
        var upgrades = CounterGuardTalents.None;
        foreach (var key in keys)
        {
            if (key == Porteur.Heroic!.Key)
            {
                upgrades |= CounterGuardTalents.LastOath;
                continue;
            }
            if (Array.FindIndex(Porteur.HeroicContinuation!.ToArray(), node => node.Key == key) is var heroic && heroic >= 0)
            {
                upgrades |= (CounterGuardTalents)(1 << (17 + heroic));
                continue;
            }
            if (key == Porteur.Capstone!.Key)
            {
                upgrades |= CounterGuardTalents.Frenzy;
                continue;
            }
            for (var branch = 0; branch < Porteur.Branches.Count; branch++)
            for (var rank = 0; rank < Porteur.Branches[branch].Talents.Count; rank++)
            {
                if (Porteur.Branches[branch].Talents[rank].Key == key)
                    upgrades |= (CounterGuardTalents)(1 << (3 * rank + branch));
            }
        }
        return upgrades;
    }

    private static readonly HeroTalentTree Thomas = new(
        new(ThomasTalents.Analyst, "Analyste", "Inflige de légers dégâts magiques de Mémoire (puissance 8) et révèle la fiche de la cible pour ce combat. Coût : 8 mana."),
        [
            Branch("Branche 1", "thomas.branch-1",
                ("Point faible", "Les techniques de Thomas contre un ennemi qu’il a analysé deviennent super efficaces, sans contourner ses immunités."),
                ("Faille partagée", "L’ennemi analysé subit 5 % de dégâts directs supplémentaires de tous les alliés."),
                ("Lecture défensive", "Si le type naturel de l’ennemi analysé est super efficace contre Thomas, ses techniques super efficaces contre Thomas deviennent neutres."),
                ("Érudition", "Analyse tous les ennemis du rang visé sans infliger de dégâts. Coût : 14 mana. Recharge : 2 tours."),
                ("Connaissance durable", "Le type d’ennemi analysé reste connu d’une traversée à l’autre. La fiche est accessible dès la rencontre ; les bonus de combat exigent une nouvelle analyse.")),
            Branch("Branche 2", "thomas.branch-2",
                ("Analyse alliée", "Analyste peut cibler un autre allié. Pendant 4 de ses tours, il subit 15 % de dégâts directs neutres ou super efficaces en moins."),
                ("Lien mutuel", "Lie Thomas à un allié déjà analysé pour 4 tours de Thomas. Quand l’un touche directement un ennemi, l’autre frappe cette même cible si elle est en vie et qu’il peut agir. Une fois par action. Coût : 14 mana. Recharge : 3 tours."),
                ("Attaque mutuelle", "L’attaque de soutien de l’allié devient super efficace sans contourner les immunités."),
                ("Altération", "Change l’affinité de l’ennemi au type choisi pour 3 de ses tours. Coût : 18 mana. Recharge : 3 tours."),
                ("Techniques neutralisées", "Un ennemi sous Altération conserve l’affinité choisie mais toutes ses techniques deviennent neutres."))
        ],
        null);

    private static readonly HeroTalentTree Mane = new(
        new("skill.mane.compassion", "Compassion", "Soigne un allié de 15 % de ses PV max ou inflige des dégâts magiques de Rupture à un ennemi (puissance 16). Coût : 14 mana."),
        [
            Branch("Branche 1", "mane.branch-1",
                ("Compassion renforcée", "Le soin direct passe à 20 % des PV max de la cible. Les dégâts augmentent de 5 %."),
                ("Soin sur la durée", "Ajoute un soin égal à 50 % du soin calculé, réparti sur 5 tours. Coûte 3 mana de plus."),
                ("Restauration de mana", "Soigner un allié déjà sous un soin sur la durée lui rend 10 % de son mana max."),
                ("Vengeance", "Pendant 3 tours de Mané, un ennemi qui touche directement un allié sous soin sur la durée subit l’équivalent de son prochain soin périodique. Coût : 18 mana. Recharge : 3 tours."),
                ("Vengeance prolongée", "Un ennemi touché par Vengeance perd 1 % de ses PV max par tour pendant 5 tours.")),
            Branch("Branche 2", "mane.branch-2",
                ("Dégâts de rang", "Les autres ennemis du rang de la cible subissent 25 % des dégâts infligés par Compassion."),
                ("Dégâts sur la durée", "Chaque ennemi touché par Compassion subit 10 % des PV qu’il a perdus par tour pendant 3 tours."),
                ("Compassion amplifiée", "Le soin passe à 25 % des PV max de la cible. Les dégâts augmentent de 10 %. Coûte 3 mana de plus."),
                ("Pitié", "Inflige des dégâts magiques de Rupture (puissance 34) à l’ennemi vivant aux PV restants les plus bas. Coût : 20 mana. Recharge : 2 tours."),
                ("Coup fatal de Pitié", "Si Pitié met sa cible K.-O., Mané récupère 25 % de son mana max et chaque allié vivant récupère 5 % de ses PV max.")),
            Branch("Branche 3", "mane.branch-3",
                ("Soin de groupe", "En mode soin, chaque allié vivant récupère 6 % de ses PV max."),
                ("Protection du groupe", "Les alliés soignés par Compassion subissent 5 % de dégâts en moins pendant 2 tours."),
                ("Soin de groupe renforcé", "Chaque allié vivant récupère 10 % de ses PV max et 2 % de son mana max. Coûte 4 mana de plus."),
                ("Amour fraternel", "Soigne un allié de 25 % de ses PV max. Pendant 2 tours, il subit −10 % de dégâts et inflige +10 % de dégâts. Coût : 25 mana. Recharge : 3 tours."),
                ("Focus combiné", "Un allié qui bénéficie des deux protections gagne 25 % de focus pendant 3 tours."))
        ],
        new("mane.final", "Jugement", "Rend 25 % des PV et du mana max à tous les alliés vivants. Inflige des dégâts magiques de Rupture (puissance 30) à tous les ennemis vivants. Coût : 25 mana. Recharge : 4 tours."));

    private static readonly HeroTalentTree Mina = new(
        new("skill.mina.stand-proud", "Stand Proud", "Invoque un compagnon qui frappe un ennemi, quel que soit son rang. Inflige des dégâts magiques de Folie (puissance 18). Coût : 12 mana."),
        [
            Branch("Killer Queen", "mina.killer-queen",
                ("Bombe", "Place une bombe sur l’ennemi touché. Après 3 tours, elle inflige 50 % des dégâts de l’attaque d’origine."),
                ("Propagation", "À l’explosion, une bombe se propage aux autres ennemis du même rang et des rangs adjacents. Elle explose après 2 tours pour 25 % des dégâts de l’explosion initiale, sans autre propagation."),
                ("Bombes cumulées", "Frapper une cible déjà porteuse d’une bombe en ajoute une qui explose en même temps pour les mêmes dégâts. Cumulable."),
                ("Miniature", "Place une miniature sur un ennemi. S’il attaque Mina, elle explose avant l’impact, lui inflige les dégâts d’une attaque normale de Mina et réduit de 25 % les dégâts infligés à Mina par cette attaque. Coût : 16 mana. Recharge : 3 tours."),
                ("Détonations répétées", "Après l’explosion de la miniature, la cible subit 25 % des dégâts de la détonation tous les 3 tours jusqu’à la fin du combat.")),
            Branch("The World", "mina.the-world",
                ("Portée normale", "Stand Proud inflige 15 % de dégâts supplémentaires et reprend une portée normale. Mina gagne 10 % de vitesse et de défense physique et magique."),
                ("Ralentissement", "La cible touchée par Stand Proud perd 25 % de vitesse et subit 10 % de dégâts supplémentaires pendant 2 tours."),
                ("Ralentissement cumulé", "Un ennemi ralenti par Stand Proud qui tente d’attaquer Mina perd 10 % de vitesse supplémentaires tant que le ralentissement initial est actif. Cumulable."),
                ("The World", "Chaque ennemi perd son prochain tour. Stand Proud retrouve sa portée maximale jusqu’à la fin du prochain tour de Mina. Coût : 25 mana. Recharge : 5 tours."),
                ("Vulnérabilité temporelle", "Chaque impact sur un ennemi affecté par The World augmente de 5 % les dégâts qu’il subit pendant 2 tours. Cumulable ; ne prolonge pas l’étourdissement.")),
            Branch("Crazy Diamond", "mina.crazy-diamond",
                ("Attaque et vitesse", "Mina gagne 25 % d’attaque magique et 15 % de vitesse."),
                ("Soin de Stand Proud", "Stand Proud peut soigner un allié de 10 % de ses PV max. Sous 35 % des PV max de Mina, il applique un malus aléatoire : −10 % d’attaque pendant 2 tours, perte de 1 % des PV max par tour pendant 5 tours, ou déplacement d’un rang au début du tour."),
                ("Soin sans malus", "Un allié soigné par Stand Proud sans effet secondaire gagne 5 % d’attaque pendant 2 tours."),
                ("Restauration", "Inflige des dégâts magiques de Folie (puissance 24). Pendant 3 tours, la cible ne peut pas changer de rang volontairement et subit +15 % de dégâts. Coût : 15 mana. Recharge : 3 tours."),
                ("Retour à l’avant", "Une cible immobilisée par Restauration est ramenée à l’Avant."))
        ],
        new("mina.final", "Gold expérience", "Soigne un allié de 5 % de ses PV max par tour ou inflige à un ennemi 2 % de ses PV max par tour. Cumulable jusqu’à la fin du combat. Si Mina a moins de 10 % de ses PV max, annule plutôt le prochain impact direct ou de zone sur Mina et renvoie 10 % des dégâts annulés à l’attaquant. Coût : 25 mana. Recharge : 4 tours."));

    private static readonly HeroTalentTree Porteur = new(
        new(Domain.Combats.Tactical.TacticalCombat.CounterGuardSkillKey, "Contre-garde", "Dépense une action sans désigner de cible. Jusqu’au prochain tour du Porteur, détourne le premier coup direct monocible qui touche un autre allié vivant, physique ou magique. Riposte seulement à un coup physique de mêlée si le Porteur peut agir. Sans riposte, la fin de la garde ou de sa fenêtre de réaction donne +5 % d’Élan de garde cumulatif pour le prochain impact direct réussi, Attaque de base et ripostes comprises."),
        [
            Branch("Effroi", "porteur.effroi",
                ("Interposition", "À l’interception, le Porteur prend le rang initial de l’allié protégé."),
                ("Déplacement défensif", "Après un changement de rang : +10 % de vitesse de base et −5 % de dégâts subis jusqu’à la fin du prochain tour du Porteur."),
                ("Bond", "Du Milieu ou de l’Arrière, frappe un ennemi hors de portée à 75 % des dégâts normaux. Applique Exposé : +10 % de dégâts physiques subis jusqu’à la fin de son prochain tour."),
                ("Hyper attentif", "Tant qu’il est Exposé après Bond, le Porteur gagne 10 points d’évasion."),
                ("Bond de rang", "Bond devient une technique ciblant tous les ennemis d’un rang, quelle que soit la position du Porteur.")),
            Branch("Rupture", "porteur.rupture",
                ("Garde ferme", "Le Porteur subit 10 % de dégâts en moins sur le coup intercepté. Contre-garde couvre toujours tous les autres alliés vivants, sans choix de cible."),
                ("Seconde ouverture", "Après une interception sans riposte immédiate, de l’activation suivante jusqu’avant le prochain tour du Porteur, la première attaque physique de mêlée réussie contre un autre allié déclenche une riposte à 50 %, sans détourner cette attaque."),
                ("Double riposte", "Après une riposte, frappe à nouveau la même cible vivante à 25 % des dégâts d’une riposte normale."),
                ("Garde collective", "La riposte de Seconde ouverture donne Protection arrière à tous les alliés vivants, Porteur compris, pour leurs 2 prochaines activations."),
                ("Rafale", "Frappe un ennemi trois fois à 75 % des dégâts normaux. Déchaîné donne +2 % de dégâts et de vitesse, cumulable pendant 2 tours. Recharge : 1 tour.")),
            Branch("Déni", "porteur.deni",
                ("Repli couvert", "Après l’interception, l’allié dont le coup a été détourné recule d’un rang sans dépenser d’action. Déjà à l’Arrière, il y reste."),
                ("Protection arrière", "Les alliés vivants derrière le Porteur subissent 10 % de dégâts en moins tant qu’il est vivant."),
                ("Partage des dégâts", "Sur un coup physique direct contre un allié derrière le Porteur : 75 % pour l’allié, 15 % pour le Porteur et 10 % annulés."),
                ("Garde solidaire", "Avec au moins 2 autres alliés sous Protection arrière, encaisser un coup donne au Porteur −25 % de dégâts subis pour 2 tours, après le coup déclencheur."),
                ("Dernier rempart", "Augmente les PV max et les deux défenses de 25 % et réduit les dégâts subis de 20 % pendant 5 tours."))
        ],
        new("porteur.final", "Frénésie", "Pendant 2 tours : +25 % de dégâts infligés, +12,5 % de dégâts subis. Contre-garde annule seulement les coups physiques interceptés et double sa riposte immédiate. La magie interceptée est encaissée normalement. Recharge : 5 tours."),
        new(Domain.Combats.Tactical.TacticalCombat.LastOathTalentKey, Domain.Combats.Tactical.TacticalCombat.LastOathName, Domain.Combats.Tactical.TacticalCombat.LastOathDescription),
        [
            new("porteur.heroic.2", "Garde mobile", "Contre-garde permet de rester sur place ou de changer de rang dans la même action, sans choisir d’allié."),
            new("porteur.heroic.3", "Garde du dernier souffle", "Le premier coup intercepté qui mettrait le Porteur K.-O. le laisse à 1 PV. Une fois par combat."),
            new("porteur.heroic.4", "Reprise", "Une riposte réussie rend 5 points de garde au Porteur. Une fois par réaction, même avec Double riposte."),
            new("porteur.heroic.5", "Maîtrise de branche", "Effroi : un K.-O. par Bond enlève Exposé. Rupture : le troisième impact de Rafale retire jusqu’à 5 points de garde supplémentaires. Déni : Dernier rempart bloque le premier déplacement forcé pendant son effet."),
            new("porteur.heroic.6", "Frénésie maîtrisée", "Le malus de Frénésie passe à +5 % de dégâts subis tant qu’une garde est préparée, coup intercepté compris."),
            new("porteur.heroic.7", "Second souffle", "Intercepter un coup destiné à un allié sous 25 % de ses PV prolonge Frénésie d’un tour. Une fois par Frénésie."),
            new("porteur.heroic.8", "Onde de rempart", "Dernier serment repousse d’un rang chaque ennemi touché, sauf s’il est déjà à l’Arrière."),
            new("porteur.heroic.9", "Serment intact", "Si Dernier serment expire sans avoir intercepté de coup, il donne +10 % d’Élan de garde au lieu de +5 %."),
            new("porteur.heroic.10", "Le rang ne cède pas", "Si l’entaille de Dernier serment met un ennemi K.-O., chaque autre allié vivant gagne 8 points de garde. Une fois par entaille.")
        ]);
}
