export type CombatantStatus = 'Active' | 'Defeated';

export type CombatSide = 'Player' | 'Enemy';
export type SideCombatRank = 'front' | 'middle' | 'back';

export type SkillType =
  | 'Damage' | 'Guard' | 'Heal' | 'Buff' | 'Debuff' | 'Status'
  | 'CopySkills' | 'ExtendDotDuration'
  // Legacy/unused values — no seeded skill produces them today, kept for safety.
  | 'Weaken' | 'Disrupt';

export type EmotionalRegisterCode = string;
export type AffinityOutcome = 'Neutral' | 'Weak' | 'Resistant' | 'Immune';

export type TargetingType =
  | 'Self'
  | 'SingleEnemy'
  | 'SingleAlly'
  | 'AllyOrEnemy'
  | 'AllEnemies'
  | 'AllAllies';

export type SkillCategory = 'Physical' | 'Magic';
export type TacticalAreaShape = 'Single' | 'Cross' | 'Diamond' | 'Map';

/** Projection du moteur pour une cible légale, sans jet de touche ni de critique. */
export type TacticalTargetPreviewDto = {
  targetId: string;
  isLeapingStrike?: boolean;
  redirectedToName?: string | null;
  effectiveManaCost?: number | null;
  vitalitySacrifice?: number | null;
  kind: 'Damage' | 'Heal';
  amount: number;
  effectiveness?: 'Weak' | 'Resistant' | 'Immune' | null;
  guardAbsorbed?: number;
};

export type CombatantSkillRuntimeDto = {
  key: string;
  displayName: string;
  skillType: SkillType;
  targetingType: TargetingType;
  effectType: SkillType;
  manaCost: number;
  chargeCost: number;
  basePower: number;
  tags: string[];
  category: SkillCategory;
  /** The skill's OWN "élément" — null for basic attacks / untyped skills. */
  emotionalRegister: EmotionalRegisterCode;
  /** Zone (cible, rang, rangs voisins ou arène). */
  tacticalAreaShape: TacticalAreaShape;
  cooldown: number;
  isUltimate: boolean;
  /** Cost after the active combatant's equipment and statuses have been applied. */
  effectiveManaCost?: number | null;
  /** Unit ids the server accepts as the center of this command in side combat. */
  legalTargetIds?: string[] | null;
  targetPreviews?: TacticalTargetPreviewDto[] | null;
  /** A combat rule prevents the skill itself; it is not a range restriction. */
  unavailableReason?: string | null;
  registerChoices?: string[] | null;
};

export type EnemyTalentTreeDto = {
  level: number | null;
  branchName: string | null;
  branchRank: number;
  branchSize: number;
  talentPoints?: number;
  talentStatBonusPercent?: number;
  talents: { name: string; detail: string; kind: 'Innate' | 'Branch' | 'Final' | 'innate' | 'talent' | 'final' }[];
};

export type CombatantRuntimeDto = {
  id: string;
  sourceKey: string;
  sourceDefinitionKey?: string | null;
  enemyTalents?: EnemyTalentTreeDto | null;
  displayName: string;
  side: CombatSide;
  archetype: string;
  /** Rarity of the actual Catalog enemy, not the risk or encounter tier. */
  rarity?: string | null;
  rarityStatBonusPercent?: number;
  maxVitality: number;
  currentVitality: number;
  guard: number;
  mana: number;
  maxMana: number;
  charge: number;
  status: CombatantStatus;
  naturalEmotionalRegister: EmotionalRegisterCode;
  effectiveAttackRegister: EmotionalRegisterCode;
  incomingAffinities: ResolvedEmotionalAffinityDto[];
  attackPower?: number;
  defense?: number;
  speed?: number;
  focus?: number;
  magicAttack?: number;
  magicDefense?: number;
  threatValue?: number;
  hitChanceBonusPercent?: number;
  evasion?: number;
  criticalChanceBonusPercent?: number;
  statusEffects?: CombatantStatusEffectDto[];
  skills: CombatantSkillRuntimeDto[];
};

export type CombatantAffinityModifierDto = {
  sourceKey: string;
  incomingRegister: EmotionalRegisterCode;
  outcomeOverride: AffinityOutcome | null;
  multiplierPercent: number;
  priority: number;
  remainingActivations: number | null;
};

export type ResolvedEmotionalAffinityDto = {
  incomingRegister: EmotionalRegisterCode;
  outcome: AffinityOutcome;
  baseMultiplier: number;
  modifierPercent: number;
  effectiveMultiplier: number;
  modifiers: CombatantAffinityModifierDto[];
};

export type StatusEffectKind =
  | 'DamageOverTime'
  | 'HealOverTime'
  | 'GuardOverTime'
  | 'StatModifier'
  | 'Stun'
  | 'Silence'
  | 'SkillGrant';

export type CombatantStatusEffectDto = {
  key: string;
  displayName: string;
  kind: StatusEffectKind;
  stat: string;
  magnitude: number;
  stacks: number;
  /** True when `magnitude` is a percentage of the base stat, not a flat delta. */
  isMagnitudePercentOfBaseStat: boolean;
  /** What one tick deals/heals/guards right now (0 for non-periodic kinds). */
  perTickAmount: number;
  /** Positive for healing and negative for damage. */
  signedPerTickAmount?: number | null;
  /** Cadence in activations of this combatant, when an exact interval is known. */
  tickIntervalTurns?: number | null;
  nextTickInTurns?: number | null;
  sources?: { actionName: string | null; casterName: string | null }[] | null;
  /** Actual total modifier for this effect, including its current stacks. */
  modifiers?: { label: string; value: number; unit: 'Percent' | 'PercentagePoints' | 'Flat' }[] | null;
  detail?: string | null;
  polarity?: 'Buff' | 'Debuff' | 'Mixed' | null;
  /** Ticks remaining from the combat's current tick — null when permanent. */
  ticksRemaining: number | null;
  isPermanent: boolean;
};

export type CombatUsableItemDto = {
  itemId: string;
  definitionKey: string;
  displayName: string;
  effectType: string;
  effectAmount: number;
  quantity: number;
  legalTargetIds?: string[] | null;
  targetPreviews?: TacticalTargetPreviewDto[] | null;
  unavailableReason?: string | null;
  targetingType: 'Self' | 'SingleAlly' | 'DefeatedAlly' | 'SingleEnemy' | 'AllEnemies' | 'AllAllies';
  tacticalAreaShape: 'Single' | 'Cross' | 'Diamond' | 'Map';
};

export type CombatStatus = 'Active' | 'Completed' | 'Failed' | 'Escaped' | 'ScriptedDefeat';

export type LogEntryType =
  | 'ActionAccepted'
  | 'SkillUsed'
  | 'ItemUsed'
  | 'DamageApplied'
  | 'GuardGained'
  | 'HealApplied'
  | 'TargetDefeated'
  | 'TurnAdvanced'
  | 'EnemyTurnResolved'
  | 'CombatCompleted'
  | 'CombatFailed'
  | 'AttackMissed'
  | 'CriticalHit'
  | 'WeaknessHit'
  | 'ResistedHit'
  | 'ImmuneHit'
  | 'StatusApplied';

export type CombatLogEntryDto = {
  occurredAtUtc: string;
  type: LogEntryType;
  message: string;
  actorId: string | null;
  skillKey: string | null;
  targetIds: string[];
};

export type TacticalBasicAttackDto = {
  damage: number;
  category?: 'Physical' | 'Magic';
  legalTargetIds: string[];
  targetPreviews?: TacticalTargetPreviewDto[] | null;
  unavailableReason?: string | null;
};

export type TacticalCombatantRuntimeDto = {
  combatant: CombatantRuntimeDto;
  /** Talent progression, independent of formation rank and rarity. */
  level?: number | null;
  talentPoints?: number;
  talentStatBonusPercent?: number;
  basicAttack?: TacticalBasicAttackDto | null;
  basicGuard?: CombatantSkillRuntimeDto | null;
  rank: SideCombatRank;
  legalMoveRanks?: SideCombatRank[] | null;
  slot: number;
  hasActed: boolean;
  /** True only when this combatant currently benefits from Rear Protection. */
  isRearProtected?: boolean;
  canInspect?: boolean;
  /** Remaining owner activations before each skill can be used again. */
  skillCooldowns: Record<string, number>;
};

export type CounterGuardDto = {
  firmGuard?: boolean;
  mobileRanks?: string[] | null;
  interposition?: boolean;
  retreat?: boolean;
  elan?: boolean;
  delayedRiposte?: boolean;
  /** The Porteur’s own opening window, until his next activation. */
  delayedRiposteTargets?: readonly { protectedId: string; triggerRound: number }[] | null;
  rearProtection?: boolean;
  protectedId?: string | null;
  porteurId: string;
  active: boolean;
  available: boolean;
  unavailableReason?: string | null;
};

export type DamageMeterEntryDto = {
  sourceId: string | null;
  sourceName: string;
  side: 'Player' | 'Enemy' | 'Unattributed';
  skillKey: string | null;
  skillName: string;
  normal: number;
  critical: number;
  periodic: number;
  guard: number;
  hits: number;
  criticalHits: number;
  periodicHits: number;
  misses: number;
  dodges: number;
  immunities: number;
};

export type DamageMeterDto = {
  rounds: number;
  partial: boolean;
  entries: readonly DamageMeterEntryDto[];
};

export type TacticalCombatRuntimeDto = {
  id: string;
  status: CombatStatus;
  roundNumber: number;
  damageMeter?: DamageMeterDto | null;
  activeCombatantId: string | null;
  /** Ordre d'action du round, du plus rapide au plus lent. */
  initiativeOrder: string[];
  allies: TacticalCombatantRuntimeDto[];
  enemies: TacticalCombatantRuntimeDto[];
  usableBattleItems: CombatUsableItemDto[];
  counterGuard?: CounterGuardDto | null;
  hallSconcesExtinguished?: boolean | null;
  sentinelSeals?: Array<{ casterId: string; ranks: Array<'front' | 'middle' | 'back'>; safeRank?: 'front' | 'middle' | 'back' | null }>;
  usedOnceSkillKeys: string[];
  /** Optional Catalog text on encounter entry or resume, keyed by skill. */
  skillDescriptions?: Record<string, string> | null;
  /** Une retraite est possible dans cette rencontre (le rang d’arrière reste requis). */
  canFlee: boolean;
  /** Palier figé à l'ouverture ; il ne baisse pas avec les morts. */
};

export type ReflectionCueDto = { kind: 'gold' | 'watcher'; phase: 'shield' | 'return'; otherId: string };

/** Ce qu'un combattant a encaissé, à l'endroit où il l'a encaissé. */
export type TacticalImpactDto = {
  combatantId: string;
  /** Vitalité perdue ; négative pour un soin. */
  vitalityDelta: number;
  /** A temporary status raised or restored the maximum PV alongside this delta. */
  maxVitalityBefore?: number | null;
  maxVitalityAfter?: number | null;
  vitalityCapacityOnly?: boolean;
  defeated: boolean;
  /** La précision de l'attaquant a échoué. */
  missed: boolean;
  /** Le jet de précision aurait réussi sans l'esquive de la cible. */
  dodged?: boolean;
  /**
   * Ce que la Garde a encaissé à la place de la vitalité. Un coup entièrement absorbé laisse
   * `vitalityDelta` à zéro — sans ce champ, il se lirait comme une action sans effet plutôt
   * que comme la Garde ayant fait exactement son travail. Optionnel : absent (donc 0) pour
   * toute réponse serveur antérieure à ce champ.
   */
  guardAbsorbed?: number;
  guardGranted?: number;
  /** Confirmed by the resolver, never inferred from the HP lost. */
  critical?: boolean;
  periodicEffect?: { name: string; sourceIds: string[]; effectKey?: string | null } | null;
  sharedProtectionFor?: string[] | null;
  /** Confirmed presentation only; PV/guard stay in their ordinary impact fields. */
  reflectionCues?: ReflectionCueDto[] | null;
  appliedEffects?: { key: string; name: string; kind: string }[] | null;
  /** Snapshot at the impact. An empty array explicitly removes all periodic badges. */
  periodicEffectsAfter?: CombatantStatusEffectDto[] | null;
  periodicEffectsBefore?: CombatantStatusEffectDto[] | null;
  nonVitalityEffectsBefore?: CombatantStatusEffectDto[] | null;
  nonVitalityEffectsAfter?: CombatantStatusEffectDto[] | null;
  /**
   * "Weak" | "Resistant" | "Immune" — résultat du système faiblesse/résistance émotionnel
   * (voir DamageCalculator côté serveur). Absent/null quand l'effet fut neutre.
   */
  effectiveness?: 'Weak' | 'Resistant' | 'Immune' | null;
};

/**
 * Un moment du combat, décrit assez précisément pour être rejoué.
 *
 * Le serveur résout un tour entier d'un coup ; cette chronologie permet d'en jouer la mise en
 * scène — changement de rang, sélection adverse, chiffres qui s'envolent — sans que
 * la décision, elle, soit rejouée.
 */
/** Presentation only; the engine's declared attack profile never changes the damage rules. */
export type CombatMotion = 'fist' | 'claw' | 'sword' | 'dagger' | 'spear' | 'greatsword'
  | 'flurry' | 'bow' | 'crossbow' | 'staff' | 'sceptre' | 'hammer' | 'grimoire' | 'guard' | 'riposte' | 'leap' | 'magic' | 'generic' | 'spin' | 'spin-hit' | 'spin-last' | 'quake' | 'back-jump' | 'summon' | 'butler-bow' | 'butler-tea';

export type MinaDetonationDto = { targetId: string; kind: 'primary' | 'spread' | 'miniature' };

export type TacticalCombatEventDto = {
  kind: 'Turn' | 'Move' | 'Skill' | 'Item' | 'Tick' | 'Ally'
    | 'HimlitRewriteStart' | 'HimlitRewriteDistortion' | 'HimlitRewriteDialogue'
    | 'HimlitRewriteWave' | 'HimlitRewriteComplete' | 'HimlitAnalysisObscured';
  rankChanges?: { combatantId: string; previousRank: SideCombatRank; rank: SideCombatRank }[] | null;
  visual?: CombatMotion | null;
  actorId: string;
  actorName: string;
  previousRank?: SideCombatRank | null;
  rank?: SideCombatRank | null;
  targetId?: string | null;
  options?: string[] | null;
  /** Enemy cooldowns when the choice was made, keyed by displayed option name. */
  spawnedId?: string | null;
  automatic?: boolean;
  counterGuardExpired?: boolean;
  secondOpeningExpired?: boolean;
  heroicCues?: { key: string; targetId: string }[] | null;
  hallSconcesExtinguishedBy?: string | null;
  /** Exact caster and advertised ranks after a seal-preparation action. */
  sentinelSeal?: { casterId: string; ranks: SideCombatRank[]; safeRank?: SideCombatRank | null } | null;
  /** The Watcher whose technique actually forced this Move. */
  watcherPullSourceId?: string | null;
  /** Actual ground impact, including empty ranks with no damage entries. */
  groundRanks?: SideCombatRank[] | null;
  /** Intended targets selected before the action resolves, excluding incidental impacts. */
  threatenedTargetIds?: readonly string[] | null;
  /** Confirmed detonations, not new or expired bomb markers. */
  minaDetonations?: readonly MinaDetonationDto[] | null;
  optionCooldowns?: Record<string, { remaining: number; total: number }> | null;
  allyProtectorId?: string | null;
  /** The ally whose hit triggered the Porteur’s follow-up reaction. */
  delayedRiposteProtectedId?: string | null;
  allyRedirects?: { protectedId: string; protectorId: string; kind?: 'CounterGuard' | 'Guardian' | 'BossShield' | null;
    delayedRiposteTriggerRound?: number | null;
    isDamageCancelled?: boolean;
    isHeroicCounterGuard?: boolean;
    rankChanges?: { combatantId: string; previousRank: SideCombatRank; rank: SideCombatRank }[] | null }[] | null;
  skillKey: string | null;
  skillName: string | null;
  impacts: TacticalImpactDto[];
};

export type TacticalCombatResponse = {
  run: unknown;
  combat: TacticalCombatRuntimeDto;
  logEntries: CombatLogEntryDto[];
  events: TacticalCombatEventDto[];
};
