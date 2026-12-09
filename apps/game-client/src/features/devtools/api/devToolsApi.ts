import { HttpError, httpRequest } from '../../../shared/api/httpClient';
import { getAccessToken } from '../../account/authSession';
import type {
  DevToolsCombatResponse,
  DevToolsCombatRiskTier,
  DevToolsCombatScenarioResponse,
  DevToolsRunPsycheResponse,
  DevToolsRunResponse,
  DevToolsStatusResponse,
  PalaceRoomStateKey,
  RoomClimateKey,
} from '../types/devToolsTypes';

const tokenHeaderName = 'X-Leds-DevTools-Token';

function tokenHeaders(token: string): HeadersInit {
  const accessToken = getAccessToken();
  return {
    [tokenHeaderName]: token,
    ...(accessToken ? { Authorization: `Bearer ${accessToken}` } : {}),
  };
}

async function request<TResponse>(
  token: string,
  path: string,
  options: RequestInit = {},
): Promise<TResponse> {
  try {
    return await httpRequest<TResponse>(path, {
      ...options,
      headers: {
        ...tokenHeaders(token),
        ...options.headers,
      },
    });
  } catch (error) {
    if (error instanceof HttpError) {
      if (error.status === 401)
        throw new Error('Session expirée : reconnecte-toi au compte développeur.');
      if (error.status === 403)
        throw new Error('Accès refusé : vérifie le jeton local et le rôle du compte, puis ouvre ta propre traversée.');
      if (error.status === 409)
        throw new Error('Cette traversée n’est plus active. Reprends-la ou ouvre une autre traversée.');
      if (error.status === 404 && path === '/api/dev/v2/status')
        throw new Error('DevTools désactivés sur cette API. Relance le jeu avec le script de développement.');
      if (error.status === 404 && path.endsWith('/equipped') && (error.body === '' || error.body == null))
        throw new Error('L’API DevTools ne trouve pas cette commande ou cette traversée. Recharge la traversée. Si le message persiste, relance les API depuis la même version que le client.');
    }

    throw error;
  }
}

function post<TResponse, TBody = unknown>(
  token: string,
  path: string,
  body?: TBody,
): Promise<TResponse> {
  return request<TResponse>(token, path, {
    method: 'POST',
    body: body === undefined ? undefined : JSON.stringify(body),
  });
}

export const devToolsApi = {
  getStatus(token: string) {
    return request<DevToolsStatusResponse>(token, '/api/dev/v2/status', { method: 'GET' });
  },

  advanceRoom(token: string, runId: string) {
    return post<DevToolsRunResponse>(token, `/api/dev/v2/runs/${runId}/advance-room`);
  },

  advanceRooms(token: string, runId: string, count: number) {
    return post<DevToolsRunResponse>(token, `/api/dev/v2/runs/${runId}/advance-rooms`, { count });
  },

  forcePalaceRoomState(token: string, runId: string, state: PalaceRoomStateKey) {
    return post<DevToolsRunResponse>(
      token,
      `/api/dev/v2/runs/${runId}/current-room/palace-state`,
      { state },
    );
  },

  forceRoomClimate(token: string, runId: string, climate: RoomClimateKey) {
    return post<DevToolsRunResponse>(
      token,
      `/api/dev/v2/runs/${runId}/current-room/climate`,
      { climate },
    );
  },

  activateLaw(token: string, runId: string, lawKey: string) {
    return post<DevToolsRunResponse>(token, `/api/dev/v2/runs/${runId}/laws/activate`, { lawKey });
  },

  clearLaws(token: string, runId: string) {
    return post<DevToolsRunResponse>(token, `/api/dev/v2/runs/${runId}/laws/clear`);
  },

  activateCurse(token: string, runId: string, curseKey: string) {
    return post<DevToolsRunResponse>(token, `/api/dev/v2/runs/${runId}/curses/activate`, { curseKey });
  },

  clearCurses(token: string, runId: string) {
    return post<DevToolsRunResponse>(token, `/api/dev/v2/runs/${runId}/curses/clear`);
  },

  startCombatScenario(token: string, runId: string, riskTier: DevToolsCombatRiskTier = 'Tendu') {
    return post<DevToolsCombatScenarioResponse>(
      token,
      `/api/dev/v2/runs/${runId}/combat-scenarios/start`,
      { riskTier },
    );
  },

  killEnemies(token: string, runId: string) {
    return post<DevToolsCombatResponse>(token, `/api/dev/v2/runs/${runId}/combats/current/kill-enemies`);
  },

  killEnemy(token: string, runId: string, combatantId: string) {
    return post<DevToolsCombatResponse>(
      token,
      `/api/dev/v2/runs/${runId}/combats/current/enemies/${combatantId}/kill`,
    );
  },

  setVitals(token: string, runId: string, combatantId: string, vitality: number, guard: number) {
    return post<DevToolsCombatResponse>(
      token,
      `/api/dev/v2/runs/${runId}/combats/current/combatants/${combatantId}/set-vitals`,
      { vitality, guard },
    );
  },

  getPsyche(token: string, runId: string) {
    return request<DevToolsRunPsycheResponse>(
      token,
      `/api/dev/v2/runs/${runId}/psyche`,
      { method: 'GET' },
    );
  },

    addAlly(token: string, runId: string, companionNpcKey: string) {
    return post<DevToolsRunResponse>(
      token,
      `/api/dev/v2/runs/${runId}/party/add-ally`,
      { companionNpcKey },
    );
  },

  removeAlly(token: string, runId: string) {
    return post<DevToolsRunResponse>(token, `/api/dev/v2/runs/${runId}/party/remove-ally`);
  },

  addItem(token: string, runId: string, itemDefinitionKey: string, quantity: number) {
    return post<DevToolsRunResponse>(
      token,
      `/api/dev/v2/runs/${runId}/items/add`,
      { itemDefinitionKey, quantity },
    );
  },

  applyStatus(
    token: string,
    runId: string,
    combatantId: string,
    statusKey: string,
    stacks: number,
    duration: number,
  ) {
    return post<DevToolsCombatResponse>(
      token,
      `/api/dev/v2/runs/${runId}/combats/current/combatants/${combatantId}/status`,
      { statusKey, stacks, duration },
    );
  },

  unlockSkill(token: string, runId: string, characterId: string, skillKey: string) {
    return post<DevToolsRunResponse>(
      token,
      `/api/dev/v2/runs/${runId}/characters/${characterId}/skills/${encodeURIComponent(skillKey)}/unlock`,
    );
  },

  setSkillEquipped(token: string, runId: string, characterId: string, skillKey: string, equipped: boolean) {
    return request<DevToolsRunResponse>(
      token,
      `/api/dev/v2/runs/${runId}/characters/${characterId}/skills/${encodeURIComponent(skillKey)}/equipped`,
      { method: 'PUT', body: JSON.stringify({ equipped }) },
    );
  },
};
