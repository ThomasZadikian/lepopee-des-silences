import { expect, it, vi } from 'vitest';
import { gameEngineApi } from '../../../shared/api/gameEngineApi';
import { mapPlaytestApi } from './mapPlaytestApi';
import type { MapDraft } from '../map-editor/mapDraft';

vi.mock('../../../shared/api/gameEngineApi', () => ({
  gameEngineApi: { getWithHeaders: vi.fn(), postWithHeaders: vi.fn() },
}));

it('checks developer access without replacing the current run', async () => {
  await mapPlaytestApi.checkAccess('player/character', 'session');
  expect(gameEngineApi.getWithHeaders).toHaveBeenCalledWith(
    '/api/dev/v2/sandboxes/current?characterId=player%2Fcharacter', { Authorization: 'Bearer session' },
  );
  expect(gameEngineApi.postWithHeaders).not.toHaveBeenCalled();
});

it('posts a draft only to the authenticated developer playtest route', async () => {
  const draft = { name: 'Salle de test' } as MapDraft;
  await mapPlaytestApi.start('character', 'session', draft);
  expect(gameEngineApi.postWithHeaders).toHaveBeenCalledWith(
    '/api/dev/v2/sandboxes/map-playtest', { characterId: 'character', draft },
    { Authorization: 'Bearer session' },
  );
});
