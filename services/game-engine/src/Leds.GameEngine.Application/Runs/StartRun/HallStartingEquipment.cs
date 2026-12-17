using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Application.Runs.ChangeRunEquipment;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Runs.StartRun;

/// <summary>Allocates separate, run-owned examples of the Catalog's Hall starter pieces.</summary>
internal static class HallStartingEquipment
{
    private const string Prefix = "item.palace-starter.";

    private static readonly (string Position, string Slug)[] CommonPieces =
    [
        ("Head", "casque"), ("Neck", "cou"), ("Cape", "cape"), ("Wrist", "brassards"),
        ("Hand", "main"), ("Legs", "jambiere"), ("Feet", "pied"), ("Ring1", "bague"), ("Relic", "bijou")
    ];

    public static bool IsCanonicalParty(IReadOnlyCollection<PlayerRunSnapshotCharacter> party) =>
        party.Select(member => member.DefinitionKey).SequenceEqual(
            ["character.player.self", "character.mina", "character.thomas", "character.mane"],
            StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyDictionary<Guid, Loadout> Create(
        IReadOnlyCollection<PlayerRunSnapshotCharacter> party,
        IReadOnlyCollection<CatalogItemDefinitionSnapshot> catalogItems,
        string roomName)
    {
        var byKey = catalogItems.ToDictionary(item => item.Key, StringComparer.OrdinalIgnoreCase);
        var origin = new RunItemOrigin(RunItemOriginKind.Starter, roomName);

        return party.ToDictionary(member => member.CharacterId, member =>
        {
            var weapon = member.DefinitionKey.ToLowerInvariant() switch
            {
                "character.mina" => "baton",
                "character.thomas" => "livre",
                "character.mane" => "sceptre",
                _ => "epee"
            };
            var definitions = new List<CatalogItemDefinitionSnapshot>();
            var assignments = new List<RunEquipmentAssignment>();
            var items = new List<RunItem>();
            foreach (var (position, slug) in CommonPieces.Append(("MainWeapon", weapon)))
            {
                var key = Prefix + slug;
                if (!byKey.TryGetValue(key, out var definition)
                    || definition.IsPermanentEligible || definition.MaxStack != 1
                    || !string.Equals(definition.UsageMode, "Equip", StringComparison.OrdinalIgnoreCase)
                    || !(definition.AllowedSlots ?? []).Any(slot => ChangeRunEquipmentCommandHandler.Accepts(position, slot)))
                    throw new InvalidOperationException($"Hall starter piece '{key}' is not published for '{position}'.");

                CatalogItemEquipmentEffectValidator.Validate(key, definition.EquipmentEffects ?? []);
                var item = CatalogRunItemMapper.Create(definition, 1);
                items.Add(item);
                definitions.Add(definition);
                assignments.Add(new RunEquipmentAssignment(item.Id.Value, null, key, position, origin));
            }

            return new Loadout(definitions, assignments, items, origin);
        });
    }

    public static IReadOnlyDictionary<Guid, Loadout> Restore(
        IReadOnlyCollection<PlayerRunSnapshotCharacter> party,
        IReadOnlyCollection<CatalogItemDefinitionSnapshot> catalogItems,
        PalaceWardrobeSnapshot previous,
        string roomName,
        out IReadOnlyCollection<RunItem> owned)
    {
        var byKey = catalogItems.ToDictionary(item => item.Key, StringComparer.OrdinalIgnoreCase);
        var copies = previous.Items.ToDictionary(item => item.Id.Value, item => item.CopyForNextTraversal());
        owned = copies.Values.ToArray();
        var used = new HashSet<Guid>();

        return party.ToDictionary(member => member.CharacterId, member =>
        {
            var definitions = new List<CatalogItemDefinitionSnapshot>();
            var assignments = new List<RunEquipmentAssignment>();
            var prior = previous.Members.SingleOrDefault(saved =>
                string.Equals(saved.DefinitionKey, member.DefinitionKey, StringComparison.OrdinalIgnoreCase));
            foreach (var slot in prior?.Assignments ?? [])
            {
                if (!copies.TryGetValue(slot.RunItemId, out var item)
                    || !byKey.TryGetValue(item.DefinitionKey, out var definition)
                    || !(definition.AllowedSlots ?? []).Any(allowed => ChangeRunEquipmentCommandHandler.Accepts(slot.Position, allowed))
                    || !used.Add(slot.RunItemId)) continue;

                CatalogItemEquipmentEffectValidator.Validate(definition.Key, definition.EquipmentEffects ?? []);
                definitions.Add(definition);
                assignments.Add(slot with
                {
                    RunItemId = item.Id.Value,
                    ItemDefinitionKey = item.DefinitionKey,
                    Origin = item.Origin
                });
            }

            // Missing/retired definitions stay in the shared wardrobe bag, not in an invalid slot.
            return new Loadout(definitions, assignments, [], new RunItemOrigin(RunItemOriginKind.Starter, roomName));
        });
    }

    internal sealed record Loadout(IReadOnlyCollection<CatalogItemDefinitionSnapshot> Definitions,
        IReadOnlyCollection<RunEquipmentAssignment> Assignments, IReadOnlyCollection<RunItem> Items, RunItemOrigin Origin);
}
