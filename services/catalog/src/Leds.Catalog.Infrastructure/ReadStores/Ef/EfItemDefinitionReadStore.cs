using System.Text.Json;
using System.Text.Json.Serialization;
using Leds.Catalog.Application.Items.Definitions.Dtos;
using Leds.Catalog.Application.Items.Definitions.Ports;
using Leds.Catalog.Domain.CatalogContent;
using Leds.Catalog.Domain.Items;
using Leds.Catalog.Infrastructure.Persistence;
using Leds.Catalog.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Leds.Catalog.Infrastructure.ReadStores.Ef;

public sealed class EfItemDefinitionReadStore : IItemDefinitionReadStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly CatalogDbContext _context;

    public EfItemDefinitionReadStore(CatalogDbContext context)
    {
        _context = context;
    }

    public async Task<ItemDefinitionDto?> GetDtoByKeyAsync(string key, CancellationToken cancellationToken)
    {
        var entity = await _context.ItemDefinitions
            .FirstOrDefaultAsync(e => e.Key == key, cancellationToken);

        return entity is null ? null : MapToDto(entity);
    }

    public async Task<IReadOnlyCollection<ItemDefinitionDto>> ListActiveDtosAsync(CancellationToken cancellationToken)
    {
        var entities = await _context.ItemDefinitions
            .Where(e => e.Status == "Active")
            .ToListAsync(cancellationToken);

        return entities.Where(e => !RetiredPalaceContent.Item(e.Key)).Select(MapToDto).ToArray();
    }

    private static ItemDefinitionDto MapToDto(ItemDefinitionEntity entity)
    {
        var equipmentEffects = JsonSerializer.Deserialize<List<ItemEquipmentEffect>>(
            entity.EquipmentEffectsJson ?? "[]", JsonOptions) ?? [];
        var readablePages = JsonSerializer.Deserialize<List<string>>(
            entity.ReadablePagesJson ?? "[]", JsonOptions) ?? [];
        var allowedSlots = JsonSerializer.Deserialize<List<string>>(entity.AllowedSlotsJson, JsonOptions) ?? [];
        var proficiencyTags = JsonSerializer.Deserialize<List<string>>(entity.ProficiencyTagsJson, JsonOptions) ?? [];
        var palaceShardCost = ItemPricing.ForRarity(entity.Rarity);

        return new ItemDefinitionDto(
            entity.Id,
            entity.Key,
            entity.Version,
            string.IsNullOrWhiteSpace(entity.DisplayName) ? entity.Name : entity.DisplayName,
            entity.Description,
            entity.NarrativeText,
            entity.Category,
            entity.FlavorTag,
            entity.Rarity,
            entity.UsageMode,
            entity.Lifecycle,
            entity.StackPolicy,
            entity.MaxStack,
            entity.IsUsableInCombat,
            entity.IsUsableOutsideCombat,
            RetiredPalaceContent.Item(entity.Key) ? "Deprecated" : entity.Status,
            IsPermanentEligible: string.Equals(entity.Duration, nameof(ItemDuration.Permanent), StringComparison.OrdinalIgnoreCase),
            EquipmentEffects: equipmentEffects.Select(ItemEquipmentEffectDto.FromDomain).ToArray(),
            IsContainer: entity.IsContainer,
            ContainerCapacity: entity.ContainerCapacity,
            IsLiquid: entity.IsLiquid,
            EffectValue: entity.EffectValue,
            EffectRunType: entity.EffectRunType,
            ReadablePages: readablePages,
            TacticalRange: entity.TacticalRange,
            TacticalAreaShape: entity.TacticalAreaShape,
            RequiresLineOfSight: entity.RequiresLineOfSight,
            BasicAttackPower: entity.BasicAttackPower,
            BasicAttackCategory: entity.BasicAttackCategory,
            PalaceShardCost: palaceShardCost,
            AllowedSlots: allowedSlots,
            UniqueEquipGroup: entity.UniqueEquipGroup,
            ProficiencyTags: proficiencyTags);
    }
}
