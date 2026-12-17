import { clearSelectedCharacter } from './selectedCharacter';

export type AuthenticatedSession = {
  accountId: string;
  sessionId: string;
  accessToken: string;
  accessTokenExpiresAtUtc: string;
  recoveryCodes?: string[] | null;
};

const challengeStorageKey = 'leds.auth-challenge';
const renewalMarginMs = 30_000;
type Refresh = () => Promise<AuthenticatedSession>;
let authenticatedSession: AuthenticatedSession | null = null;
let sessionEpoch = 0;
let renewal: { epoch: number; promise: Promise<AuthenticatedSession> } | null = null;

function browserSessionStorage(): Storage | null {
  return typeof window !== 'undefined' && window.sessionStorage
    ? window.sessionStorage
    : null;
}

export function setAuthenticatedSession(session: AuthenticatedSession): void {
  sessionEpoch += 1;
  authenticatedSession = session;
}

export function clearAuthenticatedSession(): void {
  sessionEpoch += 1;
  authenticatedSession = null;
  clearSelectedCharacter();
}

export function getAuthenticatedSession(): AuthenticatedSession | null {
  return authenticatedSession;
}

export function getAuthenticatedAccountId(): string | null {
  return authenticatedSession?.accountId ?? null;
}

export function getAccessToken(): string | null {
  return authenticatedSession?.accessToken ?? null;
}

async function exchangeSession(refresh: Refresh, previous: AuthenticatedSession | null, epoch: number) {
  // Serialise rotation of the shared HttpOnly refresh cookie across tabs when available.
  // Never start a delayed exchange after this tab has switched accounts or logged out.
  const refreshCurrent = () => {
    if (sessionEpoch !== epoch) throw new Error('La session a changé. Reconnecte-toi si nécessaire.');
    return refresh();
  };
  let refreshed: AuthenticatedSession;
  try {
    refreshed = await (typeof navigator !== 'undefined' && navigator.locks
      ? navigator.locks.request('leds-session-refresh', refreshCurrent) : refreshCurrent());
  } catch (error) {
    if (sessionEpoch !== epoch) throw new Error('La session a changé. Reconnecte-toi si nécessaire.');
    const status = (error as { status?: number } | null)?.status;
    if (status === 401 || status === 403) {
      clearAuthenticatedSession();
      throw new Error('Session expirée. Reconnecte-toi puis reprends ta traversée.');
    }
    throw new Error('Le renouvellement de la session a échoué. Réessaie dans un instant.');
  }

  if (sessionEpoch !== epoch) throw new Error('La session a changé. Reconnecte-toi si nécessaire.');
  if (previous && (refreshed.accountId !== previous.accountId || refreshed.sessionId !== previous.sessionId)) {
    clearAuthenticatedSession();
    throw new Error('La session a changé. Reconnecte-toi puis reprends ta traversée.');
  }
  authenticatedSession = { ...refreshed, recoveryCodes: refreshed.recoveryCodes ?? previous?.recoveryCodes };
  return authenticatedSession;
}

function exchangeOnce(refresh: Refresh): Promise<AuthenticatedSession> {
  const epoch = sessionEpoch;
  if (renewal?.epoch === epoch) return renewal.promise;
  const promise = exchangeSession(refresh, authenticatedSession, epoch)
    .finally(() => { if (renewal?.promise === promise) renewal = null; });
  renewal = { epoch, promise };
  return promise;
}

export async function renewAuthenticatedSessionIfNeeded(
  refresh: Refresh,
): Promise<AuthenticatedSession | null> {
  const session = authenticatedSession;
  if (!session) return null;
  if (Date.parse(session.accessTokenExpiresAtUtc) > Date.now() + renewalMarginMs) return session;
  return exchangeOnce(refresh);
}

export async function restoreAuthenticatedSession(refresh: Refresh): Promise<AuthenticatedSession | null> {
  try {
    return await (authenticatedSession ? renewAuthenticatedSessionIfNeeded(refresh) : exchangeOnce(refresh));
  } catch {
    return null;
  }
}

export function getRecoveryCodes(): readonly string[] {
  return authenticatedSession?.recoveryCodes ?? [];
}

export function setChallengeToken(token: string | null): void {
  const storage = browserSessionStorage();
  if (!storage) return;

  if (token) storage.setItem(challengeStorageKey, token);
  else storage.removeItem(challengeStorageKey);
}

export function getChallengeToken(): string | null {
  return browserSessionStorage()?.getItem(challengeStorageKey) ?? null;
}
