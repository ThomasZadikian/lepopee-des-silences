using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.DevTools;

/// <summary>Shared talent recipes, AI and workshop construction for the Hall’s Sentinel.</summary>
public static class DeveloperSentinelTraining
{
    private const int BaseVitality = 105;
    private const int StartingGuard = 6;

    public static CampaignEnemyProfile CampaignProfile() => new()
    {
        EnemyKey = TacticalCombat.SentinelSourceKey, MaxVitality = BaseVitality, StartingGuard = StartingGuard,
        InitialRank = SideBattleRank.Front,
        Innate = new(Innate.Name, Innate.Detail, [TacticalCombat.SentinelSealKey]),
        Bands = [new(0, 5, 1, 7)],
        Branches = Branches.Values.Select(branch => new CampaignEnemyBranch(branch.Name,
            branch.Ranks.Select((rank, index) => new CampaignEnemyTalent(rank.Name, rank.Detail,
                index == 3 ? [branch.Skill.Key] : null)).ToArray(),
            new(Final.Name, Final.Detail, [Gate.Key]))).ToArray(),
    };

    private static CombatantSkill Seal(int mana) => CombatantSkill.Create(
        TacticalCombat.SentinelSealKey, "Sceau du Seuil", "Support", "SingleEnemy", "SentinelPrepareSeal",
        mana, 0, 0, category: "Magic", tacticalRange: 4, cooldown: 1, emotionalRegister: "Effroi");

    private static readonly CombatantSkill Gate = CombatantSkill.Create(
        TacticalCombat.SentinelGateKey, "Dernière Porte", "Support", "SingleEnemy", "SentinelPrepareSeal",
        24, 0, 0, category: "Magic", tacticalRange: 4, cooldown: 4, isUltimate: true, emotionalRegister: "Effroi");

    private static readonly CombatantSkill Assise = CombatantSkill.Create(
        TacticalCombat.SentinelAssiseKey, "Assise de pierre", "Guard", "Self", "Guard", 10, 0, 8,
        tags: ["visual:guard"], cooldown: 2, emotionalRegister: "Effroi");

    private static readonly CombatantSkill Wave = CombatantSkill.Create(
        TacticalCombat.SentinelWaveKey, "Onde d’arrêt", "Damage", "SingleEnemy", "Damage", 12, 0, 9,
        category: "Magic", tacticalRange: 4, cooldown: 2, emotionalRegister: "Effroi");

    private static readonly CombatantSkill Lintel = CombatantSkill.Create(
        TacticalCombat.SentinelLintelKey, "Frappe de linteau", "Damage", "SingleEnemy", "Damage", 12, 0, 17,
        tags: ["visual:fist", "melee"], cooldown: 2, emotionalRegister: "Effroi");

    private static readonly EnemyTalentEntry Innate = new("Sceau du Seuil",
        "Marque un rang adverse. Au début du prochain tour de la Sentinelle, inflige des dégâts magiques d’Effroi à ses occupants. Annulé si elle tombe K.O. Puissance : 12. 12 mana. Recharge : 1 tour complet.", "innate");

    private static readonly EnemyTalentEntry Final = new("Dernière Porte",
        "Marque 2 rangs adverses. Au début du prochain tour, inflige des dégâts magiques d’Effroi à leurs occupants, sans les bonus du Sceau. Indisponible tant qu’un Sceau est en attente. Puissance : 15. 24 mana. Recharge : 4 tours complets.", "final");

    private static readonly IReadOnlyDictionary<string, (string Name, EnemyTalentEntry[] Ranks, CombatantSkill Skill)> Branches =
        new Dictionary<string, (string, EnemyTalentEntry[], CombatantSkill)>(StringComparer.Ordinal)
        {
            ["bastion"] = (TacticalCombat.SentinelBastion, [
                Node("Premier rempart", "Poser le Sceau donne 4 garde à la Sentinelle si sa garde est à zéro."),
                Node("Vide fortifié", "Si l’onde du Sceau ne touche personne, la Sentinelle gagne 4 garde."),
                Node("Voûte protectrice", "Pendant la préparation du Sceau, la Sentinelle subit 10 % de dégâts magiques en moins."),
                Node("Assise de pierre", "Confère 8 garde à la Sentinelle si sa garde est à 0. 10 mana. Recharge : 2 tours complets."),
                Node("Fissure du Seuil", "Si un adversaire brise sa garde pendant la préparation du Sceau, la puissance de l’onde est réduite de moitié et Assise de pierre redevient disponible. Une fois par Sceau."),
            ], Assise),
            ["sommation"] = (TacticalCombat.SentinelSommation, [
                Node("Pas ralentis", "Les héros touchés par l’onde du Sceau perdent 10 % de vitesse pendant un tour."),
                Node("Passage sûr", "Un rang sûr adjacent est indiqué. Un héros qui quitte volontairement le rang marqué pour ce rang gagne 3 garde, une fois par Sceau."),
                Node("Frappe au bouclier", "L’onde du Sceau retire jusqu’à 4 garde aux cibles touchées avant d’infliger ses dégâts."),
                Node("Onde d’arrêt", "Frappe magique d’Effroi monocible, puissance 9. −15 % de vitesse pendant 1 tour ; seul le ralentissement le plus fort s’applique. 12 mana. Recharge : 2 tours complets."),
                Node("Injonction", "Les cibles touchées par l’onde du Sceau infligent 10 % de dégâts en moins pendant un tour."),
            ], Wave),
            ["verdict"] = (TacticalCombat.SentinelVerdict, [
                Node("Délibération", "L’onde du Sceau passe à une puissance de 15. La Sentinelle vise le rang du héros qui a infligé le plus de dégâts."),
                Node("Isolement", "S’il ne reste qu’un héros dans le rang au déclenchement, l’onde lui inflige 15 % de dégâts de plus."),
                Node("Verdict différé", "Si le Sceau ne touche personne, la prochaine pose coûte 6 mana au lieu de 12. Non cumulable."),
                Node("Frappe de linteau", "Frappe physique d’Effroi monocible au corps à corps, puissance 17. 12 mana. Recharge : 2 tours complets."),
                Node("Jugement du Linteau", "L’onde du Sceau inflige 20 % de dégâts supplémentaires à la dernière cible touchée par Frappe de linteau. Le bonus est consommé si l’onde touche la cible, ou expire après deux tours de la Sentinelle."),
            ], Lintel),
        };

    private static EnemyTalentEntry Node(string name, string detail) => new(name, detail, "talent");
    public static bool IsBranch(string branch) => Branches.ContainsKey(branch);

    public static Combatant Create(int level, string? branch, string rarity)
    {
        if (level is < 1 or > 7 || (level == 1 ? branch is not null : branch is null || !IsBranch(branch)))
            throw new ArgumentOutOfRangeException(nameof(level), "Invalid training sentinel level or branch.");

        List<CombatantSkill> skills = [Seal(12)];
        List<EnemyTalentEntry> entries = [Innate];
        var rank = Math.Min(5, level - 1);
        string? branchName = null;
        if (branch is not null)
        {
            var tree = Branches[branch];
            branchName = tree.Name;
            entries.AddRange(tree.Ranks.Take(rank));
            if (rank >= 4) skills.Add(tree.Skill);
        }
        var final = level == 7;
        if (final)
        {
            skills.Add(Gate);
            entries.Add(Final);
        }

        return Combatant.CreateEnemy(
            TacticalCombat.SentinelSourceKey, "Sentinelle du Seuil", "Guard", BaseVitality, skills,
            startingGuard: StartingGuard, attackPower: 13, defense: 15, speed: 7, focus: 2,
            magicAttack: 9, magicDefense: 10, mana: 65, naturalEmotionalType: EmotionalType.Effroi,
            rarity: rarity, talentLoadout: new EnemyTalentLoadout(5, rank, final, branchName, SideBattleRank.Front, entries));
    }

    /// <summary>Ordered AI candidates. The driver enforces range, laws, resources, and cooldowns.</summary>
    public static IEnumerable<(CombatantSkill Skill, Combatant Target)> Candidates(TacticalCombat combat, Combatant actor)
    {
        var verdict = TacticalCombat.HasSentinelTalent(actor, TacticalCombat.SentinelVerdict, 1);
        var opponents = combat.Allies.Where(unit => !unit.IsDefeated).ToArray();
        if (opponents.Length == 0) yield break;

        var byDamage = opponents.OrderByDescending(TacticalCombat.SentinelDamageScore)
            .ThenBy(unit => combat.RankOf(unit))
            .ThenBy(unit => combat.PositionOf(unit.Id.Value).Slot).ToArray();
        var byRank = opponents.OrderByDescending(unit => opponents.Count(other => combat.RankOf(other) == combat.RankOf(unit)))
            .ThenBy(unit => combat.RankOf(unit)).ThenBy(unit => combat.PositionOf(unit.Id.Value).Slot).ToArray();
        var primary = verdict && TacticalCombat.SentinelDamageScore(byDamage[0]) > 0 ? byDamage[0] : byRank[0];

        if (TacticalCombat.HasSentinelTalent(actor, TacticalCombat.SentinelBastion, 4) && actor.Guard == 0)
            yield return (Assise, actor);

        if (combat.CanPrepareSentinelSeal(actor))
        {
            if (actor.EnemyTalents?.FinalUnlocked == true) yield return (Gate, primary);
            var seal = Seal(TacticalCombat.SentinelSealManaCost(actor));
            if (combat.PalaceMemoryAtStart == PalaceMemoryState.RemembersFront
                && combat.RankOf(primary) != SideBattleRank.Front)
            {
                foreach (var target in byRank.Where(unit => combat.RankOf(unit) == SideBattleRank.Front))
                    yield return (seal, target);
            }
            yield return (seal, primary);
        }

        if (TacticalCombat.HasSentinelTalent(actor, TacticalCombat.SentinelVerdict, 4))
            foreach (var target in byDamage) yield return (Lintel, target);
        if (TacticalCombat.HasSentinelTalent(actor, TacticalCombat.SentinelSommation, 4))
            foreach (var target in byRank) yield return (Wave, target);
        foreach (var target in verdict ? byDamage : byRank) yield return (TacticalBasicAttack.Descriptor, target);
    }
}
