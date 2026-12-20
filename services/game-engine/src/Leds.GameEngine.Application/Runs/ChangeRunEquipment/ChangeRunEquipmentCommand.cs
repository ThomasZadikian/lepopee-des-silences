using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Players;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Runs;
using MediatR;

namespace Leds.GameEngine.Application.Runs.ChangeRunEquipment;

public sealed record ChangeRunEquipmentCommand(Guid RunId, Guid CharacterId, string Position, Guid? ItemId, Guid PlayerId, string? UpgradeFromKey = null)
    : IRequest<ChangeRunEquipmentResponse>;

public sealed record ChangeRunEquipmentResponse(RunDto Run);

public sealed class ChangeRunEquipmentCommandHandler(
    IRunRepository repository,
    IPlayerRunSnapshotGateway profiles,
    PlayerSkillMerger skillMerger,
    PlayerStatMerger statMerger,
    IPlayerProfileGateway playerProfiles,
    ICatalogContentGateway catalog)
    : IRequestHandler<ChangeRunEquipmentCommand, ChangeRunEquipmentResponse>
{
    private static readonly string[] Positions =
        ["Head", "Neck", "Shoulders", "Cape", "Chest", "Wrist", "Hand", "Waist", "Legs", "Feet",
         "Ring1", "Ring2", "Relic", "MainWeapon", "OffWeapon"];

    public async Task<ChangeRunEquipmentResponse> Handle(ChangeRunEquipmentCommand command, CancellationToken ct)
    {
        var run = await repository.GetByIdAsync(new RunId(command.RunId), ct);
        if (run is null || run.PlayerId != command.PlayerId)
            throw new NotFoundException("Run", command.RunId);

        if (run.ExplorationMode == ExplorationMode.Spatial && (run.HasPendingRewardOffer || run.GetSpatialMerchantIntent() is not null))
            throw new ConflictException("Termine la récompense ou l’échange en cours avant de modifier le groupe.");

        if (run.Status != RunStatus.Active || run.HasActiveCombat)
            throw new ConflictException("L’équipement se change uniquement entre les combats, dans une partie active.");

        var party = run.PlayerSnapshot?.Characters ?? [];
        var member = party.FirstOrDefault(character => character.CharacterId == command.CharacterId)
            ?? throw new NotFoundException("Run character", command.CharacterId);
        var position = Positions.FirstOrDefault(p => Matches(p, command.Position))
            ?? throw new ConflictException("Emplacement d’équipement inconnu.");
        var previous = member.EquipmentLoadout.FirstOrDefault(entry => Matches(entry.Position, position));

        var isUpgrade = command.UpgradeFromKey is not null;
        if (!isUpgrade && command.ItemId is { } sameItem && sameItem == previous?.RunItemId)
            return new(RunDto.FromDomain(run));

        var next = member.EquipmentLoadout.Where(entry => !Matches(entry.Position, position)).ToList();
        RunItem? itemToUpgrade = null;
        CatalogItemDefinitionSnapshot? legendaryDefinition = null;
        string? upgradeMaterial = null;
        if (isUpgrade)
        {
            if (previous is null || previous.SourceOwnedItemInstanceId.HasValue || previous.RunItemId != command.ItemId
                || !Matches(previous.ItemDefinitionKey, command.UpgradeFromKey))
                throw new ConflictException("Cette pièce a changé. Vérifie sa rareté avant de réessayer.");
            itemToUpgrade = run.OwnedRunItems.SingleOrDefault(item => item.Id.Value == previous.RunItemId)
                ?? throw new ConflictException("Cette pièce n’appartient pas à la traversée.");
            PalaceEquipmentUpgrade.Validate(itemToUpgrade);
            upgradeMaterial = PalaceEquipmentUpgrade.Material(itemToUpgrade);
            if (!run.RunItems.Any(item => item.DefinitionKey == upgradeMaterial && item.Quantity > 0))
                throw new ConflictException(upgradeMaterial == RunItem.PalaceChromaticShardKey
                    ? "Il te manque un éclat chromatique." : "Il te manque un éclat de forge du Palais.");
            if (itemToUpgrade.Rarity == RunItemRarity.Legendary)
            {
                var published = await catalog.GetItemDefinitionByKeyAsync(itemToUpgrade.DefinitionKey, ct);
                if (!published.IsSuccess)
                    throw new ConflictException("La pièce légendaire d’origine n’est pas publiée.");
                legendaryDefinition = published.Value;
            }
            next.Add(previous with { ItemDefinitionKey = PalaceEquipmentUpgrade.NextKey(itemToUpgrade, legendaryDefinition) });
        }
        else if (command.ItemId is { } requestedItem)
        {
            var item = run.RunItems.FirstOrDefault(item => item.Id.Value == requestedItem)
                ?? throw new ConflictException("Cet objet n’est pas disponible dans la besace.");
            if (item.Quantity != 1)
                throw new ConflictException("Seuls les équipements non empilés peuvent être portés.");

            next.Add(new RunEquipmentAssignment(item.Id.Value, null, item.DefinitionKey, position, item.Origin));
        }
        else
        {
            if (previous is null)
                return new(RunDto.FromDomain(run));
            if (previous.SourceOwnedItemInstanceId.HasValue)
                throw new ConflictException("Un équipement de départ peut être remplacé, mais pas retiré de la partie.");
            if (run.RunItems.Count >= run.RunItemCapacity)
                throw new ConflictException("La besace est pleine. Libère une place avant de retirer cet équipement.");

            var original = member.EquipmentBaseline?.ProfileEquipment.FirstOrDefault(item => Matches(item.Position, position));
            if (original is not null)
                next.Add(original);
        }

        var currentKeys = member.EquipmentLoadout.Count > 0
            ? member.EquipmentLoadout.Select(item => item.ItemDefinitionKey).ToArray()
            : member.EquippedItemKeys;
        var nextKeys = next.Select(item => item.ItemDefinitionKey).ToArray();
        var resolved = (await skillMerger.ResolveEquippedItemsAsync(
            currentKeys.Concat(nextKeys).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), ct))
            .ToDictionary(item => item.Key, StringComparer.OrdinalIgnoreCase);
        var currentDefinitions = currentKeys.Select(key => resolved[key]);
        var definitions = nextKeys.Select(key => resolved[key]).ToArray();
        RunItem? upgradedItem = null;
        if (command.ItemId is { } equippedId)
        {
            var equipped = next.Single(item => item.RunItemId == equippedId);
            var definition = definitions.First(item => Matches(item.Key, equipped.ItemDefinitionKey));
            if (!(definition.AllowedSlots ?? []).Any(slot => Accepts(position, slot)))
                throw new ConflictException("Cet objet n’est pas compatible avec cet emplacement.");

            if (itemToUpgrade is not null)
                upgradedItem = PalaceEquipmentUpgrade.CreateUpgrade(itemToUpgrade, definition, legendaryDefinition);

            if (definition.ProficiencyTags is { Count: > 0 } tags)
            {
                var fullProfile = await playerProfiles.GetProfileAsync(run.PlayerId, ct);
                var archetype = fullProfile.Characters.FirstOrDefault(c => c.Id == member.CharacterId)?.ArchetypeKey;
                var proficiencies = string.IsNullOrWhiteSpace(archetype)
                    ? [] : await catalog.GetArchetypeProficienciesAsync(archetype, ct);
                if (tags.Any(tag => !proficiencies.Contains(tag, StringComparer.OrdinalIgnoreCase)))
                    throw new ConflictException("Ce personnage ne dispose pas de la maîtrise requise pour cet objet.");
            }
        }

        if (definitions.Where(item => !string.IsNullOrWhiteSpace(item.UniqueEquipGroup))
            .GroupBy(item => item.UniqueEquipGroup!, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
            throw new ConflictException("Ce personnage porte déjà un équipement de la même famille unique.");

        var profile = member.EquipmentBaseline is null
            ? (await profiles.GetRunSnapshotAsync(run.PlayerId, ct)).Characters
                .FirstOrDefault(character => character.CharacterId == member.CharacterId)
            : null;
        var baseline = member.EquipmentBaseline ?? CaptureBaseline(member, profile);
        var raw = new PlayerRunSnapshotCharacterStats(baseline.MaxVitality, baseline.AttackPower, baseline.Defense,
            baseline.StartingGuard, baseline.Speed, baseline.Initiative, baseline.Focus, baseline.Mana, baseline.Charge,
            baseline.MagicAttack, baseline.MagicDefense, baseline.Movement);
        var effects = definitions.SelectMany(item => item.EquipmentEffects ?? []).ToArray();
        var effective = statMerger.ComputeEffectiveStats(raw, effects);

        var oldGrants = GrantKeys(currentDefinitions.SelectMany(item => item.EquipmentEffects ?? []));
        var permanentKeys = profile?.SkillKeys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var retained = member.Skills.Where(skill => skill.TemporarySlot != "Equipment"
            && (member.EquipmentBaseline is not null || skill.TemporarySlot != "Permanent"
                || !oldGrants.Contains(skill.SkillDefinitionKey)
                || permanentKeys?.Contains(skill.SkillDefinitionKey) == true)).ToArray();
        var grantKeys = GrantKeys(effects);
        grantKeys.ExceptWith(retained.Select(skill => skill.SkillDefinitionKey));
        if (grantKeys.Count > 2)
            throw new ConflictException("Un personnage ne peut recevoir que deux sorts différents de son équipement.");

        var needsStrike = retained.Any(skill => Matches(skill.SkillDefinitionKey, "skill.basic.strike"));
        var onlyStrike = retained.Where(skill => Matches(skill.SkillDefinitionKey, "skill.basic.strike"))
            .Select(skill => new PlayerRunSnapshotCharacterSkill(skill.SkillDefinitionKey, skill.DisplayName,
                skill.SkillType, skill.TargetingMode, skill.EffectType, skill.ManaCost, skill.ChargeCost, skill.BasePower))
            .ToArray();
        var weaponKey = next.FirstOrDefault(item => item.Position == "MainWeapon")?.ItemDefinitionKey;
        var weapon = definitions.FirstOrDefault(item => Matches(item.Key, weaponKey));
        var merged = await skillMerger.MergeSkillsAsync(
            new(member.CharacterId, member.DefinitionKey, member.DisplayName, raw, onlyStrike),
            effects.Where(effect => effect.SkillKey is not null && grantKeys.Contains(effect.SkillKey)).ToArray(),
            ct, weapon);
        var rebuilt = merged.Select(skill => ToSnapshot(skill,
            needsStrike && Matches(skill.Key, "skill.basic.strike") ? "Permanent" : "Equipment"));
        var finalSkills = retained.Where(skill => !Matches(skill.SkillDefinitionKey, "skill.basic.strike"))
            .Concat(rebuilt).ToArray();

        if (upgradedItem is not null && upgradeMaterial is not null)
            run.UpgradeOwnedEquipment(upgradedItem, upgradeMaterial);

        member.SetEquipmentBaseline(baseline);
        member.SetEquipmentEvasion(effective.Evasion);
        run.ReplaceCharacterStats(member.CharacterId, effective.MaxVitality, effective.AttackPower,
            effective.Defense, effective.StartingGuard, effective.Speed, raw.Initiative, effective.Focus, effective.Mana,
            raw.Charge, effective.MagicAttack, effective.MagicDefense, effective.Movement,
            next.Select(item => item.ItemDefinitionKey).ToArray(), next);
        if (finalSkills.Length > 0)
            run.ReplaceCharacterSkills(member.CharacterId, finalSkills);
        if (party.First().CharacterId == member.CharacterId)
        {
            run.ReplacePlayerStats(effective.MaxVitality, effective.Mana, run.PlayerState.Charge,
                effective.AttackPower, effective.Defense, effective.Speed, effective.Focus, effective.MagicAttack,
                effective.MagicDefense, effective.GuardBonusPercent);
            run.ReplaceEquipmentCombatBonuses(
                effects.Where(effect => Matches(effect.Kind, "DamageReductionByType") && effect.Condition is null
                    && !string.IsNullOrWhiteSpace(effect.AffinityRegister) && effect.Amount.HasValue)
                    .GroupBy(effect => effect.AffinityRegister!, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(group => group.Key, group => Math.Min(100, group.Sum(effect => effect.Amount!.Value)),
                        StringComparer.OrdinalIgnoreCase),
                Sum("HitChanceBonus"), Math.Min(100, Sum("DotDurationReduction")),
                Math.Min(100, Sum("DotDamageReduction")), Sum("DotDamageBonusPercent"),
                Sum("MagicDamageBonusPercent"), Math.Min(100, Sum("MagicDamageReductionPercent")),
                Sum("CriticalChanceBonusPercent"), Sum("HealingBonusPercent"));
            if (finalSkills.Length > 0)
                run.ReplacePlayerSkills(finalSkills.Where(skill => skill.IsAvailableInCombat)
                    .Select(skill => skill.ToRuntimeSkill()).ToArray());
        }
        await repository.UpdateAsync(run, ct);

        return new(RunDto.FromDomain(run));

        int Sum(string kind) => effects.Where(effect => Matches(effect.Kind, kind) && effect.Condition is null)
            .Sum(effect => effect.Amount ?? 0);
    }

    private static RunEquipmentBaseline CaptureBaseline(RunCharacterSnapshot member, PlayerRunSnapshotCharacter? profile)
    {
        var s = member.StatBlock;
        var raw = profile?.Stats ?? new(s.MaxVitality, s.AttackPower, s.Defense, s.StartingGuard, s.Speed,
            s.Initiative, s.Focus, s.Mana, s.Charge, s.MagicAttack, s.MagicDefense, s.Movement);
        return new(raw.MaxVitality, raw.AttackPower, raw.Defense, raw.StartingGuard, raw.Speed, raw.Initiative, raw.Focus,
            raw.Mana, raw.Charge, raw.MagicAttack, raw.MagicDefense, raw.Movement,
            member.EquipmentLoadout.Where(item => item.SourceOwnedItemInstanceId.HasValue).ToArray());
    }

    private static HashSet<string> GrantKeys(IEnumerable<CatalogItemEquipmentEffect> effects) =>
        effects.Where(effect => Matches(effect.Kind, "GrantSkill") && !string.IsNullOrWhiteSpace(effect.SkillKey))
            .Select(effect => effect.SkillKey!).ToHashSet(StringComparer.OrdinalIgnoreCase);

    internal static bool Accepts(string position, string slot) => position switch
    {
        "Ring1" or "Ring2" => Matches(slot, "Ring"),
        "MainWeapon" => Matches(slot, "MainWeapon") || Matches(slot, "Weapon"),
        _ => Matches(position, slot)
    };

    private static bool Matches(string? left, string? right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static RunCharacterSkillSnapshot ToSnapshot(MergedCharacterSkill skill, string slot) =>
        RunCharacterSkillSnapshot.Create(skill.Key, skill.DisplayName, skill.SkillType, skill.TargetingType,
            skill.EffectType, skill.ManaCost, skill.ChargeCost, skill.BasePower, skill.Category,
            skill.BasePowerIsPercentOfMaxVitality, skill.TacticalRange, skill.TacticalAreaShape, skill.RequiresLineOfSight,
            skill.Cooldown, skill.IsUltimate, skill.EmotionalRegister, slot);
}
