using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;

namespace Leds.GameEngine.Application.Runs.Dtos;

public sealed record PlayerRuntimeStateDto(
    int MaxVitality,
    int CurrentVitality,
    int Guard,
    int Mana,
    int MaxMana,
    int Charge,
    IReadOnlyCollection<PlayerRuntimeSkillDto> Skills)
{
    public static PlayerRuntimeStateDto FromDomain(Run run)
    {
        var state = run.PlayerState;
        var character = run.PlayerSnapshot?.Characters.FirstOrDefault();
        var points = character is not null && HeroTalentTrees.For(character.DefinitionKey) is not null
            ? HeroTalentTrees.CurrentSelection(character.DefinitionKey,character.TalentKeys).Count : 0;
        var bonus = points * CombatTalentProgression.StatPercentPerPoint;
        int EffectiveResource(int amount) => CombatTalentProgression.Scale(amount, bonus);

        return new PlayerRuntimeStateDto(
            EffectiveResource(state.MaxVitality),
            EffectiveResource(state.CurrentVitality),
            state.Guard,
            EffectiveResource(state.Mana),
            EffectiveResource(state.MaxMana),
            state.Charge,
            state.Skills.Select(PlayerRuntimeSkillDto.FromDomain).ToArray());
    }
}

public sealed record PlayerRuntimeSkillDto(
    string Key,
    string DisplayName,
    string SkillType,
    string TargetingType,
    string EffectType,
    int ManaCost,
    int ChargeCost,
    int BasePower)
{
    public static PlayerRuntimeSkillDto FromDomain(PlayerRuntimeSkill skill)
    {
        return new PlayerRuntimeSkillDto(
            skill.Key,
            skill.DisplayName,
            skill.SkillType,
            skill.TargetingType,
            skill.EffectType,
            skill.ManaCost,
            skill.ChargeCost,
            skill.BasePower);
    }
}