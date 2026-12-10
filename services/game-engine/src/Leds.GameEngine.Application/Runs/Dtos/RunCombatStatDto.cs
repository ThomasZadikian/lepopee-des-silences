using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Runs.Dtos;

/// <summary>Preparation values for the next encounter, before situational modifiers.</summary>
public sealed record RunCombatStatDto(string Stat, int? Base, int? Equipment, int Talents, int Total)
{
    internal static IReadOnlyList<RunCombatStatDto> Project(RunCharacterSnapshot character, int talentBonus)
    {
        var gear = character.StatBlock;
        var baseline = character.EquipmentBaseline;
        var passives = character.DefinitionKey.Equals("character.mina", StringComparison.OrdinalIgnoreCase)
            ? MinaCombatKit.StartingPassives(character.TalentKeys)
            : [];

        RunCombatStatDto Row(string name, int? raw, int equipped, CombatStat stat = CombatStat.None,
            bool talentScales = true, int minimum = 0)
        {
            var scaled = talentScales ? CombatTalentProgression.Scale(equipped, talentBonus) : equipped;
            var percent = stat == CombatStat.None ? 0
                : passives.Where(effect => effect.Stat == stat).Sum(effect => effect.Percent);
            // Ordinary allied CombatStat percentage statuses use ToEven after talent scaling.
            var total = Math.Max(minimum, scaled + (int)Math.Round(scaled * percent / 100.0));
            return new(name, raw, raw.HasValue ? equipped - raw.Value : null, total - equipped, total);
        }

        return
        [
            Row("MaxVitality", baseline?.MaxVitality, gear.MaxVitality, minimum: 1),
            Row("Mana", baseline?.Mana, gear.Mana),
            Row("AttackPower", baseline?.AttackPower, gear.AttackPower, CombatStat.AttackPower),
            Row("MagicAttack", baseline?.MagicAttack, gear.MagicAttack, CombatStat.MagicAttack),
            Row("Defense", baseline?.Defense, gear.Defense, CombatStat.Defense),
            Row("MagicDefense", baseline?.MagicDefense, gear.MagicDefense, CombatStat.MagicDefense),
            Row("StartingGuard", baseline?.StartingGuard, gear.StartingGuard),
            Row("Speed", baseline?.Speed, gear.Speed, CombatStat.Speed, minimum: 1),
            Row("Focus", baseline?.Focus, gear.Focus, CombatStat.Focus),
            // The gear is an additive Evasion status, not part of the talent-scaled base snapshot.
            Row("Evasion", 0, character.EquipmentEvasion, talentScales: false),
        ];
    }
}
