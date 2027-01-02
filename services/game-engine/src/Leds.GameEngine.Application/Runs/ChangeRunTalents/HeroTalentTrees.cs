using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Runs.ChangeRunTalents;

public sealed record HeroTalentNode(string Key, string Name, string Description, string? LockReason = null);
public sealed record HeroTalentBranch(string Name, IReadOnlyList<HeroTalentNode> Talents);
public sealed record HeroTalentSlot(HeroTalentNode Talent, string Family, IReadOnlyList<string> Requires);

public sealed record HeroTalentTree(HeroTalentNode Innate, IReadOnlyList<HeroTalentBranch> Branches, HeroTalentNode? Capstone, HeroTalentNode? Heroic = null, IReadOnlyList<HeroTalentNode>? HeroicContinuation = null)
{
    public IReadOnlyList<IReadOnlyList<HeroTalentSlot>> Rings => Branches
        .SelectMany(branch => branch.Talents.Select((node, index) => (
            Rank: HeroTalentTrees.ClassicRing(node.Key, index + 1),
            Slot: new HeroTalentSlot(node, branch.Name, HeroTalentTrees.Prerequisites(node.Key)))))
        .GroupBy(entry => entry.Rank)
        .OrderBy(ring => ring.Key)
        .Select(ring => (IReadOnlyList<HeroTalentSlot>)ring.Select(entry => entry.Slot).ToArray())
        .ToArray();

    public IReadOnlyCollection<string> ValidateSelection(IReadOnlyCollection<string>? requested)
    {
        var rings = Rings;
        var heroicPath = Heroic is null ? [] : new[] { Heroic }.Concat(HeroicContinuation ?? []).ToArray();
        if (requested is null || requested.Count > rings.Count + (Capstone is null ? 0 : 1) + heroicPath.Length
            || requested.Any(string.IsNullOrWhiteSpace))
            throw InvalidSelection();
        var keys = requested.ToHashSet(StringComparer.Ordinal);
        if (keys.Count != requested.Count)
            throw InvalidSelection();

        var ordered = new List<string>(keys.Count);
        foreach (var ring in rings)
        {
            var choices = ring.Where(slot => keys.Contains(slot.Talent.Key)).ToArray();
            if (choices.Length == 0) break;
            if (choices.Length != 1 || choices[0].Requires.Any(key => !ordered.Contains(key)))
                throw InvalidSelection();
            if(choices[0].Talent.LockReason is {} reason)throw new ConflictException(reason);
            ordered.Add(choices[0].Talent.Key);
        }

        // The final is part of the complete classic build, not a separately equipped node.
        // Old clients may still send its key; accept either shape without counting it twice.
        var automaticFinal = false;
        if (ordered.Count == rings.Count && Capstone is { } capstone)
        {
            automaticFinal = !keys.Contains(capstone.Key);
            ordered.Add(capstone.Key);
            foreach (var node in heroicPath)
            {
                if (!keys.Contains(node.Key)) break;
                ordered.Add(node.Key);
            }
        }

        if (ordered.Count != keys.Count + (automaticFinal ? 1 : 0))
            throw InvalidSelection();
        return ordered;
    }

    private static ConflictException InvalidSelection() =>
        new("Choisis un talent par anneau, dans l’ordre, et respecte ses prérequis. Le talent final est débloqué automatiquement après les cinq anneaux classiques ; les talents héroïques se suivent après le final.");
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

    // Existing keys/flags are the combat identity. Visual ring positions are independent.
    internal static int ClassicRing(string key, int originalRank) => key switch
    {
        "porteur.effroi.2" => 4, // Déplacement défensif is useful at A4 without another talent.
        "porteur.effroi.3" => 2, // Bond precedes Hyper attentif.
        "porteur.effroi.4" => 3,
        var mane when Enumerable.Range(1, 3).Any(branch => ManeTalents.Node(branch, 4) == mane) => 5,
        var mane when Enumerable.Range(1, 3).Any(branch => ManeTalents.Node(branch, 5) == mane) => 4,
        "thomas.branch-1.4" or "thomas.branch-2.4" => 5,
        "thomas.branch-1.5" or "thomas.branch-2.5" => 4,
        _ => originalRank
    };

    internal static IReadOnlyList<string> Prerequisites(string key) => key switch
    {
        "mina.killer-queen.2" or "mina.killer-queen.3" => ["mina.killer-queen.1"],
        "mina.killer-queen.5" => ["mina.killer-queen.4"],
        "mina.the-world.3" => ["mina.the-world.2"],
        "mina.the-world.5" => ["mina.the-world.4"],
        "mina.wind.4" => ["mina.wind.2"],
        "mina.dark.4" or "mina.dark.5" => ["mina.dark.3"],
        "mane.light.5"=>["mane.light.3"],
        "mane.water.4"=>["mane.water.3"],
        "mina.crazy-diamond.3" => ["mina.crazy-diamond.2"],
        "mina.crazy-diamond.5" => ["mina.crazy-diamond.4"],
        "porteur.fire.4" => ["porteur.fire.1"],
        "porteur.earth.3" => ["porteur.earth.1"],
        "porteur.wind.3" => ["porteur.wind.1"],
        "satyr.fire.3" => ["satyr.fire.1"],
        "satyr.thunder.3" or "satyr.thunder.5" => ["satyr.thunder.1"],
        "thomas.branch-2.2" => ["thomas.branch-2.1"],
        "thomas.branch-2.3" => ["thomas.branch-2.2"],
        _ => []
    };

    private static readonly IReadOnlyDictionary<string, CounterGuardTalents> PorteurEffects =
        new Dictionary<string, CounterGuardTalents>(StringComparer.Ordinal)
        {
            ["porteur.effroi.1"] = CounterGuardTalents.Interposition,
            ["porteur.effroi.2"] = CounterGuardTalents.Elan,
            ["porteur.effroi.3"] = CounterGuardTalents.LeapingStrike,
            ["porteur.effroi.4"] = CounterGuardTalents.VigilantLeap,
            ["porteur.effroi.5"] = CounterGuardTalents.RankWideLeap,
            ["porteur.rupture.1"] = CounterGuardTalents.Designation,
            ["porteur.rupture.2"] = CounterGuardTalents.DelayedRiposte,
            ["porteur.rupture.3"] = CounterGuardTalents.DoubleRiposte,
            ["porteur.rupture.4"] = CounterGuardTalents.CollectiveRearProtection,
            ["porteur.rupture.5"] = CounterGuardTalents.Flurry,
            ["porteur.deni.1"] = CounterGuardTalents.Retreat,
            ["porteur.deni.2"] = CounterGuardTalents.RearProtection,
            ["porteur.deni.3"] = CounterGuardTalents.SharedProtection,
            ["porteur.deni.4"] = CounterGuardTalents.SteadfastGuard,
            ["porteur.deni.5"] = CounterGuardTalents.LastBastion,
            ["porteur.final"] = CounterGuardTalents.Frenzy,
            [Domain.Combats.Tactical.TacticalCombat.LastOathTalentKey] = CounterGuardTalents.LastOath,
            ["porteur.heroic.2"] = CounterGuardTalents.MobileGuard,
            ["porteur.heroic.3"] = CounterGuardTalents.LastBreath,
            ["porteur.heroic.4"] = CounterGuardTalents.RallyRiposte,
            ["porteur.heroic.5"] = CounterGuardTalents.BranchMastery,
            ["porteur.heroic.6"] = CounterGuardTalents.TamedFrenzy,
            ["porteur.heroic.7"] = CounterGuardTalents.SecondWind,
            ["porteur.heroic.8"] = CounterGuardTalents.BulwarkWave,
            ["porteur.heroic.9"] = CounterGuardTalents.KeptOath,
            ["porteur.heroic.10"] = CounterGuardTalents.UnyieldingLine,
        };

    public static CounterGuardTalents CounterGuardFor(IEnumerable<string> keys)
    {
        var upgrades = CounterGuardTalents.None;
        foreach (var key in keys)
            if (PorteurEffects.TryGetValue(key, out var effect))
                upgrades |= effect;
        return upgrades;
    }

    // Three validated elemental branches share the same five ranks.
    private static readonly HeroTalentTree Thomas = new(
        new(SatyrTalents.ManaBreath, "Souffle de mana", "Libère une vague de mana sur tous les ennemis, leur infligeant des dégâts magiques neutres. Coût : 67 PM."),
        [
            Branch("Maîtrise des flammes", "satyr.fire",
                ("Brûlure", "Envoie une gerbe de flamme sur un ennemi. Coût : 63 PM."),
                ("Absorption des flammes", "Les attaques de Feu qui touchent Satyr le soignent au lieu de le blesser."),
                ("Embrasement", "Brûlure applique Embrasement : 7 % des PV maximum par tour et −5 % d’attaque physique pendant 5 tours. Les deux effets se cumulent sans renouveler la durée."),
                ("Souffle de flamme", "Souffle de mana gagne en puissance (10) et a 10 % de chances par ennemi touché d’appliquer Embrasement. Il reste neutre."),
                ("Embrasement supérieur", "Les attaques de Satyr infligent 10 % de dégâts supplémentaires aux ennemis souffrant d’Embrasement.")),
            Branch("Maîtrise de la foudre","satyr.thunder",
                ("Foudre","Envoie une décharge électrique vers la cible. Coût : 63 PM."),
                ("Friction","Chaque attaque adverse qui touche Satyr augmente de 2 % les dégâts de sa prochaine attaque de Foudre. Cumulable."),
                ("Paralysie","Foudre a 10 % de chances de paralyser la cible. Elle passe son prochain tour."),
                ("Souffle de foudre","Souffle de mana gagne en puissance (10) et a 5 % de chances par ennemi touché d’appliquer Paralysie. Il reste neutre."),
                ("Éclair","Foudre laisse une marque pendant 2 tours de la cible. Une seconde Foudre qui touche cette cible consume la marque et inflige une décharge de puissance 4 de type Foudre.")),
            Branch("Maîtrise de la glace","satyr.ice",
                ("Stalactite","Crée une stalactite au-dessus de la cible, qui tombe au tour suivant de Satyr. Coût : 67 PM."),
                ("Terrain de glace","Ralentit tous les ennemis de 30 % pendant 5 tours. Coût : 50 PM, recharge : 3 tours."),
                ("Armure de givre","+5 % de défense physique et magique pendant 5 tours ; consomme 1 % des PM max par tour. Coût : 30 PM, recharge : 5 tours."),
                ("Souffle de givre","Souffle de mana gagne en puissance (10). Les ennemis ralentis subissent 10 % de dégâts supplémentaires. Le sort reste neutre."),
                ("Colosse de glace","Satyr gagne le premier rang et attire les attaques pendant 2 tours. Cinq charges réduisent chacune les dégâts de 15 % ; chaque impact en retire une et stocke 50 % des dégâts reçus. La dernière plaque brisée redistribue les dégâts stockés aux ennemis. Coût : 55 PM, recharge : 2 tours."))
        ], null);

    public static readonly HeroTalentTree LegacyMane = new(
        new("skill.mane.compassion", "Compassion", "Soigne un allié de 15 % de ses PV max ou inflige des dégâts magiques de Rupture à un ennemi. Coût : 14 mana."),
        [
            Branch("Réconfort", "mane.branch-1",
                ("Réconfort", "Compassion soigne la cible principale de 5 % de ses PV max supplémentaires."),
                ("Soin sur la durée", "Ajoute à la cible choisie la moitié du soin calculé, répartie sur ses 5 prochains tours. Le supplément reste sur elle avec Soin partagé. Sur un allié : +3 mana."),
                ("Restauration de mana", "Soigner un autre allié sous la moitié de son mana lui rend 10 % de son mana max."),
                ("Vengeance", ManeTalents.VengeanceDescription),
                ("Apaisement", "La cible choisie qui récupère des PV avec Compassion subit 25 % de dégâts de moins sur son prochain dégât périodique. Expire après 2 de ses tours.")),
            Branch("Miséricorde", "mane.branch-2",
                ("Onde de rang", "Les autres ennemis du rang de la cible subissent 25 % des dégâts infligés par Compassion."),
                ("Blessure persistante", "Chaque ennemi touché subit, durant 3 de ses tours, 10 % des PV que l’impact lui a retirés."),
                ("Compassion amplifiée", "Sur un ennemi, Compassion inflige 15 % de dégâts supplémentaires pour 3 mana de plus. Aucun surcoût en soin."),
                ("Pitié", ManeTalents.PityDescription),
                ("Miséricorde", "Si Compassion met un ennemi K.-O., une fois par lancer, l’allié vivant au plus faible pourcentage de PV récupère 5 % de ses PV max.")),
            Branch("Union", "mane.branch-3",
                ("Soin partagé", "En soin, Compassion rend 6 % de ses PV max à chaque allié vivant à la place du soin monocible."),
                ("Protection du groupe", "Chaque allié qui récupère réellement des PV grâce à Compassion subit 5 % de dégâts en moins pendant ses 2 prochains tours."),
                ("Sursis", "Si la cible choisie est sous 35 % de ses PV avant le soin de Compassion, elle gagne aussi 5 points de garde."),
                ("Amour fraternel", ManeTalents.BrotherlyLoveDescription),
                ("Confiance", "Si le soin de Compassion rend effectivement des PV à la cible choisie, elle gagne 25 % de focus pendant 2 tours."))
        ],
        new("mane.final", "Jugement", "Rend 25 % des PV et du mana max à tous les alliés vivants. Inflige des dégâts magiques de Rupture à tous les ennemis vivants. Coût : 25 mana. Recharge : 4 tours."));

    public static readonly HeroTalentTree ManeBeforeWater=LegacyMane with
    {
        Innate=new(HizumiLightTalents.Prayer,"Prière","Soigne un allié ou frappe un ennemi (Lumière magique, puissance 10). Coût : 47 PM."),
        Branches=[Branch("Maîtrise de la lumière","mane.light",
            ("Prière renforcée","Prière soigne également une charge d’une altération négative chez l’allié."),
            ("Lumière brûlante","Sur un ennemi touché, Prière a 10 % de chances d’infliger Embrasement."),
            ("Halo de lumière","Soigne tous les alliés vivants (puissance 8). 60 PM, recharge 3 tours."),
            ("Prière latente","Prière applique Récupération à sa cible alliée : 5 % des PV max par charge pendant 5 tours, cumul sans renouvellement."),
            ("Lumière de l’aube","Halo de lumière frappe aussi tous les ennemis (Lumière, puissance 5).")),
            LegacyMane.Branches[1],LegacyMane.Branches[2]]
    };

    public static readonly HeroTalentTree ManeBeforeGods=ManeBeforeWater with
    {
        Branches=[ManeBeforeWater.Branches[0],Branch("Maîtrise de l’eau","mane.water",
            ("Bouclier aqueux","Offre à un allié la garde calculée comme un soin (puissance 12). 35 PM, recharge 1 tour."),
            ("Reflet","La garde offerte par Hizumi renvoie 50 % des dégâts qu’elle absorbe réellement."),
            ("Sérénité","Gagne Concentré pendant 3 tours : à chaque tour, ses recharges restantes diminuent aussi de 35 %. 37 PM, recharge 5 tours."),
            ("Sérénité renforcée","Sous Concentré, les soins et dégâts de Prière augmentent de 20 %."),
            ("Vague","Offre une garde de puissance 8 aux alliés vivants et frappe tous les ennemis (Eau, puissance 8). 68 PM, recharge 4 tours.")),
            ManeBeforeWater.Branches[2]]
    };

    public const string HizumiGodsLockedMessage="Hizumi ne peut pas encore embrasser cette voie.";
    internal static readonly HeroTalentTree ManeWithRetiredEndgame=ManeBeforeGods with
    {
        Branches=[ManeBeforeGods.Branches[0],ManeBeforeGods.Branches[1],
            new HeroTalentBranch("Voie des dieux",Enumerable.Range(1,5)
                .Select(rank=>new HeroTalentNode($"mane.gods.{rank}","Talent scellé "+rank,
                    HizumiGodsLockedMessage,HizumiGodsLockedMessage)).ToArray())]
    };

    public static readonly HeroTalentTree LegacyMina = new(
        new("skill.mina.stand-proud", MinaCombatKit.EchoName, "L’ourson frappe un ennemi, quel que soit son rang. Inflige des dégâts physiques de Folie. Coût : 12 mana."),
        [
            Branch(MinaCombatKit.BuriedEchoesFamily, "mina.killer-queen",
                ("Bombe", "Place une bombe sur l’ennemi touché. Après 3 tours, elle inflige 50 % des dégâts de l’attaque d’origine."),
                ("Propagation", "À l’explosion, une bombe se propage aux autres ennemis du même rang et des rangs adjacents. Elle explose après 2 tours pour 25 % des dégâts de l’explosion initiale, sans autre propagation."),
                ("Bombes cumulées", "Frapper une cible déjà porteuse d’une bombe en ajoute une qui explose en même temps pour les mêmes dégâts. Cumulable."),
                (MinaCombatKit.SentinelEchoName, "Place une miniature sur un ennemi. S’il attaque Mina, elle explose avant l’impact, lui inflige les dégâts d’une attaque normale de Mina et réduit de 25 % les dégâts infligés à Mina par cette attaque. Coût : 16 mana. Recharge : 3 tours."),
                ("Détonations répétées", "Après l’explosion de la miniature, la cible subit 25 % des dégâts de la détonation tous les 3 tours jusqu’à la fin du combat.")),
            Branch(MinaCombatKit.OffbeatFamily, "mina.the-world",
                ("Portée normale", "Rémanence inflige 15 % de dégâts supplémentaires et reprend une portée normale. Mina gagne 10 % de vitesse et de défense physique et magique."),
                ("Ralentissement", "La cible touchée par Rémanence perd 25 % de vitesse et subit 10 % de dégâts supplémentaires pendant 2 tours."),
                ("Ralentissement cumulé", "Un ennemi ralenti par Rémanence qui tente d’attaquer Mina perd 10 % de vitesse supplémentaires tant que le ralentissement initial est actif. Cumulable."),
                (MinaCombatKit.LostBeatName, "Chaque ennemi perd son prochain tour. Rémanence retrouve sa portée maximale jusqu’à la fin du prochain tour de Mina. Coût : 25 mana. Recharge : 5 tours."),
                ("Vulnérabilité temporelle", "Chaque impact sur un ennemi affecté par Temps dérobé augmente de 5 % les dégâts qu’il subit pendant 2 tours. Cumulable ; ne prolonge pas l’étourdissement.")),
            Branch(MinaCombatKit.BindingFamily, "mina.crazy-diamond",
                ("Attaque et vitesse", "Mina gagne 25 % d’attaque physique et 15 % de vitesse."),
                ("Soin de Rémanence", "Rémanence peut soigner un allié de 10 % de ses PV max. Sous 35 % des PV max de Mina, il applique un malus aléatoire : −10 % d’attaque pendant 2 tours, perte de 1 % des PV max par tour pendant 5 tours, ou déplacement d’un rang au début du tour."),
                ("Soin sans malus", "Un allié soigné par Rémanence sans effet secondaire gagne 5 % d’attaque pendant 2 tours."),
                (MinaCombatKit.RecompositionName, "L’ourson inflige des dégâts physiques de Folie. Pendant 3 tours, la cible ne peut pas changer de rang volontairement et subit +15 % de dégâts. Coût : 15 mana. Recharge : 3 tours."),
                ("Retour à l’avant", "Une cible immobilisée par Recomposition est ramenée à l’Avant."))
        ],
        new("mina.final", MinaCombatKit.GoldTrailName, "Soigne un allié de 5 % de ses PV max par tour ou inflige à un ennemi 2 % de ses PV max par tour. Cumulable jusqu’à la fin du combat. Si Mina a moins de 10 % de ses PV max, annule plutôt le prochain impact direct ou de zone sur Mina et renvoie 10 % des dégâts annulés à l’attaquant. Coût : 25 mana. Recharge : 4 tours."));

    public static readonly HeroTalentTree MinaBeforeWind=LegacyMina with
    {
        Innate=new(MinaCombatKit.StandProud,MinaCombatKit.EchoName,"Ourson frappe un ennemi, quel que soit son rang. Dégâts physiques neutres. Coût : 57 PM."),
        Branches=[Branch("Renforcement","mina.earth",
            ("Rengorgement","Mina gagne Galvanisé puis frappe un ennemi (Terre, physique). 53 PM, recharge 2 tours."),
            ("Brise-garde","Rémanence gagne 4 de puissance contre une cible qui possède de la garde."),
            ("Frappe terrestre","Ourson frappe tous les ennemis (Terre, physique). Chaque ennemi touché a 10 % de chances de subir Saignement. 61 PM, recharge 2 tours."),
            ("Matérialisation","Ourson reste près de Mina. Un sort de Terre d’un autre allié gagne une charge supplémentaire pour ses buffs cumulables, ou 10 % de dégâts supplémentaires."),
            ("Golem de terre","1 000 PV, 200 garde, premier rang, 2 tours. Attire les attaques directes ; les attaques de zone touchent aussi le golem. Détruit : explosion Terre, Mina Affaiblie. Survivant : +150 garde au groupe. 82 PM, recharge 5 tours.")),
            LegacyMina.Branches[1],LegacyMina.Branches[2]]
    };

    public static readonly HeroTalentTree MinaBeforeDark=MinaBeforeWind with
    {
        Branches=[MinaBeforeWind.Branches[0],Branch("Pattes tranchantes","mina.wind",
            ("Couperets","Rémanence devient Vent (physique) et a 15 % de chances d’infliger Saignement à une cible touchée."),
            ("Tourbillon","Ourson bondit et tourbillonne au milieu des ennemis. Vent physique, tous les ennemis, 65 PM, recharge 2 tours. 10 % de Saignement par cible et frappe réussie."),
            ("Blessures profondes","Les attaques directes de Mina infligent 10 % de dégâts supplémentaires aux cibles qui saignent déjà."),
            ("Prison de vent","Tourbillon frappe désormais de 2 à 4 fois. Puissance 4 par impact, coût 77 PM. Chaque impact possède sa propre chance de Saignement."),
            ("Plaies bénies","Les dégâts réels de Saignement attribuables à Mina lui rendent 35 % en PV et 35 % en PM.")),
            MinaBeforeWind.Branches[2]]
    };

    internal static readonly HeroTalentTree MinaWithRetiredEndgame=MinaBeforeDark with
    {
        Branches=[MinaBeforeDark.Branches[0],MinaBeforeDark.Branches[1],Branch("Obscurité","mina.dark",
            ("Ombre d’Ourson","Rémanence devient Ténèbres physique. Une copie frappe la même cible pour 25 % des PV réellement perdus au premier impact."),
            ("Marque des ombres","90 PM, puissance 2, recharge 4. Sceau pendant deux tours de Mina : mémorise la perte de PV de la cible, puis répartit 125 % entre tous les ennemis vivants."),
            ("Vœux sombres","77 PM, recharge 3. Sacrifie 15 % des PV maximum et inflige 25 % de dégâts supplémentaires pendant cinq tours."),
            ("Prière du dernier souffle","À l’expiration de Vœux sombres, récupère 50 % des PV sacrifiés pendant son effet."),
            ("Sombrer dans la folie","Sous Vœux sombres, chaque attaque coûte 3 % des PV max et applique Poison aux ennemis touchés."))]
    };

    public static readonly HeroTalentTree LegacyPorteur = new(
        new(PorteurInnate.Key, PorteurInnate.Name, PorteurInnate.Description),
        [
            Branch("Effroi", "porteur.effroi",
                ("Interposition", "Après le coup intercepté, le Porteur rejoint le rang de l’allié protégé s’il est encore debout."),
                ("Déplacement défensif", "Après un changement de rang : +10 % de vitesse de base et −5 % de dégâts subis jusqu’à la fin du prochain tour du Porteur."),
                ("Bond", "Du Milieu ou de l’Arrière, frappe un ennemi hors de portée à 75 % des dégâts normaux. Applique Exposé : +10 % de dégâts physiques subis jusqu’à la fin de son prochain tour."),
                ("Hyper attentif", "Changer de rang donne +10 points d’esquive jusqu’à son prochain tour. Se rafraîchit sans se cumuler."),
                ("Bond de rang", "Débloque une technique qui frappe les ennemis du rang visé depuis n’importe quel rang. Applique Exposé. Ne nécessite pas le talent Bond.")),
            Branch("Rupture", "porteur.rupture",
                ("Garde ferme", "Le Porteur subit 5 % de dégâts en moins sur le coup intercepté et inflige 5 % de dégâts de plus sur sa riposte immédiate."),
                ("Seconde ouverture", "Après une interception sans riposte immédiate, de l’activation suivante jusqu’avant le prochain tour du Porteur, la première attaque physique de mêlée réussie contre un autre allié déclenche une riposte à 50 %, sans détourner cette attaque."),
                ("Double riposte", "Après une riposte immédiate, frappe à nouveau la même cible vivante à 25 % des dégâts d’une riposte normale."),
                ("Garde collective", "À chaque interception de Contre-garde, les autres alliés vivants gagnent 3 points de garde après le coup, même sans riposte."),
                ("Rafale", "Frappe un ennemi trois fois à 75 % des dégâts normaux. Chaque impact réussi donne +2 % de dégâts et de vitesse pendant 2 tours, cumulable jusqu’à 5 fois. Recharge : 1 tour.")),
            Branch("Déni", "porteur.deni",
                ("Repli couvert", "Après l’interception, l’allié dont le coup a été détourné recule d’un rang sans dépenser d’action. Déjà à l’Arrière, il y reste."),
                ("Protection arrière", "Les alliés vivants derrière le Porteur subissent 10 % de dégâts en moins tant qu’il est vivant."),
                ("Partage des dégâts", "Sur un coup physique direct contre un allié derrière le Porteur : 75 % pour l’allié, 15 % pour le Porteur et 10 % annulés. Ne se cumule pas avec Protection arrière sur le coup partagé."),
                ("Garde solidaire", "Si le Porteur perd des PV avec 2 alliés ou plus derrière lui, il subit −25 % de dégâts pendant 2 tours, après le coup déclencheur. Ne se cumule pas."),
                ("Dernier rempart", "Augmente les PV max et les deux défenses de 25 % et réduit les dégâts subis de 20 % pendant 5 tours."))
        ],
        new("porteur.final", "Frénésie", "Pendant 2 tours : +25 % de dégâts infligés, +12,5 % de dégâts subis. Contre-garde annule seulement les coups physiques interceptés et double sa riposte immédiate. La magie interceptée est encaissée normalement. Recharge : 5 tours."),
        new(Domain.Combats.Tactical.TacticalCombat.LastOathTalentKey, Domain.Combats.Tactical.TacticalCombat.LastOathName, Domain.Combats.Tactical.TacticalCombat.LastOathDescription),
        [
            new("porteur.heroic.2", "Garde mobile", "Contre-garde permet de rester sur place ou de changer de rang dans la même action, sans choisir d’allié."),
            new("porteur.heroic.3", "Garde du dernier souffle", "Le premier coup intercepté qui mettrait le Porteur K.-O. le laisse à 1 PV. Une fois par combat."),
            new("porteur.heroic.4", "Reprise", "Une riposte réussie rend 5 points de garde au Porteur. Une fois par réaction, même avec Double riposte."),
            new("porteur.heroic.5", "Maîtrise de technique", "Bond de rang : un K.-O. par Bond enlève Exposé. Rafale : le troisième impact de Rafale retire jusqu’à 5 points de garde supplémentaires. Dernier rempart : la technique bloque le premier déplacement forcé pendant son effet."),
            new("porteur.heroic.6", "Frénésie maîtrisée", "Le malus de Frénésie passe à +5 % de dégâts subis tant qu’une garde est préparée, coup intercepté compris."),
            new("porteur.heroic.7", "Second souffle", "Intercepter un coup destiné à un allié sous 25 % de ses PV prolonge Frénésie d’un tour. Une fois par Frénésie."),
            new("porteur.heroic.8", "Onde de rempart", "Dernier serment repousse d’un rang chaque ennemi touché, sauf s’il est déjà à l’Arrière."),
            new("porteur.heroic.9", "Serment intact", "Si Dernier serment expire sans avoir intercepté de coup, il donne +10 % d’Élan de garde au lieu de +5 %."),
            new("porteur.heroic.10", "Le rang ne cède pas", "Si l’entaille de Dernier serment met un ennemi K.-O., chaque autre allié vivant gagne 8 points de garde. Une fois par entaille.")
        ]);
    public static readonly HeroTalentTree PorteurBeforeEarth=LegacyPorteur with
    {
        Branches=[Branch("Maîtrise du feu","porteur.fire",
            ("Gerbes de flammes","Lance une gerbe de flammes sur tous les ennemis. Coût : 75 PM."),
            ("Perce-défense","Perce-nuit ignore jusqu’à 100 points de garde adverse."),
            ("Lumière de l’aube","Perce-nuit inflige également Embrasement."),
            ("Lumière éclatante","Chaque ennemi blessé par Gerbes de flammes a 10 % de chances de subir Ébloui."),
            ("Veille du porteur","Éclaire le groupe et applique Galvanisé pendant 5 tours. Coût : 90 PM.")),
            ..LegacyPorteur.Branches.Skip(1)]
    };
    public static readonly HeroTalentTree PorteurBeforeWind=PorteurBeforeEarth with
    {
        Branches=[PorteurBeforeEarth.Branches[0],Branch("Maîtrise de la terre","porteur.earth",
            ("Mur de terre","Dresse un mur et applique Protection (+20 % de défense physique, 5 tours). Coût : 85 PM. Recharge : 2 tours."),
            ("Perce-sol","Perce-nuit devient Terre et applique Faiblesse (−10 % de défense physique, 5 tours)."),
            ("Mur détonnant","Le Mur de terre explose vers tous les ennemis et leur inflige des dégâts magiques de Terre."),
            ("Marque terrestre","Chaque ennemi touché par un sort de Terre reçoit une charge de Marque terrestre. Les dégâts périodiques augmentent avec les charges ; à 10, la marque explose et disparaît."),
            ("Croûte terrestre","Offre deux charges de Protection à un allié. Coût : 63 PM.")),
            PorteurBeforeEarth.Branches[2]]
    };
    internal static readonly HeroTalentTree PorteurWithRetiredEndgame=PorteurBeforeWind with
    {
        Branches=[PorteurBeforeWind.Branches[0],PorteurBeforeWind.Branches[1],
            Branch("Maîtrise du vent","porteur.wind",
                ("Taillade","Taillade un ennemi avec des bourrasques de vent. Coût : 63 PM. Recharge : 1 tour."),
                ("Célérité","Augmente la vitesse de base d’un allié de 10 % pendant cinq tours. Coût : 40 PM. Recharge : 3 tours."),
                ("Taillade profonde","Taillade applique Saignement : 7 % des PV maximum par tour pendant cinq tours, de type Neutre."),
                ("Vent embrasé","Perce-nuit frappe tous les ennemis et conserve son élément, mais ne soigne plus le lanceur."),
                ("Vent arrière","Soigne légèrement tous les alliés et applique Célérité à chacun. Coût : 95 PM. Recharge : 3 tours."))]
    };

    // Retired definitions are retained for historical saves and in-flight combat replay only.
    private static readonly HeroTalentTree Mane=ManeWithRetiredEndgame with {Capstone=null,Heroic=null,HeroicContinuation=null};
    private static readonly HeroTalentTree Mina=MinaWithRetiredEndgame with {Capstone=null,Heroic=null,HeroicContinuation=null};
    private static readonly HeroTalentTree Porteur=PorteurWithRetiredEndgame with {Capstone=null,Heroic=null,HeroicContinuation=null};

    public static bool IsRetiredEndgame(string owner,string key)=>owner.ToLowerInvariant() switch
    {
        "character.mane"=>key==ManeTalents.Final,
        "character.mina"=>key=="mina.final",
        "character.thomas"=>key==ThomasTalents.Final,
        "character.player.self" or "player.self" or "archetype.porteur"=>key=="porteur.final"||Enumerable.Range(1,10).Any(i=>key==$"porteur.heroic.{i}"),
        _=>false
    };
    public static IReadOnlyCollection<string> CurrentSelection(string owner,IReadOnlyCollection<string> keys)=>
        keys.Where(key=>!IsRetiredEndgame(owner,key)).ToArray();
    internal static HeroTalentTree? BeforeEndgameRetirement(string owner)=>owner switch
    {
        "character.mane"=>ManeWithRetiredEndgame,
        "character.mina"=>MinaWithRetiredEndgame,
        "character.player.self"=>PorteurWithRetiredEndgame,
        _=>null
    };

}
