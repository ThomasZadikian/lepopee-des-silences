import { getAccessToken, renewAuthenticatedSessionIfNeeded } from '../../features/account/authSession';
import { environment } from '../config/environment';
import { httpRequestTo } from './httpTransport';
import { refreshSession } from './sessionRefreshApi';

export { HttpError, httpRequestTo } from './httpTransport';

export async function httpRequest<TResponse>(
  path: string,
  options: RequestInit = {},
): Promise<TResponse> {
  const accessToken = getAccessToken();
  const supplied = new Headers(options.headers);
  const authorization = supplied.get('authorization');
  // Never attach a bearer outside the existing implicit run scope or replace an unrelated explicit bearer.
  const usesSession = !!accessToken && (authorization === null
    ? path.startsWith('/api/v2/runs/') || (path === '/api/v2/runs' && options.method?.toUpperCase() === 'POST')
    : authorization === `Bearer ${accessToken}`);
  if (usesSession) {
    const current = await renewAuthenticatedSessionIfNeeded(refreshSession);
    if (!current || current.accessToken !== getAccessToken())
        throw new Error('La session a changé. Reconnecte-toi puis reprends ta traversée.');
    supplied.delete('authorization');
    options = {
      ...options,
      headers: { ...Object.fromEntries(supplied), Authorization: `Bearer ${current.accessToken}` },
    };
  }
  // Renew before sending the command. Do not retry a mutation after sending it,
  // since transport failures or API-level refusals may not be safe to replay.
  return httpRequestTo<TResponse>(environment.gameEngineApiUrl, path, options, 'Game Engine API');
}
