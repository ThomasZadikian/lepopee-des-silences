using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Runs.StartRun;

/// <summary>Fills unoccupied seats with existing Catalog companions, only for this run.</summary>
public static class HallStartingParty
{
    private static readonly string[] StarterNpcKeys =
        ["npc.mina", "npc.thomas", "npc.mane", "npc.john", "npc.elise"];

    public static IReadOnlyCollection<PlayerRunSnapshotCharacter> Fill(
        IReadOnlyCollection<PlayerRunSnapshotCharacter> selected,
        IReadOnlyCollection<CatalogNpcDefinition> npcs,
        IEnumerable<string> combatDefinitionKeys)
    {
        var existing = selected.Take(Run.MaxPartySize).ToList();
        if (existing.Count is 0 or Run.MaxPartySize)
            return existing;

        var compatible = combatDefinitionKeys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var occupied = existing.Select(character => character.DefinitionKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var npcKey in StarterNpcKeys)
        {
            var npc = npcs.FirstOrDefault(candidate =>
                string.Equals(candidate.Key, npcKey, StringComparison.OrdinalIgnoreCase));
            var companion = npc?.Offerings?.FirstOrDefault(offering =>
                string.Equals(offering.Kind, "Companion", StringComparison.OrdinalIgnoreCase)
                && offering.TargetKey is not null && offering.CompanionKit is not null);
            if (npc is null || companion?.TargetKey is not { } key || companion.CompanionKit is not { } kit
                || !compatible.Contains(key) || !occupied.Add(key))
                continue;

            // This identifier belongs to the run snapshot, not to the permanent Player roster.
            // PlayerSkillMerger resolves the rest of each skill from the Catalog.
            existing.Add(new PlayerRunSnapshotCharacter(
                Guid.NewGuid(), key, npc.DisplayName,
                new PlayerRunSnapshotCharacterStats(
                    kit.MaxVitality, kit.AttackPower, kit.Defense, kit.StartingGuard,
                    kit.Speed, kit.Initiative, kit.Focus, kit.Mana, kit.Charge,
                    kit.MagicAttack, kit.MagicDefense),
                kit.SkillKeys.Select(skill =>
                    new PlayerRunSnapshotCharacterSkill(skill, "", "", "", "", 0, 0, 0)).ToArray()));

            if (existing.Count == Run.MaxPartySize)
                break;
        }

        return existing;
    }
}
