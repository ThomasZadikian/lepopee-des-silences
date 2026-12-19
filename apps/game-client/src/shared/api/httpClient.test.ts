import { describe, expect, it, vi, beforeEach } from 'vitest';
import { HttpError, httpRequest } from './httpClient';
import { getAccessToken } from '../../features/account/authSession';
import { environment } from '../config/environment';

vi.mock('../../features/account/authSession', () => ({ getAccessToken: vi.fn(() => null), renewAuthenticatedSessionIfNeeded: vi.fn(async () => ({ accessToken: 'map-session' })) }));

vi.mock('../config/environment', () => ({
  environment: {
    gameEngineApiUrl: 'http://localhost:5187',
  },
}));

describe('HttpError', () => {
  it('creates error with status and body', () => {
    const error = new HttpError('Not found', 404, { detail: 'Resource missing' });
    expect(error.message).toBe('Not found');
    expect(error.status).toBe(404);
    expect(error.body).toEqual({ detail: 'Resource missing' });
    expect(error.name).toBe('HttpError');
  });
});

describe('httpRequest', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('sends request to correct URL', async () => {
    global.fetch = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      headers: { get: () => 'application/json' },
      json: () => Promise.resolve({ data: 'test' }),
    });

    await httpRequest('/api/test');

    expect(fetch).toHaveBeenCalledWith('http://localhost:5187/api/test', expect.any(Object));
  });

  it('sends with correct headers', async () => {
    global.fetch = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      headers: { get: () => 'application/json' },
      json: () => Promise.resolve({}),
    });

    await httpRequest('/api/test');

    expect(fetch).toHaveBeenCalledWith(expect.any(String), expect.objectContaining({
      headers: expect.objectContaining({
        Accept: 'application/json',
        'Content-Type': 'application/json',
      }),
    }));
  });

  it('sends the current bearer on run operations and respects an explicit authorization header', async () => {
    vi.mocked(getAccessToken).mockReturnValue('map-session');
    global.fetch = vi.fn().mockImplementation(() => Promise.resolve(new Response('{}', {
      headers: { 'Content-Type': 'application/json' },
    })));
    await httpRequest('/api/v2/runs/atelier/party/move');
    expect(fetch).toHaveBeenLastCalledWith(expect.any(String), expect.objectContaining({
      headers: expect.objectContaining({ Authorization: 'Bearer map-session' }),
    }));
    await httpRequest('/api/v2/runs/atelier', { headers: { Authorization: 'Bearer explicit' } });
    expect(fetch).toHaveBeenLastCalledWith(expect.any(String), expect.objectContaining({
      headers: expect.objectContaining({ Authorization: 'Bearer explicit' }),
    }));
    await httpRequest('/api/v2/skills');
    expect(vi.mocked(fetch).mock.lastCall?.[1]?.headers).not.toHaveProperty('Authorization');
    vi.mocked(getAccessToken).mockReturnValue(null);
  });

  it('authenticates normal run creation without expanding the scope to unrelated paths', async () => {
    vi.mocked(getAccessToken).mockReturnValue('map-session');
    global.fetch = vi.fn().mockImplementation(() => Promise.resolve(new Response('{}', {
      headers: { 'Content-Type': 'application/json' },
    })));
    try {
      await httpRequest('/api/v2/runs', { method: 'POST' });
      expect(fetch).toHaveBeenLastCalledWith('http://localhost:5187/api/v2/runs', expect.objectContaining({
        headers: expect.objectContaining({ Authorization: 'Bearer map-session' }),
      }));
      await httpRequest('/api/v2/runs');
      expect(vi.mocked(fetch).mock.lastCall?.[1]?.headers).not.toHaveProperty('Authorization');
    } finally { vi.mocked(getAccessToken).mockReturnValue(null); }
  });

  it('sends POST with body', async () => {
    global.fetch = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      headers: { get: () => 'application/json' },
      json: () => Promise.resolve({}),
    });

    await httpRequest('/api/test', {
      method: 'POST',
      body: JSON.stringify({ key: 'value' }),
    });

    expect(fetch).toHaveBeenCalledWith(expect.any(String), expect.objectContaining({
      method: 'POST',
      body: JSON.stringify({ key: 'value' }),
    }));
  });

  it('returns parsed JSON response', async () => {
    const mockData = { id: 1, name: 'test' };
    global.fetch = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      headers: { get: () => 'application/json' },
      json: () => Promise.resolve(mockData),
    });

    const result = await httpRequest('/api/test');
    expect(result).toEqual(mockData);
  });

  it('throws HttpError on non-ok response with message field', async () => {
    global.fetch = vi.fn().mockResolvedValue({
      ok: false,
      status: 400,
      headers: { get: () => 'application/json' },
      json: () => Promise.resolve({ message: 'Bad request' }),
    });

    await expect(httpRequest('/api/test')).rejects.toThrow('Bad request');
    await expect(httpRequest('/api/test')).rejects.toBeInstanceOf(HttpError);
  });

  it('throws HttpError with the specific message from a ProblemDetails errors array, not the generic title', async () => {
    global.fetch = vi.fn().mockResolvedValue({
      ok: false,
      status: 400,
      headers: { get: () => 'application/json' },
      json: () => Promise.resolve({
        title: 'Domain rule violated.',
        errors: ['Le sac est plein — il n\'y a plus de place pour cet objet.'],
      }),
    });

    await expect(httpRequest('/api/test')).rejects.toThrow(
      'Le sac est plein — il n\'y a plus de place pour cet objet.',
    );
  });

  it.each(['application/problem+json; charset=utf-8', 'Application/Problem+JSON'])(
    'decodes structured API errors served as %s',
    async (contentType) => {
      const problem = { detail: 'Ressource indisponible', status: 409 };
      global.fetch = vi.fn().mockResolvedValue(
        new Response(JSON.stringify(problem), { status: 409, headers: { 'Content-Type': contentType } }),
      );

      await expect(httpRequest('/api/test')).rejects.toMatchObject({
        name: 'HttpError', status: 409, message: problem.detail, body: problem,
      });
    },
  );

  it('throws HttpError with title field fallback', async () => {
    global.fetch = vi.fn().mockResolvedValue({
      ok: false,
      status: 400,
      headers: { get: () => 'application/json' },
      json: () => Promise.resolve({ title: 'Error title' }),
    });

    await expect(httpRequest('/api/test')).rejects.toThrow('Error title');
  });

  it('throws HttpError with detail field fallback', async () => {
    global.fetch = vi.fn().mockResolvedValue({
      ok: false,
      status: 400,
      headers: { get: () => 'application/json' },
      json: () => Promise.resolve({ detail: 'Error detail' }),
    });

    await expect(httpRequest('/api/test')).rejects.toThrow('Error detail');
  });

  it('throws HttpError with string body fallback', async () => {
    global.fetch = vi.fn().mockResolvedValue({
      ok: false,
      status: 500,
      headers: { get: () => 'text/plain' },
      text: () => Promise.resolve('Server error'),
    });

    await expect(httpRequest('/api/test')).rejects.toThrow('Server error');
  });

  it('throws HttpError with generic fallback message', async () => {
    global.fetch = vi.fn().mockResolvedValue({
      ok: false,
      status: 500,
      headers: { get: () => 'application/json' },
      json: () => Promise.resolve({}),
    });

    await expect(httpRequest('/api/test')).rejects.toThrow('Game Engine API request failed with status 500');
  });

  it('handles 204 No Content response', async () => {
    global.fetch = vi.fn().mockResolvedValue({
      ok: true,
      status: 204,
      headers: { get: () => null },
    });

    const result = await httpRequest('/api/test');
    expect(result).toBeNull();
  });

  it('merges custom headers', async () => {
    global.fetch = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      headers: { get: () => 'application/json' },
      json: () => Promise.resolve({}),
    });

    await httpRequest('/api/test', {
      headers: { 'X-Custom': 'value' },
    });

    expect(fetch).toHaveBeenCalledWith(expect.any(String), expect.objectContaining({
      headers: expect.objectContaining({
        'X-Custom': 'value',
      }),
    }));
  });
});
