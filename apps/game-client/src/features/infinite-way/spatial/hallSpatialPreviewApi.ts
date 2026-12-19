import hallProfile from '../../../assets/hall-diorama/hall.spatial.1.json';
import { gameEngineApi } from '../../../shared/api/gameEngineApi';
import { playerApi } from '../../../shared/api/playerApi';
import { getAuthenticatedSession, restoreAuthenticatedSession } from '../../account/authSession';
import type { HallSpatialPoint } from './hallSpatialNavigation';
import { HALL_ROOM_KEY } from '../hallDecor';
import { unwrapRunResponse, type RunPartyMemberDto, type RunResponse } from '../../runs/types/runTypes';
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
  broochStage?: HallBroochStage;
  interactionRevision?: number;
  serverNowUtc: string;
  walk: Readonly<{ movementId: string; startedAtUtc: string; path: readonly HallSpatialCell[] }> | null;
}>;

export type HallSpatialRunInfo = Readonly<{
  id: string;
  roomId: string;
  roomName: string | null;
  party: readonly RunPartyMemberDto[];
  lit: boolean;
}>;

export type HallSpatialEncounterPreview = Readonly<{
  id: 'veilleur-tapis';
  enemyKey: 'canon.enemy.veilleur-tapis';
  displayName: string;
  approachCell: HallSpatialCell;
  range: number;
  enabled: false;
}>;

export type HallSpatialIntent =
  | { target: HallSpatialCell; stopMovementId?: never }
  | { target?: never; stopMovementId: string };

const route = '/api/v2/hall-spatial-preview';
const validGuid = (id: string) => /^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i.test(id)
  && id !== '00000000-0000-0000-0000-000000000000';
const invalid = () => new Error('La géométrie du Hall ne correspond pas à celle du serveur.');
const [originX, originZ] = hallProfile.origin as [number, number];
const { cellSize, width, height } = hallProfile;

export function pointForHallSpatialCell({ column, row }: HallSpatialCell): HallSpatialPoint {
  return { x: originX + (column + .5) * cellSize, z: originZ + (row + .5) * cellSize };
}

function walkableCell(cell: HallSpatialCell | null | undefined): cell is HallSpatialCell {
  return !!cell && Number.isInteger(cell.column) && Number.isInteger(cell.row)
    && cell.column >= 0 && cell.column < width && cell.row >= 0 && cell.row < height
    && hallProfile.rows[cell.row]?.[cell.column] === '.';
}

export function targetHallSpatialCell({ x, z }: HallSpatialPoint): HallSpatialCell | null {
  const cell = { column: Math.floor((x - originX) / cellSize), row: Math.floor((z - originZ) / cellSize) };
  return walkableCell(cell) ? cell : null;
}

function readProjection(view: HallSpatialPreviewView, roomInstanceId?: string): HallSpatialPreviewView {
  if (!view || typeof view.roomInstanceId !== 'string' || !view.roomInstanceId
    || (roomInstanceId !== undefined && view.roomInstanceId !== roomInstanceId)
    || view.layoutKey !== hallProfile.key || view.geometryRevision !== hallProfile.geometryRevision
    || !Number.isSafeInteger(view.revision) || view.revision < 0 || !walkableCell(view.lastReachedCell)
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
    || !Array.isArray(walk.path) || !walk.path.length || walk.path.length > width * height) throw invalid();
  let includesLastReached = false;
  let previous: HallSpatialCell | undefined;
  for (const cell of walk.path) {
    if (!walkableCell(cell)) throw invalid();
    if (previous) {
      const dx = Math.abs(cell.column - previous.column);
      const dz = Math.abs(cell.row - previous.row);
      if (Math.max(dx, dz) !== 1 || (dx && dz && (
        !walkableCell({ column: cell.column, row: previous.row })
        || !walkableCell({ column: previous.column, row: cell.row })
      ))) throw invalid();
    }
    if (cell.column === view.lastReachedCell.column && cell.row === view.lastReachedCell.row) includesLastReached = true;
    previous = cell;
  }
  if (!includesLastReached) throw invalid();
  return view;
}

export function hallSpatialPlayback(view: HallSpatialPreviewView) {
  const path = view.walk?.path.map(pointForHallSpatialCell) ?? [pointForHallSpatialCell(view.lastReachedCell)];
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
    return readProjection(await forOwner(request), id);
  }

  function runRoute(scope: HallSpatialRunInfo) {
    return `/api/v2/runs/${encodeURIComponent(scope.id)}/rooms/${encodeURIComponent(scope.roomId)}/spatial`;
  }

  function confirmedRunRoute(roomId: string) {
    if (!activeRun || activeRun.roomId !== roomId) throw new Error('La pièce active de cette traversée a changé.');
    return runRoute(activeRun);
  }

  async function loadRun(id: string): Promise<HallSpatialRunInfo> {
    if (!validGuid(id)) throw new Error('Identifiant de traversée invalide.');
    const result = await forOwner(headers => gameEngineApi.getWithHeaders<RunResponse>(
      `/api/v2/runs/${encodeURIComponent(id)}`, headers,
    ));
    const run = unwrapRunResponse(result);
    const room = run.currentRoom;
    if (typeof run.id !== 'string' || run.id.toLowerCase() !== id.toLowerCase()
      || run.explorationMode !== 'spatial' || run.mode !== 'Normal' || run.status !== 'Active'
      || run.activeCombatId || run.pendingRewardOfferId || !room
      || room.catalogRoomKey !== HALL_ROOM_KEY || room.state !== 'Active'
      || typeof room.id !== 'string' || !validGuid(room.id)) {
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
    // isActive identifies the lead character in RunPartySnapshot, not the
    // presence of other heroes. Keep the four-hero order sent by the server.
    const party = members.filter(member => !member.isDefeated && member.currentVitality > 0);
    if (!party.length) throw new Error('Aucun membre du groupe ne peut avancer dans cette traversée.');
    return { id: run.id, roomId: room.id, roomName: room.catalogName ?? null, party, lit: !room.hallSconcesExtinguished };
  }

  return {
    runInfo: () => activeRun,
    async open() {
      if (runId === undefined) return authenticated(headers => gameEngineApi.postWithHeaders(`${route}/session`, {}, headers));
      const info = await loadRun(runId);
      const view = await authenticated(
        headers => gameEngineApi.postWithHeaders(`${runRoute(info)}/session`, {}, headers), info.roomId,
      );
      activeRun = info;
      return view;
    },
    project: (id: string) => authenticated(
      headers => gameEngineApi.getWithHeaders(runId === undefined
        ? `${route}/session/${encodeURIComponent(id)}` : `${confirmedRunRoute(id)}/session`, headers), id,
    ),
    async readEncounter(roomId: string): Promise<HallSpatialEncounterPreview | undefined> {
      // No encounter lookup exists in the standalone demonstrations.
      const root = confirmedRunRoute(roomId);
      const response = await forOwner(headers => gameEngineApi.getWithHeaders<{
        encounters: readonly HallSpatialEncounterPreview[];
      }>(`${root}/encounters`, headers));
      if (!Array.isArray(response?.encounters)) throw invalid();
      const entry = response.encounters.find(candidate => candidate?.id === 'veilleur-tapis');
      if (!entry) return undefined;
      if (entry.enemyKey !== 'canon.enemy.veilleur-tapis' || typeof entry.displayName !== 'string'
        || !entry.displayName.trim() || !walkableCell(entry.approachCell) || entry.enabled !== false
        || !Number.isFinite(entry.range) || entry.range <= 0) throw invalid();
      return entry;
    },
    command: (view: HallSpatialPreviewView, requestId: string, intent: HallSpatialIntent) => authenticated(
      headers => gameEngineApi.postWithHeaders(runId === undefined
        ? `${route}/commands` : `${confirmedRunRoute(view.roomInstanceId)}/commands`, {
        requestId,
        roomInstanceId: view.roomInstanceId,
        expectedRevision: view.revision,
        expectedGeometryRevision: view.geometryRevision,
        target: intent.target ?? null,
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
