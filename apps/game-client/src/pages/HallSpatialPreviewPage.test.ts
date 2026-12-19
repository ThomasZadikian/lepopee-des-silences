// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { HallSpatialPoint } from '../features/infinite-way/spatial/hallSpatialNavigation';
import type { HallSpatialPose } from '../features/infinite-way/spatial/hallSpatialParty';
import {
  createHallSpatialPreviewApi, hallSpatialPlayback, targetHallSpatialCell,
  type HallSpatialPreviewView,
} from '../features/infinite-way/spatial/hallSpatialPreviewApi';
import { HttpError } from '../shared/api/httpClient';
import HallSpatialPreviewPage from './HallSpatialPreviewPage.vue';

type Scene = {
  onGround: (point: HallSpatialPoint) => void;
  frame: (dt: number, motion: boolean) => readonly HallSpatialPose[];
};
const mocks = vi.hoisted(() => ({
  post: vi.fn(),
  get: vi.fn(),
  restore: vi.fn(),
  current: vi.fn(),
  refresh: vi.fn(),
  scene: null as Scene | null,
  motion: false,
}));
vi.mock('../shared/api/gameEngineApi', () => ({ gameEngineApi: { getWithHeaders: mocks.get, postWithHeaders: mocks.post } }));
vi.mock('../shared/api/playerApi', () => ({ playerApi: { refreshSession: mocks.refresh } }));
vi.mock('../features/account/authSession', () => ({
  restoreAuthenticatedSession: mocks.restore,
  getAuthenticatedSession: mocks.current,
}));
vi.mock('../features/infinite-way/hallDioramaBoard', () => ({
  createHallDioramaBoard: (...args: unknown[]) => {
    mocks.scene = args[11] as Scene;
    (args[8] as () => void)();
    return { update: vi.fn(), redraw: vi.fn(), dispose: vi.fn(), turn: vi.fn(), preset: vi.fn() };
  },
}));

const session = { accountId: 'player-a', sessionId: 'session-a', accessToken: 'token-a' };
const base: HallSpatialPreviewView = {
  roomInstanceId: 'hall-instance',
  layoutKey: 'hall.spatial.1',
  geometryRevision: 1,
  revision: 1,
  lastReachedCell: { column: 48, row: 75 },
  column: 48,
  row: 75,
  hasArrived: true,
  serverNowUtc: '2026-12-19T15:00:00.000Z',
  walk: null,
};
const moving: HallSpatialPreviewView = {
  ...base, revision: 2, hasArrived: false, column: 49.2,
  lastReachedCell: { column: 49, row: 75 }, serverNowUtc: '2026-12-19T15:00:00.100Z',
  walk: {
    movementId: 'accepted-walk', startedAtUtc: base.serverNowUtc,
    path: [48, 49, 50, 51].map(column => ({ column, row: 75 })),
  },
};
const status = (view: ReturnType<typeof mount>) => view.get('.spatial-status');

beforeEach(() => {
  vi.resetAllMocks();
  mocks.scene = null;
  mocks.motion = false;
  mocks.restore.mockResolvedValue(session);
  mocks.current.mockReturnValue(session);
  mocks.post.mockResolvedValue(base);
  vi.stubGlobal('matchMedia', vi.fn(() => ({
    matches: mocks.motion, addEventListener: vi.fn(), removeEventListener: vi.fn(),
  })));
  window.history.replaceState({}, '', '/prototype/hall-libre?serveur=1');
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.useRealTimers();
  window.history.replaceState({}, '', '/');
});

describe('Hall spatial pilot', () => {
  it('resumes the existing server movement from elapsed server time without issuing a new command', async () => {
    mocks.post.mockResolvedValue(moving);
    const page = mount(HallSpatialPreviewPage);
    try {
      await flushPromises();
      expect(mocks.restore).toHaveBeenCalledWith(mocks.refresh);
      expect(mocks.post).toHaveBeenCalledExactlyOnceWith('/api/v2/hall-spatial-preview/session', {}, { Authorization: 'Bearer token-a' });
      expect(status(page).attributes('data-server-room')).toBe('hall-instance');
      expect(status(page).attributes('data-walking')).toBe('true');
      expect(status(page).text()).toContain('Trajet repris depuis le serveur');
      const [leader] = mocks.scene!.frame(0, true);
      expect(leader!.x).toBeCloseTo(.425);
      expect(leader!.z).toBeCloseTo(8.875);
    } finally { page.unmount(); }
  });

  it('sends one quantized movement at a time and stops the server movement by ID', async () => {
    const page = mount(HallSpatialPreviewPage);
    try {
      await flushPromises();
      let accept: (view: HallSpatialPreviewView) => void = () => undefined;
      mocks.post.mockReturnValueOnce(new Promise<HallSpatialPreviewView>(resolve => { accept = resolve; }));
      mocks.scene!.onGround({ x: .875, z: 8.875 });
      mocks.scene!.onGround({ x: 1.125, z: 8.875 });
      await flushPromises();
      expect(mocks.post).toHaveBeenCalledTimes(2);
      expect(mocks.post).toHaveBeenLastCalledWith('/api/v2/hall-spatial-preview/commands', {
        roomInstanceId: 'hall-instance', requestId: expect.any(String), expectedRevision: 1,
        expectedGeometryRevision: 1, target: { column: 51, row: 75 }, stopMovementId: null,
      }, { Authorization: 'Bearer token-a' });
      accept(moving);
      await flushPromises();

      const stopped = { ...base, revision: 3, column: 49, lastReachedCell: { column: 49, row: 75 } };
      mocks.post.mockResolvedValueOnce(stopped);
      await page.findAll('button').find(button => button.text() === 'Arrêter')!.trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith('/api/v2/hall-spatial-preview/commands', {
        roomInstanceId: 'hall-instance', requestId: expect.any(String), expectedRevision: 2,
        expectedGeometryRevision: 1, target: null, stopMovementId: 'accepted-walk',
      }, { Authorization: 'Bearer token-a' });
      expect(status(page).text()).toContain('Arrêt confirmé');
      expect(status(page).attributes('data-x')).toBe('0.375');
    } finally { page.unmount(); }
  });

  it('reconciles an ambiguous mutation with a single GET, never a repeated mutation', async () => {
    const page = mount(HallSpatialPreviewPage);
    try {
      await flushPromises();
      mocks.post.mockRejectedValueOnce(new TypeError('Service unavailable after sending'));
      mocks.get.mockResolvedValueOnce(moving);
      mocks.scene!.onGround({ x: .875, z: 8.875 });
      await flushPromises();
      expect(mocks.get).toHaveBeenCalledExactlyOnceWith('/api/v2/hall-spatial-preview/session/hall-instance', { Authorization: 'Bearer token-a' });
      expect(mocks.post).toHaveBeenCalledTimes(2);
      expect(status(page).text()).toContain('Aucun ordre n’a été relancé');
      expect(status(page).attributes('data-server-revision')).toBe('2');
    } finally { page.unmount(); }
  });

  it('does not silently leave connected mode when the preview endpoint is disabled', async () => {
    mocks.post.mockRejectedValueOnce(new HttpError('', 404, null));
    const page = mount(HallSpatialPreviewPage);
    try {
      await flushPromises();
      const checkpoint = page.get('[data-spatial-anchor="merchant"]');
      expect(checkpoint.attributes('disabled')).toBeDefined();
      expect(status(page).text()).toContain('pilote connecté n’est pas activé');
      await checkpoint.trigger('click');
      expect(mocks.post).toHaveBeenCalledTimes(1);
      expect(status(page).attributes('data-walking')).toBe('false');
    } finally { page.unmount(); }
  });

  it('keeps the original local prototype independent of auth and engine API', async () => {
    window.history.replaceState({}, '', '/prototype/hall-libre');
    const page = mount(HallSpatialPreviewPage);
    try {
      await flushPromises();
      await page.get('[data-spatial-anchor="merchant"]').trigger('click');
      expect(status(page).attributes('data-walking')).toBe('true');
      const [leader] = mocks.scene!.frame(.1, true);
      expect(leader!.x).toBeLessThan(.125);
      expect(mocks.restore).not.toHaveBeenCalled();
      expect(mocks.post).not.toHaveBeenCalled();
    } finally { page.unmount(); }
  });
});

describe('Hall spatial API contract', () => {
  it('does not issue a request after switching authenticated account', async () => {
    const api = createHallSpatialPreviewApi();
    await api.open();
    const other = { ...session, accountId: 'player-b', accessToken: 'token-b' };
    mocks.restore.mockResolvedValue(other);
    mocks.current.mockReturnValue(other);
    await expect(api.project(base.roomInstanceId)).rejects.toThrow('compte a changé');
    expect(mocks.get).not.toHaveBeenCalled();
  });

  it('rejects a response with incompatible geometry or a path through an obstacle', async () => {
    const api = createHallSpatialPreviewApi();
    mocks.post.mockResolvedValueOnce({ ...base, geometryRevision: 999 });
    await expect(api.open()).rejects.toThrow('géométrie du Hall');
    mocks.post.mockResolvedValueOnce({ ...moving, walk: {
      ...moving.walk!, path: [{ column: 49, row: 75 }, { column: 0, row: 0 }],
    } });
    await expect(api.open()).rejects.toThrow('géométrie du Hall');
    expect(targetHallSpatialCell({ x: -12, z: -10 })).toBeNull();
    expect(hallSpatialPlayback({ ...moving, hasArrived: true }).elapsedSeconds).toBe(Infinity);
  });
});
