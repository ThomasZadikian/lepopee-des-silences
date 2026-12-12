using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;

namespace Leds.GameEngine.Application.Runs.Dtos;

public sealed record RunPartySnapshotDto(
    IReadOnlyCollection<RunPartyMemberDto> Members)
{
    public static RunPartySnapshotDto? FromDomain(
        RunPlayerSnapshot? snapshot,
        PlayerRuntimeState playerState,
        IReadOnlyCollection<RunItem>? ownedRunItems = null)
    {
        if (snapshot is null)
            return null;

        var itemOrigins = (ownedRunItems ?? []).ToDictionary(item => item.Id.Value, item => item.Origin);
        var members = snapshot.Characters
            .Select((character, index) =>
            {
                bool isMain = index == 0;
                var tree = HeroTalentTrees.For(character.DefinitionKey);
                var points = tree is null ? 0 : character.TalentKeys.Count;
                var heroicKeys = tree?.Heroic is { } node ? new[] { node }.Concat(tree.HeroicContinuation ?? []) : [];
                var heroic = heroicKeys.Count(key => character.TalentKeys.Contains(key.Key));
                var talentBonus = (points - heroic) * CombatTalentProgression.StatPercentPerPoint;
                var currentVitality = isMain ? playerState.CurrentVitality : character.CurrentVitality;
                var currentMana = isMain ? playerState.Mana : character.CurrentMana;
                return new RunPartyMemberDto(
                    Id: character.CharacterId,
                    DefinitionKey: character.DefinitionKey,
                    DisplayName: character.DisplayName,
                    MaxVitality: character.StatBlock.MaxVitality,
                    CurrentVitality: currentVitality,
                    Guard: isMain ? playerState.Guard : 0,
                    Mana: currentMana,
                    Charge: isMain ? playerState.Charge : character.StatBlock.Charge,
                    Movement: character.StatBlock.Movement,
                    IsActive: isMain,
                    IsDefeated: isMain ? playerState.IsDefeated : character.CurrentVitality == 0,
                    EquippedItemKeys: character.EquippedItemKeys,
                    EquipmentLoadout: character.EquipmentLoadout.Select(item =>
                        new RunPartyEquipmentDto(item.RunItemId, item.ItemDefinitionKey, item.Position,
                            item.SourceOwnedItemInstanceId.HasValue,
                            RunItemOriginDto.FromDomain(item.Origin ?? itemOrigins.GetValueOrDefault(item.RunItemId)))).ToArray(),
                    Skills: character.Skills
                        .Select(RunPartyMemberSkillDto.FromDomain)
                        .ToArray(),
                    TalentTree: tree,
                    TalentKeys: character.TalentKeys,
                    CombatLevel: 1 + points,
                    CombatStats: RunCombatStatDto.Project(character, talentBonus),
                    ProjectedVitality: CombatTalentProgression.Scale(currentVitality, talentBonus),
                    ProjectedMana: CombatTalentProgression.Scale(currentMana, talentBonus),
                    MaxMana: isMain ? playerState.MaxMana : character.StatBlock.Mana);
            })
            .ToArray();

        return new RunPartySnapshotDto(members);
    }
}

public sealed record RunPartyMemberDto(
    Guid Id,
    string DefinitionKey,
    string DisplayName,
    int MaxVitality,
    int CurrentVitality,
    int Guard,
    int Mana,
    int Charge,
    bool IsActive,
    bool IsDefeated,
    IReadOnlyCollection<RunPartyMemberSkillDto> Skills,
    int Movement = 4,
    IReadOnlyCollection<string>? EquippedItemKeys = null,
    IReadOnlyCollection<RunPartyEquipmentDto>? EquipmentLoadout = null,
    HeroTalentTree? TalentTree = null,
    IReadOnlyCollection<string>? TalentKeys = null,
    int CombatLevel = 1,
    IReadOnlyList<RunCombatStatDto>? CombatStats = null,
    int? ProjectedVitality = null,
    int? ProjectedMana = null,
    int? MaxMana = null);

public sealed record RunPartyEquipmentDto(Guid ItemId, string DefinitionKey, string Position, bool IsProfileItem, RunItemOriginDto? Origin = null);

public sealed record RunPartyMemberSkillDto(
    string Key,
    string DisplayName,
    string SkillType,
    string TargetingMode,
    string EffectType,
    int ManaCost,
    int ChargeCost,
    int BasePower,
    string TemporarySlot = "Permanent",
    string? EmotionalRegister = null)
{
    public static RunPartyMemberSkillDto FromDomain(RunCharacterSkillSnapshot skill) => new(
        skill.SkillDefinitionKey,
        skill.DisplayName,
        skill.SkillType,
        skill.TargetingMode,
        skill.EffectType,
        skill.ManaCost,
        skill.ChargeCost,
        skill.BasePower,
        skill.TemporarySlot,
        skill.EmotionalRegister);
}
