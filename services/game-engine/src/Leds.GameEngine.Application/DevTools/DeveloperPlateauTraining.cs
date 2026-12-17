using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Application.DevTools;

/// <summary>Shared talent recipes and workshop construction for the Hall’s Plateau.</summary>
public static class DeveloperPlateauTraining
{
    private const int BaseVitality = 75;

    public static CampaignEnemyProfile CampaignProfile() => new()
    {
        EnemyKey = TacticalCombat.PlateauDefinition, MaxVitality = BaseVitality,
        InitialRank = SideBattleRank.Middle,
        Innate = new(Innate.Name, Innate.Detail, [TacticalCombat.PlateauService]),
        Bands = [new(0, 5, 1, 7)],
        Branches = Branches.Select(pair => new CampaignEnemyBranch(pair.Value.Name,
            pair.Value.Ranks.Select((rank, index) => new CampaignEnemyTalent(rank.Name, rank.Detail,
                index == 3 ? [BranchSkillKey(pair.Key)] : null)).ToArray(),
            new(Final.Name, Final.Detail, [TacticalCombat.PlateauGrandService]))).ToArray(),
    };

    private static string BranchSkillKey(string branch) => branch switch
    {
        "service" => TacticalCombat.PlateauStep,
        "casse" => TacticalCombat.PlateauRevers,
        "interrompu" => TacticalCombat.PlateauRenverse,
        _ => throw new ArgumentOutOfRangeException(nameof(branch)),
    };

    private static readonly EnemyTalentEntry Innate = new("Service rapide",
        "Frappe physique à distance sur un héros de n’importe quel rang. Puissance : 16. 8 mana. Sans recharge.", "Innate");
    private static readonly EnemyTalentEntry Final = new("Grand service",
        "Frappe physique à distance, puissance 22. Ricochet à 55 % des dégâts sur un héros d’un rang adjacent, en priorité celui aux PV les plus bas. 18 mana. Recharge : 4 tours.", "Final");

    private static readonly IReadOnlyDictionary<string, (string Name, EnemyTalentEntry[] Ranks)> Branches =
        new Dictionary<string, (string, EnemyTalentEntry[])>(StringComparer.Ordinal)
        {
            ["service"] = (TacticalCombat.PlateauMobilityBranch, [
                Node("Pas du serveur", "Après un Service réussi du Milieu ou de l’Arrière, avance d’un rang."),
                Node("Repli de service", "Après un Service réussi depuis l’Avant, recule au Milieu."),
                Node("Plateau en garde", "Après un déplacement, remonte sa garde à 4 minimum."),
                Node("Pas glissé", "Change de rang. 6 mana ; recharge de 2 tours."),
                Node("Angle de service", "Après un déplacement, son prochain Service gagne 20 % de dégâts sur une cible au Milieu ou à l’Arrière. Ne se cumule pas.")
            ]),
            ["casse"] = (TacticalCombat.PlateauBreakerBranch, [
                Node("Bord ferré", "Si Service rapide touche, retire jusqu’à 5 garde avant d’appliquer les dégâts."),
                Node("Garde fendue", "Service applique Exposé s’il brise la garde : +10 % de dégâts physiques subis jusqu’à la fin du prochain tour de la cible."),
                Node("Faille exploitée", "Service inflige 15 % de dégâts en plus à une cible déjà Exposée."),
                Node("Revers de plateau", "Frappe de mêlée de puissance 20. Retire jusqu’à 6 points de garde ; Exposé si elle est brisée. 12 mana ; recharge de 2 tours."),
                Node("Revers d’expulsion", "Revers repousse d’un rang s’il brise la garde. Aucun déplacement depuis l’Arrière.")
            ]),
            ["interrompu"] = (TacticalCombat.PlateauDelayBranch, [
                Node("Retard de service", "Service réussi réduit la vitesse de 10 % pendant 2 tours de la cible."),
                Node("Soin contrarié", "Retard réduit aussi de 15 % les soins prodigués par la cible."),
                Node("Économie de geste", "Si Service rapide touche une cible déjà sous Retard, le Porteur de Plateau récupère 4 mana. Retard se renouvelle sans cumul."),
                Node("Plateau renversé", "Jet de puissance 12 sur un rang adverse. Les cibles touchées reçoivent Retard. 12 mana ; recharge de 3 tours."),
                Node("Retard collectif", "Si Plateau renversé touche deux cibles ou plus, il réduit leur vitesse de 15 % au lieu de 10 %.")
            ])
        };

    public static bool IsBranch(string? branch) => branch is not null && Branches.ContainsKey(branch);

    public static Combatant Create(int level, string? branch, string rarity, string displayName = "Porteur de Plateau", int roomStatBonusPercent = 0)
    {
        if (level is < 1 or > 7) throw new ArgumentOutOfRangeException(nameof(level));
        if (level > 1 && !IsBranch(branch)) throw new ArgumentException("Branche du Porteur de Plateau invalide.", nameof(branch));
        var rank = Math.Min(5, level - 1);
        var final = level == 7;
        var selected = level > 1 ? Branches[branch!] : default;
        var talents = new List<EnemyTalentEntry> { Innate };
        if (rank > 0) talents.AddRange(selected.Ranks.Take(rank));
        if (final) talents.Add(Final);

        var skills = new List<CombatantSkill> { Service() };
        if (rank >= 4)
            skills.Add(branch switch
            {
                "service" => CombatantSkill.Create(TacticalCombat.PlateauStep, "Pas glissé", "Buff", "Self",
                    "PlateauStep", manaCost: 6, chargeCost: 0, basePower: 0, tags: ["visual:guard"],
                    category: "Physical", cooldown: 2, emotionalRegister: "Rupture"),
                "casse" => Strike(TacticalCombat.PlateauRevers, "Revers de plateau", 20, 12, 2, melee: true),
                _ => Strike(TacticalCombat.PlateauRenverse, "Plateau renversé", 12, 12, 3, shape: TacticalAreaShape.Cross)
            });
        if (final) skills.Add(Strike(TacticalCombat.PlateauGrandService, "Grand service", 22, 18, 4, ultimate: true));

        return Combatant.CreateEnemy(TacticalCombat.PlateauDefinition, displayName, "Skirmisher", BaseVitality,
            skills: skills, attackPower: 16, defense: 9, speed: 15, focus: 6, magicAttack: 7, magicDefense: 8,
            startingGuard: 0, mana: 48, naturalEmotionalType: EmotionalType.Rupture, rarity: rarity,
            talentLoadout: new EnemyTalentLoadout(5, rank, final, selected.Name, SideBattleRank.Middle, talents),
            roomStatBonusPercent: roomStatBonusPercent);
    }

    private static CombatantSkill Service() => Strike(TacticalCombat.PlateauService, "Service rapide", 16, 8, 0);

    private static EnemyTalentEntry Node(string name, string detail) => new(name, detail, "Branch");

    private static CombatantSkill Strike(string key, string name, int power, int mana, int cooldown,
        TacticalAreaShape shape = TacticalAreaShape.Single, bool melee = false, bool ultimate = false) =>
        CombatantSkill.Create(key, name, "Damage", "SingleEnemy", "Damage", mana, 0, power,
            tags: melee ? ["melee", "visual:fist"] : ["ranged", "visual:staff"],
            category: "Physical", tacticalRange: melee ? 1 : 4, tacticalAreaShape: shape, cooldown: cooldown,
            isUltimate: ultimate, emotionalRegister: "Rupture");
}
