using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Application.DevTools;

internal static class DeveloperBossTraining
{
    internal const string Scenario = "grand-mannequin";
    internal const string SummonKey = "skill.training.boss.reinforcement";
    internal const string EntranceKey = "skill.training.boss.entrance";
    internal const string TremorKey = "skill.training.boss.tremor";
    internal static readonly CombatantSkill Sweep = Attack("skill.training.boss.sweep", "Balayage de bois", 21,
        shape: TacticalAreaShape.Cross);
    private static readonly CombatantSkill Rotation = Attack(TacticalCombat.TrainingBossRotation, "Rotation mortelle",
        21, mana: 20, cooldown: 4, shape: TacticalAreaShape.Cross, visual: "claw");

    internal static Combatant CreateBoss(CombatTalentProgression? authored = null, string rarity = "Epic")
    {
        var progression = authored ?? new(5, 5, true);
        var skills = new List<CombatantSkill> { Attack("skill.training.boss.strike", "Frappe de bois massive", 20) };
        if (progression.BranchRank >= 2) skills.Add(Sweep);
        skills.Add(Rotation);
        return Combatant.CreateEnemy(
            TacticalCombat.TrainingBossSourceFor(progression), "Grand mannequin d’entraînement", "Bruiser", maxVitality: 250,
            skills: skills, startingGuard: 10, attackPower: 25, defense: 25, magicAttack: 35, magicDefense: 35,
            speed: 10, focus: 5, mana: 150, movement: 5, naturalEmotionalType: EmotionalType.Effroi,
            sourceDefinitionKey: TacticalCombat.TrainingBossDefinition, rarity: rarity, talents: progression);
    }

    internal static Combatant CreateCompanion(string suffix) =>
        DeveloperEnemyTalentTraining.Create(new DeveloperEnemyTalentTraining.Build("dummy-1", null, 1),
            "Mannequin d’entraînement " + suffix, maxVitality: 65);

    private static readonly EnemyTalentDto[] TalentNodes =
    [
            new("Aura menaçante", "+10 % aux attributs de combat des autres mannequins tant que le boss est debout.", "Innate"),
            new("Montée en force", "Après une attaque hors du rang Avant, avance d’un rang. +2 % aux attaques et −2 % aux défenses physiques et magiques de base par avancée. Cumulable.", "Branch"),
            new("Balayage de bois", "Depuis l’avant, frappe le rang de sa cible et revient à l’arrière. Annule les cumuls de Montée en force.", "Branch"),
            new("Secousse du retour", "Après le recul du Balayage, chaque unité debout des deux camps perd 2 % de ses PV maximum, garde ignorée.", "Branch"),
            new("Bouclier forcé", "À l’Arrière, redirige une attaque directe vers un autre mannequin vivant s’il y en a un. Celui-ci subit 150 % des dégâts du coup.", "Branch"),
            new("Faiblesse", "À l’Avant, dès que les pertes de PV cumulées atteignent 15 % des PV max, recule à l’Arrière. Pendant 2 tours, le boss ne peut pas agir et subit +15 % de dégâts. Ses alliés gagnent +5 % de dégâts infligés.", "Branch"),
            new("Terreur", "L’aura augmente de 4 % les dégâts subis par tous les héros.", "Final"),
    ];

    internal static EnemyTalentTreeDto? Describe(Combatant enemy)
    {
        if (TacticalCombat.TrainingBossProgressionOf(enemy) is not { } progression) return null;
        var talents = TalentNodes.Take(1 + progression.BranchRank).ToList();
        if (progression.FinalUnlocked) talents.Add(TalentNodes[^1]);
        return EnemyTalentTreeDto.FromProgression(progression, "Aura menaçante", talents);
    }

    internal static TacticalCombatEventDto? Opening(TacticalCombat combat) => combat.TrainingBoss is { } boss
        ? TacticalCombatEventDto.Skill(boss.Id.Value, boss.DisplayName, EntranceKey, "Entrée du Grand mannequin",
            boss.Id.Value, [], visual: "quake") with { Automatic = true }
        : null;

    private static CombatantSkill Attack(string key, string name, int power, int mana = 0, int cooldown = 0,
        TacticalAreaShape shape = TacticalAreaShape.Single, string visual = "hammer") =>
        CombatantSkill.Create(key, name, "Damage", "SingleEnemy", "Damage", mana, 0,
            basePower: power, cooldown: cooldown, category: "Physical", tacticalAreaShape: shape,
            tags: ["melee", $"visual:{visual}"], emotionalRegister: "Effroi");
}
