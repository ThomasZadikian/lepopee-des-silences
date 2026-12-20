import { beforeEach, describe, expect, it, vi } from 'vitest';
import { HttpError } from '../../../shared/api/httpClient';
import type { RunDto, RunPartyMemberDto } from '../../runs/types/runTypes';
import {
  createHallSpatialPreviewApi, hallSpatialPlayback,
  type HallSpatialBattleView, type HallSpatialCell, type HallSpatialPreviewView, type HallSpatialRestSite,
} from './hallSpatialPreviewApi';
import { hallSpatialGeometry } from './spatialRoomProfile';

const transport = vi.hoisted(() => ({ get: vi.fn(), post: vi.fn(), restore: vi.fn(), current: vi.fn(), refresh: vi.fn() }));
vi.mock('../../../shared/api/gameEngineApi', () => ({
  gameEngineApi: { getWithHeaders: transport.get, postWithHeaders: transport.post },
}));
vi.mock('../../../shared/api/playerApi', () => ({ playerApi: { refreshSession: transport.refresh } }));
vi.mock('../../account/authSession', () => ({
  restoreAuthenticatedSession: transport.restore, getAuthenticatedSession: transport.current,
}));

const runId = 'c0476796-8d48-4aeb-82f5-ba45daab2fef';
const hall = '103ec730-d39c-4486-a3b6-a12bd198e596';
const palier = 'e6794574-cd80-43ba-9cee-510ac1da02cb';
const duel = 'f09b2bf6-48d8-4fe8-9067-59bc7ee57dcf';
const orderId = '59ee6314-25da-4a23-97ad-ee9da419086d';
const root = (room = hall) => `/api/v2/runs/${runId}/rooms/${room}/spatial`;
const session = { accountId: 'player-a', sessionId: 'session-a', accessToken: 'token-a' };
const auth = { Authorization: 'Bearer token-a' };
const standing = {
  id: 'hero-thomas', definitionKey: 'character.thomas', displayName: 'Thomas',
  isDefeated: false, currentVitality: 25, maxVitality: 50, mana: 17,
} as RunPartyMemberDto;

function save(roomId = hall, revision = 12, members = [standing]): RunDto {
  return {
    id: runId, revision, status: 'Active', mode: 'Normal', explorationMode: 'spatial',
    currentRoom: {
      id: roomId, state: 'Active', catalogRoomKey: roomId === hall ? 'room.halldentree' : 'room.palier',
      catalogName: roomId === hall ? 'Le Hall' : 'Le Palier',
    },
    party: { members }, activeCombatId: null, pendingRewardOfferId: null,
  } as RunDto;
}

const atHall: HallSpatialPreviewView = {
  roomInstanceId: hall, layoutKey: 'hall.spatial.1', geometryRevision: 1, revision: 3,
  lastReachedCell: { column: 48, row: 75 }, column: 48, row: 75, hasArrived: true,
  serverNowUtc: '2026-12-19T15:00:00.100Z', walk: null,
};
const atPalier: HallSpatialPreviewView = {
  ...atHall, roomInstanceId: palier, layoutKey: 'palier.spatial.1', revision: 0,
  lastReachedCell: { column: 48, row: 72 }, row: 72,
};
const fixtureCamp: HallSpatialRestSite = {
  siteId: 'feu-du-hall', approachCell: { column: 21, row: 44 },
  range: 1.25, recoveryPercent: 25, used: false, runRevision: 12,
};
const scriptedDefeat: HallSpatialBattleView = {
  site: 'himlit', combatId: duel, runRevision: 12, encounterState: 'ScriptedDefeat',
  run: save(), combat: null, pendingRewardOfferId: null,
};
const receipt = { sourceRoomId: hall, destinationRoomId: palier, duelId: duel, appliedRunRevision: 13 };

beforeEach(() => {
  vi.resetAllMocks();
  transport.restore.mockResolvedValue(session);
  transport.current.mockReturnValue(session);
});

async function connected(room = hall) {
  const api = createHallSpatialPreviewApi(runId);
  transport.get.mockResolvedValueOnce({ run: save(room) });
  await api.readRun();
  return api;
}

describe('Hall to Palier spatial protocol', () => {
  it.each(['Applied', 'Replayed'] as const)('uses the authoritative room rather than the %s departure receipt alone', async (status) => {
    const api = await connected();
    transport.post.mockResolvedValueOnce({ status, view: receipt });
    await expect(api.departHimlit(scriptedDefeat, orderId)).resolves.toEqual(receipt);
    expect(transport.post).toHaveBeenLastCalledWith(`${root()}/encounters/himlit/departure`, {
      requestId: orderId, duelId: duel, expectedRunRevision: 12,
    }, auth);
    expect(api.runInfo()?.roomId).toBe(hall);

    transport.get.mockResolvedValueOnce({ run: save(palier, 13) });
    await expect(api.readRun()).resolves.toMatchObject({ roomId: palier, roomKey: 'room.palier' });
    await expect(api.command(atHall, orderId, { target: { column: 48, row: 74 } })).rejects.toThrow('pièce active');
    await expect(api.readRest(palier)).rejects.toThrow('réservée au Hall');
    expect(transport.post).toHaveBeenCalledTimes(1);

    transport.post.mockResolvedValueOnce(atPalier);
    await expect(api.openRunSession(palier)).resolves.toEqual(atPalier);
    expect(transport.post).toHaveBeenLastCalledWith(`${root(palier)}/session`, {}, auth);
  });

  it.each([
    { ...scriptedDefeat, site: 'veilleur-tapis' as const },
    { ...scriptedDefeat, encounterState: 'Active' },
  ])('never asks to cross before the Hall duel is ready ($site, $encounterState)', async (view) => {
    const api = await connected();
    await expect(api.departHimlit(view, orderId)).rejects.toThrow();
    expect(transport.post).not.toHaveBeenCalled();
  });

  it.each([
    ['no acknowledgement', { status: 'Pending', view: receipt }],
    ['wrong room', { status: 'Applied', view: { ...receipt, sourceRoomId: palier } }],
    ['wrong duel', { status: 'Applied', view: { ...receipt, duelId: orderId } }],
    ['missing destination', { status: 'Applied', view: { ...receipt, destinationRoomId: '' } }],
  ])('does not adopt a cross-room departure receipt with %s or replay the mutation', async (_, result) => {
    const api = await connected();
    transport.post.mockResolvedValueOnce(result);
    await expect(api.departHimlit(scriptedDefeat, orderId)).rejects.toThrow();
    expect(api.runInfo()?.roomId).toBe(hall);
    expect(transport.get).toHaveBeenCalledTimes(1);
    expect(transport.post).toHaveBeenCalledTimes(1);
  });

  it('discards an in-flight save when the session changes, even for the same account', async () => {
    const api = await connected();
    let finish!: (value: { run: RunDto }) => void;
    transport.get.mockReturnValueOnce(new Promise(resolve => { finish = resolve; }));
    const refresh = api.readRun();
    await vi.waitFor(() => expect(transport.get).toHaveBeenCalledTimes(2));
    transport.current.mockReturnValue({ ...session, sessionId: 'session-new' });
    finish({ run: save(palier, 13) });
    await expect(refresh).rejects.toThrow('session du Hall a changé');
    expect(api.runInfo()?.roomId).toBe(hall);
    expect(transport.post).not.toHaveBeenCalled();
  });

  it('does not start free exploration on a historical save or when no hero can move', async () => {
    const old = createHallSpatialPreviewApi(runId);
    transport.get.mockResolvedValueOnce({ run: { ...save(), explorationMode: 'legacyNode' } });
    await expect(old.open()).rejects.toThrow('traversée n’est pas disponible');
    const defeated = createHallSpatialPreviewApi(runId);
    transport.get.mockResolvedValueOnce({ run: save(hall, 12, [{ ...standing, isDefeated: true, currentVitality: 0 }]) });
    await expect(defeated.open()).rejects.toThrow('Aucun membre du groupe ne peut avancer');
    expect(transport.post).not.toHaveBeenCalled();
  });
});

describe('resuming a server-authored route', () => {
  const path = [{ column: 48, row: 75 }, { column: 49, row: 75 }, { column: 50, row: 75 }];
  function walking(cells: HallSpatialCell[], lastReachedCell = cells[0]!): HallSpatialPreviewView {
    return { ...atHall, hasArrived: false, lastReachedCell,
      walk: { movementId: orderId, startedAtUtc: '2026-12-19T15:00:00.000Z', path: cells } };
  }

  it('uses the server clock and the walk stored in the save, without posting a movement command', async () => {
    const api = await connected();
    const saved = walking(path);
    transport.get.mockResolvedValueOnce(saved);
    const playback = hallSpatialPlayback(await api.project(hall));
    expect(playback.path).toHaveLength(3);
    expect(playback.path[1]!.x - playback.path[0]!.x).toBeCloseTo(hallSpatialGeometry.cellSize);
    expect(playback.elapsedSeconds).toBeCloseTo(0.1);
    expect(transport.get).toHaveBeenLastCalledWith(`${root()}/session`, auth);
    expect(transport.post).not.toHaveBeenCalled();
  });

  const step = (a: HallSpatialCell, b: HallSpatialCell) => ({ column: a.column + b.column, row: a.row + b.row });
  function obstructedCorner() {
    const { rows, width, height } = hallSpatialGeometry;
    for (let row = 1; row < height - 1; row++) for (let column = 1; column < width - 1; column++) {
      if (rows[row]![column] !== '.') continue;
      for (const [x, z] of [[-1,-1], [-1,1], [1,-1], [1,1]] as const) {
        if (rows[row + z]![column + x] === '.' && (rows[row]![column + x] !== '.' || rows[row + z]![column] !== '.'))
          return [{ column, row }, step({ column, row }, { column: x, row: z })];
      }
    }
    throw new Error('No walkable diagonal around a furniture corner in the Hall');
  }

  it.each([
    ['a skipped tile', walking([path[0]!, path[2]!])],
    ['a diagonal through an obstacle corner', walking(obstructedCorner())],
    ['a last reached cell not on the route', walking(path, { column: 48, row: 74 })],
    ['a remote room’s coordinates', { ...walking(path), roomInstanceId: palier }],
  ])('rejects a resumed path with %s before it reaches the renderer', async (_, bad) => {
    const api = await connected();
    transport.get.mockResolvedValueOnce(bad);
    await expect(api.project(hall)).rejects.toThrow('géométrie de cette salle');
    expect(api.runInfo()?.roomId).toBe(hall);
    expect(transport.post).not.toHaveBeenCalled();
  });
});

describe('authoritative rest receipt', () => {
  const recovered = { ...standing, currentVitality: 37, mana: 17 };
  const cured = save(hall, 13, [recovered]);
  const spent = { ...fixtureCamp, used: true, runRevision: 13 };

  it('distinguishes no camp from an unavailable server instead of inventing a camp', async () => {
    const api = await connected();
    transport.get.mockRejectedValueOnce(new HttpError('', 404, null));
    await expect(api.readRest(hall)).resolves.toBeUndefined();
    transport.get.mockRejectedValueOnce(new HttpError('', 503, null));
    await expect(api.readRest(hall)).rejects.toMatchObject({ status: 503 });
    expect(transport.post).not.toHaveBeenCalled();
  });

  it('adopts a durable replay only when its camp, revision and party agree', async () => {
    const api = await connected();
    transport.get.mockResolvedValueOnce(fixtureCamp);
    const camp = await api.readRest(hall);
    transport.post.mockResolvedValueOnce({ status: 'Replayed', site: spent, run: cured });
    await expect(api.rest(atHall, camp!, orderId)).resolves.toMatchObject({ status: 'Replayed', site: { used: true } });
    expect(api.runInfo()?.party[0]).toMatchObject({ currentVitality: 37, mana: 17 });
    expect(api.runInfo()?.run.revision).toBe(13);
    expect(transport.post).toHaveBeenCalledExactlyOnceWith(`${root()}/rest`, {
      requestId: orderId, expectedRunRevision: 12, expectedMovementRevision: 3, expectedGeometryRevision: 1,
    }, auth);
  });

  it.each([
    ['still-burning camp', { status: 'Rested', site: { ...spent, used: false }, run: cured }],
    ['run revision that differs from the camp', { status: 'Rested', site: { ...spent, runRevision: 14 }, run: cured }],
    ['healing from another room', { status: 'Rested', site: spent, run: save(palier, 13, [recovered]) }],
  ])('does not apply healing from a receipt with %s', async (_, response) => {
    const api = await connected();
    transport.post.mockResolvedValueOnce(response);
    await expect(api.rest(atHall, fixtureCamp, orderId)).rejects.toThrow();
    expect(api.runInfo()?.party[0]?.currentVitality).toBe(25);
    expect(api.runInfo()?.run.revision).toBe(12);
    expect(transport.post).toHaveBeenCalledTimes(1);
  });
});
