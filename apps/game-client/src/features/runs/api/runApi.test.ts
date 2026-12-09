import { describe, expect, it, vi, beforeEach } from 'vitest';
import { runApi } from './runApi';
import { getAccessToken } from '../../account/authSession';

vi.mock('../../account/authSession', () => ({ getAccessToken: vi.fn() }));
import { gameEngineApi } from '../../../shared/api/gameEngineApi';

vi.mock('../../../shared/api/gameEngineApi', () => ({
  gameEngineApi: {
    post: vi.fn(),
    postWithHeaders: vi.fn(),
    get: vi.fn(),
    getWithHeaders: vi.fn(),
  },
}));

describe('runApi', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('resets a developer sandbox with the authenticated character', async () => {
    vi.mocked(gameEngineApi.postWithHeaders).mockResolvedValueOnce({} as any);

    await runApi.resetDeveloperSandbox('character-2', 'access-token');

    expect(gameEngineApi.postWithHeaders).toHaveBeenCalledWith(
      '/api/dev/v2/sandboxes/reset',
      { characterId: 'character-2' },
      { Authorization: 'Bearer access-token' },
    );
  });

  it('asks the server for the selected test attack without changing the user or profile', async () => {
    await runApi.resetDeveloperSandbox('character-2', 'access-token', 'area');
    expect(gameEngineApi.postWithHeaders).toHaveBeenCalledWith(
      '/api/dev/v2/sandboxes/reset',
      { characterId: 'character-2', scenario: 'area' },
      { Authorization: 'Bearer access-token' },
    );
  });

  it('posts the configured party in the same authenticated request as the character', async () => {
    const setup = { heroTalent: 'talent-rafale', reinforcedParty: true,
      enemies: [{ kind: 'boss', level: 7, rarity: 'Legendary' }] } as const;
    await runApi.resetDeveloperSandbox('character-2', 'access-token',
      { ...setup, enemies: [...setup.enemies] });
    expect(gameEngineApi.postWithHeaders).toHaveBeenCalledWith(
      '/api/dev/v2/sandboxes/reset', { characterId: 'character-2', setup },
      { Authorization: 'Bearer access-token' },
    );
  });

  it('finds the current developer sandbox with the access token', async () => {
    vi.mocked(gameEngineApi.getWithHeaders).mockResolvedValueOnce({ run: null });

    await runApi.getDeveloperSandbox('character/2', 'access-token');

    expect(gameEngineApi.getWithHeaders).toHaveBeenCalledWith(
      '/api/dev/v2/sandboxes/current?characterId=character%2F2',
      { Authorization: 'Bearer access-token' },
    );
  });

  it('startRun sends the account and selected character identifiers', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});
    await runApi.startRun('player-1', 'character-2');
    expect(gameEngineApi.post).toHaveBeenCalledWith('/api/v2/runs', {
      playerId: 'player-1',
      characterId: 'character-2',
    });
  });

  it('keeps character selection optional for legacy and difficulty calls', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValue({});

    await runApi.startRun('demo-player');
    await runApi.startRun('demo-player', undefined, 3);

    expect(gameEngineApi.post).toHaveBeenNthCalledWith(1, '/api/v2/runs', {
      playerId: 'demo-player',
    });
    expect(gameEngineApi.post).toHaveBeenNthCalledWith(2, '/api/v2/runs', {
      playerId: 'demo-player',
      difficultyLevel: 3,
    });
  });

  it('sends an authenticated lantern start and uses the selected branch without navigating', async () => {
    vi.mocked(getAccessToken).mockReturnValueOnce('session-token');
    await runApi.startRun('player-1', 'character-2', undefined, true);
    expect(gameEngineApi.postWithHeaders).toHaveBeenCalledWith('/api/v2/runs', {
      playerId: 'player-1', characterId: 'character-2', bringThresholdLantern: true,
    }, { Authorization: 'Bearer session-token' });
    await runApi.useThresholdLantern('run-1', 'node-1');
    expect(gameEngineApi.post).toHaveBeenCalledWith('/api/v2/runs/run-1/threshold-lantern', { nodeId: 'node-1' });
  });

  it('getRun sends GET request', async () => {
    vi.mocked(gameEngineApi.get).mockResolvedValueOnce({});
    await runApi.getRun('run-1');
    expect(gameEngineApi.get).toHaveBeenCalledWith('/api/v2/runs/run-1');
  });

  it('getOpenRun finds the authoritative open run for a player', async () => {
    vi.mocked(gameEngineApi.get).mockResolvedValueOnce({});
    await runApi.getOpenRun('player/1');
    expect(gameEngineApi.get).toHaveBeenCalledWith('/api/v2/runs/open?playerId=player%2F1');
  });

  it('resolveCurrentEvent sends POST request', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});
    await runApi.resolveCurrentEvent('run-1');
    expect(gameEngineApi.post).toHaveBeenCalledWith('/api/v2/runs/run-1/current-event/resolve');
  });

  it('progressRun sends POST request', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});
    await runApi.progressRun('run-1');
    expect(gameEngineApi.post).toHaveBeenCalledWith('/api/v2/runs/run-1/progress');
  });

  it('confirmRoomExit sends POST request', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});
    await runApi.confirmRoomExit('run-1', 'node-1');
    expect(gameEngineApi.post).toHaveBeenCalledWith('/api/v2/runs/run-1/nodes/node-1/exit');
  });

  it('saveAndExitRun sends POST request', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});
    await runApi.saveAndExitRun('run-1');
    expect(gameEngineApi.post).toHaveBeenCalledWith('/api/v2/runs/run-1/save-and-exit');
  });

  it('resumeRun sends POST request', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});
    await runApi.resumeRun('run-1');
    expect(gameEngineApi.post).toHaveBeenCalledWith('/api/v2/runs/run-1/resume');
  });

  it('exitMidRoom sends POST request', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});
    await runApi.exitMidRoom('run-1');
    expect(gameEngineApi.post).toHaveBeenCalledWith('/api/v2/runs/run-1/exit-mid-room');
  });

  it('abandonRun sends POST request', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});
    await runApi.abandonRun('run-1');
    expect(gameEngineApi.post).toHaveBeenCalledWith('/api/v2/runs/run-1/abandon');
  });

  it('getPermanentItemCandidates sends GET request', async () => {
    vi.mocked(gameEngineApi.get).mockResolvedValueOnce({});
    await runApi.getPermanentItemCandidates('run-1');
    expect(gameEngineApi.get).toHaveBeenCalledWith('/api/v2/runs/run-1/permanent-item-candidates');
  });

  it('confirmPermanentItemSelection sends POST with the selected keys', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});
    await runApi.confirmPermanentItemSelection('run-1', ['item.a', 'item.b']);
    expect(gameEngineApi.post).toHaveBeenCalledWith(
      '/api/v2/runs/run-1/permanent-items/confirm',
      { itemDefinitionKeys: ['item.a', 'item.b'] },
    );
  });

  it('confirmPermanentItemSelection can assign an immediate reward to a character', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});
    await runApi.confirmPermanentItemSelection('run-1', ['item.a'], 'character-selected');
    expect(gameEngineApi.post).toHaveBeenCalledWith(
      '/api/v2/runs/run-1/permanent-items/confirm',
      { itemDefinitionKeys: ['item.a'], characterId: 'character-selected' },
    );
  });

  it('removePalaceLaw sends POST to the revoke route', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});
    await runApi.removePalaceLaw('run-1', 'law-echo-v1');
    expect(gameEngineApi.post).toHaveBeenCalledWith(
      '/api/v2/runs/run-1/palace-laws/law-echo-v1/revoke',
    );
  });

  it('useCaliceInfini sends POST to the calice-infini use route', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});
    await runApi.useCaliceInfini('run-1');
    expect(gameEngineApi.post).toHaveBeenCalledWith(
      '/api/v2/runs/run-1/calice-infini/use',
      { targetCombatantId: null },
    );
  });

  const runRequests: { name: string; invoke: () => unknown; request: unknown[] }[] = [
    { name: 'item swap', invoke: () => runApi.swapGroundItem('run-1', 'ground-2', 'held-3'), request: ['/api/v2/runs/run-1/ground-items/ground-2/swap', { heldItemId: 'held-3' }] },
    { name: 'enter a node', invoke: () => runApi.enterNode('run-1', 'node-2'), request: ['/api/v2/runs/run-1/nodes/node-2/enter'] },
    { name: 'sync skills', invoke: () => runApi.syncPartySkills('run-1'), request: ['/api/v2/runs/run-1/sync-skills'] },
    { name: 'sync stats', invoke: () => runApi.syncPartyStats('run-1'), request: ['/api/v2/runs/run-1/sync-stats'] },
    { name: 'targeted Calice', invoke: () => runApi.useCaliceInfini('run-1', 'ally-2'), request: ['/api/v2/runs/run-1/calice-infini/use', { targetCombatantId: 'ally-2' }] },
  ];

  it.each(runRequests)('sends and returns the request for $name', async ({ invoke, request }) => {
    const response = { runId: 'run-1' };
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce(response);

    await expect(invoke()).resolves.toBe(response);
    expect(gameEngineApi.post).toHaveBeenCalledExactlyOnceWith(...request);
  });

  it('returns the API response', async () => {
    const mockResponse = { id: 'run-1', status: 'Active' };
    vi.mocked(gameEngineApi.get).mockResolvedValueOnce(mockResponse);

    const result = await runApi.getRun('run-1');
    expect(result).toEqual(mockResponse);
  });
});
