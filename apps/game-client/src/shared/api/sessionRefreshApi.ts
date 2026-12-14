import type { AuthenticatedSession } from '../../features/account/authSession';
import { environment } from '../config/environment';
import { httpRequestTo } from './httpTransport';

export function refreshSession(): Promise<AuthenticatedSession> {
  return httpRequestTo<AuthenticatedSession>(
    environment.playerApiUrl,
    '/api/v2/account/refresh',
    { method: 'POST', credentials: 'include' },
    'Player API',
  );
}
