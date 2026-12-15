using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Combats;

/// <summary>Shared preparation of live party stats, equipment and skills for battles.</summary>
internal static class RunBattlePreparation
{
    internal static async Task<(CombatRoster Roster, IReadOnlyCollection<CatalogSkillDefinition> SkillDefinitions)>
        BuildRosterAsync(ICombatFactory combatFactory, ICatalogContentGateway catalog, CombatId combatId,
            Run run, Room room, CombatEncounterDraft draft, CancellationToken ct)
    {
        var (skillEffects, skillDefinitions) = await LoadBattleSkillMetadataAsync(catalog, run, draft, ct);
        var equipmentEffectsByCharacterId = await ResolveEquipmentEffectsAsync(catalog, run, ct);

        var roster = combatFactory.BuildRoster(
            combatId, draft, run.PlayerState, run.RunModifiers,
            attackPower: run.Attack, defense: run.Defense, speed: run.Speed,
            palaceRoomState: run.Mode == RunMode.Normal && room.IsEntranceHall
                ? PalaceRoomState.Neutral : room.PalaceState, focus: run.Focus,
            magicAttack: run.MagicAttack, magicDefense: run.MagicDefense,
            skillEffects: skillEffects,
            typedDamageReductions: ToTypedDamageReductions(run.TypedDamageReductions),
            hitChanceBonusPercent: run.HitChanceBonusPercent,
            dotDurationReductionPercent: run.DotDurationReductionPercent,
            dotDamageReductionPercent: run.DotDamageReductionPercent,
            dotDamageBonusPercent: run.DotDamageBonusPercent,
            magicDamageBonusPercent: run.MagicDamageBonusPercent,
            magicDamageReductionPercent: run.MagicDamageReductionPercent,
            criticalChanceBonusPercent: run.CriticalChanceBonusPercent,
            guardBonusPercent: run.GuardBonusPercent,
            himLitProtectionEnabled: run.HimLitProtectionEnabled,
            healingBonusPercent: run.HealingBonusPercent,
            forgottenSkillKey: run.ForgottenSkillKey,
            roomTheme: room.Theme,
            equipmentEffectsByCharacterId: equipmentEffectsByCharacterId);
        return (roster, skillDefinitions);
    }

    // Builds the combat party from the run roster: Characters[0] is the protagonist
    // (its stats already drive PlayerState/run stats), the rest are companions
    // (up to 3), each with its own kit. Total party is capped at 4.
    internal static IReadOnlyCollection<CombatEncounterDraftAlly> BuildPartyAllies(Run run)
    {
        var characters = run.PlayerSnapshot?.Characters.ToArray() ?? [];
        if (characters.Length == 0)
        {
            return []; // the draft generator rejects a run without a snapshotted party
        }

        var allies = new List<CombatEncounterDraftAlly>(capacity: Run.MaxPartySize);

        var protagonist = characters[0];
        allies.Add(new CombatEncounterDraftAlly(
            AllyKey: protagonist.DefinitionKey,
            DisplayName: protagonist.DisplayName,
            Role: "Protagonist",
            Tags: new[] { "player", "protagonist" },
            IsProtagonist: true,
            MaxVitality: protagonist.StatBlock.MaxVitality,
            AttackPower: protagonist.StatBlock.AttackPower,
            Defense: protagonist.StatBlock.Defense,
            StartingGuard: protagonist.StatBlock.StartingGuard,
            Speed: protagonist.StatBlock.Speed,
            Initiative: protagonist.StatBlock.Initiative,
            Focus: protagonist.StatBlock.Focus,
            Mana: protagonist.StatBlock.Mana,
            Charge: protagonist.StatBlock.Charge,
            MagicAttack: protagonist.StatBlock.MagicAttack,
            MagicDefense: protagonist.StatBlock.MagicDefense,
            Movement: protagonist.StatBlock.Movement,
            EmotionalRegister: protagonist.EmotionalRegisterCode,
            CharacterInstanceId: protagonist.CharacterId,
            CurrentVitality: protagonist.CurrentVitality,
            CurrentMana: protagonist.CurrentMana,
            Skills: MapCharacterSkills(protagonist)));

        foreach (var companion in characters.Skip(1).Take(Run.MaxPartySize - 1))
        {
            allies.Add(new CombatEncounterDraftAlly(
                // The combatant source key is the immutable Catalog definition key.
                // CharacterId remains the instance identity in the run snapshot; replacing
                // DefinitionKey here used to make emotional profiles and equipment lookup
                // impossible for every companion.
                AllyKey: companion.DefinitionKey,
                DisplayName: companion.DisplayName,
                Role: "Companion",
                Tags: new[] { "companion" },
                IsProtagonist: false,
                MaxVitality: companion.StatBlock.MaxVitality,
                AttackPower: companion.StatBlock.AttackPower,
                Defense: companion.StatBlock.Defense,
                StartingGuard: companion.StatBlock.StartingGuard,
                Speed: companion.StatBlock.Speed,
                Initiative: companion.StatBlock.Initiative,
                Focus: companion.StatBlock.Focus,
                Mana: companion.StatBlock.Mana,
                Charge: companion.StatBlock.Charge,
                MagicAttack: companion.StatBlock.MagicAttack,
                MagicDefense: companion.StatBlock.MagicDefense,
                Movement: companion.StatBlock.Movement,
                EmotionalRegister: companion.EmotionalRegisterCode,
                CharacterInstanceId: companion.CharacterId,
                CurrentVitality: companion.CurrentVitality,
                CurrentMana: companion.CurrentMana,
                Skills: MapCharacterSkills(companion)));
        }

        return allies;
    }

    private static async Task<(
        IReadOnlyDictionary<string, IReadOnlyList<SkillStatusEffectSpec>> Effects,
        IReadOnlyCollection<CatalogSkillDefinition> Definitions)> LoadBattleSkillMetadataAsync(
        ICatalogContentGateway catalog, Run run, CombatEncounterDraft draft, CancellationToken ct)
    {
        var keys = draft.Enemies.SelectMany(e => e.SkillKeys)
            .Concat(run.PlayerState?.Skills.Select(s => s.Key) ?? Enumerable.Empty<string>())
            .Concat(run.PlayerSnapshot?.Characters.SelectMany(c => c.Skills.Select(s => s.SkillDefinitionKey))
                    ?? Enumerable.Empty<string>())
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var dict = new Dictionary<string, IReadOnlyList<SkillStatusEffectSpec>>(StringComparer.OrdinalIgnoreCase);
        if (keys.Length == 0) return (dict, []);

        var defs = await catalog.ListSkillDefinitionsByKeysAsync(keys, ct);
        foreach (var d in defs)
        {
            var specs = ToStatusSpecs(d);
            if (specs.Count > 0) dict[d.Key] = specs;
        }
        return (dict, defs);
    }

    /// <summary>
    /// Complete declarative equipment effects carried by every snapshotted character.
    /// Source keys remain attached for traceability and handler selection.
    /// </summary>
    private static async Task<IReadOnlyDictionary<Guid, IReadOnlyCollection<CatalogItemEquipmentEffect>>> ResolveEquipmentEffectsAsync(
        ICatalogContentGateway catalog, Run run, CancellationToken ct)
    {
        var characters = run.PlayerSnapshot?.Characters ?? [];
        if (characters.All(character => character.EquippedItemKeys.Count == 0))
            return new Dictionary<Guid, IReadOnlyCollection<CatalogItemEquipmentEffect>>();

        var itemDefinitions = await catalog.ListActiveItemDefinitionsAsync(ct);
        var definitionsByKey = itemDefinitions.ToDictionary(item => item.Key, StringComparer.OrdinalIgnoreCase);
        var result = new Dictionary<Guid, IReadOnlyCollection<CatalogItemEquipmentEffect>>();
        foreach (var character in characters)
        {
            var effects = new List<CatalogItemEquipmentEffect>();
            foreach (var itemKey in character.EquippedItemKeys)
            {
                if (!definitionsByKey.TryGetValue(itemKey, out var item))
                    throw new DomainException(
                        $"Character '{character.DefinitionKey}' references missing equipped item '{itemKey}'.");

                effects.AddRange((item.EquipmentEffects ?? [])
                    .Select(effect => effect with { SourceDefinitionKey = item.Key }));
            }

            result[character.CharacterId] = effects;
        }

        return result;
    }

    private static IReadOnlyList<SkillStatusEffectSpec> ToStatusSpecs(CatalogSkillDefinition d)
    {
        if (d.Effects is not { Count: > 0 })
            return [];

        var specs = new List<SkillStatusEffectSpec>();
        foreach (var effect in d.Effects)
        {
            if (string.IsNullOrWhiteSpace(effect.Kind)
                || !Enum.TryParse<StatusEffectKind>(effect.Kind, true, out var kind)
                || !Enum.IsDefined(kind))
                throw new DomainException(
                    $"Skill '{d.Key}' contains unsupported status effect kind '{effect.Kind}'.");

            var stat = CombatStat.None;
            if (!string.IsNullOrWhiteSpace(effect.Stat)
                && (!Enum.TryParse(effect.Stat, true, out stat) || !Enum.IsDefined(stat)))
                throw new DomainException(
                    $"Skill '{d.Key}' contains unsupported combat stat '{effect.Stat}'.");
            if (kind == StatusEffectKind.StatModifier && stat == CombatStat.None)
                throw new DomainException($"Skill '{d.Key}' StatModifier requires a combat stat.");

            // Disambiguate multiple effects on the same skill (e.g. HealOverTime + GuardOverTime
            // both from "Construction perpétuelle") — a shared key would make the second
            // Reinforce() the first as if it were the same status instead of a distinct one.
            // DisplayName stays the skill's own name (not the internal Key, which is a raw
            // catalog key like "canon.skill.regard-infantile:StatModifier" and would otherwise
            // leak straight into player-facing combat log lines).
            var key = string.IsNullOrWhiteSpace(effect.StatusKey) ? $"{d.Key}:{effect.Kind}" : effect.StatusKey;
            EmotionalType? affinityRegister = string.IsNullOrWhiteSpace(effect.AffinityRegister)
                ? null
                : EmotionalTypeCode.ParseRequired(
                    effect.AffinityRegister,
                    $"Skill '{d.Key}' affinity modifier register");
            DamageEffectiveness? affinityOutcome = string.IsNullOrWhiteSpace(effect.AffinityOutcome)
                ? null
                : Enum.TryParse<DamageEffectiveness>(effect.AffinityOutcome, true, out var parsedOutcome)
                    ? parsedOutcome
                    : throw new DomainException($"Skill '{d.Key}' affinity modifier outcome is invalid.");
            specs.Add(new SkillStatusEffectSpec(
                Key: key, DisplayName: d.DisplayName, Kind: kind,
                Magnitude: effect.Magnitude, DurationTicks: effect.DurationTicks,
                TickInterval: effect.TickInterval, Stat: stat, EmotionalType: affinityRegister, Stacks: 1,
                MagnitudeIsPercentOfMax: effect.MagnitudeIsPercentOfMax,
                MagnitudeIsPercentOfBaseStat: effect.MagnitudeIsPercentOfBaseStat,
                AppliesToActor: effect.AppliesToActor,
                IsPermanent: effect.IsPermanent,
                AffinityOutcome: affinityOutcome,
                AffinityPriority: effect.AffinityPriority));
        }
        return specs;
    }

    private static IReadOnlyDictionary<EmotionalType, int> ToTypedDamageReductions(
        IReadOnlyDictionary<string, int> reductions)
    {
        var result = new Dictionary<EmotionalType, int>();
        foreach (var (typeName, percent) in reductions)
        {
            if (Enum.TryParse<EmotionalType>(typeName, true, out var type))
                result[type] = percent;
        }
        return result;
    }

    private static IReadOnlyCollection<CombatEncounterDraftSkill> MapCharacterSkills(RunCharacterSnapshot character)
    {
        return character.Skills
            .Where(s => s.IsAvailableInCombat)
            .Select(s => new CombatEncounterDraftSkill(
                Key: s.SkillDefinitionKey,
                DisplayName: s.DisplayName,
                Description: string.Empty,
                SkillType: s.SkillType,
                TargetingType: s.TargetingMode,
                EffectType: s.EffectType,
                ManaCost: s.ManaCost,
                ChargeCost: s.ChargeCost,
                BasePower: s.BasePower,
                Tags: Array.Empty<string>(),
                EmotionalRegister: s.EmotionalRegister))
            .ToArray();
    }

}
