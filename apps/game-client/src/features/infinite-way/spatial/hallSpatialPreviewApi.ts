import { hallSpatialGeometry, spatialGeometryFor, spatialRoomKey, type SpatialGeometry, type SpatialRoomKey } from './spatialRoomProfile';
import { gameEngineApi } from '../../../shared/api/gameEngineApi';
import { HttpError } from '../../../shared/api/httpClient';
import { playerApi } from '../../../shared/api/playerApi';
import { getAuthenticatedSession, restoreAuthenticatedSession } from '../../account/authSession';
import type { HallSpatialPoint } from './hallSpatialNavigation';
import { HALL_ROOM_KEY } from '../hallDecor';
import { unwrapRunResponse, type RunDto, type RunPartyMemberDto, type RunResponse } from '../../runs/types/runTypes';
import type { CombatLogEntryDto, SideCombatRank, TacticalCombatEventDto, TacticalCombatRuntimeDto } from '../../combat/types/combatContracts';
import { unwrapRewardOffer, type PendingRewardOfferResponse, type RewardOfferDto } from '../../rewards/types/rewardTypes';
import type { PalaceView } from '../palace/palaceLife';
import { isSpatialPalaceLandmark, type SpatialPalaceLandmark, type SpatialPalaceView } from './spatialPalaceEcho';
import type { HallSpatialCachesView } from './hallSpatialCaches';
import { isHallSpatialTrayChoice, type HallSpatialTrayChoice, type HallSpatialTrayView } from './hallSpatialTray';
import { isHallSpatialGroundLootView, type HallSpatialGroundLootResult, type HallSpatialGroundLootView } from './hallSpatialGroundLoot';
import { isHallSpatialMerchantView, type HallSpatialMerchantOrder, type HallSpatialMerchantResult, type HallSpatialMerchantView } from './hallSpatialMerchant';
import { isHallBroochStage, type HallBroochAction, type HallBroochStage } from './hallSpatialBrooch';

export type HallSpatialCell = Readonly<{ column: number; row: number }>;
export type HallSpatialPreviewView = Readonly<{
  roomInstanceId: string;
  layoutKey: string;
  geometryRevision: number;
  revision: number;
  lastReachedCell: HallSpatialCell;
  column: number;
  row: number;
  hasArrived: boolean;
  ambush?: boolean;
  patrolsRemaining?: number | null;
  broochStage?: HallBroochStage;
  interactionRevision?: number;
  serverNowUtc: string;
  walk: Readonly<{ movementId: string; speed?: number; startedAtUtc: string; path: readonly HallSpatialCell[] }> | null;
}>;

export type HallSpatialRunInfo = Readonly<{
  id: string;
  roomId: string;
  roomName: string | null;
  roomKey: SpatialRoomKey;
  party: readonly RunPartyMemberDto[];
  lit: boolean;
  run: RunDto;
}>;

export type HallSpatialEncounterPreview = Readonly<{
  id: 'veilleur-tapis';
  enemyKey: 'canon.enemy.veilleur-tapis';
  displayName: string;
  approachCell: HallSpatialCell;
  range: number;
  enabled: boolean;
  encounterState?: string;
}>;

export type HallSpatialRestSite = Readonly<{
  siteId: 'feu-du-hall';
  approachCell: HallSpatialCell;
  range: number;
  used: boolean;
  recoveryPercent: number;
  runRevision: number;
}>;

export type HallSpatialRestResult = Readonly<{
  status: 'Rested' | 'Replayed';
  site: HallSpatialRestSite;
  run: RunDto;
}>;

export type HallSpatialGateStage = 'Uncommitted' | 'PassSigned' | 'PassPresented';
export type HallSpatialGateAction = 'Sign' | 'Present';
export type HallSpatialGateSiteView = Readonly<{ siteId: string; approachCell: HallSpatialCell; range: number }>;
export type HallSpatialGateView = Readonly<{
  stage: HallSpatialGateStage;
  evidence?: string | null;
  registry: HallSpatialGateSiteView;
  post: HallSpatialGateSiteView;
  threshold: HallSpatialGateSiteView;
  runRevision: number;
  hasClearance: boolean;
}>;
export type HallSpatialFightSite = 'veilleur-tapis' | 'himlit';
type HallSpatialDeparture = Readonly<{
  status: 'Applied' | 'Replayed';
  view: Readonly<{ sourceRoomId: string; destinationRoomId: string; duelId: string; appliedRunRevision: number }>;
}>;

export type HallSpatialBattleView = Readonly<{
  combatId: string;
  site?: HallSpatialFightSite;
  runRevision: number;
  encounterState: string;
  pendingRewardOfferId: string | null;
  run: RunDto;
  combat: TacticalCombatRuntimeDto | null;
}>;
type HallSpatialStartView = Readonly<{
  combatId: string; runRevision: number; encounterState: string; openingEvents: TacticalCombatEventDto[];
}>;
export type HallSpatialBattleAction =
  | { action: 'Skill'; skillKey: string; targetCombatantId: string; confirmVitalitySacrifice: boolean; chosenRegister?: string }
  | { action: 'Move'; rank: SideCombatRank }
  | { action: 'EndTurn' | 'Flee' };
export type HallSpatialBattleTurn = Readonly<{
  status: 'Applied' | 'Replayed';
  view: HallSpatialBattleView;
  events: TacticalCombatEventDto[];
  logs: CombatLogEntryDto[];
}>;
type HallSpatialRewardSelection = Readonly<{ run: RunDto; offer: RewardOfferDto | null; offerId: string; choiceId: string; groundItemId?: string | null }>;

export type HallSpatialIntent =
  | { target: HallSpatialCell; sprint?: boolean; stopMovementId?: never }
  | { target?: never; stopMovementId: string };

const route = '/api/v2/hall-spatial-preview';
const validGuid = (id: string) => /^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i.test(id)
  && id !== '00000000-0000-0000-0000-000000000000';
const invalid = () => new Error('La géométrie de cette salle ne correspond pas à celle du serveur.');

export function pointForHallSpatialCell({ column, row }: HallSpatialCell, geometry = hallSpatialGeometry): HallSpatialPoint {
  return { x: geometry.origin[0]! + (column + .5) * geometry.cellSize, z: geometry.origin[1]! + (row + .5) * geometry.cellSize };
}

function walkableCell(cell: HallSpatialCell | null | undefined, geometry = hallSpatialGeometry): cell is HallSpatialCell {
  return !!cell && Number.isInteger(cell.column) && Number.isInteger(cell.row)
    && cell.column >= 0 && cell.column < geometry.width && cell.row >= 0 && cell.row < geometry.height
    && geometry.rows[cell.row]?.[cell.column] === '.';
}

export function targetHallSpatialCell({ x, z }: HallSpatialPoint, geometry = hallSpatialGeometry): HallSpatialCell | null {
  const { origin, cellSize } = geometry;
  const cell = { column: Math.floor((x - origin[0]!) / cellSize), row: Math.floor((z - origin[1]!) / cellSize) };
  return walkableCell(cell, geometry) ? cell : null;
}

function readProjection(view: HallSpatialPreviewView, geometry: SpatialGeometry, roomInstanceId?: string): HallSpatialPreviewView {
  if (!view || typeof view.roomInstanceId !== 'string' || !view.roomInstanceId
    || (roomInstanceId !== undefined && view.roomInstanceId !== roomInstanceId)
    || view.layoutKey !== geometry.key || view.geometryRevision !== geometry.geometryRevision
    || !Number.isSafeInteger(view.revision) || view.revision < 0 || !walkableCell(view.lastReachedCell, geometry)
    || !Number.isFinite(view.column) || !Number.isFinite(view.row) || !Number.isFinite(Date.parse(view.serverNowUtc))
    || typeof view.hasArrived !== 'boolean') throw invalid();

  if (view.broochStage !== undefined || view.interactionRevision !== undefined) {
    if (!isHallBroochStage(view.broochStage) || !Number.isSafeInteger(view.interactionRevision)
      || view.interactionRevision! < 0) throw invalid();
  }

  const walk = view.walk;
  if (walk === null) {
    if (!view.hasArrived) throw invalid();
    return view;
  }
  if (!walk || typeof walk.movementId !== 'string' || !walk.movementId || !Number.isFinite(Date.parse(walk.startedAtUtc))
    || !Array.isArray(walk.path) || !walk.path.length || walk.path.length > geometry.width * geometry.height) throw invalid();
  let includesLastReached = false;
  let previous: HallSpatialCell | undefined;
  for (const cell of walk.path) {
    if (!walkableCell(cell, geometry)) throw invalid();
    if (previous) {
      const dx = Math.abs(cell.column - previous.column);
      const dz = Math.abs(cell.row - previous.row);
      if (Math.max(dx, dz) !== 1 || (dx && dz && (
        !walkableCell({ column: cell.column, row: previous.row }, geometry)
        || !walkableCell({ column: previous.column, row: cell.row }, geometry)
      ))) throw invalid();
    }
    if (cell.column === view.lastReachedCell.column && cell.row === view.lastReachedCell.row) includesLastReached = true;
    previous = cell;
  }
  if (!includesLastReached) throw invalid();
  return view;
}

function validateRest(site: HallSpatialRestSite): HallSpatialRestSite {
  if (!site || site.siteId !== 'feu-du-hall' || !walkableCell(site.approachCell)
    || !Number.isFinite(site.range) || site.range <= 0 || typeof site.used !== 'boolean'
    || !Number.isFinite(site.recoveryPercent) || site.recoveryPercent <= 0 || site.recoveryPercent > 100
    || !Number.isSafeInteger(site.runRevision) || site.runRevision < 0) throw invalid();
  return site;
}

function validateGate(view: HallSpatialGateView) {
  function validSite(site: HallSpatialGateSiteView | undefined) {
    return !!site && typeof site.siteId === 'string' && !!site.siteId
      && walkableCell(site.approachCell) && Number.isFinite(site.range) && site.range > 0;
  }
  if (!view || !['Uncommitted', 'PassSigned', 'PassPresented'].includes(view.stage)
    || view.hasClearance !== (view.stage === 'PassPresented') || !Number.isSafeInteger(view.runRevision)
    || view.runRevision < 0 || !validSite(view.registry) || !validSite(view.post) || !validSite(view.threshold)) throw invalid();
  return view;
}

function validateTray(view: HallSpatialTrayView): HallSpatialTrayView {
  const linesAreText = (lines: unknown): boolean => Array.isArray(lines) && lines.every(line => line
    && typeof line.speaker === 'string' && typeof line.text === 'string');
  if (!view || view.siteId !== 'plateau-fele' || !walkableCell(view.approachCell) || !Number.isFinite(view.range) || view.range <= 0
    || !Number.isSafeInteger(view.runRevision) || view.runRevision < 0
    || !['Available', 'Busy', 'Resolved'].includes(view.state)) throw invalid();
  const offer = view.encounter;
  if (!offer || typeof offer.title !== 'string' || typeof offer.description !== 'string' || typeof offer.resolutionKind !== 'string'
    || typeof offer.requiresPlayerChoice !== 'boolean' || !Array.isArray(offer.choices) || !linesAreText(offer.narrativeFragments)
    || offer.choices.some(choice => !choice || !isHallSpatialTrayChoice(choice.choiceId)
      || typeof choice.label !== 'string' || typeof choice.consequencePreview !== 'string')
    || new Set(offer.choices.map(choice => choice.choiceId)).size !== offer.choices.length) throw invalid();
  if (view.state === 'Resolved' && (!view.result || !isHallSpatialTrayChoice(view.result.choiceId) || view.result.accepted !== true
    || !linesAreText(view.result.narrativeFragments) || (view.result.appliedEffects !== null
      && (!Array.isArray(view.result.appliedEffects) || view.result.appliedEffects.some(effect => !effect
        || typeof effect.kind !== 'string' || typeof effect.label !== 'string' || !Number.isFinite(effect.amount)))))) throw invalid();
  if (view.state !== 'Resolved' && view.result) throw invalid();
  return view;
}

function validateCaches(view: HallSpatialCachesView): HallSpatialCachesView {
  if (!view || !Number.isSafeInteger(view.runRevision) || view.runRevision < 0 || !Array.isArray(view.caches)
    || view.caches.some(cache => !cache || !/^[a-z0-9][a-z0-9-]{0,62}$/.test(cache.anchorId)
      || !walkableCell(cache.cell) || !Number.isFinite(cache.range) || cache.range <= 0
      || !Number.isSafeInteger(cache.amount) || cache.amount <= 0
      || (cache.state !== 'Available' && cache.state !== 'Collected'))
    || new Set(view.caches.map(cache => cache.anchorId)).size !== view.caches.length) throw invalid();
  return view;
}

function validatePalaceAmbience(view: PalaceView) {
  if (!view || view.version !== 2 || typeof view.theme !== 'string' || typeof view.name !== 'string'
    || !Number.isFinite(view.intensity) || typeof view.notice !== 'string' || typeof view.activity !== 'string'
    || !Array.isArray(view.history) || !view.history.every(line => typeof line === 'string')
    || !Array.isArray(view.offers) || view.offers.some(offer => !offer?.id || typeof offer.id !== 'string'
      || typeof offer.title !== 'string' || !Array.isArray(offer.choices)
      || offer.choices.some(choice => !choice?.id || typeof choice.id !== 'string' || typeof choice.label !== 'string'))) throw invalid();
  return view;
}

function validateSpatialPalace(view: SpatialPalaceView, geometry: SpatialGeometry): SpatialPalaceView {
  if (!view || !Number.isSafeInteger(view.runRevision) || view.runRevision < 0 || !Array.isArray(view.sites)
    || view.sites.length !== 2 || new Set(view.sites.map(site => site?.landmark)).size !== 2
    || view.sites.some(site => !site || !isSpatialPalaceLandmark(site.landmark) || typeof site.discovered !== 'boolean'
      || !walkableCell(site.cell, geometry) || !Number.isFinite(site.range) || site.range <= 0)) throw invalid();
  validatePalaceAmbience(view.ambience);
  return view;
}

export function hallSpatialPlayback(view: HallSpatialPreviewView, geometry = hallSpatialGeometry) {
  const point = (cell: HallSpatialCell) => pointForHallSpatialCell(cell, geometry);
  const path = view.walk?.path.map(point) ?? [point(view.lastReachedCell)];
  // Elapsed server time survives a reload without trusting the browser clock.
  // An arrived path is retained by the server, so replay can place the trail
  // without moving the group through already traversed space on the screen.
  return {
    path,
    elapsedSeconds: view.hasArrived ? Number.POSITIVE_INFINITY
      : Math.max(0, (Date.parse(view.serverNowUtc) - Date.parse(view.walk!.startedAtUtc)) / 1000),
  };
}

/** A page instance is bound to the identity that opened it. Auth refresh never
 * silently reopens its Hall for a different account. No mutation auto-retry. */
export function createHallSpatialPreviewApi(runId?: string) {
  let owner: { accountId: string; sessionId: string } | undefined;
  let activeRun: HallSpatialRunInfo | undefined;

  function sameOwner(current: { accountId: string; sessionId: string } | null) {
    return !!current && current.accountId === owner?.accountId && current.sessionId === owner?.sessionId;
  }
  async function forOwner<T>(request: (headers: HeadersInit) => Promise<T>): Promise<T> {
    const session = await restoreAuthenticatedSession(playerApi.refreshSession);
    if (!session) throw new Error('Connecte-toi au jeu pour reprendre le Hall connecté.');
    owner ??= { accountId: session.accountId, sessionId: session.sessionId };
    if (!sameOwner(session) || !sameOwner(getAuthenticatedSession())) {
      throw new Error('Le compte a changé. Recharge cet aperçu avant de continuer.');
    }
    const view = await request({ Authorization: `Bearer ${session.accessToken}` });
    if (!sameOwner(getAuthenticatedSession())) throw new Error('La session du Hall a changé. Recharge cet aperçu.');
    return view;
  }
  async function authenticated(request: (headers: HeadersInit) => Promise<HallSpatialPreviewView>, id?: string) {
    const geometry = activeRun ? spatialGeometryFor(activeRun.roomKey) : hallSpatialGeometry;
    if (!geometry) throw new Error('Le plan de cette salle n’est pas disponible.');
    return readProjection(await forOwner(request), geometry, id);
  }

  function runRoute(scope: HallSpatialRunInfo) {
    return `/api/v2/runs/${encodeURIComponent(scope.id)}/rooms/${encodeURIComponent(scope.roomId)}/spatial`;
  }

  function confirmedRunRoute(roomId: string) {
    if (!activeRun || activeRun.roomId !== roomId) throw new Error('La pièce active de cette traversée a changé.');
    return runRoute(activeRun);
  }

  function runInfoFrom(run: RunDto, id: string, allowTerminal = false): HallSpatialRunInfo {
    const room = run?.currentRoom;
    const roomKey = spatialRoomKey(room?.catalogRoomKey);
    if (typeof run?.id !== 'string' || run.id.toLowerCase() !== id.toLowerCase()
      || run.explorationMode !== 'spatial' || run.mode !== 'Normal'
      || (!allowTerminal && (run.status !== 'Active' || room?.state !== 'Active')) || !room
      || !roomKey || typeof room.id !== 'string' || !validGuid(room.id)) {
      throw new Error('Cette traversée n’est pas disponible dans le Hall spatial actif.');
    }
    const members = run.party?.members;
    if (!Array.isArray(members) || !members.length || members.some(member => !member
      || typeof member.id !== 'string' || !member.id || typeof member.definitionKey !== 'string' || !member.definitionKey
      || typeof member.displayName !== 'string' || !member.displayName
      || typeof member.isDefeated !== 'boolean' || !Number.isFinite(member.currentVitality)
      || !Number.isFinite(member.maxVitality) || member.maxVitality <= 0)) {
      throw new Error('Le moteur n’a pas fourni le groupe réel de cette traversée.');
    }
    const party = members.filter(member => !member.isDefeated && member.currentVitality > 0);
    if (!allowTerminal && !run.activeCombatId && !run.pendingRewardOfferId && !party.length) {
      throw new Error('Aucun membre du groupe ne peut avancer dans cette traversée.');
    }
    return { id: run.id, roomId: room.id, roomName: room.catalogName ?? null, roomKey, party,
      lit: !room.hallSconcesExtinguished, run };
  }

  async function loadRun(id: string, allowTerminal = false): Promise<HallSpatialRunInfo> {
    if (!validGuid(id)) throw new Error('Identifiant de traversée invalide.');
    const result = await forOwner(headers => gameEngineApi.getWithHeaders<RunResponse>(
      `/api/v2/runs/${encodeURIComponent(id)}`, headers,
    ));
    return runInfoFrom(unwrapRunResponse(result), id, allowTerminal);
  }

  function hallRunRoute(roomId: string) {
    const prefix = confirmedRunRoute(roomId);
    if (activeRun?.roomKey !== HALL_ROOM_KEY) throw new Error('Cette interaction est réservée au Hall.');
    return prefix;
  }

  function palaceRoute(roomId: string) {
    const prefix = confirmedRunRoute(roomId);
    const geometry = activeRun && spatialGeometryFor(activeRun.roomKey);
    if (!geometry) throw invalid();
    return { route: `${prefix}/palace`, geometry };
  }

  function storePalace(view: Pick<SpatialPalaceView, 'runRevision' | 'ambience'>, roomId: string) {
    if (!activeRun || activeRun.roomId !== roomId) throw invalid();
    if (view.runRevision >= (activeRun.run.revision ?? 0)) {
      activeRun = { ...activeRun, run: { ...activeRun.run, revision: view.runRevision, ambience: view.ambience } };
    }
  }

  function battleRoute(roomId: string, site: HallSpatialFightSite = 'veilleur-tapis') {
    return `${site === 'himlit' ? hallRunRoute(roomId) : confirmedRunRoute(roomId)}/encounters/${site}`;
  }

  function scopedBattle(view: HallSpatialBattleView, roomId: string, site: HallSpatialFightSite, combatId?: string) {
    if (!activeRun || !view || !Number.isSafeInteger(view.runRevision) || view.runRevision < 0
      || typeof view.combatId !== 'string' || !validGuid(view.combatId) || (view.combat !== null && view.combat?.id !== view.combatId)
      || (combatId && view.combatId !== combatId)) throw invalid();
    const info = runInfoFrom(view.run, activeRun.id, true);
    if (info.roomId !== roomId) throw invalid();
    activeRun = info;
    return { ...view, site };
  }

  function merchantResult(response: HallSpatialMerchantResult, roomId: string, minimumRevision = 0) {
    if (!response || !['Purchased', 'Sold', 'Replayed', 'Pending', 'InsufficientFunds'].includes(response.status)
      || !isHallSpatialMerchantView(response.view, walkableCell, validGuid)
      || response.view.runRevision < minimumRevision
      || (response.status === 'Purchased' && response.view.lastTrade?.action !== 'buy')
      || (response.status === 'Sold' && response.view.lastTrade?.action !== 'sell')
      || (response.status === 'Pending' && response.view.state !== 'pending')) throw invalid();
    if (response.run) {
      const info = runInfoFrom(response.run, activeRun!.id);
      if (info.roomId !== roomId || info.run.revision !== response.view.runRevision) throw invalid();
      activeRun = info;
    } else if (activeRun && response.view.runRevision >= (activeRun.run.revision ?? 0)) {
      activeRun = { ...activeRun, run: { ...activeRun.run, revision: response.view.runRevision } };
    }
    return response;
  }

  async function readBattle(roomId: string, combatId?: string, site: HallSpatialFightSite = 'veilleur-tapis', allowMissing = false) {
    const root = battleRoute(roomId, site);
    try {
      const view = await forOwner(headers => gameEngineApi.getWithHeaders<HallSpatialBattleView>(`${root}/battle`, headers));
      if (combatId && view?.combatId !== combatId && allowMissing) return undefined;
      return scopedBattle(view, roomId, site, combatId);
    } catch (error) {
      if (error instanceof HttpError && error.status === 404 && (!combatId || allowMissing)) return undefined;
      throw error;
    }
  }

  return {
    runInfo: () => activeRun,
    async open() {
      if (runId === undefined) return authenticated(headers => gameEngineApi.postWithHeaders(`${route}/session`, {}, headers));
      const info = await loadRun(runId);
      if (info.run.activeCombatId || info.run.pendingRewardOfferId) throw new Error('Cette traversée est déjà en combat.');
      activeRun = info;
      return authenticated(headers => gameEngineApi.postWithHeaders(`${runRoute(info)}/session`, {}, headers), info.roomId);
    },
    async readRun() {
      if (runId === undefined) throw invalid();
      const info = await loadRun(runId, true);
      activeRun = info;
      return info;
    },
    openRunSession: (roomId: string) => authenticated(
      headers => gameEngineApi.postWithHeaders(`${confirmedRunRoute(roomId)}/session`, {}, headers), roomId,
    ),
    readBattle,
    async startBattle(movement: HallSpatialPreviewView, requestId: string,
      site: HallSpatialFightSite = 'veilleur-tapis', gateRunRevision?: number) {
      const roomId = movement.roomInstanceId;
      const expectedRunRevision = site === 'himlit' ? gateRunRevision : activeRun?.run.revision;
      if (!activeRun || !Number.isSafeInteger(expectedRunRevision)) throw invalid();
      const started = await forOwner(headers => gameEngineApi.postWithHeaders<HallSpatialStartView>(
        `${battleRoute(roomId, site)}/start`, {
          requestId, expectedRunRevision,
          expectedMovementRevision: movement.revision, expectedGeometryRevision: movement.geometryRevision,
        }, headers));
      if (!started?.combatId || !validGuid(started.combatId)) throw invalid();
      const view = await readBattle(roomId, started.combatId, site);
      if (!view) throw invalid();
      return { view, events: started.openingEvents ?? [] };
    },
    async sendTurn(current: HallSpatialBattleView, requestId: string, actingCombatantId: string, action: HallSpatialBattleAction) {
      const roomId = current.run.currentRoom.id;
      const response = await forOwner(headers => gameEngineApi.postWithHeaders<HallSpatialBattleTurn>(
        `${battleRoute(roomId, current.site)}/turns`, {
          requestId, combatId: current.combatId, expectedRunRevision: current.runRevision, actingCombatantId, ...action,
        }, headers));
      if (response?.status !== 'Applied' && response?.status !== 'Replayed') throw invalid();
      return { ...response, view: scopedBattle(response.view, roomId, current.site ?? 'veilleur-tapis', current.combatId) };
    },
    async readReward(view: HallSpatialBattleView) {
      const offer = unwrapRewardOffer(await forOwner(headers => gameEngineApi.getWithHeaders<PendingRewardOfferResponse>(
        `${battleRoute(view.run.currentRoom.id)}/reward`, headers)));
      if (!offer || offer.id !== view.pendingRewardOfferId) throw invalid();
      return offer;
    },
    async selectReward(view: HallSpatialBattleView, choiceId: string, requestId: string) {
      if (!view.pendingRewardOfferId) throw invalid();
      const roomId = view.run.currentRoom.id;
      const response = await forOwner(headers => gameEngineApi.postWithHeaders<HallSpatialRewardSelection>(
        `${battleRoute(roomId)}/reward`, {
          requestId, combatId: view.combatId, offerId: view.pendingRewardOfferId, choiceId,
          expectedRunRevision: view.runRevision,
        }, headers));
      const info = runInfoFrom(response?.run, view.run.id, true);
      if (info.roomId !== roomId || info.run.pendingRewardOfferId
        || response.offerId !== view.pendingRewardOfferId || response.choiceId !== choiceId) throw invalid();
      activeRun = info;
      return response;
    },
    project: (id: string) => authenticated(
      headers => gameEngineApi.getWithHeaders(runId === undefined
        ? `${route}/session/${encodeURIComponent(id)}` : `${confirmedRunRoute(id)}/session`, headers), id,
    ),
    async readEncounter(roomId: string): Promise<HallSpatialEncounterPreview | undefined> {
      // No encounter lookup exists in the standalone demonstrations.
      const root = hallRunRoute(roomId);
      const response = await forOwner(headers => gameEngineApi.getWithHeaders<{
        encounters: readonly HallSpatialEncounterPreview[];
      }>(`${root}/encounters`, headers));
      if (!Array.isArray(response?.encounters)) throw invalid();
      const entry = response.encounters.find(candidate => candidate?.id === 'veilleur-tapis');
      if (!entry) return undefined;
      if (entry.enemyKey !== 'canon.enemy.veilleur-tapis' || typeof entry.displayName !== 'string'
        || !entry.displayName.trim() || !walkableCell(entry.approachCell) || typeof entry.enabled !== 'boolean'
        || !Number.isFinite(entry.range) || entry.range <= 0) throw invalid();
      return entry;
    },
    async readGate(roomId: string): Promise<HallSpatialGateView | undefined> {
      const root = hallRunRoute(roomId);
      try {
        return validateGate(await forOwner(headers => gameEngineApi.getWithHeaders<HallSpatialGateView>(`${root}/gate`, headers)));
      } catch (error) {
        if (error instanceof HttpError && error.status === 404) return undefined;
        throw error;
      }
    },
    async actGate(movement: HallSpatialPreviewView, gate: HallSpatialGateView, action: HallSpatialGateAction, requestId: string) {
      const result = await forOwner(headers => gameEngineApi.postWithHeaders<{
        status: 'Applied' | 'Replayed'; view: HallSpatialGateView;
      }>(`${hallRunRoute(movement.roomInstanceId)}/gate`, {
        requestId, expectedRunRevision: gate.runRevision, expectedMovementRevision: movement.revision,
        expectedGeometryRevision: movement.geometryRevision, action,
      }, headers));
      if (result?.status !== 'Applied' && result?.status !== 'Replayed') throw invalid();
      const next = validateGate(result.view);
      if (activeRun && next.runRevision >= (activeRun.run.revision ?? 0)) {
        activeRun = { ...activeRun, run: { ...activeRun.run, revision: next.runRevision } };
      }
      return next;
    },
    async departHimlit(view: HallSpatialBattleView, requestId: string) {
      if (view.site !== 'himlit' || view.encounterState !== 'ScriptedDefeat') throw invalid();
      const sourceRoomId = view.run.currentRoom.id;
      const receipt = await forOwner(headers => gameEngineApi.postWithHeaders<HallSpatialDeparture>(
        `${battleRoute(sourceRoomId, 'himlit')}/departure`, {
          requestId, duelId: view.combatId, expectedRunRevision: view.runRevision,
        }, headers));
      if ((receipt?.status !== 'Applied' && receipt?.status !== 'Replayed') || receipt.view?.sourceRoomId !== sourceRoomId
        || receipt.view.duelId !== view.combatId || !validGuid(receipt.view.destinationRoomId)) throw invalid();
      return receipt.view;
    },
    async readGroundLoot(roomId: string): Promise<HallSpatialGroundLootView | undefined> {
      const root = battleRoute(roomId);
      try {
        const view = await forOwner(headers =>
          gameEngineApi.getWithHeaders<HallSpatialGroundLootView>(`${root}/ground-loot`, headers));
        if (!isHallSpatialGroundLootView(view, walkableCell, validGuid)) throw invalid();
        return view;
      } catch (error) {
        if (error instanceof HttpError && error.status === 404) return undefined;
        throw error;
      }
    },
    async collectGroundLoot(movement: HallSpatialPreviewView, pile: HallSpatialGroundLootView,
      groundItemId: string, requestId: string, heldItemId?: string) {
      const roomId = movement.roomInstanceId;
      if (!activeRun || !pile.items.some(item => item.id === groundItemId) || !validGuid(requestId)
        || (heldItemId !== undefined && !validGuid(heldItemId))) throw invalid();
      const result = await forOwner(headers => gameEngineApi.postWithHeaders<HallSpatialGroundLootResult>(
        `${battleRoute(roomId)}/ground-loot`, {
          requestId, expectedRunRevision: pile.runRevision, expectedMovementRevision: movement.revision,
          expectedGeometryRevision: movement.geometryRevision, groundItemId, heldItemId,
        }, headers));
      if ((result?.status !== 'Applied' && result?.status !== 'Replayed') ||
        !isHallSpatialGroundLootView(result.view, walkableCell, validGuid)) throw invalid();
      const info = runInfoFrom(result.run, activeRun.id);
      if (info.roomId !== roomId || result.view.runRevision < pile.runRevision
        || result.view.runRevision !== info.run.revision) throw invalid();
      activeRun = info;
      return result.view;
    },
    async readPalace(roomId: string): Promise<SpatialPalaceView | undefined> {
      const { route: path, geometry } = palaceRoute(roomId);
      try {
        const view = validateSpatialPalace(await forOwner(headers =>
          gameEngineApi.getWithHeaders<SpatialPalaceView>(path, headers)), geometry);
        storePalace(view, roomId);
        return view;
      } catch (error) {
        if (error instanceof HttpError && error.status === 404) return undefined;
        throw error;
      }
    },
    async discoverPalace(movement: HallSpatialPreviewView, view: SpatialPalaceView, landmark: SpatialPalaceLandmark, requestId: string) {
      const { route: path, geometry } = palaceRoute(movement.roomInstanceId);
      if (!view.sites.some(site => site.landmark === landmark && !site.discovered)) throw invalid();
      const response = await forOwner(headers => gameEngineApi.postWithHeaders<{
        status: 'Applied' | 'Replayed'; view: SpatialPalaceView;
      }>(`${path}/discoveries`, {
        requestId, expectedRunRevision: view.runRevision, expectedMovementRevision: movement.revision,
        expectedGeometryRevision: movement.geometryRevision, landmark,
      }, headers));
      if (response?.status !== 'Applied' && response?.status !== 'Replayed') throw invalid();
      const resolved = validateSpatialPalace(response.view, geometry);
      if (resolved.runRevision < view.runRevision || !resolved.sites.some(site => site.landmark === landmark && site.discovered)) throw invalid();
      storePalace(resolved, movement.roomInstanceId);
      return resolved;
    },
    async choosePalace(movement: HallSpatialPreviewView, view: SpatialPalaceView, offerId: string, choiceId: string, requestId: string) {
      const { route: path } = palaceRoute(movement.roomInstanceId);
      if (!view.ambience.offers.some(offer => offer.id === offerId && offer.choices.some(choice => choice.id === choiceId))) throw invalid();
      const response = await forOwner(headers => gameEngineApi.postWithHeaders<{
        status: 'Applied' | 'Replayed'; runRevision: number; ambience: PalaceView;
      }>(`${path}/choices`, {
        requestId, expectedRunRevision: view.runRevision, expectedMovementRevision: movement.revision,
        expectedGeometryRevision: movement.geometryRevision, offerId, choiceId,
      }, headers));
      if ((response?.status !== 'Applied' && response?.status !== 'Replayed')
        || !Number.isSafeInteger(response.runRevision) || response.runRevision < view.runRevision) throw invalid();
      const resolved = { ...view, runRevision: response.runRevision, ambience: validatePalaceAmbience(response.ambience) };
      storePalace(resolved, movement.roomInstanceId);
      return resolved;
    },
    async readCaches(roomId: string): Promise<HallSpatialCachesView | undefined> {
      const root = hallRunRoute(roomId);
      try {
        return validateCaches(await forOwner(headers =>
          gameEngineApi.getWithHeaders<HallSpatialCachesView>(`${root}/hall-caches`, headers)));
      } catch (error) {
        if (error instanceof HttpError && error.status === 404) return undefined;
        throw error;
      }
    },
    async collectCache(movement: HallSpatialPreviewView, caches: HallSpatialCachesView, anchorId: string, requestId: string) {
      const root = hallRunRoute(movement.roomInstanceId);
      if (!caches.caches.some(cache => cache.anchorId === anchorId && cache.state === 'Available')) throw invalid();
      const response = await forOwner(headers => gameEngineApi.postWithHeaders<{
        status: 'Applied' | 'Replayed'; view: HallSpatialCachesView;
      }>(`${root}/hall-caches/${encodeURIComponent(anchorId)}/collect`, {
        requestId, expectedRunRevision: caches.runRevision, expectedMovementRevision: movement.revision,
        expectedGeometryRevision: movement.geometryRevision,
      }, headers));
      if (response?.status !== 'Applied' && response?.status !== 'Replayed') throw invalid();
      const view = validateCaches(response.view);
      if (view.runRevision < caches.runRevision || !view.caches.some(cache => cache.anchorId === anchorId && cache.state === 'Collected')) throw invalid();
      if (activeRun && view.runRevision >= (activeRun.run.revision ?? 0)) {
        activeRun = { ...activeRun, run: { ...activeRun.run, revision: view.runRevision } };
      }
      return { status: response.status, view };
    },
    async readTray(roomId: string): Promise<HallSpatialTrayView | undefined> {
      const root = hallRunRoute(roomId);
      try {
        return validateTray(await forOwner(headers =>
          gameEngineApi.getWithHeaders<HallSpatialTrayView>(`${root}/encounters/plateau-fele`, headers)));
      } catch (error) {
        if (error instanceof HttpError && error.status === 404) return undefined;
        throw error;
      }
    },
    async chooseTray(movement: HallSpatialPreviewView, tray: HallSpatialTrayView, choiceId: HallSpatialTrayChoice, requestId: string) {
      const root = hallRunRoute(movement.roomInstanceId);
      const response = await forOwner(headers => gameEngineApi.postWithHeaders<{
        status: 'Applied' | 'Replayed'; view: HallSpatialTrayView;
      }>(`${root}/encounters/plateau-fele`, {
        requestId, expectedRunRevision: tray.runRevision, expectedMovementRevision: movement.revision,
        expectedGeometryRevision: movement.geometryRevision, choiceId,
      }, headers));
      if (response?.status !== 'Applied' && response?.status !== 'Replayed') throw invalid();
      const resolved = validateTray(response.view);
      if (resolved.state !== 'Resolved' || resolved.result?.choiceId !== choiceId || resolved.runRevision < tray.runRevision) throw invalid();
      if (activeRun && resolved.runRevision >= (activeRun.run.revision ?? 0)) {
        activeRun = { ...activeRun, run: { ...activeRun.run, revision: resolved.runRevision } };
      }
      return { status: response.status, view: resolved };
    },
    async readMerchant(roomId: string): Promise<HallSpatialMerchantView | undefined> {
      const root = hallRunRoute(roomId);
      try {
        const view = await forOwner(headers => gameEngineApi.getWithHeaders<HallSpatialMerchantView>(`${root}/merchant`, headers));
        if (!isHallSpatialMerchantView(view, walkableCell, validGuid)) throw invalid();
        return view;
      } catch (error) {
        if (error instanceof HttpError && error.status === 404) return undefined;
        throw error;
      }
    },
    async sendMerchantOrder(roomId: string, order: HallSpatialMerchantOrder) {
      if (!validGuid(order.requestId) || (order.action === 'sell' ? !order.itemId || !validGuid(order.itemId) : order.itemId !== undefined)) throw invalid();
      const root = hallRunRoute(roomId);
      return merchantResult(await forOwner(headers => gameEngineApi.postWithHeaders<HallSpatialMerchantResult>(
        `${root}/merchant`, order, headers)), roomId, order.expectedRunRevision);
    },
    async recoverMerchant(roomId: string, view: HallSpatialMerchantView) {
      if (view.state !== 'pending' || !view.pendingAttemptId || !validGuid(view.pendingAttemptId)) throw invalid();
      const root = hallRunRoute(roomId);
      return merchantResult(await forOwner(headers => gameEngineApi.postWithHeaders<HallSpatialMerchantResult>(
        `${root}/merchant/recover`, { attemptId: view.pendingAttemptId }, headers)), roomId, view.runRevision);
    },
    async readRest(roomId: string): Promise<HallSpatialRestSite | undefined> {
      const root = hallRunRoute(roomId);
      try {
        return validateRest(await forOwner(headers =>
          gameEngineApi.getWithHeaders<HallSpatialRestSite>(`${root}/rest`, headers)));
      } catch (error) {
        if (error instanceof HttpError && error.status === 404) return undefined;
        throw error;
      }
    },
    async rest(movement: HallSpatialPreviewView, site: HallSpatialRestSite, requestId: string) {
      const root = hallRunRoute(movement.roomInstanceId);
      const response = await forOwner(headers => gameEngineApi.postWithHeaders<HallSpatialRestResult>(
        `${root}/rest`, {
          requestId, expectedRunRevision: site.runRevision, expectedMovementRevision: movement.revision,
          expectedGeometryRevision: movement.geometryRevision,
        }, headers));
      if (!response || (response.status !== 'Rested' && response.status !== 'Replayed')) throw invalid();
      const resolved = validateRest(response.site);
      const info = runInfoFrom(response.run, activeRun!.id);
      if (!resolved.used || resolved.runRevision !== info.run.revision || info.roomId !== movement.roomInstanceId) throw invalid();
      activeRun = info;
      return response;
    },
    command: (view: HallSpatialPreviewView, requestId: string, intent: HallSpatialIntent) => authenticated(
      headers => gameEngineApi.postWithHeaders(runId === undefined
        ? `${route}/commands` : `${confirmedRunRoute(view.roomInstanceId)}/commands`, {
        requestId,
        roomInstanceId: view.roomInstanceId,
        expectedRevision: view.revision,
        expectedGeometryRevision: view.geometryRevision,
        target: intent.target ?? null,
        ...(intent.target && intent.sprint ? { sprint: true } : {}),
        stopMovementId: intent.stopMovementId ?? null,
      }, headers),
      view.roomInstanceId,
    ),
    interact: (view: HallSpatialPreviewView, requestId: string, action: HallBroochAction) => {
      if (runId !== undefined || view.interactionRevision === undefined) throw new Error('Cet aperçu ne gère pas cette interaction.');
      return authenticated(headers => gameEngineApi.postWithHeaders(
        `${route}/session/${encodeURIComponent(view.roomInstanceId)}/interactions`,
        {
          requestId,
          roomInstanceId: view.roomInstanceId,
          expectedRevision: view.revision,
          expectedGeometryRevision: view.geometryRevision,
          expectedInteractionRevision: view.interactionRevision,
          action,
        },
        headers,
      ), view.roomInstanceId);
    },
  };
}
