export type DummyBranch = 'effroi' | 'rupture' | 'deni';
export type DummyLevel = 1 | 2 | 3 | 4 | 5 | 6 | 7;
export type DummyTalentScenario = 'dummy-1' | 'dummy-epic-deni-7' | `dummy-${DummyBranch}-${Exclude<DummyLevel, 1>}`;

export type DeveloperTrainingScenario = 'melee' | 'ranged' | 'magic' | 'area' | 'grand-mannequin'
  | 'talent-interposition' | 'talent-designation' | 'talent-repli'
  | 'talent-elan' | 'talent-riposte-differee' | 'talent-protection-arriere'
  | 'talent-bond' | 'talent-double-riposte' | 'talent-partage'
  | 'talent-hyper-attentif' | 'talent-garde-collective' | 'talent-garde-solidaire'
  | 'talent-bond-rang' | 'talent-rafale' | 'talent-dernier-rempart'
  | 'talent-frenesie-bond' | 'talent-frenesie-rafale' | 'talent-frenesie-rempart'
  | 'talent-serment-bond' | 'talent-serment-rafale' | 'talent-serment-rempart' | DummyTalentScenario;

export type TrainingRarity = 'Common' | 'Uncommon' | 'Rare' | 'Epic' | 'Legendary' | 'Chromatic';
export type WorkshopEnemyKind = 'dummy' | 'boss' | 'plateau' | 'sentinel';
export type WorkshopEnemyBranch = DummyBranch | 'service' | 'casse' | 'interrompu' | 'bastion' | 'sommation' | 'verdict';
export interface DeveloperTrainingEnemy {
  kind: WorkshopEnemyKind;
  level: DummyLevel;
  rarity: TrainingRarity;
  branch?: WorkshopEnemyBranch;
}
export interface DeveloperTrainingSetup {
  heroTalent: Extract<DeveloperTrainingScenario, `talent-${string}`> | null;
  heroicRank?: number;
  reinforcedParty: boolean;
  enemies: DeveloperTrainingEnemy[];
}
export type DeveloperTrainingSelection = DeveloperTrainingScenario | DeveloperTrainingSetup;

export function isDeveloperRunMode(mode: RunDto['mode']): boolean {
  return mode === 'DeveloperSandbox' || mode === 'DeveloperCombatTraining';
}

export type HallEncounterPreview = { nodeId: string; enemyKey: string; displayName: string; rarity: string };
export type HallEncounterPreviewsResponse = { roomId: string; previews: HallEncounterPreview[] };
export type HallTreasureDto = { nodeId: string; canClaim: boolean };
export type HallTreasureClaimResponse = { run: RunDto; palaceShardsAwarded: number };

export type NodeDto = {
  id: string;
  type: string;
  row: number;
  lane: number;
  /** Legacy raw generation value used by non-combat event rewards. */
  riskLevel: number;
  rewardProfile: string;
  parentNodeIds: string[];
  state: string;
  isBoss: boolean;
  isInitial: boolean;
  hasChosenEventOption: boolean;
  /** Exit nodes only (type === 'Exit') — the catalog room this exit leads to. Null means the
   * destination is only decided when the exit is confirmed (legacy content, no reachability
   * graph at placement time). */
  exitDestinationRoomKey?: string | null;
  /** Exit nodes only — cached display name for exitDestinationRoomKey, "???" when unresolved. */
  exitDestinationDisplayName?: string | null;
};

export type ActivePalaceLawDto = {
  lawId?: string;
  key: string;
  version: string;
  displayName: string;
  description: string;
  rarity: string;
  polarity: string;
  domains: string[];
  duration?: string | null;
  expiresAtRoomId?: string | null;
};

export type BossPreviewDto = {
  bossId: string;
  name: string;
  roomType: string;
  dangerHint: string;
};

export type RoomClimateDto = {
  key?: string | null;
  type?: string | null;
  displayName?: string | null;
  description?: string | null;
  source?: string | null;
  expiresAt?: string | null;
  expiresWhen?: string | null;
  roomId?: string | null;
};

export type RoomClimateStateDto = string | RoomClimateDto;

export type GroundItemDto = {
  id: string;
  definitionKey: string;
  displayName: string;
  rarity: string;
  quantity: number;
  origin?: RunItemOrigin | null;
};

export type RoomDto = {
  id: string;
  depth: number;
  roomType: string;
  theme: string;
  state: string;
  currentNodeDepth: number;
  maxNodeDepth: number;
  totalNodeCount: number;
  bossPreview: BossPreviewDto | null;
  nodes: NodeDto[];
  availableNodes: NodeDto[];
  activeClimate?: RoomClimateStateDto | null;
  climate?: RoomClimateStateDto | null;
    /** Catalog room this room was drawn from (e.g. "canon.room.mounkaanet"). Null = procedural. */
  catalogRoomKey?: string | null;
  /** Canon room name to display (e.g. "Le temple de Mounkaanêt"). Null = procedural. */
  catalogName?: string | null;
  /** Canon room narrative/flavour text. */
  catalogNarrative?: string | null;
  groundItems: GroundItemDto[];
  hallSconcesExtinguished?: boolean;
  canOpenEntranceMerchant?: boolean;
  canUseHallExitRest?: boolean;
  /** Only the first Hall in a normal traversal can require a guarded exit. */
  hallExitGuard?: 'Waiting' | 'Defeated' | null;
  hallTreasures?: HallTreasureDto[];
};

export type HallCrackedTrayBenefits = {
  deferredShards: number;
  bonusDamagePercent: number;
  butlerProtectionPending: boolean;
  escortFavorPending: boolean;
};

export type RunDto = {
  revision?: number;
  hallCrackedTrayOutcome?: ResolvedNodeEventOutcomeDto | null;
  hallCrackedTrayBenefits?: HallCrackedTrayBenefits | null;
  ambience?: import('../../infinite-way/palace/palaceLife').PalaceView | null;
  id: string;
  playerId: string;
  seed: string;
  generatorVersion: string;
  markovMatrixVersion: string;
  status: string;
  /** Terminal result when status === 'Resolved'. Legacy payloads may still use terminal statuses. */
  outcome?: 'Success' | 'Defeat' | 'Abandon' | null;
  mode?: 'Normal' | 'DeveloperSandbox' | 'DeveloperCombatTraining';
  explorationMode?: 'legacyNode' | 'spatial';
  developerSourceRunId?: string | null;
  progressionMode?: 'Story' | 'Standard';
  storyDifficulty?: 'Canonical' | null;
  difficultyLevel?: number | null;
  story?: {
    sequenceKey?: string | null;
    sequenceVersion?: string | null;
    stepKey?: string | null;
    checkpointKey?: string | null;
  } | null;
  activeCombatId?: string | null;
  currentDepth: number;
  /** Zero-based index of the current room in the infinite run sequence. Use currentRoomIndex + 1 for display. */
  currentRoomIndex: number;
  /** One-based room number for player display ("Salle 1"). Equals currentRoomIndex + 1. */
  currentRoomNumber: number;
  /** Server-projected bonus on enemy base stats from completed rooms alone. */
  enemyRoomStatBonusPercent?: number;
  currentRoom: RoomDto;
  rooms: RoomDto[];
  pendingRewardOfferId?: string | null;
  spatialMerchantAttemptId?: string | null;
  activePalaceLaws: ActivePalaceLawDto[];
  inventoryItems: RunItemDto[];
  /** Run-bag capacity — distinct item slots (SFD "Système d'équipement et sac permanent" § 5). */
  runItemCapacity: number;
  /** true when status === 'Suspended' — run paused at a safe point, can be resumed. */
  canResume?: boolean;
  /** ISO timestamp set by SaveAndExit. null if the run was never suspended. */
  savedAt?: string | null;
  /** ISO timestamp set when status === 'Abandoned'. Equals EndedAt on the domain object. */
  abandonedAt?: string | null;
  /** Active (unconsumed) RunModifiers on this run. Null/absent when none are active. */
  activeModifiers?: RunModifierDto[] | null;
  /** Active curses on this run (alpha-0.7.8+). Null/absent when none are active. */
  activeCurses?: ActiveCurseDto[] | null;
  /** Party snapshot — available hors combat depuis alpha-0.8.1. Null pour les runs antérieures. */
  party?: RunPartySnapshotDto | null;
  /** true when the player owns the "Carnet de bord" permanent item — gates the journal UI. */
  journalEnabled?: boolean;
  /** Auto-written journal entries for this run, one per event, tagged with the room they happened in. */
  journalEntries?: RunJournalEntryDto[] | null;
  /** true when the player owns the "Déni permanent" permanent item — gates the law-revoke UI. */
  lawDenialEnabled?: boolean;
  /** true when law denial is currently usable: owned, and cooldown (10 rooms) has elapsed. */
  canUseLawDenial?: boolean;
  /** true when the player owns the "Calice infini" permanent item — gates the Calice infini UI. */
  caliceInfiniEnabled?: boolean;
  /** true when Calice infini is currently usable: owned, and at least 1 room has elapsed since last use. */
  canUseCaliceInfini?: boolean;
};

export type RunJournalEntryDto = {
  roomIndex: number;
  roomNumber: number;
  roomDisplayName: string | null;
  text: string;
};

export type RunItemOrigin = {
  kind: 'Exploration' | 'Merchant' | 'Gift' | 'Combat' | 'GroundLoot' | 'DevTools' | 'Mixed' | 'Starter';
  roomName?: string | null;
  actorName?: string | null;
};

export type RunItemDto = {
  id: string;
  definitionKey: string;
  displayName: string;
  description: string;
  type: string;
  rarity: string;
  quantity: number;
  effectType: string;
  effectAmount: number;
  isUsable?: boolean;
  canTargetCompanionOutsideCombat?: boolean;
  tacticalAreaShape?: 'Single' | 'Cross' | 'Diamond' | 'Map';
  /** Weapon/Accessory/Relic, or null when not equippable — resolved server-side. */
  equipSlot?: string | null;
  origin?: RunItemOrigin | null;
};

export type SwapGroundItemResponse = {
  run: RunDto;
};

export type RunPartyMemberSkillDto = {
  key: string;
  displayName: string;
  skillType: string;
  targetingMode: string;
  effectType: string;
  manaCost: number;
  chargeCost: number;
  basePower: number;
  temporarySlot?: 'Permanent' | 'Temporary1' | 'Temporary2' | 'Grimoire' | 'DeveloperSandbox' | 'DevTools' | 'DevToolsReserve';
  emotionalRegister?: string | null;
};

export type RunTalentNodeDto = {
  key: string;
  name: string;
  description: string;
};

export type RunTalentSlotDto = {
  talent: RunTalentNodeDto;
  family: string;
  requires: string[];
};

export type RunTalentTreeDto = {
  innate: RunTalentNodeDto;
  rings: RunTalentSlotDto[][];
  capstone?: RunTalentNodeDto | null;
  heroic?: RunTalentNodeDto | null;
  heroicContinuation?: RunTalentNodeDto[] | null;
};

export type RunCombatStat = {
  stat: string;
  base: number | null;
  equipment: number | null;
  talents: number;
  total: number;
};

export type RunPartyMemberDto = {
  combatLevel?: number;
  combatStats?: RunCombatStat[] | null;
  equipmentLoadout?: { itemId: string; definitionKey: string; position: string; isProfileItem: boolean; origin?: RunItemOrigin | null }[];
  id: string;
  definitionKey: string;
  displayName: string;
  maxVitality: number;
  currentVitality: number;
  guard: number;
  mana: number;
  maxMana?: number | null;
  charge: number;
  isActive: boolean;
  isDefeated: boolean;
  skills: RunPartyMemberSkillDto[];
  equippedItemKeys?: string[];
  talentKeys?: string[];
  talentTree?: RunTalentTreeDto | null;
};

export type RunPartySnapshotDto = {
  members: RunPartyMemberDto[];
};

export type RunModifierDto = {
  id: string;
  type: string;
  value: number;
  duration: string;
  sourceType: string;
  sourceKey: string;
};

export type ActiveCurseDto = {
  id: string;
  curseDefinitionKey: string;
  displayName?: string | null;
  description?: string | null;
  severity?: string | null;
  duration?: string | null;
  consumedAtUtc?: string | null;
};

/**
 * Lightweight projection of an Active or Suspended run displayed on ThresholdPage.
 * The backend is authoritative; localStorage is only a compatibility cache for saved runs.
 */
export type ResumableRunDto = {
  id: string;
  seed: string;
  savedAt: string;
  currentRoomNumber: number;
  status: string;
};

export type NarrativeFragmentDto = {
  speaker: string;
  text: string;
};

export type NpcDialogueChoiceDto = {
  choiceId: string;
  label: string;
  consequencePreview: string;
};

export type NpcDialogueViewDto = {
  npcKey: string;
  /** Optional Catalogue character identity for dialogue with a hero. */
  speakerDefinitionKey?: string | null;
  speaker: string;
  nodeKey: string;
  lines: string[];
  choices: NpcDialogueChoiceDto[];
  encounterActive: boolean;
};

export type ResolvedNodeEventOutcomeDto = {
  nodeId: string;
  eventTypes: string[];
  primaryEventType: string;
  resolutionKind: string;
  riskLevel: number;
  rewardProfile: string;
  title: string;
  description: string;
  requiresPlayerChoice: boolean;
  choices?: unknown[];
  narrativeFragments?: NarrativeFragmentDto[];
};

export type ResolveCurrentEventResponse = {
  run: RunDto;
  outcome: ResolvedNodeEventOutcomeDto;
  tacticalCombat?:
    | import('../../combat/types/combatContracts').TacticalCombatRuntimeDto
    | null;
  /** Tours ennemis déjà joués à l'ouverture, quand l'initiative revient à l'adversaire. */
  tacticalEvents?:
    | import('../../combat/types/combatContracts').TacticalCombatEventDto[]
    | null;
  npcDialogue?: NpcDialogueViewDto | null;
};

export type PermanentItemCandidateDto = {
  itemDefinitionKey: string;
  displayName: string;
  description: string;
  rarity: string;
};

export type GetPermanentItemCandidatesResponse = {
  runId: string;
  candidates: PermanentItemCandidateDto[];
};

export type ConfirmPermanentItemSelectionResponse = {
  runId: string;
  confirmedItemDefinitionKeys: string[];
};

export type ConfirmRoomExitResponse = {
  run: RunDto;
  hallExitGuardStarted?: boolean;
  tacticalCombat?: import('../../combat/types/combatContracts').TacticalCombatRuntimeDto | null;
  tacticalEvents?: import('../../combat/types/combatContracts').TacticalCombatEventDto[] | null;
};

export type RunResponse =
  | RunDto
  | { run: RunDto }
  | { data: RunDto }
  | { value: RunDto };

export type StartRunResponse = RunResponse & {
  combatOpeningEvents?: import('../../combat/types/combatContracts').TacticalCombatEventDto[];
  terminalTrainingOpening?: import('../../combat/types/combatContracts').TacticalCombatRuntimeDto | null;
};

export type GetOpenRunResponse = { run: RunDto | null };


function isRunDto(value: unknown): value is RunDto {
  return (
    typeof value === 'object' &&
    value !== null &&
    'id' in value &&
    'currentRoom' in value
  );
}

export function unwrapRunResponse(response: RunResponse): RunDto {
  if (isRunDto(response)) {
    return response;
  }

  if ('run' in response && isRunDto(response.run)) {
    return response.run;
  }

  if ('data' in response && isRunDto(response.data)) {
    return response.data;
  }

  if ('value' in response && isRunDto(response.value)) {
    return response.value;
  }

  throw new Error('Unable to unwrap RunDto from API response.');
}
