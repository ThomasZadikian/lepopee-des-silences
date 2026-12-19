using Leds.Player.Domain.Players;

namespace Leds.Player.Application.Players;

public sealed record PlayerProfileDto(
    Guid Id,
    string DisplayName,
    IReadOnlyCollection<PlayerCharacterDto> Characters,
    PlayerProgressionDto Progression,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    MainStoryProgressDto MainStory,
    IReadOnlyCollection<PlayerPermanentUnlockDto> PermanentUnlocks,
    IReadOnlyCollection<PlayerPermanentItemDto> PermanentItems)
{
    public static PlayerProfileDto FromDomain(PlayerProfile profile)
    {
        return new PlayerProfileDto(
            profile.Id.Value,
            profile.DisplayName,
            profile.Roster.Characters.Select(PlayerCharacterDto.FromDomain).ToArray(),
            PlayerProgressionDto.FromDomain(profile.Progression) with
            {
                PalaceRelationshipHistory = ServantRelationshipHistory.Read(profile)
            },
            profile.CreatedAtUtc,
            profile.UpdatedAtUtc,
            MainStoryProgressDto.FromDomain(profile.MainStoryProgress),
            profile.PermanentUnlocks.Where(unlock => !ServantRelationshipHistory.IsRelationship(unlock))
                .Select(PlayerPermanentUnlockDto.FromDomain).ToArray(),
            profile.PermanentItems.Select(PlayerPermanentItemDto.FromDomain).ToArray());
    }
}

public sealed record MainStoryProgressDto(
    string? SequenceKey,
    string? SequenceVersion,
    string? StepKey,
    string? CheckpointKey,
    bool IsCompleted,
    int HighestDifficultyLevelUnlocked,
    IReadOnlyCollection<string> UnlockedRoomKeys,
    IReadOnlyCollection<string> VisibleRoomKeys)
{
    public static MainStoryProgressDto FromDomain(MainStoryProgress progress) => new(
        progress.SequenceKey,
        progress.SequenceVersion,
        progress.StepKey,
        progress.CheckpointKey,
        progress.IsCompleted,
        progress.HighestDifficultyLevelUnlocked,
        progress.UnlockedRoomKeys.ToArray(),
        progress.VisibleRoomKeys.ToArray());
}

public sealed record PlayerPermanentUnlockDto(
    string UnlockKey,
    string UnlockType,
    Guid? SourceRunId,
    DateTimeOffset UnlockedAtUtc)
{
    public static PlayerPermanentUnlockDto FromDomain(PlayerPermanentUnlock unlock) => new(
        unlock.UnlockKey, unlock.UnlockType, unlock.SourceRunId, unlock.UnlockedAtUtc);
}

public sealed record PlayerPermanentItemDto(
    string ItemDefinitionKey,
    Guid? SourceRunId,
    DateTimeOffset AcquiredAtUtc,
    string? ContainedLiquidDefinitionKey = null,
    Guid ItemInstanceId = default,
    PlayerItemOrigin? Origin = null)
{
    public static PlayerPermanentItemDto FromDomain(PlayerPermanentItem item) => new(
        item.ItemDefinitionKey, item.SourceRunId, item.AcquiredAtUtc, item.ContainedLiquidDefinitionKey, item.Id.Value, item.Origin);
}

public sealed record PlayerCharacterDto(
    Guid Id,
    string DefinitionKey,
    string DisplayName,
    string CharacterType,
    string? ArchetypeKey,
    bool IsArchived,
    DateTimeOffset? ArchivedAtUtc,
    int MaxVitality,
    int BaseMana,
    int BaseCharge,
    IReadOnlyCollection<string> SkillKeys,
    IReadOnlyCollection<PlayerCharacterSkillDto> Skills,
    PlayerCharacterStatsDto Stats,
    int MaxEquippedSkills,
    IReadOnlyCollection<string> ItemKeys,
    IReadOnlyCollection<PlayerCharacterItemDto> Items,
    int MaxEquippedItems)
{
    public static PlayerCharacterDto FromDomain(PlayerCharacter character)
    {
        var manageableSkills = character.Skills
            .Where(s => !string.Equals(s.SkillDefinitionKey, PlayerCharacter.BasicSkillKey, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        return new PlayerCharacterDto(
            character.Id.Value,
            character.DefinitionKey,
            character.DisplayName,
            character.CharacterType,
            character.ArchetypeKey,
            character.IsArchived,
            character.ArchivedAtUtc,
            character.MaxVitality,
            character.BaseMana,
            character.BaseCharge,
            manageableSkills.Select(s => s.SkillDefinitionKey).ToArray(),
            manageableSkills.Select(PlayerCharacterSkillDto.FromDomain).ToArray(),
            PlayerCharacterStatsDto.FromDomain(character.StatBlock),
            PlayerCharacter.MaxEquippedSkills,
            character.ItemKeys.ToArray(),
            character.Items.Select(PlayerCharacterItemDto.FromDomain).ToArray(),
            PlayerCharacter.MaxEquippedItems);
    }
}

public sealed record PlayerCharacterItemDto(
    string ItemKey,
    DateTimeOffset AcquiredAtUtc,
    string? Source,
    bool IsEquipped,
    string Slot,
    Guid ItemInstanceId = default,
    string? Position = null)
{
    public static PlayerCharacterItemDto FromDomain(PlayerCharacterItem item)
    {
        return new PlayerCharacterItemDto(
            item.ItemDefinitionKey,
            item.AcquiredAtUtc,
            item.Source,
            item.IsEquipped,
            item.Position?.ToString() ?? string.Empty,
            item.Id.Value,
            item.Position?.ToString());
    }
}

public sealed record PlayerCharacterSkillDto(
    string SkillKey,
    DateTimeOffset UnlockedAtUtc,
    string? Source,
    bool IsEquipped)
{
    public static PlayerCharacterSkillDto FromDomain(PlayerCharacterSkill skill)
    {
        return new PlayerCharacterSkillDto(
            skill.SkillDefinitionKey,
            skill.UnlockedAtUtc,
            skill.Source,
            skill.IsEquipped);
    }
}

public sealed record PlayerCharacterStatsDto(
    int MaxVitality,
    int AttackPower,
    int Defense,
    int StartingGuard,
    int Speed,
    int Focus,
    int Mana,
    int Charge,
    int MagicAttack,
    int MagicDefense,
    int Movement = 4)
{
    public static PlayerCharacterStatsDto FromDomain(PlayerCharacterStatBlock statBlock)
    {
        return new PlayerCharacterStatsDto(
            statBlock.MaxVitality,
            statBlock.AttackPower,
            statBlock.Defense,
            statBlock.StartingGuard,
            statBlock.Speed,
            statBlock.Focus,
            statBlock.Mana,
            statBlock.Charge,
            statBlock.MagicAttack,
            statBlock.MagicDefense,
            statBlock.Movement);
    }
}

public sealed record PlayerProgressionDto(
    int TotalRunsStarted,
    int TotalRunsCompleted,
    int TotalRunsFailed,
    int TotalRunsAbandoned,
    int PalaceShardCount,
    IReadOnlyCollection<PalaceRelationshipFact>? PalaceRelationshipHistory = null)
{
    public static PlayerProgressionDto FromDomain(PlayerProgression progression)
    {
        return new PlayerProgressionDto(
            progression.TotalRunsStarted,
            progression.TotalRunsCompleted,
            progression.TotalRunsFailed,
            progression.TotalRunsAbandoned,
            progression.PalaceShardCount);
    }
}
