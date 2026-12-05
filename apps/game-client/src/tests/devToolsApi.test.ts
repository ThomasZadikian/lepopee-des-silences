import { beforeEach, describe, expect, it, vi } from 'vitest';

import { HttpError, httpRequest } from '../shared/api/httpClient';
import { devToolsApi } from '../features/devtools/api/devToolsApi';

vi.mock('../shared/api/httpClient', async () => {
  class MockHttpError extends Error {
    public readonly status: number;
    public readonly body: unknown;

    public constructor(message: string, status: number, body: unknown) {
      super(message);
      this.name = 'HttpError';
      this.status = status;
      this.body = body;
    }
  }

  return {
    HttpError: MockHttpError,
    httpRequest: vi.fn(),
  };
});

describe('devToolsApi', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(httpRequest).mockResolvedValue({});
  });

  it('sends the devtools token header', async () => {
    await devToolsApi.getStatus('local-token');

    expect(httpRequest).toHaveBeenCalledWith('/api/dev/v2/status', {
      method: 'GET',
      headers: {
        'X-Leds-DevTools-Token': 'local-token',
      },
    });
  });

  it('posts action payloads to backend devtools endpoints', async () => {
    await devToolsApi.advanceRooms('local-token', 'run-1', 4);

    expect(httpRequest).toHaveBeenCalledWith(
      '/api/dev/v2/runs/run-1/advance-rooms',
      expect.objectContaining({
        method: 'POST',
        body: JSON.stringify({ count: 4 }),
        headers: expect.objectContaining({
          'X-Leds-DevTools-Token': 'local-token',
        }),
      }),
    );
  });

  it('posts item grant payloads to the besace endpoint', async () => {
    await devToolsApi.addItem('local-token', 'run-1', 'item.the-seuil', 3);

    expect(httpRequest).toHaveBeenCalledWith(
      '/api/dev/v2/runs/run-1/items/add',
      expect.objectContaining({
        method: 'POST',
        body: JSON.stringify({ itemDefinitionKey: 'item.the-seuil', quantity: 3 }),
        headers: expect.objectContaining({
          'X-Leds-DevTools-Token': 'local-token',
        }),
      }),
    );
  });

  it('unlocks skills only through the sandbox run endpoint', async () => {
    await devToolsApi.unlockSkill('local-token', 'run-1', 'character-1', 'skill.writer.touch');

    expect(httpRequest).toHaveBeenCalledWith(
      '/api/dev/v2/runs/run-1/characters/character-1/skills/skill.writer.touch/unlock',
      expect.objectContaining({
        method: 'POST',
        headers: expect.objectContaining({
          'X-Leds-DevTools-Token': 'local-token',
        }),
      }),
    );
  });

  it('starts a combat scenario with the requested risk tier', async () => {
    await devToolsApi.startCombatScenario('local-token', 'run-1', 'Fatal');

    expect(httpRequest).toHaveBeenCalledWith(
      '/api/dev/v2/runs/run-1/combat-scenarios/start',
      expect.objectContaining({
        method: 'POST',
        body: JSON.stringify({ riskTier: 'Fatal' }),
        headers: expect.objectContaining({
          'X-Leds-DevTools-Token': 'local-token',
        }),
      }),
    );
  });

  it.each([
    [401, 'Session expirée'],
    [403, 'vérifie le jeton local'],
    [404, 'Relance le jeu avec le script de développement'],
  ])('explains why the status request failed (%i)', async (status, message) => {
    vi.mocked(httpRequest).mockRejectedValueOnce(new HttpError('Unavailable', status, null));
    await expect(devToolsApi.getStatus('bad-token')).rejects.toThrow(message);
  });

  it('explains why a suspended run cannot be mutated', async () => {
    vi.mocked(httpRequest).mockRejectedValueOnce(new HttpError('Conflict', 409, null));
    await expect(devToolsApi.advanceRoom('local-token', 'run-7')).rejects.toThrow('traversée n’est plus active');
  });

  it('does not report a missing run as a disabled DevTools server', async () => {
    vi.mocked(httpRequest).mockRejectedValueOnce(new HttpError('Run not found', 404, null));
    await expect(devToolsApi.advanceRoom('local-token', 'missing')).rejects.toThrow('Run not found');
  });
});
