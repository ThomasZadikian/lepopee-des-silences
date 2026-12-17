import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { clearAuthenticatedSession, getAccessToken, setAuthenticatedSession } from '../../features/account/authSession';
import { httpRequest } from './httpClient';
import { playerApi } from './playerApi';

vi.mock('../config/environment', () => ({
  environment: { gameEngineApiUrl: 'http://localhost:5187', playerApiUrl: 'http://localhost:5189' },
}));

const previous = {
  accountId: 'player-a', sessionId: 'session-a', accessToken: 'expired',
  accessTokenExpiresAtUtc: '2000-01-01T00:00:00Z',
};
const renewed = { ...previous, accessToken: 'renewed', accessTokenExpiresAtUtc: '2099-01-01T00:00:00Z' };
const command = '/api/v2/runs/run-1/party/hero-1/equipment/Neck';
const options = { method: 'POST', body: JSON.stringify({ itemId: 'neck-1' }) };

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } });

beforeEach(() => setAuthenticatedSession(previous));
afterEach(() => { clearAuthenticatedSession(); vi.unstubAllGlobals(); });

describe('renewing the play session', () => {
  it('uses the refresh cookie before sending an expired session’s mutation, without replaying it', async () => {
    const fetch = vi.fn().mockResolvedValueOnce(json(renewed)).mockResolvedValueOnce(json({ equipped: true }));
    vi.stubGlobal('fetch', fetch);

    await expect(httpRequest(command, options)).resolves.toEqual({ equipped: true });
    expect(fetch).toHaveBeenNthCalledWith(1, 'http://localhost:5189/api/v2/account/refresh',
      expect.objectContaining({ method: 'POST', credentials: 'include' }));
    expect(fetch.mock.calls[0]?.[1]?.headers).not.toHaveProperty('Authorization');
    expect(fetch).toHaveBeenNthCalledWith(2, 'http://localhost:5187' + command,
      expect.objectContaining({ ...options, headers: expect.objectContaining({ Authorization: 'Bearer renewed' }) }));
    expect(fetch).toHaveBeenCalledTimes(2);
    expect(getAccessToken()).toBe('renewed');
  });

  it('deduplicates in-flight refreshes and respects another explicit bearer', async () => {
    const fetch = vi.fn()
      .mockImplementation(async (url: string) => url.endsWith('/refresh') ? json(renewed) : json({}));
    vi.stubGlobal('fetch', fetch);

    await Promise.all([
      httpRequest(command, options),
      httpRequest('/api/v2/runs/run-1', { headers: new Headers({ authorization: 'Bearer expired' }) }),
    ]);
    const refreshCalls = fetch.mock.calls.filter(([url]) => url.endsWith('/refresh'));
    expect(refreshCalls).toHaveLength(1);
    expect(fetch.mock.calls.filter(([url]) => !url.endsWith('/refresh')).map(([, init]) => init.headers.Authorization))
      .toEqual(['Bearer renewed', 'Bearer renewed']);
    await httpRequest(command, { ...options, headers: new Headers({ Authorization: 'Bearer another' }) });
    expect(fetch.mock.lastCall?.[1].headers.authorization).toBe('Bearer another');
  });

  it('still permits explicit sign-out after the access token naturally expires', async () => {
    const fetch = vi.fn().mockResolvedValueOnce(json(renewed)).mockResolvedValueOnce(new Response(null, { status: 204 }));
    vi.stubGlobal('fetch', fetch);

    await playerApi.logout('expired');
    expect(fetch.mock.calls.map(([url]) => url)).toEqual([
      'http://localhost:5189/api/v2/account/refresh', 'http://localhost:5189/api/v2/account/logout',
    ]);
    expect(fetch.mock.lastCall?.[1].headers.Authorization).toBe('Bearer renewed');
  });

  it('does not resurrect a session when logout clears state during renewal', async () => {
    let finish!: (value: Response) => void;
    const fetch = vi.fn().mockReturnValueOnce(new Promise<Response>(resolve => { finish = resolve; }));
    vi.stubGlobal('fetch', fetch);

    const waiting = httpRequest(command, options);
    clearAuthenticatedSession();
    finish(json(renewed));
    await expect(waiting).rejects.toThrow('La session a changé');
    expect(fetch).toHaveBeenCalledTimes(1);
    expect(getAccessToken()).toBeNull();
  });

  it('does not send a mutation when renewal is rejected and explains how to recover', async () => {
    const fetch = vi.fn().mockResolvedValueOnce(json({}, 401));
    vi.stubGlobal('fetch', fetch);

    await expect(httpRequest(command, options)).rejects.toThrow('Reconnecte-toi');
    expect(fetch).toHaveBeenCalledTimes(1);
    expect(getAccessToken()).toBeNull();
  });

  it('does not clear local state or send a mutation on a temporary refresh-network failure', async () => {
    const fetch = vi.fn().mockRejectedValueOnce(new TypeError('network'));
    vi.stubGlobal('fetch', fetch);

    await expect(httpRequest(command, options)).rejects.toThrow('Réessaie');
    expect(fetch).toHaveBeenCalledTimes(1);
    expect(getAccessToken()).toBe('expired');
  });

  it('never retries a write on a network or HTTP failure after sending a valid bearer', async () => {
    setAuthenticatedSession(renewed);
    const fetch = vi.fn().mockRejectedValueOnce(new TypeError('network')).mockResolvedValueOnce(json({}, 401));
    vi.stubGlobal('fetch', fetch);

    await expect(httpRequest(command, options)).rejects.toThrow('network');
    expect(fetch).toHaveBeenCalledTimes(1);
    await expect(httpRequest(command, options)).rejects.toMatchObject({ status: 401 });
    expect(fetch).toHaveBeenCalledTimes(2);
  });

  it('does not substitute a different cookie identity after account switch, and never sends the pending mutation', async () => {
    const fetch = vi.fn().mockResolvedValueOnce(json({ ...renewed, accountId: 'player-b', sessionId: 'session-b' }));
    vi.stubGlobal('fetch', fetch);

    await expect(httpRequest(command, options)).rejects.toThrow('Reconnecte-toi');
    expect(fetch).toHaveBeenCalledTimes(1);
    expect(getAccessToken()).toBeNull();
  });
});
