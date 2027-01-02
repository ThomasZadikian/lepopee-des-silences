using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Domain.Combats;

public sealed class Combatant
{
    public const string ChromaticRarity = "Chromatic";
    public const string LastBastionStatusKey = "talent.porteur.dernier-rempart";
    public const int LastBastionDefensePercent = 25;
    public const int LastBastionDamageReductionPercent = 20;
    private Combatant(
        CombatantId id,
        string sourceKey,
        string displayName,
        CombatantSide side,
        string archetype,
        EmotionalType naturalEmotionalType,
        int maxVitality,
        int currentVitality,
        int guard,
        int baseGuard,
        int mana,
        int maxMana,
        decimal charge,
        IReadOnlyCollection<CombatantSkill> skills,
        CombatantBaseStatSnapshot baseStatSnapshot,
        CombatantRuntimeState runtimeState,
        bool hasActedThisCombat = false,
        Guid? characterInstanceId = null,
        string? sourceDefinitionKey = null,
        string? rarity = null)
    {
        Id = id;
        SourceKey = sourceKey;
        SourceDefinitionKey = string.IsNullOrWhiteSpace(sourceDefinitionKey)
            ? sourceKey
            : sourceDefinitionKey.Trim();
        DisplayName = displayName;
        Side = side;
        Archetype = archetype;
        Rarity = side == CombatantSide.Enemy && !string.IsNullOrWhiteSpace(rarity)
            ? rarity.Trim()
            : null;
        NaturalEmotionalType = naturalEmotionalType;
        BaseMaxVitality = maxVitality;
        CurrentVitality = currentVitality;
        Guard = guard;
        BaseGuard = baseGuard;
        Mana = mana;
        MaxMana = maxMana;
        HasActedThisCombat = hasActedThisCombat;
        Charge = charge;
        _permanentSkills = skills;
        BaseStatSnapshot = baseStatSnapshot;
        RuntimeState = runtimeState;
        CharacterInstanceId = characterInstanceId;
    }

    public CombatantId Id { get; }
    public string SourceKey { get; }
    public string SourceDefinitionKey { get; }
    public Guid? CharacterInstanceId { get; }
    public string DisplayName { get; }
    public CombatantSide Side { get; }
    public string Archetype { get; }
    /// <summary>Catalog rarity at encounter generation, independent of encounter tier.</summary>
    public string? Rarity { get; }
    public EnemyTalentLoadout? EnemyTalents { get; private set; }

    /// <summary>Restores presentation and rules metadata only; persisted stats are already scaled.</summary>
    public void RestoreEnemyTalents(EnemyTalentLoadout loadout)
    {
        if (Side != CombatantSide.Enemy || EnemyTalents is not null)
            throw new InvalidOperationException("Enemy talents can only be set once on an enemy.");
        _ = loadout.Progression;
        EnemyTalents = loadout;
    }
    public int RarityStatBonusPercent => Rarity?.ToLowerInvariant() switch
    {
        "uncommon" => 25,
        "rare" => 75,
        "epic" => 125,
        "legendary" => 175,
        "chromatic" => 225,
        _ => 0,
    };
    public EmotionalType NaturalEmotionalType { get; }
    public int BaseMaxVitality { get; private set; }
    public int MaxVitality => BaseMaxVitality + (HasLastBastion ? LastBastionBonus(BaseMaxVitality) : 0);
    public int CurrentVitality { get; private set; }
    public int Guard { get; private set; }

    /// <summary>
    /// The passive guard floor restored at the start of each new round.
    /// Set from StartingGuardBonus run modifiers at combat creation.
    /// </summary>
    public int BaseGuard { get; private set; }

    public int Mana { get; private set; }
    public int MaxMana { get; private set; }
    public decimal Charge { get; private set; }
    public CombatantStatus Status => IsDefeated ? CombatantStatus.Defeated : CombatantStatus.Active;

    /// <summary>
    /// True once this combatant has performed an action in the current combat;
    /// used by the Loi des Présentations to announce the first enemy skill.
    /// </summary>
    public bool HasActedThisCombat { get; private set; }

    public void MarkActedThisCombat() => HasActedThisCombat = true;

    private IReadOnlyCollection<CombatantSkill> _permanentSkills;

    internal void KeepOnlyBasicTacticalActions() =>
        _permanentSkills = _permanentSkills.Where(skill =>
            Tactical.TacticalBasicAttack.IsAnyBasicKey(skill.Key)
            || string.Equals(skill.Key, "skill.basic.guard", StringComparison.OrdinalIgnoreCase)).ToArray();

    internal void IncludeCombatTalentSkill(CombatantSkill skill)
    {
        if (!_permanentSkills.Any(known => string.Equals(known.Key, skill.Key, StringComparison.OrdinalIgnoreCase)))
            _permanentSkills = [.. _permanentSkills, skill];
    }

    internal void InstallHeroKit(IReadOnlyCollection<CombatantSkill> skills)
    {
        var ownedKeys = skills.Select(skill => skill.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _permanentSkills = [.. _permanentSkills.Where(skill => !ownedKeys.Contains(skill.Key)), .. skills];
    }

    /// <summary>The combatant's own, permanently-owned skills (what persistence should
    /// save) — excludes anything temporarily granted via a SkillGrant status effect
    /// (e.g. "Création"). Use <see cref="Skills"/> for anything gameplay-facing.</summary>
    public IReadOnlyCollection<CombatantSkill> PermanentSkills => _permanentSkills;

    /// <summary>All skills currently usable by this combatant: its own permanent kit
    /// plus any not-yet-expired skills temporarily granted by a SkillGrant status
    /// effect (e.g. "Création", the Architect's legendary skill). This is what action
    /// validation, the runtime DTO, and enemy AI planning all read.</summary>
    public IReadOnlyCollection<CombatantSkill> Skills => _statusEffects.Count == 0
        ? _permanentSkills
        : _permanentSkills
            .Concat(_statusEffects
                .Where(e => e.Kind == StatusEffectKind.SkillGrant)
                .SelectMany(e => e.GrantedSkills))
            .ToArray();

    public bool IsDefeated => CurrentVitality <= 0;
    /// <summary>
    /// Optional emotional attack type override, set from an AttackTypeOverride run
    /// modifier at combat creation (e.g. an item that changes the hero's type).
    /// When null, the combatant's attack type comes from its default type profile.
    /// </summary>
    public EmotionalType? AttackTypeOverride { get; private set; }

    private readonly List<EmotionalAffinityModifier> _emotionalAffinityModifiers = [];
    public IReadOnlyCollection<EmotionalAffinityModifier> PersistentEmotionalAffinityModifiers =>
        _emotionalAffinityModifiers.AsReadOnly();
    public IReadOnlyCollection<EmotionalAffinityModifier> EmotionalAffinityModifiers =>
        _emotionalAffinityModifiers
            .Concat(_statusEffects
                .Where(effect => effect.Kind == StatusEffectKind.AffinityModifier)
                .Select(effect => EmotionalAffinityModifier.Create(
                    effect.Key,
                    effect.EmotionalType!.Value,
                    effect.AffinityOutcome,
                    effect.Magnitude * effect.Stacks,
                    effect.AffinityPriority)))
            .ToArray();

    public void ApplyEmotionalAffinityModifier(EmotionalAffinityModifier modifier)
    {
        ArgumentNullException.ThrowIfNull(modifier);
        _emotionalAffinityModifiers.RemoveAll(existing =>
            string.Equals(existing.SourceKey, modifier.SourceKey, StringComparison.OrdinalIgnoreCase)
            && existing.IncomingRegister == modifier.IncomingRegister);
        _emotionalAffinityModifiers.Add(modifier);
    }

    public void AdvanceEmotionalAffinityModifiers()
    {
        foreach (var modifier in _emotionalAffinityModifiers)
            modifier.ConsumeActivation();

        _emotionalAffinityModifiers.RemoveAll(modifier => modifier.IsExpired);
    }

    private readonly HashSet<string> _equipmentBehaviorCodes = new(StringComparer.OrdinalIgnoreCase);
    public IReadOnlySet<string> EquipmentBehaviorCodes => _equipmentBehaviorCodes;

    public void ApplyEquipmentBehavior(string behaviorCode, string sourceDefinitionKey)
    {
        if (string.IsNullOrWhiteSpace(behaviorCode))
            throw new DomainException("Equipment behavior code is required.");
        if (string.IsNullOrWhiteSpace(sourceDefinitionKey))
            throw new DomainException("Equipment behavior source definition key is required.");

        _equipmentBehaviorCodes.Add($"{behaviorCode.Trim()}|{sourceDefinitionKey.Trim()}");
    }

    /// <summary>
    /// Sets (or clears) the emotional attack type override. Applied at combat
    /// creation and restored on rehydration; never mutated mid-turn.
    /// </summary>
    public void ApplyAttackTypeOverride(EmotionalType? attackType)
    {
        AttackTypeOverride = attackType;
    }

    /// <summary>
    /// Percentage (0-100) reduction to damage of a given incoming <see cref="EmotionalType"/>,
    /// granted by equipped items (e.g. Craie créatrice: -15% Mémoire). Independent of the
    /// categorical weak/resist/immune type system. Empty = no reduction.
    /// </summary>
    public IReadOnlyDictionary<EmotionalType, int> TypedDamageReductionPercent { get; private set; }
        = new Dictionary<EmotionalType, int>();

    /// <summary>
    /// Sets (or clears) the equipment-driven typed damage reductions. Applied at combat
    /// creation and restored on rehydration; never mutated mid-turn.
    /// </summary>
    public void ApplyTypedDamageReductions(IReadOnlyDictionary<EmotionalType, int>? reductions)
    {
        TypedDamageReductionPercent = reductions ?? new Dictionary<EmotionalType, int>();
    }

    /// <summary>
    /// Percentage points added to this combatant's hit chance (e.g. Lunettes
    /// d'érudit: +10%), granted by equipped items. Stacks additively with the
    /// base hit chance in <see cref="Typing.HitChanceCalibration"/>.
    /// </summary>
    public int HitChanceBonusPercent { get; private set; }

    /// <summary>
    /// Percentage (0-100) by which incoming DamageOverTime effects have their
    /// duration/per-tick damage reduced, granted by equipped items
    /// (e.g. Main de Khasma: -25% durée, -15% dégâts).
    /// </summary>
    public int DotDurationReductionPercent { get; private set; }
    public int DotDamageReductionPercent { get; private set; }

    /// <summary>
    /// Percentage points added to the DAMAGE DEALT by DamageOverTime effects this
    /// combatant applies to others, granted by equipped items (e.g. l'Écrivain's
    /// Plume d'écrivain: +5%). Distinct from <see cref="DotDamageReductionPercent"/>,
    /// which reduces incoming DoT damage taken. Permanent for the run.
    /// </summary>
    public int DotDamageBonusPercent { get; private set; }

    /// <summary>
    /// Percentage points added to / subtracted from Magic-category skill damage,
    /// granted by equipped items (e.g. Pomenian's monocle: +10% offensive spell
    /// damage). Permanent for the run — distinct from the temporary, skill-driven
    /// component summed in <see cref="EffectiveMagicDamageBonusPercent"/>.
    /// </summary>
    public int MagicDamageBonusPercent { get; private set; }
    public int MagicDamageReductionPercent { get; private set; }

    /// <summary>
    /// Percentage points added directly to critical hit chance, granted by equipped
    /// items (e.g. Iris's Doudou de Ethan: +5%), on top of the chance derived from
    /// Focus. Permanent for the run.
    /// </summary>
    public int CriticalChanceBonusPercent { get; private set; }

    /// <summary>
    /// Percentage points added to ALL healing this combatant applies (skills and items),
    /// granted by equipped items (e.g. Majordome's legendary "La tasse du majordome":
    /// +15%). Permanent for the run — distinct from the temporary, skill-driven component
    /// summed in <see cref="EffectiveHealingBonusPercent"/>.
    /// </summary>
    public int HealingBonusPercent { get; private set; }

    /// <summary>
    /// Sets (or clears) the equipment-driven hit chance bonus, DOT reductions/bonus, Magic
    /// damage bonus/reduction, critical chance bonus, and healing bonus. Applied at combat
    /// creation and restored on rehydration; never mutated mid-turn.
    /// </summary>
    public void ApplyEquipmentCombatModifiers(
        int hitChanceBonusPercent, int dotDurationReductionPercent, int dotDamageReductionPercent,
        int magicDamageBonusPercent = 0, int magicDamageReductionPercent = 0, int criticalChanceBonusPercent = 0,
        int dotDamageBonusPercent = 0, int healingBonusPercent = 0)
    {
        HitChanceBonusPercent = hitChanceBonusPercent;
        DotDurationReductionPercent = dotDurationReductionPercent;
        DotDamageReductionPercent = dotDamageReductionPercent;
        DotDamageBonusPercent = dotDamageBonusPercent;
        MagicDamageBonusPercent = magicDamageBonusPercent;
        MagicDamageReductionPercent = magicDamageReductionPercent;
        CriticalChanceBonusPercent = criticalChanceBonusPercent;
        HealingBonusPercent = healingBonusPercent;
    }

    /// <summary>
    /// Total Magic-category damage bonus (%): permanent equipment component plus any
    /// active temporary StatModifier(MagicDamageBonus) status effect (e.g. Pomenian's
    /// "Connaissance académique").
    /// </summary>
    public int EffectiveMagicDamageBonusPercent
        => MagicDamageBonusPercent + EffectiveStat(CombatStat.MagicDamageBonus, 0);

    /// <summary>
    /// Total healing bonus (%): permanent equipment component (e.g. La tasse du
    /// majordome) plus any active temporary StatModifier(HealingBonus) status effect.
    /// Read by <see cref="Leds.GameEngine.Application.Combats.Effects.CombatSkillEffectResolver"/>
    /// when this combatant applies healing to a target.
    /// </summary>
    public int EffectiveHealingBonusPercent
        => HealingBonusPercent + EffectiveStat(CombatStat.HealingBonus, 0);
    public int EffectiveFireDamageBonusPercent
        => EffectiveStat(CombatStat.FireDamageBonus, 0);

    /// <summary>
    /// Total DoT-damage-dealt bonus (%): permanent equipment component (e.g. Plume
    /// d'écrivain) plus any active temporary StatModifier(DotDamageBonus) status
    /// effect. Read by <see cref="Leds.GameEngine.Application.Combats.Effects.CombatSkillEffectResolver"/>
    /// when this combatant applies a new DamageOverTime effect to a target.
    /// </summary>
    public int EffectiveDotDamageBonusPercent
        => DotDamageBonusPercent + EffectiveStat(CombatStat.DotDamageBonus, 0);

    /// <summary>
    /// Total Magic-category incoming damage reduction (%): permanent equipment
    /// component plus any active temporary StatModifier(MagicDamageReduction) status
    /// effect.
    /// </summary>
    public int EffectiveMagicDamageReductionPercent
        => MagicDamageReductionPercent + EffectiveStat(CombatStat.MagicDamageReduction, 0);

    /// <summary>
    /// Total Physical-category damage bonus (%) — symmetric counterpart to
    /// <see cref="EffectiveMagicDamageBonusPercent"/>, virtual only (no permanent
    /// equipment component exists yet). "Loi du Silence Dû" (law.silence-du) is its
    /// only source today.
    /// </summary>
    public int EffectivePhysicalDamageBonusPercent
        => EffectiveStat(CombatStat.PhysicalDamageBonus, 0);

    /// <summary>
    /// Flat (not percentage) mana cost added to this combatant's next skill casts, on
    /// top of <see cref="EffectiveSkillCostReductionPercent"/>'s percentage reduction.
    /// Read by <see cref="Leds.GameEngine.Application.Combats.Effects.CombatSkillEffectResolver"/>.ConsumeResources.
    /// "Loi du Silence Dû" (law.silence-du) is its only source today.
    /// </summary>
    public int EffectiveFlatManaCostBonus
        => EffectiveStat(CombatStat.FlatManaCostBonus, 0);

    /// <summary>
    /// Total flat critical chance bonus (percentage points): permanent equipment
    /// component plus any active temporary StatModifier(CriticalChanceBonus) status
    /// effect. Added on top of the Focus-derived chance, still capped overall by
    /// CriticalHitCalibration.MaxCritChance.
    /// </summary>
    public int EffectiveCriticalChanceBonusPercent
        => CriticalChanceBonusPercent + EffectiveStat(CombatStat.CriticalChanceBonus, 0);

    public int EffectivePhysicalDamageTakenPercent => Math.Max(0, EffectiveStat(CombatStat.PhysicalDamageTakenPercent, 0));

    /// <summary>
    /// Percentage points subtracted from a skill's mana/charge cost at cast time — e.g.
    /// Mina's "Protection de Him'Lit" (-5%, permanent). See CombatSkillEffectResolver.
    /// </summary>
    public int EffectiveSkillCostReductionPercent => EffectiveStat(CombatStat.SkillCostReductionPercent, 0);

    // ── Threat (enemy targeting) ────────────────────────────────────────────

    /// <summary>Accumulated threat this combatant has drawn over the fight so far.</summary>
    public double ThreatValue => RuntimeState.ThreatValue;

    /// <summary>Id of whoever most recently damaged this combatant, if any.</summary>
    public Guid? LastAttackerId => RuntimeState.LastAttackerId;

    public void AccrueThreat(double amount) => RuntimeState.AccrueThreat(amount);

    public void RecordLastAttacker(Guid attackerId) => RuntimeState.RecordLastAttacker(attackerId);

    /// <summary>Flags a "coup très puissant" (≥25% MaxVitality in one hit) since this
    /// combatant's last action — see <see cref="CombatantRuntimeState.RecordDamageTaken"/>.</summary>
    public void RecordDamageTaken(int amount) => RuntimeState.RecordDamageTaken(amount, MaxVitality);

    /// <summary>One-shot read of whether a "coup très puissant" landed since this
    /// combatant's last action; clears the flag once read.</summary>
    public bool ConsumePowerfulHitSinceLastAction() => RuntimeState.ConsumePowerfulHitSinceLastAction();

    /// <summary>
    /// Immutable stat values frozen at combat creation.
    /// Canonical source for base/max/starting values.
    /// </summary>
    public CombatantBaseStatSnapshot BaseStatSnapshot { get; private set; }

    /// <summary>
    /// Mutable runtime state during combat.
    /// Canonical source for current vitality, guard, mana, charge.
    /// </summary>
    public CombatantRuntimeState RuntimeState { get; }

    // Called at creation, not during restore. The resulting base snapshot and
    // resources already include the bonus and are persisted in existing fields.
    internal void ApplyStartingStatBonus(int percent)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(percent);
        ApplyStartingStatFactor(1m + percent / 100m);
    }

    public void ApplyCampaignEncounterVariance(int percent)
    {
        if (Side != CombatantSide.Enemy || percent is < -3 or > 3)
            throw new ArgumentOutOfRangeException(nameof(percent));
        ApplyStartingStatFactor(1m + percent / 100m);
    }

    private void ApplyStartingStatFactor(decimal factor)
    {
        if (factor == 1m) return;
        BaseStatSnapshot = BaseStatSnapshot.WithStartingStatFactor(factor);
        RuntimeState.ApplyStartingStatFactor(factor);
        BaseMaxVitality = BaseStatSnapshot.MaxVitality;
        BaseGuard = BaseStatSnapshot.StartingGuard;
        CurrentVitality = RuntimeState.CurrentVitality;
        Guard = RuntimeState.CurrentGuard;
        Mana = RuntimeState.CurrentMana;
        MaxMana = RuntimeState.MaxMana;
        Charge = RuntimeState.CurrentCharge;
    }

    public static Combatant CreateAlly(
        string sourceKey,
        string displayName,
        string archetype,
        int maxVitality,
        int baseGuard = 0,
        IReadOnlyCollection<CombatantSkill>? skills = null,
        EmotionalType naturalEmotionalType = EmotionalType.Neutral,
        Guid? characterInstanceId = null,
        string? sourceDefinitionKey = null)
    {
        var id = CombatantId.New();
        var snapshot = CombatantBaseStatSnapshot.Create(
            maxVitality: maxVitality,
            attackPower: 0,
            defense: 0,
            startingGuard: baseGuard,
            speed: 10,
            initiative: 0,
            focus: 0,
            mana: 0,
            charge: 0);

        var runtimeState = CombatantRuntimeState.Create(
            currentVitality: maxVitality,
            currentGuard: baseGuard);

        return new Combatant(
            id,
            sourceKey,
            displayName,
            CombatantSide.Player,
            archetype,
            naturalEmotionalType,
            maxVitality,
            currentVitality: maxVitality,
            guard: baseGuard,
            baseGuard: baseGuard,
            mana: 0,
            maxMana: runtimeState.MaxMana,
            charge: 0,
            skills?.ToArray() ?? Array.Empty<CombatantSkill>(),
            snapshot,
            runtimeState,
            characterInstanceId: characterInstanceId,
            sourceDefinitionKey: sourceDefinitionKey);
    }

    public static Combatant CreateEnemy(
        string sourceKey,
        string displayName,
        string archetype,
        int maxVitality,
        IReadOnlyCollection<CombatantSkill>? skills = null,
        int startingGuard = 0,
        int attackPower = 0,
        int defense = 0,
        int speed = 10,
        int focus = 0,
        int magicAttack = 0,
        int magicDefense = 0,
        int mana = 0,
        int movement = 4,
        EmotionalType naturalEmotionalType = EmotionalType.Neutral,
        Guid? characterInstanceId = null,
        string? sourceDefinitionKey = null,
        string? rarity = null,
        CombatTalentProgression talents = default,
        EnemyTalentLoadout? talentLoadout = null,
        int roomStatBonusPercent = 0,
        int startingEvasion = 0,
        bool authoredFinalStats = false)
    {
        var id = CombatantId.New();
        var snapshot = CombatantBaseStatSnapshot.Create(
            maxVitality: maxVitality,
            attackPower: attackPower,
            defense: defense,
            startingGuard: startingGuard,
            speed: speed,
            initiative: 0,
            focus: focus,
            mana: mana,
            charge: 0,
            magicAttack: magicAttack,
            magicDefense: magicDefense,
            movement: movement);

        var runtimeState = CombatantRuntimeState.Create(
            currentVitality: maxVitality,
            currentGuard: startingGuard,
            currentMana: mana,
            maxMana: mana);

        var enemy = new Combatant(
            id,
            sourceKey,
            displayName,
            CombatantSide.Enemy,
            archetype,
            naturalEmotionalType,
            maxVitality,
            currentVitality: maxVitality,
            guard: startingGuard,
            baseGuard: startingGuard,
            mana: mana,
            maxMana: runtimeState.MaxMana,
            charge: 0,
            skills?.ToArray() ?? Array.Empty<CombatantSkill>(),
            snapshot,
            runtimeState,
            characterInstanceId: characterInstanceId,
            sourceDefinitionKey: sourceDefinitionKey,
            rarity: rarity);
        if (talentLoadout is not null)
            enemy.RestoreEnemyTalents(talentLoadout);
        var progressionPercent = (talentLoadout?.Progression ?? talents).StatBonusPercent + enemy.RarityStatBonusPercent;
        ArgumentOutOfRangeException.ThrowIfNegative(roomStatBonusPercent);
        // Talent and rarity share one additive block. The room scales that block.
        // Keep the product exact until each stat (including evasion) is rounded.
        var factor = (1m + progressionPercent / 100m) * (1m + roomStatBonusPercent / 100m);
        // Scripted encounters may specify final displayed stats, including their rarity and talent level.
        // Catalog-generated enemies continue to use progression and rarity multipliers.
        if (authoredFinalStats) factor = 1m;
        enemy.ApplyStartingStatFactor(factor);
        if (startingEvasion > 0)
            enemy.ApplyStatusEffect(CombatStatusEffect.Create(EquipmentEvasionKey, "Esquive", StatusEffectKind.StatModifier,
                0, 1, CombatTalentProgression.ScaleByFactor(startingEvasion, factor),
                stat: CombatStat.Evasion, isPermanent: true));
        return enemy;
    }

    public static Combatant Create(
        CombatantId id,
        string sourceKey,
        string displayName,
        CombatantSide side,
        string archetype,
        int maxVitality,
        int currentVitality,
        int guard,
        int baseGuard,
        int mana,
        decimal charge,
        IReadOnlyCollection<CombatantSkill>? skills = null,
        int attackPower = 0,
        int defense = 0,
        int speed = 10,
        int focus = 0,
        int? maxMana = null,
        int magicAttack = 0,
        int magicDefense = 0,
        int movement = 4,
        EmotionalType naturalEmotionalType = EmotionalType.Neutral,
        Guid? characterInstanceId = null,
        string? sourceDefinitionKey = null)
    {
        if (id.Value == Guid.Empty)
            throw new DomainException("Combatant id is required.");

        if (string.IsNullOrWhiteSpace(sourceKey))
            throw new DomainException("Combatant source key is required.");

        if (string.IsNullOrWhiteSpace(displayName))
            throw new DomainException("Combatant display name is required.");

        if (maxVitality <= 0)
            throw new DomainException("Combatant max vitality must be greater than zero.");

        if (currentVitality < 0 || currentVitality > maxVitality)
            throw new DomainException("Combatant current vitality must be between zero and max vitality.");

        if (guard < 0)
            throw new DomainException("Combatant guard must be non-negative.");

        if (baseGuard < 0)
            throw new DomainException("Combatant base guard must be non-negative.");

        if (mana < 0)
            throw new DomainException("Combatant mana must be non-negative.");

        if (charge < 0)
            throw new DomainException("Combatant charge must be non-negative.");

        var resolvedMaxMana = maxMana ?? int.MaxValue;

        if (mana > resolvedMaxMana)
            throw new DomainException("Combatant mana cannot exceed max mana.");

        var snapshot = CombatantBaseStatSnapshot.Create(
            maxVitality: maxVitality,
            attackPower: attackPower,
            defense: defense,
            startingGuard: baseGuard,
            speed: speed,
            initiative: 0,
            focus: focus,
            mana: mana,
            charge: (int)Math.Floor(charge),
            magicAttack: magicAttack,
            magicDefense: magicDefense,
            movement: movement);

        var runtimeState = CombatantRuntimeState.Create(
            currentVitality: currentVitality,
            currentGuard: guard,
            currentMana: mana,
            currentCharge: charge,
            maxMana: resolvedMaxMana);

        return new Combatant(
            id,
            sourceKey.Trim(),
            displayName.Trim(),
            side,
            archetype,
            naturalEmotionalType,
            maxVitality,
            currentVitality,
            guard,
            baseGuard,
            mana,
            resolvedMaxMana,
            charge,
            skills?.ToArray() ?? Array.Empty<CombatantSkill>(),
            snapshot,
            runtimeState,
            characterInstanceId: characterInstanceId,
            sourceDefinitionKey: sourceDefinitionKey);
    }

    public void MarkDefeated()
    {
        if (IsDefeated)
            throw new DomainException("Combatant is already defeated.");

        CurrentVitality = 0;
        RuntimeState.MarkDefeated();
    }

    public void Revive(int vitality)
    {
        if (!IsDefeated)
            throw new DomainException("Only a defeated combatant can be revived.");

        RemoveStatusEffect(Tactical.HizumiWaterTalents.WardKey);
        RuntimeState.Revive(MaxVitality, vitality);
        CurrentVitality = RuntimeState.CurrentVitality;
        Guard = RuntimeState.CurrentGuard;
    }

    public const string PriestessBlessingKey="status.priestess.blessing";
    public bool HasPriestessBlessing => _statusEffects.Any(e=>e.Key==PriestessBlessingKey);

    /// <summary>One non-stacking charge of a scenario reward, independent of the Art and talent trees.</summary>
    public bool GrantPriestessBlessing()
    {
        if(IsDefeated||Side!=CombatantSide.Player||HasPriestessBlessing)return false;
        ApplyStatusEffect(CombatStatusEffect.Create(PriestessBlessingKey,"Bénédiction de la prêtresse",
            StatusEffectKind.StatModifier,0,1,magnitude:50,isPermanent:true));
        return true;
    }

    /// <summary>Damage after the one-hit protection but before guard. A preview never consumes the charge.</summary>
    public int PreviewPriestessDamage(int amount)=>HasPriestessBlessing&&amount>0?amount/2+amount%2:amount;

    // Final protection boundary; callers may predict it without spending any status.
    public int PreviewIncomingProtectionDamage(int amount)=>
        Tactical.SatyrTalents.ReduceColossusDamage(this,PreviewPriestessDamage(Tactical.CombatArts.ReduceIncomingDamage(this,amount)));

    public void ApplyDamage(int amount,int? maximumAfterProtection=null,bool physical=true,bool periodic=false,int ignoredGuard=0)
    {
        if (amount <= 0)
            throw new DomainException("Damage amount must be greater than zero.");

        if (IsDefeated)
            throw new DomainException("Defeated combatants cannot receive damage.");

        if (Tactical.AnnexEnemySkills.IsBurrowed(this)) return;
        // Defensive boundary for fixed/direct reactions that bypass the skill resolver.
        // Periodic effects may still interact with guard, but do not consume this shield.
        if (!periodic && Tactical.PrologueEnemySkills.ConsumeDisappearance(this)) return;
        if (Tactical.TacticalCombat.IsHallHimlit(this))
            amount = Math.Min(amount, (int)Math.Min(int.MaxValue, (long)CombatantRuntimeState.GuardAvailable(Guard,ignoredGuard) + CurrentVitality - 1));
        if (amount == 0) return;
        var blessed=HasPriestessBlessing;
        amount=PreviewIncomingProtectionDamage(amount);
        if(maximumAfterProtection.HasValue)amount=Math.Min(amount,Math.Max(0,maximumAfterProtection.Value));
        if(amount<=0)return;
        if(blessed)RemoveStatusEffect(PriestessBlessingKey);
        var before=CurrentVitality+Guard;
        int beforeVitality=CurrentVitality;
        int guardBefore=Guard;
        RuntimeState.ApplyDamage(amount,ignoredGuard);

        Guard = RuntimeState.CurrentGuard;
        CurrentVitality = RuntimeState.CurrentVitality;
        AqueousGuardConsumedTotal+=Tactical.HizumiWaterTalents.ConsumeWard(this,guardBefore);
        Tactical.MinaDarkTalents.RecordMarkedDamage(this,beforeVitality-CurrentVitality);
        Tactical.SatyrTalents.ReceiveColossusDamage(this,before-CurrentVitality-Guard);
        Tactical.AnnexEnemySkills.ReceiveDamage(this,physical);

    }

    /// <summary>Direct vitality damage bypassing guard — used by DoT (poison/burn).</summary>
    public void ApplyVitalityDamage(int amount)
    {
        if (amount <= 0)
            throw new DomainException("Damage amount must be greater than zero.");

        if (IsDefeated)
            throw new DomainException("Defeated combatants cannot receive damage.");

        if (Tactical.TacticalCombat.IsHallHimlit(this)) amount = Math.Min(amount, CurrentVitality - 1);
        if (amount == 0) return;
        int beforeVitality=CurrentVitality;
        RuntimeState.ApplyVitalityDamage(amount);
        CurrentVitality = RuntimeState.CurrentVitality;
        Tactical.MinaDarkTalents.RecordMarkedDamage(this,beforeVitality-CurrentVitality);

    }

    public void GainGuard(int amount)
    {
        if (amount <= 0)
            throw new DomainException("Guard amount must be greater than zero.");

        if (IsDefeated)
            throw new DomainException("Defeated combatants cannot gain guard.");

        RuntimeState.GainGuard(amount);
        Guard = RuntimeState.CurrentGuard;
    }

    /// <summary>
    /// Restores Guard to BaseGuard at the start of each new round.
    /// Guard may still exceed BaseGuard from GainGuard (skill.basic.guard);
    /// we only restore if Guard has been consumed below BaseGuard.
    /// </summary>
    public void ResetGuardToBase()
    {
        if (IsDefeated) return;

        RuntimeState.ResetGuardToBase(BaseGuard);
        Guard = RuntimeState.CurrentGuard;
    }

    /// <summary>
    /// Rehydrates a combatant from a trusted persistence snapshot.
    /// This method must not be used to create a new gameplay combatant.
    /// </summary>
    public static Combatant Rehydrate(
        CombatantId id,
        string sourceKey,
        string displayName,
        CombatantSide side,
        string archetype,
        int maxVitality,
        int currentVitality,
        int guard,
        int baseGuard,
        int mana,
        decimal charge,
        CombatantStatus status,
        IReadOnlyCollection<CombatantSkill> skills,
        CombatantBaseStatSnapshot? baseStatSnapshot = null,
        CombatantRuntimeState? runtimeState = null,
        EmotionalType? attackTypeOverride = null,
        IReadOnlyDictionary<EmotionalType, int>? typedDamageReductionPercent = null,
        int hitChanceBonusPercent = 0,
        int dotDurationReductionPercent = 0,
        int dotDamageReductionPercent = 0,
        int magicDamageBonusPercent = 0,
        int magicDamageReductionPercent = 0,
        int criticalChanceBonusPercent = 0,
        int dotDamageBonusPercent = 0,
        int maxMana = int.MaxValue,
        int healingBonusPercent = 0,
        bool hasActedThisCombat = false,
        EmotionalType naturalEmotionalType = EmotionalType.Neutral,
        Guid? characterInstanceId = null,
        IReadOnlyCollection<EmotionalAffinityModifier>? emotionalAffinityModifiers = null,
        string? sourceDefinitionKey = null,
        string? rarity = null)
    {
        var snapshot = baseStatSnapshot ?? CombatantBaseStatSnapshot.Rehydrate(
            Guid.NewGuid(),
            maxVitality,
            0,
            0,
            baseGuard,
            10,
            0,
            0,
            mana,
            (int)Math.Floor(charge),
            DateTime.UtcNow);

        var state = runtimeState ?? CombatantRuntimeState.Rehydrate(
            Guid.NewGuid(),
            currentVitality,
            guard,
            0,
            mana,
            charge,
            DateTime.UtcNow,
            maxMana: maxMana);

        // Old snapshots could carry an Active marker despite zero vitality. Keep both
        // persisted vitality mirrors consistent without resurrecting a defeated combatant.
        if (currentVitality <= 0 || state.IsDefeated || status == CombatantStatus.Defeated)
        {
            currentVitality = 0;
            if (!state.IsDefeated)
                state.MarkDefeated();
        }
        var combatant = new Combatant(id, sourceKey, displayName, side, archetype, naturalEmotionalType, maxVitality, currentVitality, guard, baseGuard, mana, runtimeState?.MaxMana ?? maxMana, charge, skills, snapshot, state, hasActedThisCombat, characterInstanceId, sourceDefinitionKey, rarity);
        combatant.AttackTypeOverride = attackTypeOverride;
        combatant.TypedDamageReductionPercent = typedDamageReductionPercent ?? new Dictionary<EmotionalType, int>();
        combatant.ApplyEquipmentCombatModifiers(
            hitChanceBonusPercent, dotDurationReductionPercent, dotDamageReductionPercent,
            magicDamageBonusPercent, magicDamageReductionPercent, criticalChanceBonusPercent,
            dotDamageBonusPercent, healingBonusPercent);
        foreach (var modifier in emotionalAffinityModifiers ?? [])
            combatant.ApplyEmotionalAffinityModifier(modifier);
        return combatant;
    }

    public void ApplyHeal(int amount)
    {
        if (amount <= 0)
            throw new DomainException("Heal amount must be greater than zero.");

        if (IsDefeated)
            throw new DomainException("Defeated combatant cannot be healed.");

        int before=CurrentVitality;
        RuntimeState.ApplyHeal(MaxVitality, amount);
        CurrentVitality = RuntimeState.CurrentVitality;
        VitalityRestorationTotal+=Math.Max(0,CurrentVitality-before);
    }

    public void DebugSetVitals(int vitality, int guard)
    {
        RemoveStatusEffect(Tactical.HizumiWaterTalents.WardKey);
        RuntimeState.DebugSetVitals(MaxVitality, vitality, guard);
        CurrentVitality = RuntimeState.CurrentVitality;
        Guard = RuntimeState.CurrentGuard;
    }

    // Local action-ledger counters are not save data. A snapshot only compares values
    // inside one live resolution; natural turn regeneration remains silent.
    public long AqueousGuardConsumedTotal { get; private set; }
    public long ManaRestorationTotal { get; private set; }
    public long VitalityRestorationTotal { get; private set; }

    public void GainMana(int amount)
    {
        if (amount < 0)
            throw new DomainException("Mana gain amount cannot be negative.");

        int before=Mana;
        RuntimeState.GainMana(amount);
        Mana = RuntimeState.CurrentMana;
        ManaRestorationTotal+=Math.Max(0,Mana-before);
    }

    public void GainCharge(decimal amount)
    {
        if (amount < 0)
            throw new DomainException("Charge gain amount cannot be negative.");

        Charge = Math.Min(5m, Charge + Math.Round(amount, 1));
        RuntimeState.GainCharge(amount);
    }

    public void SpendMana(int amount)
    {
        if (amount <= 0)
            return;

        Mana = Math.Max(0, Mana - amount);
        RuntimeState.SpendMana(amount);
    }

    public void SpendCharge(int amount)
    {
        if (amount <= 0)
            return;

        Charge = Math.Max(0, Charge - amount);
        RuntimeState.SpendCharge(amount);
    }

    // ── Durable status effects (DoT/HoT, buffs/debuffs, control) ──────────────

    public const string EquipmentEvasionKey = "equipment:evasion";
    private readonly List<CombatStatusEffect> _statusEffects = new();

    /// <summary>Active durable effects (poison, regen, buffs/debuffs, stun…).</summary>
    public IReadOnlyCollection<CombatStatusEffect> StatusEffects => _statusEffects.AsReadOnly();

    public bool DispelOneStatusStack(Func<CombatStatusEffect, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        var effect = _statusEffects.FirstOrDefault(effect => effect.Key != EquipmentEvasionKey && effect.Key!=PriestessBlessingKey && effect.Key!=Tactical.HizumiWaterTalents.WardKey && !Tactical.PorteurEarthTalents.IsTalentCounter(effect.Key) && predicate(effect));
        if (effect is null)
            return false;

        if (effect.RemoveOneStack())
        {
            _statusEffects.Remove(effect);
            if (effect.Key == LastBastionStatusKey)
                ClampToCurrentVitalityLimit();
        }

        return true;
    }

    /// <summary>
    /// Applies a status effect. Re-applying the same key adds stacks; remaining
    /// duration is NEVER refreshed by re-applying (see CombatStatusEffect.Reinforce) —
    /// only an explicit extend-duration mechanic changes it. A fresh key is added.
    /// No-op on a defeated combatant.
    /// </summary>
    public void ApplyStatusEffect(CombatStatusEffect effect)
    {
        if (effect is null)
            throw new DomainException("Status effect is required.");

        if (IsDefeated)
            return;

        var existing = _statusEffects.FirstOrDefault(
            e => string.Equals(e.Key, effect.Key, StringComparison.OrdinalIgnoreCase));

        if (existing is not null && !effect.IsVitalityPeriodic && (Tactical.CampaignStatusCatalog.Replaces(effect)||effect.Key==Tactical.AnnexEnemySkills.PasteStatus))
        { _statusEffects.Remove(existing); _statusEffects.Add(effect); }
        else if (existing is not null)
            existing.Reinforce(effect);
        else
            _statusEffects.Add(effect);
    }

    internal void ReplaceStatusEffect(CombatStatusEffect status)
    {
        // Periodic vitality effects always use the general accumulation rule, even
        // when a legacy skill calls the replacement helper for its other statuses.
        if (!status.IsVitalityPeriodic)
            RemoveStatusEffect(status.Key);
        ApplyStatusEffect(status);
    }

    internal void RemoveStatusEffect(string key)
    {
        var removed = _statusEffects.RemoveAll(effect => string.Equals(effect.Key, key, StringComparison.OrdinalIgnoreCase));
        if (removed > 0 && string.Equals(key, LastBastionStatusKey, StringComparison.OrdinalIgnoreCase))
            ClampToCurrentVitalityLimit();
    }

    public bool HasLastBastion => _statusEffects.Any(effect => effect.Key == LastBastionStatusKey);

    internal void ApplyLastBastionStatus(CombatStatusEffect status)
    {
        if (IsDefeated) return;
        var existing = _statusEffects.FindIndex(effect => effect.Key == LastBastionStatusKey);
        if (existing >= 0)
        {
            // Replace the clock in place: removing the old effect would clamp
            // health and adding another one would heal on every refresh.
            _statusEffects[existing] = status;
            return;
        }

        _statusEffects.Add(status);
        var bonus = MaxVitality - BaseMaxVitality;
        if (bonus > 0)
            ApplyHeal(bonus);
    }

    private static int LastBastionBonus(int value) =>
        (int)Math.Round(value * (LastBastionDefensePercent / 100m), MidpointRounding.AwayFromZero);

    private void ClampToCurrentVitalityLimit()
    {
        var excess = CurrentVitality - MaxVitality;
        if (excess > 0) ApplyVitalityDamage(excess);
    }

    /// <summary>Rehydration only: re-attaches a persisted effect without stacking.</summary>
    public void RehydrateStatusEffect(CombatStatusEffect effect) => _statusEffects.Add(effect);

    /// <summary>Projected before guard, current HP, or simultaneous effects; uses the same reduction as resolution.</summary>
    public int PeekStatusPerTickAmount(CombatStatusEffect effect)
    {
        var amount = Math.Max(0, effect.PeekPerTickAmount(MaxVitality, effect.Kind==StatusEffectKind.DamageOverTime?ElementalCombatRules.PeriodicMultiplier(this,effect.Key):1m));
        return effect.Kind == StatusEffectKind.DamageOverTime ? Tactical.CombatArts.ReduceIncomingDamage(this,ApplyPeriodicDamageReduction(amount, effect)) : amount;
    }

    private int ApplyPeriodicDamageReduction(
        int amount, CombatStatusEffect effect, decimal incomingDamageMultiplier = 1m)
    {
        var reduced = DotDamageReductionPercent > 0
            ? Math.Max(0, (int)Math.Round(amount * (1.0 - Math.Min(DotDamageReductionPercent, 100) / 100.0)))
            : amount;
        var physicalStacks = EffectivePhysicalDamageTakenPercent > 0
            ? effect.StackOrigins.Count(origin => origin.IsPhysical) : 0;
        var exposure = physicalStacks > 0
            ? 1m + EffectivePhysicalDamageTakenPercent * ((decimal)physicalStacks / effect.Stacks) / 100m : 1m;
        var multiplier = incomingDamageMultiplier * exposure;
        return multiplier == 1m ? reduced : (int)Math.Round(reduced * multiplier, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Advances all durable effects to <paramref name="currentTick"/>: applies any due
    /// DoT/HoT and removes expired effects. Returns what happened (for combat logs).
    /// </summary>
    public IReadOnlyCollection<StatusTickEvent> TickStatusEffects(int currentTick, decimal incomingDamageMultiplier = 1m,
        Func<CombatStatusEffect, int, int>? moveDamage = null, Func<CombatStatusEffect, decimal>? outgoingDamageMultiplier = null,
        Func<CombatStatusEffect,int,int[],(int[] Amounts,bool Critical)>? periodicCritical = null)
    {
        if (_statusEffects.Count == 0)
            return Array.Empty<StatusTickEvent>();

        var events = new List<StatusTickEvent>();

        foreach (var effect in _statusEffects.ToArray())
        {
            if (!IsDefeated && effect.IsPeriodic)
            {
                bool critical=false;
                decimal[]? stackContributions=effect.Kind==StatusEffectKind.DamageOverTime?new decimal[effect.Stacks]:null;
                var affinity=effect.Kind==StatusEffectKind.DamageOverTime?ElementalCombatRules.PeriodicMultiplier(this,effect.Key):1m;
                var amount = effect.ConsumeDueTicks(currentTick, MaxVitality,
                    (scheduled,baseAmount)=>
                    {
                        if(!effect.IsVitalityPeriodic)return baseAmount;
                        var perStack=effect.TickAmountsByStack(scheduled,MaxVitality,affinity);
                        var rolled=periodicCritical is null?(Amounts:perStack,Critical:false):periodicCritical(effect,scheduled,perStack);
                        critical|=rolled.Critical;
                        if(stackContributions!=null)
                            for(int i=0;i<rolled.Amounts.Length;i++)stackContributions[i]+=rolled.Amounts[i];
                        return (int)Math.Min(int.MaxValue,rolled.Amounts.Sum(a=>(long)a));
                    }, affinity);
                if (amount > 0)
                {
                    if (effect.Kind == StatusEffectKind.DamageOverTime)
                    {
                        var reduced = ApplyPeriodicDamageReduction(amount, effect, incomingDamageMultiplier * (outgoingDamageMultiplier?.Invoke(effect) ?? 1m));
                        if (moveDamage is not null && reduced > 0) reduced = moveDamage(effect, reduced);
                        if(Tactical.AnnexEnemySkills.IsBurrowed(this))reduced=0;
                        var before = CurrentVitality;
                        var guardBefore = Guard;
                        var afterProtection=PreviewIncomingProtectionDamage(reduced);
                        if (reduced > 0)
                            ApplyDamage(reduced,physical:effect.StackOrigins.All(origin=>origin.IsPhysical),periodic:true);
                        events.Add(new StatusTickEvent(
                            effect.Key, effect.DisplayName, effect.Kind, afterProtection, false,
                            effect.StackSourceIds, before - CurrentVitality, IsDefeated, guardBefore - Guard, Critical:critical,
                            SourceVitalityDamage:AllocatePeriodicDamage(effect,stackContributions!,before-CurrentVitality)));
                    }
                    else if (effect.Kind == StatusEffectKind.HealOverTime && CurrentVitality < MaxVitality)
                    {
                        var before = CurrentVitality;
                        ApplyHeal(amount);
                        events.Add(new StatusTickEvent(
                            effect.Key, effect.DisplayName, effect.Kind, amount, false,
                            effect.StackSourceIds, CurrentVitality - before, Critical:critical));
                    }
                    else if (effect.Kind == StatusEffectKind.GuardOverTime)
                    {
                        GainGuard(amount);
                        events.Add(new StatusTickEvent(
                            effect.Key, effect.DisplayName, effect.Kind, amount, false,
                            effect.StackSourceIds));
                    }
                }
            }

            if (effect.IsExpired(currentTick))
            {
                _statusEffects.Remove(effect);
                if (effect.Key == LastBastionStatusKey)
                    ClampToCurrentVitalityLimit();
                events.Add(new StatusTickEvent(
                    effect.Key, effect.DisplayName, effect.Kind, 0, true,
                    effect.StackSourceIds));
            }
        }

        return events;
    }

    // A shared DoT remains a single hit. Allocate its real HP loss proportionally
    // to the rolled per-stack damage, using cumulative rounding so no point is
    // invented, even if some damage was absorbed by guard or capped by remaining HP.
    private static IReadOnlyList<PeriodicSourceDamage> AllocatePeriodicDamage(CombatStatusEffect effect,decimal[] weights,int actual)
    {
        if(actual<=0||weights.Sum()<=0)return [];
        decimal total=weights.Sum(),previousWeight=0;
        int previous=0;
        var parts=new List<PeriodicSourceDamage>();
        for(int i=0;i<weights.Length;i++)
        {
            previousWeight+=weights[i];
            int now=(int)Math.Round(actual*previousWeight/total,MidpointRounding.AwayFromZero);
            if(now>previous)parts.Add(new(effect.StackOrigins[i].CasterId,now-previous));
            previous=now;
        }
        return parts.GroupBy(p=>p.SourceId).Select(g=>new PeriodicSourceDamage(g.Key,g.Sum(p=>p.VitalityDamage))).ToArray();
    }

    private int StatModifierFlatSum(CombatStat stat)
        => _statusEffects
            .Where(e => e.Kind == StatusEffectKind.StatModifier && e.Stat == stat && !e.IsMagnitudePercentOfBaseStat)
            .Sum(e => e.Magnitude * e.Stacks);

    // Percent-based StatModifier effects (the default going forward) are summed
    // separately, then applied against the combatant's BASE value for that stat —
    // e.g. two stacked "+10% AttackPower" effects add up to +20% of base, not a
    // compounding ×1.1×1.1.
    private int StatModifierPercentSum(CombatStat stat)
        => _statusEffects
            .Where(e => e.Kind == StatusEffectKind.StatModifier && e.Stat == stat && e.IsMagnitudePercentOfBaseStat)
            .Sum(e => e.Magnitude * e.Stacks);

    public int TrainingBossEffectMagnitude(string key) =>
        _statusEffects.FirstOrDefault(effect => effect.Key == key)?.Magnitude ?? 0;

    private int TrainingBossAuraPercent(CombatStat stat) => stat is CombatStat.AttackPower or CombatStat.Defense
        or CombatStat.Speed or CombatStat.Movement or CombatStat.Focus or CombatStat.MagicAttack or CombatStat.MagicDefense
        ? TrainingBossEffectMagnitude(Tactical.TacticalCombat.TrainingBossAura) : 0;

    private int EffectiveStat(CombatStat stat, int baseValue)
    {
        var bossAura = TrainingBossAuraPercent(stat);
        var percent = StatModifierPercentSum(stat) + bossAura
            + Tactical.CampaignStatusCatalog.AdditionalStatPercent(this,stat);
        var rounding = bossAura != 0 || Tactical.TacticalCombat.IsTrainingBoss(this)
            ? MidpointRounding.AwayFromZero : MidpointRounding.ToEven;
        return baseValue + StatModifierFlatSum(stat) + (int)Math.Round(baseValue * percent / 100.0, rounding);
    }

    // Effective stats = base snapshot + active StatModifier effects (flat and/or
    // percent-of-base; debuffs are negative).
    public int EffectiveAttackPower => Math.Max(0, EffectiveStat(CombatStat.AttackPower, BaseStatSnapshot.AttackPower));
    public int EffectiveDefense => Math.Max(0, EffectiveStat(CombatStat.Defense, BaseStatSnapshot.Defense)
        + (HasLastBastion ? LastBastionBonus(BaseStatSnapshot.Defense) : 0));
    public int EffectiveSpeed => Math.Max(1, EffectiveStat(CombatStat.Speed, BaseStatSnapshot.Speed));
    public int EffectiveMovement => Math.Max(1, EffectiveStat(CombatStat.Movement, BaseStatSnapshot.Movement));
    public int EffectiveFocus => Math.Max(0, EffectiveStat(CombatStat.Focus, BaseStatSnapshot.Focus));
    public int EffectiveEvasion => Math.Max(0, EffectiveStat(CombatStat.Evasion, 0));
    public int EffectiveAccuracyModifier => EffectiveStat(CombatStat.Accuracy, 0);
    public int EffectiveMagicAttack => Math.Max(0, EffectiveStat(CombatStat.MagicAttack, BaseStatSnapshot.MagicAttack));
    public int EffectiveMagicDefense => Math.Max(0, EffectiveStat(CombatStat.MagicDefense, BaseStatSnapshot.MagicDefense)
        + (HasLastBastion ? LastBastionBonus(BaseStatSnapshot.MagicDefense) : 0));

    // Control flags consumed by tactical action validation.
    public bool IsStunned => _statusEffects.Any(e => e.Kind == StatusEffectKind.Stun);
    public bool IsSilenced => _statusEffects.Any(e => e.Kind == StatusEffectKind.Silence);
    public bool IsActivationBlocked => IsStunned || IsSilenced;
    // EffectiveMovement retains its legacy display floor of one; a modifier
    // that actually reduces movement to zero still prevents a moving reaction.
    public bool IsImmobilized => EffectiveStat(CombatStat.Movement, BaseStatSnapshot.Movement) <= 0;
    public bool CanPerformRiposte => !IsDefeated && !IsActivationBlocked && !IsImmobilized;
}
