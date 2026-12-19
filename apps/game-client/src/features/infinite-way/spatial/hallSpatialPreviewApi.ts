import hallProfile from '../../../assets/hall-diorama/hall.spatial.1.json';
import { gameEngineApi } from '../../../shared/api/gameEngineApi';
import { playerApi } from '../../../shared/api/playerApi';
import { getAuthenticatedSession, restoreAuthenticatedSession } from '../../account/authSession';
import type { HallSpatialPoint } from './hallSpatialNavigation';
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

export type HallSpatialIntent =
  | { target: HallSpatialCell; stopMovementId?: never }
  | { target?: never; stopMovementId: string };

const route = '/api/v2/hall-spatial-preview';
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
export function createHallSpatialPreviewApi() {
  let owner: { accountId: string; sessionId: string } | undefined;

  function sameOwner(current: { accountId: string; sessionId: string } | null) {
    return !!current && current.accountId === owner?.accountId && current.sessionId === owner?.sessionId;
  }
  async function authenticated(request: (headers: HeadersInit) => Promise<HallSpatialPreviewView>, id?: string) {
    const session = await restoreAuthenticatedSession(playerApi.refreshSession);
    if (!session) throw new Error('Connecte-toi au jeu pour reprendre le Hall connecté.');
    owner ??= { accountId: session.accountId, sessionId: session.sessionId };
    if (!sameOwner(session) || !sameOwner(getAuthenticatedSession())) {
      throw new Error('Le compte a changé. Recharge cet aperçu avant de continuer.');
    }
    const view = await request({ Authorization: `Bearer ${session.accessToken}` });
    if (!sameOwner(getAuthenticatedSession())) throw new Error('La session du Hall a changé. Recharge cet aperçu.');
    return readProjection(view, id);
  }

  return {
    open: () => authenticated(headers => gameEngineApi.postWithHeaders(`${route}/session`, {}, headers)),
    project: (id: string) => authenticated(
      headers => gameEngineApi.getWithHeaders(`${route}/session/${encodeURIComponent(id)}`, headers), id,
    ),
    command: (view: HallSpatialPreviewView, requestId: string, intent: HallSpatialIntent) => authenticated(
      headers => gameEngineApi.postWithHeaders(`${route}/commands`, {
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
      if (view.interactionRevision === undefined) throw new Error('Cet aperçu ne gère pas cette interaction.');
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
