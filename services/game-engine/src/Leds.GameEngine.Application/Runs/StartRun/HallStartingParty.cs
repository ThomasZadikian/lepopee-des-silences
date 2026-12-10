using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Runs.StartRun;

/// <summary>Builds the Hall starter formation from published Catalog kits without writing to Player.</summary>
public static class HallStartingParty
{
    private static readonly string[] StarterNpcKeys =
        ["npc.mina", "npc.thomas", "npc.mane", "npc.john", "npc.elise"];

    public static IReadOnlyCollection<PlayerRunSnapshotCharacter> Fill(
        IReadOnlyCollection<PlayerRunSnapshotCharacter> selected,
        IReadOnlyCollection<CatalogNpcDefinition> npcs,
        IEnumerable<string> combatDefinitionKeys)
    {
        var compatible = combatDefinitionKeys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var canonical = new[] { "mina", "thomas", "mane" }.Select(slug =>
        {
            var npc = npcs.FirstOrDefault(candidate => candidate.Key == $"npc.hall-starter-{slug}");
            var offering = GetKit(npc);
            return (Npc: npc, Offering: offering);
        }).ToArray();
        if (selected.FirstOrDefault() is { } protagonist
            && canonical.All(entry => entry.Npc is not null && entry.Offering?.TargetKey is { } key && compatible.Contains(key)))
        {
            // Fixed Hall party, not a rewrite of the permanent Player roster.
            // Reuse a selected permanent instance only if it is one of these three.
            return [protagonist, .. canonical.Select(entry =>
                selected.Skip(1).FirstOrDefault(character => string.Equals(
                    character.DefinitionKey, entry.Offering!.TargetKey, StringComparison.OrdinalIgnoreCase))
                ?? CreateMember(entry.Npc!, entry.Offering!))];
        }

        var existing = selected.Take(Run.MaxPartySize).ToList();
        if (existing.Count is 0 or Run.MaxPartySize)
            return existing;

        var occupied = existing.Select(character => character.DefinitionKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var npcKey in StarterNpcKeys)
        {
            var npc = npcs.FirstOrDefault(candidate =>
                string.Equals(candidate.Key, npcKey, StringComparison.OrdinalIgnoreCase));
            var companion = GetKit(npc);
            if (npc is null || companion?.TargetKey is not { } key
                || !compatible.Contains(key) || !occupied.Add(key))
                continue;

            existing.Add(CreateMember(npc, companion));

            if (existing.Count == Run.MaxPartySize)
                break;
        }

        return existing;
    }

    private static CatalogNpcOffering? GetKit(CatalogNpcDefinition? npc) =>
        npc?.Offerings?.FirstOrDefault(offering =>
            string.Equals(offering.Kind, "Companion", StringComparison.OrdinalIgnoreCase)
            && offering.TargetKey is not null && offering.CompanionKit is not null);

    private static PlayerRunSnapshotCharacter CreateMember(CatalogNpcDefinition npc, CatalogNpcOffering offering)
    {
        var kit = offering.CompanionKit!;
        return new PlayerRunSnapshotCharacter(
            Guid.NewGuid(), offering.TargetKey!, npc.DisplayName,
            new PlayerRunSnapshotCharacterStats(
                kit.MaxVitality, kit.AttackPower, kit.Defense, kit.StartingGuard,
                kit.Speed, kit.Initiative, kit.Focus, kit.Mana, kit.Charge,
                kit.MagicAttack, kit.MagicDefense),
            kit.SkillKeys.Select(skill =>
                new PlayerRunSnapshotCharacterSkill(skill, "", "", "", "", 0, 0, 0)).ToArray());
    }
}
