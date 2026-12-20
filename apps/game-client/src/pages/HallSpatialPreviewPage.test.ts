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
  getGate: vi.fn(),
  getTray: vi.fn(),
  getGround: vi.fn(),
  getCaches: vi.fn(),
  getPalace: vi.fn(),
  getMerchant: vi.fn(),
  restore: vi.fn(),
  current: vi.fn(),
  refresh: vi.fn(),
  update: vi.fn(),
  scene: null as Scene | null,
  motion: false,
  boardArt: undefined as unknown,
  loadPalier: vi.fn(),
}));
vi.mock('../shared/api/gameEngineApi', () => ({ gameEngineApi: { getWithHeaders: (path: string, headers: HeadersInit) => path.endsWith('/gate') ? mocks.getGate(path, headers)
  : path.endsWith('/encounters/plateau-fele') ? mocks.getTray(path, headers)
  : path.endsWith('/ground-loot') ? mocks.getGround(path, headers)
  : path.endsWith('/hall-caches') ? mocks.getCaches(path, headers)
  : path.endsWith('/spatial/merchant') ? mocks.getMerchant(path, headers)
  : path.endsWith('/spatial/palace') ? mocks.getPalace(path, headers) : mocks.get(path, headers), postWithHeaders: mocks.post } }));
vi.mock('../shared/api/playerApi', () => ({ playerApi: { refreshSession: mocks.refresh } }));
vi.mock('../features/account/authSession', () => ({
  restoreAuthenticatedSession: mocks.restore,
  getAuthenticatedSession: mocks.current,
}));
vi.mock('../features/infinite-way/palierDioramaArt', () => ({ loadPalierDioramaArt: mocks.loadPalier }));
vi.mock('../features/infinite-way/hallDioramaBoard', () => ({
  createHallDioramaBoard: (...args: unknown[]) => {
    mocks.scene = args[9] as Scene;
    mocks.boardArt = args[6];
    (args[7] as () => void)();
    return { update: mocks.update, redraw: vi.fn(), dispose: vi.fn(), turn: vi.fn(), preset: vi.fn() };
  },
}));

vi.mock('../features/side-battle/HallSideBattle.vue', () => ({
  default: {
    name: 'ScopedBattleTestView',
    props: ['runId', 'transport', 'room'],
    emits: ['finished', 'scriptedDefeat'],
    template: '<div data-test-scoped-battle />',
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
  mocks.boardArt = undefined;
  mocks.motion = false;
  mocks.restore.mockResolvedValue(session);
  mocks.current.mockReturnValue(session);
  mocks.post.mockResolvedValue(base);
  mocks.getGate.mockRejectedValue(new HttpError('', 404, null));
  mocks.getTray.mockRejectedValue(new HttpError('', 404, null));
  mocks.getGround.mockRejectedValue(new HttpError('', 404, null));
  mocks.getCaches.mockRejectedValue(new HttpError('', 404, null));
  mocks.getMerchant.mockRejectedValue(new HttpError('', 404, null));
  mocks.getPalace.mockRejectedValue(new HttpError('', 404, null));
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
    await expect(api.open()).rejects.toThrow('géométrie de cette salle');
    mocks.post.mockResolvedValueOnce({ ...moving, walk: {
      ...moving.walk!, path: [{ column: 49, row: 75 }, { column: 0, row: 0 }],
    } });
    await expect(api.open()).rejects.toThrow('géométrie de cette salle');
    expect(targetHallSpatialCell({ x: -12, z: -10 })).toBeNull();
    expect(hallSpatialPlayback({ ...moving, hasArrived: true }).elapsedSeconds).toBe(Infinity);
  });
});

describe('La broche égarée', () => {
  function choose(page: ReturnType<typeof mount>, place: 'servant' | 'console') {
    return page.get(`[data-spatial-interest="${place}"]`).trigger('click');
  }
  function button(page: ReturnType<typeof mount>, title: string) {
    return page.findAll('button').find(candidate => candidate.text() === title);
  }
  async function press(page: ReturnType<typeof mount>, title: string) {
    const control = button(page, title);
    expect(control, title).toBeDefined();
    await control!.trigger('click');
  }
  async function arriveLocal() {
    mocks.scene!.frame(20, true);
    await flushPromises();
  }

  it('lets the player inspect, accept, collect and return in the demo; arrival alone never acts', async () => {
    window.history.replaceState({}, '', '/prototype/hall-libre');
    const page = mount(HallSpatialPreviewPage);
    try {
      await flushPromises();
      await choose(page, 'console');
      expect(status(page).attributes('data-walking')).toBe('false');
      expect(button(page, 'Examiner')).toBeUndefined();
      await press(page, 'S’approcher');
      expect(status(page).attributes('data-walking')).toBe('true');
      await arriveLocal();
      expect(button(page, 'Prendre la broche')).toBeUndefined();
      await press(page, 'Examiner');
      expect(page.get('[data-brooch-place="console"]').text()).not.toContain('Une broche en cuivre');
      expect(button(page, 'Prendre la broche')).toBeUndefined();

      await choose(page, 'servant');
      await press(page, 'S’approcher');
      await arriveLocal();
      expect(button(page, 'Je vais regarder')).toBeUndefined();
      await press(page, 'Parler');
      await press(page, 'Je vais regarder');
      expect(page.get('[data-brooch-stage="looking"]').exists()).toBe(true);
      await choose(page, 'console');
      await press(page, 'S’approcher');
      await arriveLocal();
      expect(button(page, 'Prendre la broche')).toBeUndefined();
      await press(page, 'Examiner');
      expect(page.get('[data-brooch-place="console"]').text()).toContain('Une broche en cuivre');
      await press(page, 'Prendre la broche');
      expect(page.get('[data-brooch-stage="found"]').exists()).toBe(true);
      expect(button(page, 'Prendre la broche')).toBeUndefined();

      await choose(page, 'servant');
      await press(page, 'S’approcher');
      await arriveLocal();
      await press(page, 'Parler');
      await press(page, 'Rendre la broche');
      expect(page.get('[data-brooch-stage="returned"]').text()).toContain('Vous êtes revenus');
      expect(button(page, 'Rendre la broche')).toBeUndefined();
      expect(mocks.post).not.toHaveBeenCalled();
    } finally { page.unmount(); }
  });

  it('does not reoffer the brooch after an explicit decline, even after reopening the panel', async () => {
    window.history.replaceState({}, '', '/prototype/hall-libre');
    const page = mount(HallSpatialPreviewPage);
    try {
      await flushPromises();
      await choose(page, 'servant');
      await press(page, 'S’approcher');
      await arriveLocal();
      await press(page, 'Parler');
      await press(page, 'Je dois continuer');
      expect(page.get('[data-brooch-stage="declined"]').exists()).toBe(true);
      await press(page, 'Fermer');
      await choose(page, 'servant');
      await press(page, 'Parler');
      expect(button(page, 'Je vais regarder')).toBeUndefined();
      expect(mocks.post).not.toHaveBeenCalled();
    } finally { page.unmount(); }
  });

  it('opens and reads locally but sends exactly one revision-checked connected action', async () => {
    const there = { ...base, lastReachedCell: { column: 33, row: 62 }, column: 33, row: 62, broochStage: 'unoffered', interactionRevision: 7 };
    mocks.post.mockResolvedValueOnce(there);
    mocks.post.mockResolvedValueOnce({ ...there, broochStage: 'looking', interactionRevision: 8 });
    const page = mount(HallSpatialPreviewPage);
    try {
      await flushPromises();
      await choose(page, 'servant');
      await press(page, 'Parler');
      expect(mocks.post).toHaveBeenCalledTimes(1);
      await press(page, 'Je vais regarder');
      await flushPromises();
      expect(mocks.post).toHaveBeenCalledTimes(2);
      expect(mocks.post).toHaveBeenLastCalledWith('/api/v2/hall-spatial-preview/session/hall-instance/interactions', {
        requestId: expect.any(String), roomInstanceId: 'hall-instance', expectedRevision: 1,
        expectedGeometryRevision: 1, expectedInteractionRevision: 7, action: 'accept',
      }, { Authorization: 'Bearer token-a' });
      expect(page.get('[data-brooch-stage="looking"]').exists()).toBe(true);
    } finally { page.unmount(); }
  });
});

it('does not use a query parameter to connect the standalone demo to a real traversal', async () => {
  window.history.replaceState({}, '', '/prototype/hall-libre?partie=c0476796-8d48-4aeb-82f5-ba45daab2fef');
  const page = mount(HallSpatialPreviewPage);
  try {
    await flushPromises();
    expect(page.get('[data-exploration-mode="local-preview"]').exists()).toBe(true);
    expect(mocks.get).not.toHaveBeenCalled();
    expect(mocks.getCaches).not.toHaveBeenCalled();
    expect(mocks.getPalace).not.toHaveBeenCalled();
    expect(mocks.getMerchant).not.toHaveBeenCalled();
    expect(mocks.update.mock.lastCall?.[0]).not.toHaveProperty('ambience');
    expect(mocks.post).not.toHaveBeenCalled();
  } finally { page.unmount(); }
});

describe('Traversée spatiale réelle', () => {
  const runId = 'c0476796-8d48-4aeb-82f5-ba45daab2fef';
  const roomId = '103ec730-d39c-4486-a3b6-a12bd198e596';
  const root = `/api/v2/runs/${runId}/rooms/${roomId}/spatial`;
  const actualParty = [
    { id: 'real-mina', definitionKey: 'character.mina', displayName: 'Mina du test', currentVitality: 38, maxVitality: 66, combatLevel: 4, isActive: true, isDefeated: false },
    { id: 'real-thomas', definitionKey: 'character.thomas', displayName: 'Thomas K.-O.', currentVitality: 0, maxVitality: 80, combatLevel: 3, isActive: false, isDefeated: true },
    { id: 'real-mane', definitionKey: 'character.mane', displayName: 'Mané du test', currentVitality: 25, maxVitality: 44, combatLevel: 2, isActive: false, isDefeated: false },
  ];
  const actualRun = {
    id: runId, revision: 17, status: 'Active', mode: 'Normal', explorationMode: 'spatial',
    currentRoom: { id: roomId, state: 'Active', catalogRoomKey: 'room.halldentree', catalogName: 'Le Hall' },
    party: { members: actualParty }, activeCombatId: null, pendingRewardOfferId: null,
  };
  const actualPosition = { ...base, roomInstanceId: roomId };
  const noCamp = () => new HttpError('', 404, null);

  beforeEach(() => {
    window.history.replaceState({}, '', `/run/${runId}/hall`);
  });

  it('loads the authorized party and sends only a command bound to the active Hall', async () => {
    mocks.get.mockResolvedValueOnce({ run: actualRun }).mockResolvedValueOnce({ encounters: [] }).mockRejectedValueOnce(noCamp());
    mocks.post.mockResolvedValueOnce(actualPosition);
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: { SessionMenu: true, RouterLink: true } } });
    try {
      await flushPromises();
      expect(mocks.get).toHaveBeenNthCalledWith(1, `/api/v2/runs/${runId}`, { Authorization: 'Bearer token-a' });
      expect(mocks.get).toHaveBeenNthCalledWith(2, `${root}/encounters`, { Authorization: 'Bearer token-a' });
      expect(page.find('[data-spatial-encounter]').exists()).toBe(false);
      expect(mocks.post).toHaveBeenCalledExactlyOnceWith(`${root}/session`, {}, { Authorization: 'Bearer token-a' });
      expect(page.get('[data-exploration-mode="spatial-run"]').exists()).toBe(true);
      expect(page.get('[data-spatial-party="live"]').text()).toContain('38 / 66 PV');
      expect(page.get('[data-spatial-party="live"]').text()).toContain('Niv. 4');
      expect(page.findAll('[data-spatial-party-member]').map(m => m.attributes('data-spatial-party-member'))).toEqual(['real-mina', 'real-mane']);
      expect(mocks.update).toHaveBeenLastCalledWith(expect.objectContaining({ party: [actualParty[0], actualParty[2]], merchant: false }));
      expect(page.find('[data-spatial-interest="servant"]').exists()).toBe(false);
      expect(page.find('[data-spatial-anchor="merchant"]').exists()).toBe(false);

      mocks.post.mockResolvedValueOnce({ ...moving, roomInstanceId: roomId });
      mocks.scene!.onGround({ x: .875, z: 8.875 });
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(`${root}/commands`, {
        requestId: expect.any(String), roomInstanceId: roomId, expectedRevision: 1,
        expectedGeometryRevision: 1, target: { column: 51, row: 75 }, stopMovementId: null,
      }, { Authorization: 'Bearer token-a' });

      mocks.get.mockResolvedValueOnce({ ...moving, roomInstanceId: roomId, hasArrived: true, lastReachedCell: { column: 51, row: 75 } });
      mocks.scene!.frame(2, true);
      await flushPromises();
      expect(mocks.get).toHaveBeenLastCalledWith(`${root}/session`, { Authorization: 'Bearer token-a' });
    } finally { page.unmount(); }
  });

  it('feeds the real Hall ambience to the board without a merchant or legacy-node interaction', async () => {
    const ambience = { version: 2, theme: 'fete', intensity: 3, name: 'Fête', notice: 'Une fête.', activity: 'Les habitants dansent.',
      offers: [{ id: 'legacy-only', title: 'Ne pas utiliser', choices: [{ id: 'x', label: 'x' }] }], history: [], traces: ['greet'] };
    mocks.get.mockResolvedValueOnce({ run: { ...actualRun, ambience } }).mockResolvedValueOnce({ encounters: [] }).mockRejectedValueOnce(noCamp());
    mocks.post.mockResolvedValueOnce(actualPosition);
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: { SessionMenu: true, RouterLink: true } } });
    try {
      await flushPromises();
      expect(mocks.update).toHaveBeenLastCalledWith(expect.objectContaining({
        ambience, merchant: false,
        spatialLandmarks: expect.arrayContaining([expect.objectContaining({ x: .125, z: 8.875 })]),
      }));
      expect(page.find('[data-spatial-anchor="merchant"]').exists()).toBe(false);
      expect(page.text()).not.toContain('Ne pas utiliser');
      expect(page.find('[data-spatial-echo-trigger], [data-spatial-echo-site]').exists()).toBe(false);
      expect(mocks.post).toHaveBeenCalledExactlyOnceWith(`${root}/session`, {}, { Authorization: 'Bearer token-a' });
    } finally { page.unmount(); }
  });

  it('lets the player separately select and approach the published Veilleur, without starting combat', async () => {
    const encounter = {
      id: 'veilleur-tapis', enemyKey: 'canon.enemy.veilleur-tapis', displayName: 'Veilleur du Tapis',
      approachCell: { column: 60, row: 38 }, range: 1.25, enabled: false,
    };
    mocks.get.mockResolvedValueOnce({ run: actualRun }).mockResolvedValueOnce({ encounters: [encounter] }).mockRejectedValueOnce(noCamp());
    mocks.post.mockResolvedValueOnce(actualPosition);
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: { SessionMenu: true, RouterLink: true } } });
    try {
      await flushPromises();
      expect(mocks.get).toHaveBeenCalledWith(`${root}/encounters`, { Authorization: 'Bearer token-a' });
      const entry = page.get('[data-spatial-encounter="veilleur-tapis"]');
      expect(entry.text()).toContain('Veilleur du Tapis');
      expect(page.find('[data-spatial-threat-preview]').exists()).toBe(false);
      await entry.trigger('click');
      const panel = page.get('[data-spatial-threat-preview="veilleur-tapis"]');
      expect(panel.attributes('data-in-range')).toBe('false');
      expect(panel.text()).toContain('Rencontre facultative');
      expect(mocks.post).toHaveBeenCalledTimes(1);

      mocks.post.mockResolvedValueOnce({
        ...actualPosition, column: 60, row: 38, lastReachedCell: encounter.approachCell, revision: 2,
      });
      const approach = panel.findAll('button').find(control => control.text() === 'S’approcher');
      expect(approach).toBeDefined();
      await approach!.trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(`${root}/commands`, {
        requestId: expect.any(String), roomInstanceId: roomId, expectedRevision: 1,
        expectedGeometryRevision: 1, target: encounter.approachCell, stopMovementId: null,
      }, { Authorization: 'Bearer token-a' });
      expect(panel.attributes('data-in-range')).toBe('true');
      const fight = panel.findAll('button').find(control => control.text() === 'Affronter');
      expect(fight?.attributes('disabled')).toBeDefined();
      await fight!.trigger('click');
      expect(mocks.post).toHaveBeenCalledTimes(2);
      expect(mocks.update).toHaveBeenLastCalledWith(expect.objectContaining({
        spatialEncounter: expect.objectContaining({ id: 'veilleur-tapis', enemyKey: 'canon.enemy.veilleur-tapis' }),
      }));
    } finally { page.unmount(); }
  });

  it('does not fake a threat or block movement when the encounter lookup fails', async () => {
    mocks.get.mockResolvedValueOnce({ run: actualRun }).mockRejectedValueOnce(new TypeError('Service unavailable')).mockRejectedValueOnce(noCamp());
    mocks.post.mockResolvedValueOnce(actualPosition);
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: { SessionMenu: true, RouterLink: true } } });
    try {
      await flushPromises();
      expect(page.find('[data-spatial-encounter]').exists()).toBe(false);
      expect(page.get('.threat-unavailable').text()).toContain('peut encore se déplacer');
      mocks.post.mockResolvedValueOnce({ ...moving, roomInstanceId: roomId });
      mocks.scene!.onGround({ x: .875, z: 8.875 });
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(`${root}/commands`, expect.objectContaining({ roomInstanceId: roomId }),
        { Authorization: 'Bearer token-a' });
    } finally { page.unmount(); }
  });

  it.each([
    { ...actualRun, explorationMode: 'legacyNode' },
    { ...actualRun, currentRoom: { ...actualRun.currentRoom, catalogRoomKey: 'room.inconnue' } },
    { ...actualRun, party: { members: [] } },
  ])('does not open a spatial session for a rejected Run', async run => {
    mocks.get.mockResolvedValueOnce({ run });
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: { SessionMenu: true, RouterLink: true } } });
    try {
      await flushPromises();
      expect(mocks.get).toHaveBeenCalledTimes(1);
      expect(mocks.post).not.toHaveBeenCalled();
      expect(page.find('[data-spatial-party]').exists()).toBe(false);
      mocks.scene!.onGround({ x: .875, z: 8.875 });
      await flushPromises();
      expect(mocks.post).not.toHaveBeenCalled();
    } finally { page.unmount(); }
  });

  it('recovers a real Watcher drop only on request, and opens an exchange on a full bag', async () => {
    const groundId = '00686e51-fbb2-442a-87c4-5cf471d9d855';
    const heldId = '35b90534-555c-4c36-a03a-d7a5815f1398';
    const groundPath = `${root}/encounters/veilleur-tapis/ground-loot`;
    const near = { ...actualPosition, column: 60, row: 38, lastReachedCell: { column: 60, row: 38 } };
    const pile = { siteId: 'butin-du-veilleur', approachCell: near.lastReachedCell, range: 1.25, canInteract: true, runRevision: 17,
      items: [{ id: groundId, definitionKey: 'item.watcher', displayName: 'Médaillon', rarity: 'Rare', quantity: 1 }] };
    const run = { ...actualRun, inventoryItems: [{ id: heldId, definitionKey: 'item.held', displayName: 'Anneau', rarity: 'Common', quantity: 1 }] };
    mocks.get.mockResolvedValue({ run }).mockResolvedValueOnce({ run })
      .mockResolvedValueOnce({ encounters: [] }).mockRejectedValueOnce(noCamp());
    mocks.getGround.mockResolvedValue(pile);
    mocks.post.mockResolvedValueOnce(near);
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: { SessionMenu: true, RouterLink: true } } });
    try {
      await flushPromises();
      expect(mocks.post).toHaveBeenCalledTimes(1);
      await page.get('[data-spatial-ground]').trigger('click');
      expect(mocks.post).toHaveBeenCalledTimes(1);
      mocks.post.mockRejectedValueOnce(new HttpError('', 409, { code: 'BagFull' }));
      await page.get('[data-spatial-ground-collect]').trigger('click');
      await flushPromises();
      expect(page.get('dialog.ground-choice').text()).toContain('Anneau');
      mocks.post.mockResolvedValueOnce({ status: 'Applied',
        view: { ...pile, runRevision: 18, items: [{ ...pile.items[0], id: heldId, displayName: 'Anneau' }] },
        run: { ...run, revision: 18, inventoryItems: [{ ...run.inventoryItems[0], id: groundId }] },
      });
      await page.get('dialog.ground-choice button.ground-choice__item').trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(groundPath,
        expect.objectContaining({ groundItemId: groundId, heldItemId: heldId, expectedRunRevision: 17, expectedMovementRevision: 1 }),
        { Authorization: 'Bearer token-a' });
      expect(page.find('dialog.ground-choice').exists()).toBe(false);
      expect(page.get('[data-spatial-ground-panel]').text()).toContain('Anneau');
    } finally { page.unmount(); }
  });

  it('starts only on explicit engagement and sends a skill to the scoped battle transport', async () => {
    const combatId = '504a8a62-0eb0-404a-813e-8e779177a6d9';
    const combatRoot = `${root}/encounters/veilleur-tapis`;
    const near = { ...actualPosition, column: 60, row: 38, lastReachedCell: { column: 60, row: 38 } };
    const battle = {
      combatId, runRevision: 18, encounterState: 'Active', pendingRewardOfferId: null,
      run: { ...actualRun, revision: 18, activeCombatId: combatId },
      combat: { id: combatId, status: 'Active' },
    };
    mocks.get.mockResolvedValueOnce({ run: actualRun }).mockResolvedValueOnce({ encounters: [{
      id: 'veilleur-tapis', enemyKey: 'canon.enemy.veilleur-tapis', displayName: 'Le Veilleur',
      approachCell: near.lastReachedCell, range: 1.25, enabled: true,
    }] }).mockRejectedValueOnce(noCamp()).mockResolvedValueOnce(battle);
    mocks.post.mockResolvedValueOnce(near).mockResolvedValueOnce({
      combatId, runRevision: 18, encounterState: 'Active', openingEvents: [{ kind: 'Ally' }],
    });
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: { SessionMenu: true, RouterLink: true } } });
    try {
      await flushPromises();
      await page.get('[data-spatial-encounter="veilleur-tapis"]').trigger('click');
      expect(mocks.post).toHaveBeenCalledTimes(1);
      const fight = page.get('[data-spatial-threat-preview]').findAll('button').find(button => button.text() === 'Affronter')!;
      expect(fight.attributes('disabled')).toBeUndefined();
      await fight.trigger('click');
      await vi.waitFor(() => expect(page.find('[data-test-scoped-battle]').exists()).toBe(true));
      expect(mocks.post).toHaveBeenLastCalledWith(`${combatRoot}/start`, {
        requestId: expect.any(String), expectedRunRevision: 17, expectedMovementRevision: 1, expectedGeometryRevision: 1,
      }, { Authorization: 'Bearer token-a' });
      const stage = page.findComponent({ name: 'ScopedBattleTestView' });
      const transport = stage.props('transport');
      expect(transport.combat.id).toBe(combatId);
      expect(transport.takeEntrance(combatId)).toBe(true);
      expect(transport.takeEntrance(combatId)).toBe(false);
      expect(transport.supports({ key: 'item:foo' })).toBe(false);
      expect(transport.supports({ key: 'counter-guard' })).toBe(false);
      mocks.post.mockResolvedValueOnce({
        status: 'Applied', view: { ...battle, runRevision: 19 }, events: [{ kind: 'Ally' }], logs: [],
      });
      await transport.useSkill(runId, 'action.basic.attack', 'enemy-b', false, 'real-mina');
      expect(mocks.post).toHaveBeenLastCalledWith(`${combatRoot}/turns`, {
        requestId: expect.any(String), combatId, expectedRunRevision: 18, action: 'Skill',
        skillKey: 'action.basic.attack', targetCombatantId: 'enemy-b', actingCombatantId: 'real-mina',
        confirmVitalitySacrifice: false, chosenRegister: undefined,
      }, { Authorization: 'Bearer token-a' });
      expect(transport.sidePlaybackBatch.events).toEqual([{ kind: 'Ally' }]);
    } finally { page.unmount(); }
  });

  it('resumes an active scoped battle before trying any movement or replaying an opening', async () => {
    const combatId = '504a8a62-0eb0-404a-813e-8e779177a6d9';
    const combatRoot = `${root}/encounters/veilleur-tapis`;
    const run = { ...actualRun, revision: 19, activeCombatId: combatId };
    const battle = {
      combatId, runRevision: 19, encounterState: 'Active', pendingRewardOfferId: null,
      run, combat: { id: combatId, status: 'Active' },
    };
    mocks.get.mockResolvedValueOnce({ run }).mockResolvedValueOnce(battle);
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: { SessionMenu: true, RouterLink: true } } });
    try {
      await vi.waitFor(() => expect(page.find('[data-test-scoped-battle]').exists()).toBe(true));
      expect(mocks.get.mock.calls.map(call => call[0])).toEqual([`/api/v2/runs/${runId}`, `${combatRoot}/battle`]);
      expect(mocks.post).not.toHaveBeenCalled();
      const stage = page.findComponent({ name: 'ScopedBattleTestView' });
      const transport = stage.props('transport');
      expect(transport.takeEntrance(combatId)).toBe(false);
      expect(transport.sidePlaybackBatch).toBeNull();
      mocks.post.mockRejectedValueOnce(new TypeError('Connection interrupted'));
      mocks.get.mockResolvedValueOnce({ ...battle, runRevision: 20 });
      await transport.endTurn(runId, 'real-mina');
      expect(mocks.post).toHaveBeenCalledExactlyOnceWith(`${combatRoot}/turns`, {
        requestId: expect.any(String), combatId, expectedRunRevision: 19, action: 'EndTurn', actingCombatantId: 'real-mina',
      }, { Authorization: 'Bearer token-a' });
      expect(mocks.get).toHaveBeenLastCalledWith(`${combatRoot}/battle`, { Authorization: 'Bearer token-a' });
      expect(transport.error).toContain('L’action n’a pas été renvoyée');
    } finally { page.unmount(); }
  });

  it('resumes a pending real reward before reading movement, then returns to the persisted fight location', async () => {
    const combatId = '504a8a62-0eb0-404a-813e-8e779177a6d9';
    const rewardRoot = `${root}/encounters/veilleur-tapis`;
    const pendingRun = { ...actualRun, revision: 20, pendingRewardOfferId: 'offer-watch' };
    const returnedRun = { ...actualRun, revision: 21 };
    const near = { ...actualPosition, column: 60, row: 38, lastReachedCell: { column: 60, row: 38 } };
    const offer = { id: 'offer-watch', choices: [{ id: 'choice-watch', label: 'Prendre le butin', rewardType: 'TemporaryItem' }] };
    mocks.get.mockResolvedValueOnce({ run: pendingRun }).mockResolvedValueOnce({
      combatId, runRevision: 20, encounterState: 'Won', pendingRewardOfferId: offer.id, run: pendingRun, combat: null,
    }).mockResolvedValueOnce(offer).mockResolvedValueOnce({ run: returnedRun }).mockResolvedValueOnce(near).mockResolvedValueOnce({ encounters: [] });
    mocks.post.mockResolvedValueOnce({ run: returnedRun, offer, offerId: offer.id, choiceId: 'choice-watch' });
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: { SessionMenu: true, RouterLink: true } } });
    try {
      await flushPromises();
      expect(mocks.get.mock.calls.map(call => call[0])).toEqual([`/api/v2/runs/${runId}`, `${rewardRoot}/battle`, `${rewardRoot}/reward`]);
      expect(mocks.post).not.toHaveBeenCalled();
      expect(page.get('[data-spatial-reward]').text()).toContain('Prendre le butin');
      await page.findComponent({ name: 'RewardOfferPanel' }).vm.$emit('selectReward', 'choice-watch');
      await flushPromises();
      expect(mocks.post).toHaveBeenCalledExactlyOnceWith(`${rewardRoot}/reward`, {
        requestId: expect.any(String), combatId, expectedRunRevision: 20, offerId: 'offer-watch', choiceId: 'choice-watch',
      }, { Authorization: 'Bearer token-a' });
      expect(page.find('[data-spatial-reward]').exists()).toBe(false);
      expect(status(page).text()).toContain('Retour au Hall à la position du combat');
      expect(status(page).attributes('data-x')).toBe('3.125');
      expect(status(page).attributes('data-z')).toBe('-0.375');
    } finally { page.unmount(); }
  });

  it('approaches a live camp without healing until confirmation, then reads the persisted recovery', async () => {
    const site = { siteId: 'feu-du-hall', approachCell: { column: 21, row: 44 }, range: 1.25,
      used: false, recoveryPercent: 25, runRevision: 17 };
    const near = { ...actualPosition, column: 21, row: 44, lastReachedCell: site.approachCell, revision: 3 };
    const curedRun = { ...actualRun, revision: 18, party: { members: [
      { ...actualParty[0], currentVitality: 55, mana: 18, maxMana: 20 }, ...actualParty.slice(1),
    ] } };
    mocks.get.mockResolvedValueOnce({ run: actualRun }).mockResolvedValueOnce({ encounters: [] }).mockResolvedValueOnce(site);
    mocks.post.mockResolvedValueOnce(actualPosition).mockResolvedValueOnce(near).mockResolvedValueOnce({
      status: 'Rested', site: { ...site, used: true, runRevision: 18 }, run: curedRun,
    });
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: {
      SessionMenu: true, RouterLink: true, teleport: true, RoomPassage: { name: 'RestFilmFixture', template: '<button data-test-rest-film>Terminer</button>' },
    } } });
    try {
      await flushPromises();
      await page.get('[data-spatial-rest="feu-du-hall"]').trigger('click');
      const panel = page.get('[data-spatial-rest-panel]');
      expect(panel.attributes('data-in-range')).toBe('false');
      expect(panel.text()).toContain('25 %');
      expect(mocks.post).toHaveBeenCalledTimes(1);
      expect(panel.findAll('button').find(button => button.text() === 'Se reposer')?.attributes('disabled')).toBeDefined();
      await panel.findAll('button').find(button => button.text() === 'S’approcher')!.trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(`${root}/commands`, expect.objectContaining({ target: site.approachCell }),
        { Authorization: 'Bearer token-a' });
      expect(mocks.post).toHaveBeenCalledTimes(2);
      expect(panel.attributes('data-in-range')).toBe('true');
      expect(page.get('[data-spatial-party="live"]').text()).toContain('38 / 66 PV');
      await panel.findAll('button').find(button => button.text() === 'Se reposer')!.trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(`${root}/rest`, {
        requestId: expect.any(String), expectedRunRevision: 17, expectedMovementRevision: 3, expectedGeometryRevision: 1,
      }, { Authorization: 'Bearer token-a' });
      expect(mocks.update).toHaveBeenLastCalledWith(expect.objectContaining({
        spatialRest: expect.objectContaining({ id: site.siteId, used: true }),
      }));
      expect(page.get('[data-spatial-party="live"]').text()).toContain('55 / 66 PV');
      expect(page.get('[data-spatial-party="live"]').text()).toContain('18 / 20 Mana');
      await page.findComponent({ name: 'RestFilmFixture' }).vm.$emit('finish');
      expect(page.find('[data-test-rest-film]').exists()).toBe(false);
      expect(panel.attributes('data-used')).toBe('true');
      await panel.findAll('button').find(button => button.text() === 'Se reposer')!.trigger('click');
      expect(mocks.post).toHaveBeenCalledTimes(3);
    } finally { page.unmount(); }
  });

  it.each([
    { status: 'Rested', reduced: true }, { status: 'Replayed', reduced: false },
  ])('does not open a cinematic for $status with reduced motion=$reduced', async ({ status: restStatus, reduced }) => {
    mocks.motion = reduced;
    const site = { siteId: 'feu-du-hall', approachCell: { column: 21, row: 44 }, range: 1.25,
      used: false, recoveryPercent: 25, runRevision: 17 };
    const near = { ...actualPosition, column: 21, row: 44, lastReachedCell: site.approachCell };
    mocks.get.mockResolvedValueOnce({ run: actualRun }).mockResolvedValueOnce({ encounters: [] }).mockResolvedValueOnce(site);
    mocks.post.mockResolvedValueOnce(near).mockResolvedValueOnce({
      status: restStatus, site: { ...site, used: true, runRevision: 18 }, run: { ...actualRun, revision: 18 },
    });
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: {
      SessionMenu: true, RouterLink: true, teleport: true, RoomPassage: true,
    } } });
    try {
      await flushPromises();
      await page.get('[data-spatial-rest="feu-du-hall"]').trigger('click');
      const panel = page.get('[data-spatial-rest-panel]');
      await panel.findAll('button').find(button => button.text() === 'Se reposer')!.trigger('click');
      await flushPromises();
      expect(panel.attributes('data-used')).toBe('true');
      expect(page.find('[data-spatial-rest-film]').exists()).toBe(false);
      expect(mocks.post).toHaveBeenCalledTimes(2);
    } finally { page.unmount(); }
  });

  it('loads spent embers without starting a rest or replaying a film', async () => {
    const site = { siteId: 'feu-du-hall', approachCell: { column: 21, row: 44 }, range: 1.25,
      used: true, recoveryPercent: 25, runRevision: 17 };
    mocks.get.mockResolvedValueOnce({ run: actualRun }).mockResolvedValueOnce({ encounters: [] }).mockResolvedValueOnce(site);
    mocks.post.mockResolvedValueOnce(actualPosition);
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: {
      SessionMenu: true, RouterLink: true, teleport: true, RoomPassage: true,
    } } });
    try {
      await flushPromises();
      await page.get('[data-spatial-rest="feu-du-hall"]').trigger('click');
      expect(page.get('[data-spatial-rest-panel]').attributes('data-used')).toBe('true');
      expect(page.find('[data-spatial-rest-film]').exists()).toBe(false);
      expect(mocks.post).toHaveBeenCalledTimes(1);
    } finally { page.unmount(); }
  });

  it('redirects an old Hall URL to the server’s current Palier before opening any movement session', async () => {
    const palier = { ...actualRun, currentRoom: { ...actualRun.currentRoom, catalogRoomKey: 'room.palier', catalogName: 'Le Palier' } };
    mocks.get.mockResolvedValueOnce({ run: palier });
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: { SessionMenu: true, RouterLink: true } } });
    try {
      await flushPromises();
      expect(page.emitted('activeRoom')).toEqual([[palier]]);
      expect(mocks.post).not.toHaveBeenCalled();
      expect(mocks.loadPalier).not.toHaveBeenCalled();
      mocks.scene?.onGround({ x: .375, z: 8.875 });
      await flushPromises();
      expect(mocks.post).not.toHaveBeenCalled();
    } finally { page.unmount(); }
  });

  it('restores a persisted Palier walk, mounts authored Palier art, and sends no Hall-only interaction requests', async () => {
    const palierId = 'c0bfca78-76b5-48c8-81fd-c4d42df90901';
    const ambience = { version: 2, theme: 'deuil', intensity: 2, history: [], offers: [], traces: ['lily'] };
    const palier = { ...actualRun, ambience, currentRoom: { ...actualRun.currentRoom, id: palierId, catalogRoomKey: 'room.palier', catalogName: 'Le Palier' } };
    const palierRoute = `/api/v2/runs/${runId}/rooms/${palierId}/spatial`;
    const initial = {
      ...actualPosition, roomInstanceId: palierId, layoutKey: 'palier.spatial.1', hasArrived: false, row: 72,
      lastReachedCell: { column: 48, row: 72 }, walk: {
        movementId: 'palier-order', startedAtUtc: base.serverNowUtc,
        path: [48, 49, 50].map(column => ({ column, row: 72 })),
      },
    };
    const art = { dispose: vi.fn() };
    mocks.loadPalier.mockResolvedValueOnce(art);
    mocks.get.mockResolvedValueOnce({ run: palier });
    mocks.post.mockResolvedValueOnce(initial);
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId, roomCatalogKey: 'room.palier' },
      global: { stubs: { SessionMenu: true, RouterLink: true } } });
    try {
      await vi.waitFor(() => expect(mocks.boardArt).toBe(art));
      expect(mocks.get).toHaveBeenCalledExactlyOnceWith(`/api/v2/runs/${runId}`, { Authorization: 'Bearer token-a' });
      expect(mocks.post).toHaveBeenCalledExactlyOnceWith(`${palierRoute}/session`, {}, { Authorization: 'Bearer token-a' });
      expect(page.get('[data-spatial-room="room.palier"]').exists()).toBe(true);
      expect(mocks.getCaches).not.toHaveBeenCalled();
      expect(mocks.update).toHaveBeenLastCalledWith(expect.objectContaining({
        ambience, merchant: false, spatialLandmarks: expect.arrayContaining([
          { x: .125, z: -5.875 }, { x: .125, z: 8.125 },
        ]),
      }));
      expect(status(page).attributes('data-walking')).toBe('true');
      expect(status(page).attributes('data-z')).toBe('8.125');
      expect(page.find('[data-spatial-anchor="tome"]').exists()).toBe(true);
      expect(page.find('[data-spatial-anchor="merchant"], [data-spatial-rest], [data-spatial-encounter]').exists()).toBe(false);
      mocks.post.mockResolvedValueOnce({ ...initial, revision: 2 });
      mocks.scene!.onGround({ x: .375, z: 8.125 });
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(`${palierRoute}/commands`, {
        requestId: expect.any(String), roomInstanceId: palierId, expectedRevision: 1,
        expectedGeometryRevision: 1, target: { column: 49, row: 72 }, stopMovementId: null,
      }, { Authorization: 'Bearer token-a' });
    } finally { page.unmount(); }
  });

  it.each(['missing', 'wrong-geometry'])('fails closed in the Palier with %s server support', async failure => {
    const palier = { ...actualRun, currentRoom: { ...actualRun.currentRoom, catalogRoomKey: 'room.palier', catalogName: 'Le Palier' } };
    mocks.get.mockResolvedValueOnce({ run: palier });
    if (failure === 'missing') mocks.post.mockRejectedValueOnce(new HttpError('', 404, null));
    else mocks.post.mockResolvedValueOnce(actualPosition); // Hall collision manifest cannot load a Palier scene.
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId, roomCatalogKey: 'room.palier' },
      global: { stubs: { SessionMenu: true, RouterLink: true } } });
    try {
      await flushPromises();
      expect(mocks.loadPalier).not.toHaveBeenCalled();
      expect(mocks.scene).toBeNull();
      expect(status(page).attributes('data-server-room')).toBeUndefined();
      expect(page.get<HTMLButtonElement>('[data-spatial-anchor="tome"]').element.disabled).toBe(true);
      expect(mocks.post).toHaveBeenCalledTimes(1);
    } finally { page.unmount(); }
  });

  it('signs and presents only on confirmation, engages Him’Lit by his own transport, then departs to the persisted Palier', async () => {
    const duelId = '504a8a62-0eb0-404a-813e-8e779177a6d9';
    const palierId = 'c0bfca78-76b5-48c8-81fd-c4d42df90901';
    const himlit = `${root}/encounters/himlit`;
    const registry = { siteId: 'registre-du-hall', approachCell: { column: 20, row: 27 }, range: 1.25 };
    const post = { siteId: 'poste-du-seuil', approachCell: { column: 48, row: 24 }, range: 1.25 };
    const threshold = { siteId: 'seuil-du-palier', approachCell: { column: 48, row: 10 }, range: 1.25 };
    const view = (stage: string, runRevision: number) => ({ stage, registry, post, threshold, runRevision, hasClearance: stage === 'PassPresented' });
    const at = (site: typeof registry, revision: number) => ({
      ...actualPosition, ...site.approachCell, lastReachedCell: site.approachCell, revision,
    });
    const inDuel = { ...actualRun, revision: 20, activeCombatId: duelId };
    const battle = { run: inDuel, combatId: duelId, runRevision: 20, pendingRewardOfferId: null,
      encounterState: 'Active', combat: { id: duelId, status: 'Active' } };
    const terminal = { ...battle, runRevision: 21, encounterState: 'ScriptedDefeat', combat: { id: duelId, status: 'ScriptedDefeat' } };
    const palier = { ...actualRun, revision: 22, currentRoom: { ...actualRun.currentRoom, id: palierId, catalogRoomKey: 'room.palier' } };
    mocks.get.mockResolvedValueOnce({ run: actualRun }).mockResolvedValueOnce({ encounters: [] }).mockRejectedValueOnce(noCamp());
    mocks.getGate.mockResolvedValueOnce(view('Uncommitted', 17));
    mocks.post.mockResolvedValueOnce(at(registry, 1));
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: {
      SessionMenu: true, RouterLink: true, teleport: true,
      RoomPassage: { name: 'DuelFilmFixture', template: '<div />' },
    } } });
    const choose = (site: string) => page.get(`[data-spatial-gate-site="${site}"]`).trigger('click');
    const commit = () => page.get<HTMLButtonElement>('[data-spatial-gate-commit]');
    const finishFilm = () => page.findComponent({ name: 'DuelFilmFixture' }).vm.$emit('finish');
    try {
      await flushPromises();
      await choose('threshold');
      expect(commit().element.disabled).toBe(true);
      await choose('register');
      expect(commit().element.disabled).toBe(false);
      expect(mocks.post).toHaveBeenCalledTimes(1);
      mocks.post.mockResolvedValueOnce({ status: 'Applied', view: view('PassSigned', 18) });
      await commit().trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(`${root}/gate`, {
        requestId: expect.any(String), action: 'Sign', expectedRunRevision: 17,
        expectedMovementRevision: 1, expectedGeometryRevision: 1,
      }, { Authorization: 'Bearer token-a' });
      await choose('post');
      expect(commit().element.disabled).toBe(true);
      mocks.post.mockResolvedValueOnce(at(post, 2));
      await page.get('[data-spatial-gate-panel]').findAll('button').find(button => button.text() === 'S’approcher')!.trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenCalledTimes(3);
      expect(mocks.post).toHaveBeenLastCalledWith(`${root}/commands`, expect.objectContaining({ target: post.approachCell }),
        { Authorization: 'Bearer token-a' });
      mocks.post.mockResolvedValueOnce({ status: 'Applied', view: view('PassPresented', 19) });
      await commit().trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(`${root}/gate`, {
        requestId: expect.any(String), action: 'Present', expectedRunRevision: 18,
        expectedMovementRevision: 2, expectedGeometryRevision: 1,
      }, { Authorization: 'Bearer token-a' });
      await choose('threshold');
      mocks.post.mockResolvedValueOnce(at(threshold, 3));
      await page.get('[data-spatial-gate-panel]').findAll('button').find(button => button.text() === 'S’approcher')!.trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenCalledTimes(5);
      mocks.post.mockResolvedValueOnce({ combatId: duelId, runRevision: 20, encounterState: 'Active', openingEvents: [] });
      mocks.get.mockResolvedValueOnce(battle);
      await commit().trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(`${himlit}/start`, {
        requestId: expect.any(String), expectedRunRevision: 19, expectedMovementRevision: 3, expectedGeometryRevision: 1,
      }, { Authorization: 'Bearer token-a' });
      expect(page.find('[data-spatial-duel-intro]').exists()).toBe(true);
      expect(page.find('[data-test-scoped-battle]').exists()).toBe(false);
      await finishFilm();
      await vi.waitFor(() => expect(page.find('[data-test-scoped-battle]').exists()).toBe(true));
      const stage = page.findComponent({ name: 'ScopedBattleTestView' });
      const transport = stage.props('transport');
      expect(transport.supports({ key: 'flee' })).toBe(false);
      mocks.post.mockResolvedValueOnce({ status: 'Applied', view: terminal, events: [{ kind: 'HimlitRewriteComplete' }] });
      await transport.endTurn(runId, 'real-mina');
      expect(mocks.post).toHaveBeenLastCalledWith(`${himlit}/turns`, {
        requestId: expect.any(String), combatId: duelId, expectedRunRevision: 20, action: 'EndTurn', actingCombatantId: 'real-mina',
      }, { Authorization: 'Bearer token-a' });
      expect(transport.sidePlaybackBatch.events).toEqual([{ kind: 'HimlitRewriteComplete' }]);
      await stage.vm.$emit('scriptedDefeat');
      expect(page.find('[data-spatial-duel-outro]').exists()).toBe(true);
      expect(page.emitted('activeRoom')).toBeUndefined();
      mocks.post.mockResolvedValueOnce({ status: 'Applied', view: {
        sourceRoomId: roomId, destinationRoomId: palierId, duelId, appliedRunRevision: 22,
      } });
      mocks.get.mockResolvedValueOnce({ run: palier });
      await finishFilm();
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(`${himlit}/departure`, {
        requestId: expect.any(String), duelId, expectedRunRevision: 21,
      }, { Authorization: 'Bearer token-a' });
      expect(page.find('[data-spatial-duel-crossing]').exists()).toBe(true);
      expect(page.emitted('activeRoom')).toBeUndefined();
      await finishFilm();
      expect(page.emitted('activeRoom')).toEqual([[palier]]);
    } finally { page.unmount(); }
  });

  it('resumes a terminal Him’Lit receipt at the outro without replaying the encounter or mutating the run', async () => {
    const duelId = '504a8a62-0eb0-404a-813e-8e779177a6d9';
    const saved = { ...actualRun, revision: 21, activeCombatId: duelId };
    mocks.get.mockResolvedValueOnce({ run: saved }).mockRejectedValueOnce(new HttpError('', 404, null)).mockResolvedValueOnce({
      run: saved, combatId: duelId, runRevision: 21, pendingRewardOfferId: null,
      encounterState: 'ScriptedDefeat', combat: { id: duelId, status: 'ScriptedDefeat' },
    });
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: {
      SessionMenu: true, RouterLink: true, teleport: true, RoomPassage: true,
    } } });
    try {
      await flushPromises();
      expect(mocks.get).toHaveBeenLastCalledWith(`${root}/encounters/himlit/battle`, { Authorization: 'Bearer token-a' });
      expect(page.find('[data-spatial-duel-outro]').exists()).toBe(true);
      expect(page.find('[data-spatial-duel-intro]').exists()).toBe(false);
      expect(page.find('[data-test-scoped-battle]').exists()).toBe(false);
      expect(mocks.post).not.toHaveBeenCalled();
    } finally { page.unmount(); }
  });

  const traySite = {
    siteId: 'plateau-fele', approachCell: { column: 33, row: 62 }, range: 1.25, runRevision: 17,
    state: 'Available', encounter: {
      resolutionKind: 'CrackedTray', title: 'Le plateau fêlé', description: 'Un plateau vient de se fendre.', requiresPlayerChoice: true,
      choices: [
        { choiceId: 'help', label: 'L’aider discrètement', consequencePreview: 'Aider à ramasser.' },
        { choiceId: 'watch', label: 'Se taire', consequencePreview: 'Écouter sans se faire remarquer.' },
        { choiceId: 'report', label: 'Prévenir le Majordome', consequencePreview: 'Faire venir le Majordome.' },
        { choiceId: 'pass', label: 'Ignorer', consequencePreview: 'Reprendre la traversée.' },
      ],
      narrativeFragments: [{ speaker: 'La servante', text: 'Il est fêlé…' }],
    },
  };
  const trayNear = { ...actualPosition, ...traySite.approachCell, lastReachedCell: traySite.approachCell, revision: 3 };
  const trayRoute = `${root}/encounters/plateau-fele`;
  const beginTray = (near = false) => {
    mocks.get.mockResolvedValueOnce({ run: actualRun }).mockResolvedValueOnce({ encounters: [] }).mockRejectedValueOnce(noCamp());
    mocks.getTray.mockResolvedValueOnce(traySite);
    mocks.post.mockResolvedValueOnce(near ? trayNear : actualPosition);
  };

  it('approaches the real servant, opens the authored dialog explicitly, and shows only the authoritative future benefits', async () => {
    beginTray();
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: { SessionMenu: true, RouterLink: true } } });
    try {
      await flushPromises();
      expect(mocks.getTray).toHaveBeenCalledExactlyOnceWith(trayRoute, { Authorization: 'Bearer token-a' });
      await page.get('[data-spatial-tray="plateau-fele"]').trigger('click');
      const panel = page.get('[data-spatial-tray-panel]');
      expect(panel.get<HTMLButtonElement>('[data-spatial-tray-open]').element.disabled).toBe(true);
      mocks.post.mockResolvedValueOnce(trayNear);
      await panel.findAll('button').find(button => button.text() === 'S’approcher')!.trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenCalledTimes(2);
      expect(mocks.post).toHaveBeenLastCalledWith(`${root}/commands`, expect.objectContaining({ target: traySite.approachCell }),
        { Authorization: 'Bearer token-a' });
      expect(page.find('[data-spatial-tray-dialog]').exists()).toBe(false);
      expect(panel.attributes('data-in-range')).toBe('true');
      await panel.get('[data-spatial-tray-open]').trigger('click');
      const dialog = page.get('[data-spatial-tray-dialog]');
      expect(dialog.findAll('[data-servant-choice]').map(choice => choice.attributes('data-servant-choice')))
        .toEqual(['help', 'watch', 'report', 'pass']);
      expect(dialog.text()).toContain('Écouter sans se faire remarquer.');
      expect(mocks.post).toHaveBeenCalledTimes(2);
      await dialog.get('[data-servant-close]').trigger('click');
      expect(page.find('[data-spatial-tray-dialog]').exists()).toBe(false);
      expect(mocks.post).toHaveBeenCalledTimes(2);
      await page.get('[data-spatial-tray="plateau-fele"]').trigger('click');
      await page.get('[data-spatial-tray-open]').trigger('click');
      mocks.post.mockResolvedValueOnce({ status: 'Applied', view: {
        ...traySite, runRevision: 18, state: 'Resolved', encounter: { ...traySite.encounter, choices: [], requiresPlayerChoice: false },
        result: { choiceId: 'watch', accepted: true, message: 'Elle te confie un indice.', narrativeFragments: [],
          appliedEffects: [{ kind: 'next-majordome-damage-reduction-percent', amount: 50, label: '−50 % lors du prochain affrontement contre lui.' }] },
      } });
      await page.get('[data-servant-choice="watch"]').trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(trayRoute, {
        requestId: expect.any(String), expectedRunRevision: 17, expectedMovementRevision: 3,
        expectedGeometryRevision: 1, choiceId: 'watch',
      }, { Authorization: 'Bearer token-a' });
      expect(page.get('[data-spatial-tray-dialog]').text()).toContain('Lors d’un futur combat contre le Majordome');
      expect(page.get('[data-spatial-tray-dialog]').text()).not.toContain('Éclats réservés');
      expect(page.find('[data-servant-choice]').exists()).toBe(false);
      expect(page.get('[data-spatial-tray]').attributes('data-state')).toBe('Resolved');
    } finally { page.unmount(); }
  });

  it('recovers a lost report response with the persisted receipt, never retrying the choice or playing the report anew', async () => {
    beginTray(true);
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: { SessionMenu: true, RouterLink: true } } });
    try {
      await flushPromises();
      await page.get('[data-spatial-tray]').trigger('click');
      await page.get('[data-spatial-tray-open]').trigger('click');
      mocks.post.mockRejectedValueOnce(new TypeError('Connection interrupted'));
      mocks.get.mockResolvedValueOnce({ run: { ...actualRun, revision: 18 } }).mockResolvedValueOnce(trayNear);
      mocks.getTray.mockResolvedValueOnce({
        ...traySite, runRevision: 18, state: 'Resolved', encounter: { ...traySite.encounter, choices: [], requiresPlayerChoice: false },
        result: { choiceId: 'report', accepted: true, message: 'Elle se souvient du signalement.', narrativeFragments: [], appliedEffects: [] },
      });
      await page.get('[data-servant-choice="report"]').trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenCalledTimes(2);
      expect(page.get('[data-spatial-tray-dialog]').text()).toContain('Elle se souvient du signalement.');
      expect(page.get('[data-spatial-tray-dialog]').text()).not.toContain('Le Majordome approche');
      expect(page.get('[data-spatial-tray-dialog]').text()).not.toContain('Journal · Relations');
      expect(page.find('[data-servant-choice]').exists()).toBe(false);
      expect(mocks.update).toHaveBeenLastCalledWith(expect.objectContaining({
        spatialTray: expect.objectContaining({ id: 'plateau-fele', cue: 'offstage' }),
      }));
    } finally { page.unmount(); }
  });

  it('re-reads a resolved pass choice with no receipt entries, without offering or dispatching it twice', async () => {
    mocks.get.mockResolvedValueOnce({ run: actualRun }).mockResolvedValueOnce({ encounters: [] }).mockRejectedValueOnce(noCamp());
    mocks.post.mockResolvedValueOnce(trayNear);
    mocks.getTray.mockResolvedValueOnce({
      ...traySite, runRevision: 17, state: 'Resolved', encounter: { ...traySite.encounter, choices: [], requiresPlayerChoice: false },
      result: { choiceId: 'pass', accepted: true, message: 'Vous reprenez la traversée.', narrativeFragments: [], appliedEffects: null },
    });
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: { SessionMenu: true, RouterLink: true } } });
    try {
      await flushPromises();
      expect(page.find('[data-spatial-tray-dialog]').exists()).toBe(false);
      await page.get('[data-spatial-tray]').trigger('click');
      expect(page.get('[data-spatial-tray-open]').text()).toBe('Relire le résultat');
      await page.get('[data-spatial-tray-open]').trigger('click');
      expect(page.get('[data-spatial-tray-dialog]').text()).toContain('Vous reprenez la traversée.');
      expect(page.find('[data-servant-choice]').exists()).toBe(false);
      expect(mocks.post).toHaveBeenCalledTimes(1);
    } finally { page.unmount(); }
  });

  const leftCache = { anchorId: 'cache-west', cell: { column: 56, row: 75 }, state: 'Available', range: .75, amount: 15 };
  const rightCache = { anchorId: 'cache-east', cell: { column: 48, row: 72 }, state: 'Available', range: .75, amount: 15 };
  const cacheList = { runRevision: 17, caches: [leftCache, rightCache] };
  const cacheTaken = { runRevision: 18, caches: [{ ...leftCache, state: 'Collected' }, rightCache] };
  const atCache = { ...actualPosition, ...leftCache.cell, lastReachedCell: leftCache.cell, revision: 3 };
  const cacheRoute = `${root}/hall-caches`;
  function openCaches(near = false) {
    mocks.get.mockResolvedValueOnce({ run: actualRun }).mockResolvedValueOnce({ encounters: [] }).mockRejectedValueOnce(noCamp());
    mocks.getCaches.mockResolvedValue(cacheList);
    mocks.post.mockResolvedValueOnce(near ? atCache : actualPosition);
    return mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: {
      SessionMenu: true, RouterLink: true, teleport: true,
      RoomPassage: { name: 'CacheFilmFixture', template: '<div />' },
    } } });
  }

  it('shows only server caches, approaches without picking up, then collects one and plays Mina once without crediting a wallet', async () => {
    const page = openCaches();
    try {
      await flushPromises();
      expect(mocks.getCaches).toHaveBeenCalledExactlyOnceWith(cacheRoute, { Authorization: 'Bearer token-a' });
      await page.get('[data-spatial-cache="cache-west"]').trigger('click');
      const panel = page.get('[data-spatial-cache-panel]');
      expect(panel.get<HTMLButtonElement>('[data-spatial-cache-collect]').element.disabled).toBe(true);
      expect(mocks.post).toHaveBeenCalledTimes(1);
      expect(mocks.update).toHaveBeenLastCalledWith(expect.objectContaining({
        spatialCaches: expect.arrayContaining([expect.objectContaining({ id: 'cache-west', point: { x: 2.125, z: 8.875 } })]),
      }));
      mocks.post.mockResolvedValueOnce(atCache);
      await panel.findAll('button').find(button => button.text() === 'S’approcher')!.trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(`${root}/commands`, expect.objectContaining({ target: leftCache.cell }),
        { Authorization: 'Bearer token-a' });
      expect(mocks.post).toHaveBeenCalledTimes(2);
      expect(page.find('[data-spatial-cache-film]').exists()).toBe(false);
      expect(panel.attributes('data-in-range')).toBe('true');
      mocks.post.mockResolvedValueOnce({ status: 'Applied', view: cacheTaken });
      await panel.get('[data-spatial-cache-collect]').trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(`${cacheRoute}/cache-west/collect`, {
        requestId: expect.any(String), expectedRunRevision: 17, expectedMovementRevision: 3, expectedGeometryRevision: 1,
      }, { Authorization: 'Bearer token-a' });
      expect(page.get('[data-spatial-cache-film]').attributes('variant')).toBe('treasure');
      expect(page.find('[data-spatial-cache="cache-west"]').exists()).toBe(false);
      expect(page.find('[data-spatial-cache="cache-east"]').exists()).toBe(true);
      expect(page.get('[data-spatial-cache-credit="pending"]').text()).toContain('Crédit en attente de confirmation.');
      await page.findComponent({ name: 'CacheFilmFixture' }).vm.$emit('finish');
      expect(page.find('[data-spatial-cache-film]').exists()).toBe(false);
      expect(mocks.get.mock.calls.some(call => /player|wallet/.test(call[0]))).toBe(false);
      expect(mocks.post).toHaveBeenCalledTimes(3);
    } finally { page.unmount(); }
  });

  it.each([{ status: 'Replayed', reduced: false }, { status: 'Applied', reduced: true }])(
    'does not play the cache film for $status with reduced motion=$reduced', async ({ status: cacheStatus, reduced }) => {
      mocks.motion = reduced;
      const page = openCaches(true);
      try {
        await flushPromises();
        await page.get('[data-spatial-cache="cache-west"]').trigger('click');
        mocks.post.mockResolvedValueOnce({ status: cacheStatus, view: cacheTaken });
        await page.get('[data-spatial-cache-collect]').trigger('click');
        await flushPromises();
        expect(page.find('[data-spatial-cache-film]').exists()).toBe(false);
        expect(page.get('[data-spatial-cache-panel]').attributes('data-state')).toBe('Collected');
        expect(page.find('[data-spatial-cache-collect]').exists()).toBe(false);
        expect(mocks.post).toHaveBeenCalledTimes(2);
      } finally { page.unmount(); }
    },
  );

  it('re-reads a lost cache response without retrying the pick-up', async () => {
    const page = openCaches(true);
    try {
      await flushPromises();
      await page.get('[data-spatial-cache="cache-west"]').trigger('click');
      mocks.getCaches.mockResolvedValueOnce(cacheList).mockResolvedValueOnce(cacheTaken);
      mocks.post.mockRejectedValueOnce(new TypeError('Connection interrupted'));
      mocks.get.mockResolvedValueOnce({ run: { ...actualRun, revision: 18 } }).mockResolvedValueOnce(atCache);
      await page.get('[data-spatial-cache-collect]').trigger('click');
      await flushPromises();
      expect(page.find('[data-spatial-cache-film]').exists()).toBe(false);
      expect(page.get('[data-spatial-cache-panel]').attributes('data-state')).toBe('Collected');
      expect(page.get('[data-spatial-cache-credit]').text()).toContain('Crédit en attente');
      expect(mocks.post).toHaveBeenCalledTimes(2);
    } finally { page.unmount(); }
  });

  it('restores a collected cache after reloading without offering to collect it or opening a film', async () => {
    const page = openCaches(true);
    mocks.getCaches.mockResolvedValueOnce(cacheTaken);
    try {
      await flushPromises();
      expect(page.find('[data-spatial-cache="cache-west"]').exists()).toBe(false);
      expect(page.find('[data-spatial-cache="cache-east"]').exists()).toBe(true);
      expect(page.get('[data-spatial-cache-credit]').text()).toContain('Crédit en attente');
      expect(page.find('[data-spatial-cache-film]').exists()).toBe(false);
      expect(mocks.post).toHaveBeenCalledTimes(1);
    } finally { page.unmount(); }
  });

  const echoRoute = `${root}/palace`;
  const echoFirst = { landmark: 'First', cell: { column: 56, row: 75 }, range: .75, discovered: false };
  const echoSecond = { landmark: 'Second', cell: { column: 48, row: 72 }, range: .75, discovered: false };
  const echoMood = { version: 2, theme: 'deuil', name: 'Deuil', intensity: 3, notice: 'Le Palais change.',
    activity: 'Le Palais est en deuil', history: [] as string[],
    offers: [{ id: 'real-offer', title: 'Un véritable choix', choices: [{ id: 'read', label: 'Lire' }] }],
  };
  const echoView = { runRevision: 17, sites: [echoFirst, echoSecond], ambience: echoMood };
  const echoSeen = { ...echoView, runRevision: 18, sites: [{ ...echoFirst, discovered: true }, echoSecond],
    ambience: { ...echoMood, history: ['Une inscription vérifiée.'] } };
  const echoPosition = { ...actualPosition, ...echoFirst.cell, lastReachedCell: echoFirst.cell, revision: 3 };

  it('approaches and inspects a real Echo landmark explicitly, then sends the authoritative choice only through the scoped API', async () => {
    mocks.get.mockResolvedValueOnce({ run: actualRun }).mockResolvedValueOnce({ encounters: [] }).mockRejectedValueOnce(noCamp());
    mocks.getPalace.mockResolvedValue(echoView);
    mocks.post.mockResolvedValueOnce(actualPosition);
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: { SessionMenu: true, RouterLink: true, teleport: true } } });
    try {
      await flushPromises();
      expect(mocks.getPalace).toHaveBeenCalledExactlyOnceWith(echoRoute, { Authorization: 'Bearer token-a' });
      await page.get('[data-spatial-echo-site="First"]').trigger('click');
      const panel = page.get('[data-spatial-echo-panel]');
      expect(panel.get<HTMLButtonElement>('[data-spatial-echo-inspect]').element.disabled).toBe(true);
      mocks.post.mockResolvedValueOnce(echoPosition);
      await panel.findAll('button').find(button => button.text() === 'S’approcher')!.trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenCalledTimes(2);
      expect(mocks.post).toHaveBeenLastCalledWith(`${root}/commands`, expect.objectContaining({ target: echoFirst.cell }),
        { Authorization: 'Bearer token-a' });
      expect(page.find('[data-spatial-echo-dialog] .state').exists()).toBe(false);
      expect(panel.attributes('data-in-range')).toBe('true');
      mocks.post.mockResolvedValueOnce({ status: 'Applied', view: echoSeen });
      await panel.get('[data-spatial-echo-inspect]').trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(`${echoRoute}/discoveries`, {
        requestId: expect.any(String), landmark: 'First', expectedRunRevision: 17, expectedMovementRevision: 3, expectedGeometryRevision: 1,
      }, { Authorization: 'Bearer token-a' });
      const dialog = page.get('[data-spatial-echo-dialog]');
      expect(dialog.text()).toContain('Une inscription vérifiée.');
      expect(panel.attributes('data-discovered')).toBe('true');
      const chosen = { ...echoSeen.ambience, offers: [], nextStep: 'Poursuis vers le seuil.', lastInteraction: 'La lecture est enregistrée.' };
      mocks.getPalace.mockResolvedValueOnce(echoSeen);
      mocks.post.mockResolvedValueOnce({ status: 'Applied', runRevision: 19, ambience: chosen });
      await dialog.get('[data-echo-offer="real-offer"][data-echo-choice="read"]').trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(`${echoRoute}/choices`, {
        requestId: expect.any(String), offerId: 'real-offer', choiceId: 'read',
        expectedRunRevision: 18, expectedMovementRevision: 3, expectedGeometryRevision: 1,
      }, { Authorization: 'Bearer token-a' });
      await vi.waitFor(() => {
        expect(mocks.update).toHaveBeenLastCalledWith(expect.objectContaining({ ambience: chosen }));
        const current = page.get('[data-spatial-echo-dialog]');
        expect(current.text()).toContain('La lecture est enregistrée.');
        expect(current.text()).toContain('Poursuis vers le seuil.');
      });
    } finally { page.unmount(); }
  });

  it.each([false, true])('shows the sealed Fête letter after a saved rest (response lost: %s)', async (lost) => {
    const cell = { column: 21, row: 44 };
    const position = { ...actualPosition, ...cell, lastReachedCell: cell };
    const camp = { siteId: 'feu-du-hall', approachCell: cell, range: 1.25, used: false, recoveryPercent: 25, runRevision: 17 };
    const restedCamp = { ...camp, used: true, runRevision: 18 };
    const before = { ...echoView, ambience: { ...echoMood, theme: 'fete', offers: [], nextStep: 'Rejoins le feu sans ouvrir le pli.' } };
    const after = { ...before, runRevision: 18, ambience: { ...before.ambience, offers: [{
      id: 'fire', title: 'Au feu, Thomas reconnaît son écriture.',
      choices: [{ id: 'open', label: 'Ouvrir le pli' }, { id: 'keep', label: 'Garder le sceau intact' }],
    }] } };
    const rested = { ...actualRun, revision: 18, party: { members: [
      { ...actualParty[0], currentVitality: 55 }, ...actualParty.slice(1),
    ] } };
    mocks.get.mockResolvedValueOnce({ run: actualRun }).mockResolvedValueOnce({ encounters: [] }).mockResolvedValueOnce(camp);
    mocks.getPalace.mockResolvedValueOnce(before).mockResolvedValue(after);
    mocks.post.mockResolvedValueOnce(position);
    if (lost) {
      mocks.post.mockRejectedValueOnce(new Error('Connexion interrompue après enregistrement'));
      mocks.get.mockResolvedValueOnce({ run: rested }).mockResolvedValueOnce(position).mockResolvedValueOnce(restedCamp);
    } else {
      mocks.post.mockResolvedValueOnce({ status: 'Rested', site: restedCamp, run: rested });
    }
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: {
      SessionMenu: true, RouterLink: true, teleport: true,
      RoomPassage: { name: 'RestFilmFixture', template: '<button data-test-rest-film>Terminer</button>' },
    } } });
    try {
      await flushPromises();
      await page.get('[data-spatial-rest="feu-du-hall"]').trigger('click');
      const panel = page.get('[data-spatial-rest-panel]');
      await panel.findAll('button').find(button => button.text() === 'Se reposer')!.trigger('click');
      await flushPromises();
      expect(panel.attributes('data-used')).toBe('true');
      expect(page.get('[data-spatial-party="live"]').text()).toContain('55 / 66 PV');
      expect(page.find('[data-test-rest-film]').exists()).toBe(!lost);
      if (!lost) {
        page.findComponent({ name: 'RestFilmFixture' }).vm.$emit('finish');
        await flushPromises();
      }
      await page.get('button[aria-label*="Écho du Palais"]').trigger('click');
      const dialog = page.get('[data-spatial-echo-dialog]');
      expect(dialog.get('[data-echo-offer="fire"][data-echo-choice="open"]').text()).toBe('Ouvrir le pli');
      expect(dialog.get('[data-echo-offer="fire"][data-echo-choice="keep"]').text()).toBe('Garder le sceau intact');
      expect(mocks.getPalace).toHaveBeenLastCalledWith(echoRoute, { Authorization: 'Bearer token-a' });
      expect(mocks.post.mock.calls.map(call => call[0])).toEqual([`${root}/session`, `${root}/rest`]);
    } finally { page.unmount(); }
  });

  it('restores a discovered Palier repère on reload and reopens the existing mood with no new mutation', async () => {
    const palier = { ...actualRun, revision: 20, currentRoom: { ...actualRun.currentRoom, catalogRoomKey: 'room.palier', catalogName: 'Le Palier' } };
    const first = { landmark: 'First', cell: { column: 48, row: 72 }, range: .75, discovered: true };
    const second = { landmark: 'Second', cell: { column: 49, row: 71 }, range: .75, discovered: false };
    const persisted = { runRevision: 20, sites: [first, second], ambience: { ...echoMood, offers: [], history: ['Une mémoire confirmée.'] } };
    mocks.loadPalier.mockResolvedValueOnce({ dispose: vi.fn() });
    mocks.get.mockResolvedValueOnce({ run: palier });
    mocks.getPalace.mockResolvedValue(persisted);
    mocks.post.mockResolvedValueOnce({ ...actualPosition, layoutKey: 'palier.spatial.1', row: 72, lastReachedCell: first.cell });
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId, roomCatalogKey: 'room.palier' },
      global: { stubs: { SessionMenu: true, RouterLink: true, teleport: true } } });
    try {
      await vi.waitFor(() => expect(page.find('[data-spatial-echo-site="First"]').exists()).toBe(true));
      expect(mocks.getPalace).toHaveBeenCalledExactlyOnceWith(echoRoute, { Authorization: 'Bearer token-a' });
      expect(mocks.getTray).not.toHaveBeenCalled();
      expect(mocks.getGround).not.toHaveBeenCalled();
      expect(mocks.getCaches).not.toHaveBeenCalled();
      expect(page.find('[data-spatial-echo-dialog] .state').exists()).toBe(false);
      await page.get('[data-spatial-echo-site="First"]').trigger('click');
      expect(page.get('[data-spatial-echo-inspect]').text()).toBe('Relire l’Écho');
      await page.get('[data-spatial-echo-inspect]').trigger('click');
      await flushPromises();
      expect(page.get('[data-spatial-echo-dialog]').text()).toContain('Une mémoire confirmée.');
      expect(page.find('[data-echo-choice]').exists()).toBe(false);
      expect(mocks.post).toHaveBeenCalledExactlyOnceWith(`${root}/session`, {}, { Authorization: 'Bearer token-a' });
    } finally { page.unmount(); }
  });

  it('does not send an Echo choice for a new revision that the player has not reviewed', async () => {
    mocks.get.mockResolvedValueOnce({ run: actualRun }).mockResolvedValueOnce({ encounters: [] }).mockRejectedValueOnce(noCamp());
    mocks.getPalace.mockResolvedValueOnce(echoView).mockResolvedValueOnce(echoSeen);
    mocks.post.mockResolvedValueOnce(actualPosition);
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: runId }, global: { stubs: { SessionMenu: true, RouterLink: true, teleport: true } } });
    try {
      await flushPromises();
      await page.get('[data-spatial-echo-trigger]').trigger('click');
      await page.get('[data-echo-choice="read"]').trigger('click');
      await flushPromises();
      expect(page.get('[data-spatial-echo-dialog]').text()).toContain('Vérifie le nouvel état avant de choisir.');
      expect(mocks.post).toHaveBeenCalledExactlyOnceWith(`${root}/session`, {}, { Authorization: 'Bearer token-a' });
    } finally { page.unmount(); }
  });

  const merchantRoute = `${root}/merchant`;
  const merchantCell = { column: 19, row: 72 };
  const merchantPosition = { ...actualPosition, ...merchantCell, lastReachedCell: merchantCell };
  const sellingItem = '2616c405-07d0-468a-81de-8140971275fa';
  const merchantAvailable = {
    siteId: 'comptoir-du-hall', approachCell: merchantCell, range: 1.25, canInteract: true, runRevision: 17,
    state: 'available', purchase: { definitionKey: 'item.test', displayName: 'Un remède du Hall', price: 12, description: 'Un effet publié au Catalogue.' },
    sales: [{ itemId: sellingItem, displayName: 'Objet de la besace', price: 5 }],
    pendingAttemptId: null, lastTrade: null,
  };
  const merchantTraded = {
    ...merchantAvailable, runRevision: 18, state: 'traded', purchase: null, sales: [], lastTrade: { action: 'buy', price: 12 },
  };
  const merchantPending = {
    ...merchantAvailable, runRevision: 18, state: 'pending', purchase: null, sales: [],
    pendingAttemptId: 'c667ef39-34f0-4b6a-9df5-94e26210c92a',
  };
  const mountMerchant = () => mount(HallSpatialPreviewPage, { props: { runInstanceId: runId },
    global: { stubs: { SessionMenu: true, RouterLink: true, teleport: true } } });
  function bootMerchant(view: object, position = merchantPosition) {
    mocks.motion = true;
    mocks.get.mockImplementation(async (path: string) => {
      if (path === `/api/v2/runs/${runId}`) return { run: actualRun };
      if (path === `${root}/encounters`) return { encounters: [] };
      if (path === `${root}/session`) return position;
      throw new HttpError('', 404, null);
    });
    mocks.getMerchant.mockResolvedValue(view);
    mocks.post.mockResolvedValueOnce(position);
    return mountMerchant();
  }
  async function openMerchantView(page: ReturnType<typeof mountMerchant>) {
    await flushPromises();
    await page.get('[data-spatial-merchant]').trigger('click');
    await page.get('[data-spatial-merchant-open]').trigger('click');
    await flushPromises();
    return page.get('[data-spatial-merchant-dialog]');
  }
  async function merchantTab(page: ReturnType<typeof mountMerchant>, name: string) {
    await page.get('[data-spatial-merchant-dialog]').findAll('.merchant__tabs button')
      .find(button => button.text() === name)!.trigger('click');
  }

  it('only approaches the authoritative cart cell, never spends on select, approach, open, or close', async () => {
    const page = bootMerchant({ ...merchantAvailable, canInteract: false }, actualPosition);
    try {
      await flushPromises();
      expect(mocks.update).toHaveBeenLastCalledWith(expect.objectContaining({ merchant: false, spatialMerchant: {
        id: 'comptoir-du-hall', approach: { x: -7.125, z: 8.125 },
      } }));
      await page.get('[data-spatial-merchant]').trigger('click');
      const panel = page.get('[data-spatial-merchant-panel]');
      expect(panel.attributes('data-in-range')).toBe('false');
      expect(page.find('[data-spatial-merchant-open]').exists()).toBe(false);
      mocks.post.mockResolvedValueOnce({ ...merchantPosition, revision: 2 });
      await panel.findAll('button').find(button => button.text() === 'S’approcher')!.trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(`${root}/commands`, expect.objectContaining({ target: merchantCell }),
        { Authorization: 'Bearer token-a' });
      mocks.getMerchant.mockResolvedValue(merchantAvailable);
      await page.get('[data-spatial-merchant-open]').trigger('click');
      await flushPromises();
      expect(page.get('[data-spatial-merchant-dialog]').text()).toContain('La marchande du Palais');
      await page.get('[data-spatial-merchant-close]').trigger('click');
      expect(page.find('[data-spatial-merchant-dialog]').exists()).toBe(false);
      expect(mocks.post).toHaveBeenCalledTimes(2);
    } finally { page.unmount(); }
  });

  it('resubmits only the exact same scoped order after a timeout and an explicit retry', async () => {
    const page = bootMerchant(merchantAvailable);
    try {
      await openMerchantView(page);
      await merchantTab(page, 'Acheter');
      expect(page.get('[data-spatial-merchant-dialog]').text()).toContain('Un remède du Hall');
      expect(page.get('[data-spatial-merchant-dialog]').text()).toContain('Un effet publié au Catalogue.');
      expect(page.get('[data-spatial-merchant-dialog]').text()).toContain('Un seul échange par salle.');
      mocks.post.mockRejectedValueOnce(new TypeError('réseau'));
      await page.get('[data-spatial-merchant-confirm="buy"]').trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenCalledTimes(2);
      expect(page.find('[data-spatial-merchant-receipt]').exists()).toBe(false);
      const submitted = mocks.post.mock.calls[1]![1];
      expect(submitted).toEqual({ requestId: expect.any(String), expectedRunRevision: 17,
        expectedMovementRevision: 1, expectedGeometryRevision: 1, action: 'buy' });
      mocks.getMerchant.mockResolvedValue(merchantTraded);
      mocks.post.mockResolvedValueOnce({ status: 'Replayed', view: merchantTraded, run: { ...actualRun, revision: 18 } });
      await page.get('[data-spatial-merchant-retry]').trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenCalledTimes(3);
      expect(mocks.post).toHaveBeenLastCalledWith(merchantRoute, submitted, { Authorization: 'Bearer token-a' });
      expect(page.get('[data-spatial-merchant-receipt]').text()).toContain('Achat confirmé · 12 éclats');
      await page.get('[data-spatial-merchant-close]').trigger('click');
      await page.get('[data-spatial-merchant-open]').trigger('click');
      await flushPromises();
      expect(page.get('[data-spatial-merchant-receipt]').exists()).toBe(true);
      await merchantTab(page, 'Acheter');
      expect(page.find('[data-spatial-merchant-confirm]').exists()).toBe(false);
      expect(mocks.post).toHaveBeenCalledTimes(3);
    } finally { page.unmount(); }
  });

  it('recovers a durable attempt on reopen without buying again or displaying it as confirmed', async () => {
    const page = bootMerchant(merchantPending);
    try {
      await openMerchantView(page);
      expect(page.find('[data-spatial-merchant-receipt]').exists()).toBe(false);
      expect(page.get('[data-spatial-merchant-dialog]').text()).toContain('en attente de confirmation');
      expect(mocks.post).toHaveBeenCalledTimes(1);
      mocks.getMerchant.mockResolvedValue(merchantTraded);
      mocks.post.mockResolvedValueOnce({ status: 'Purchased', view: merchantTraded, run: { ...actualRun, revision: 18 } });
      await page.get('[data-spatial-merchant-recover]').trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(`${merchantRoute}/recover`,
        { attemptId: merchantPending.pendingAttemptId }, { Authorization: 'Bearer token-a' });
      expect(page.get('[data-spatial-merchant-receipt]').text()).toContain('Achat confirmé');
    } finally { page.unmount(); }
  });

  it('reopens the authoritative pending purchase after a reload without opening the Hall session or a Watcher reward first', async () => {
    mocks.motion = true;
    const pendingRun = { ...actualRun, revision: 18, spatialMerchantAttemptId: merchantPending.pendingAttemptId };
    mocks.get.mockImplementation(async (path: string) => {
      if (path === `/api/v2/runs/${runId}`) return { run: pendingRun };
      if (path === `${root}/encounters`) return { encounters: [] };
      throw new HttpError('', 404, null);
    });
    mocks.getMerchant.mockResolvedValue(merchantPending);
    const page = mountMerchant();
    try {
      await flushPromises();
      expect(page.get('[data-spatial-merchant-recover]').exists()).toBe(true);
      expect(page.find('[data-spatial-merchant-receipt]').exists()).toBe(false);
      expect(mocks.post).not.toHaveBeenCalled();
      expect(mocks.get.mock.calls.some(([path]) => path.endsWith('/battle'))).toBe(false);
      mocks.getMerchant.mockResolvedValue(merchantTraded);
      mocks.post.mockResolvedValueOnce({ status: 'Replayed', view: merchantTraded,
        run: { ...actualRun, revision: 18, spatialMerchantAttemptId: null } }).mockResolvedValueOnce(merchantPosition);
      await page.get('[data-spatial-merchant-recover]').trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenNthCalledWith(1, `${merchantRoute}/recover`,
        { attemptId: merchantPending.pendingAttemptId }, { Authorization: 'Bearer token-a' });
      expect(mocks.post).toHaveBeenNthCalledWith(2, `${root}/session`, {}, { Authorization: 'Bearer token-a' });
      expect(page.get('[data-spatial-merchant-receipt]').text()).toContain('Achat confirmé');
      expect(status(page).attributes('data-server-room')).toBe(roomId);
    } finally { page.unmount(); }
  });

  it('uses the exact sale item and shows insufficient funds without a successful receipt', async () => {
    const page = bootMerchant(merchantAvailable);
    try {
      await openMerchantView(page);
      await merchantTab(page, 'Acheter');
      mocks.post.mockResolvedValueOnce({ status: 'InsufficientFunds', view: merchantAvailable });
      await page.get('[data-spatial-merchant-confirm="buy"]').trigger('click');
      await flushPromises();
      expect(page.get('[data-spatial-merchant-dialog]').text()).toContain('Solde insuffisant');
      expect(page.find('[data-spatial-merchant-receipt]').exists()).toBe(false);
      await merchantTab(page, 'Vendre');
      const sold = { ...merchantTraded, lastTrade: { action: 'sell', price: 5 } };
      mocks.getMerchant.mockResolvedValueOnce(merchantAvailable).mockResolvedValue(sold);
      mocks.post.mockResolvedValueOnce({ status: 'Sold', view: sold, run: { ...actualRun, revision: 18 } });
      await page.get('[data-spatial-merchant-confirm="sell"]').trigger('click');
      await flushPromises();
      expect(mocks.post).toHaveBeenLastCalledWith(merchantRoute, expect.objectContaining({ action: 'sell', itemId: sellingItem }),
        { Authorization: 'Bearer token-a' });
      expect(page.get('[data-spatial-merchant-receipt]').text()).toContain('Vente confirmée · 5 éclats');
    } finally { page.unmount(); }
  });

  it('fails closed for malformed opt-in instead of opening the local demo', async () => {
    window.history.replaceState({}, '', '/run/invalide/hall');
    const page = mount(HallSpatialPreviewPage, { props: { runInstanceId: 'invalide' }, global: { stubs: { SessionMenu: true, RouterLink: true } } });
    try {
      await flushPromises();
      expect(status(page).text()).toContain('Identifiant de traversée invalide');
      expect(mocks.get).not.toHaveBeenCalled();
      expect(mocks.post).not.toHaveBeenCalled();
      expect(mocks.update).toHaveBeenLastCalledWith(expect.objectContaining({ party: [], merchant: false }));
    } finally { page.unmount(); }
  });
});
