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

    internal sealed record Loadout(IReadOnlyCollection<CatalogItemDefinitionSnapshot> Definitions,
        IReadOnlyCollection<RunEquipmentAssignment> Assignments, IReadOnlyCollection<RunItem> Items, RunItemOrigin Origin);
}
