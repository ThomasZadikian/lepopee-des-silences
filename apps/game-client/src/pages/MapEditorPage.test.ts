// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import type { MapDraft } from '../features/devtools/map-editor/mapDraft';
import MapEditorPage from './MapEditorPage.vue';

const dependencies = vi.hoisted(() => ({
  enabled: vi.fn(() => true),
  token: vi.fn(() => 'token'),
  character: vi.fn(() => 'developer-character'),
  check: vi.fn(),
  start: vi.fn(),
  push: vi.fn(),
}));

vi.mock('vue-router', () => ({ RouterLink: { template: '<a><slot /></a>' }, useRouter: () => ({ push: dependencies.push }) }));
vi.mock('../features/account/authSession', () => ({ getAccessToken: dependencies.token }));
vi.mock('../features/account/selectedCharacter', () => ({ getSelectedCharacterId: dependencies.character }));
vi.mock('../features/devtools/utils/isDevToolsEnabled', () => ({ isDevToolsEnabled: dependencies.enabled }));
vi.mock('../features/devtools/api/mapPlaytestApi', () => ({
  mapPlaytestApi: { checkAccess: dependencies.check, start: dependencies.start },
}));
vi.mock('../features/devtools/map-editor/MapEditor.vue', () => ({
  __esModule: true,
  default: {
    props: ['characterId', 'isLoading', 'launchError'],
    emits: ['playtest'],
    template: '<div><p v-if="launchError" role="alert">{{ launchError }}</p><button @click="$emit(\'playtest\', { name: \'Test atelier\' })">Jouer la salle</button></div>',
  },
}));

const draft = { name: 'Test atelier' } as MapDraft;

beforeEach(() => {
  vi.clearAllMocks();
  dependencies.enabled.mockReturnValue(true);
  dependencies.token.mockReturnValue('token');
  dependencies.character.mockReturnValue('developer-character');
  dependencies.check.mockResolvedValue({ run: null });
  dependencies.start.mockResolvedValue({ run: { id: 'room-playtest', mode: 'DeveloperMapPlaytest' } });
  dependencies.push.mockResolvedValue(undefined);
});
afterEach(() => vi.restoreAllMocks());

it('opens the actual run page only for an authorized developer playtest', async () => {
  const page = mount(MapEditorPage);
  await flushPromises();
  expect(dependencies.check).toHaveBeenCalledWith('developer-character', 'token');
  await page.get('button').trigger('click');
  await flushPromises();
  expect(dependencies.start).toHaveBeenCalledWith('developer-character', 'token', draft);
  expect(dependencies.push).toHaveBeenCalledWith({ name: 'run', params: { runId: 'room-playtest' }, query: { atelier: '1' } });
  page.unmount();
});

it('does not make the editor available if disabled or denied at the server', async () => {
  dependencies.enabled.mockReturnValueOnce(false);
  const disabled = mount(MapEditorPage);
  await flushPromises();
  expect(dependencies.check).not.toHaveBeenCalled();
  expect(disabled.get('[role="alert"]').text()).toContain('Atelier indisponible');
  disabled.unmount();
  dependencies.check.mockRejectedValueOnce(new Error('Accès refusé'));
  const denied = mount(MapEditorPage);
  await flushPromises();
  expect(denied.find('button').exists()).toBe(false);
  expect(denied.get('[role="alert"]').text()).toContain('Atelier indisponible');
  denied.unmount();
});

it('preserves the editor and shows the engine response if it rejects a draft', async () => {
  dependencies.start.mockRejectedValueOnce(new Error('La sortie est inaccessible.'));
  const page = mount(MapEditorPage);
  await flushPromises();
  await page.get('button').trigger('click');
  await flushPromises();
  expect(dependencies.push).not.toHaveBeenCalled();
  expect(page.get('[role="alert"]').text()).toBe('La sortie est inaccessible.');
  expect(page.get('button').text()).toBe('Jouer la salle');
  page.unmount();
});

it('does not open an unrelated normal run or run a draft for a newly selected character', async () => {
  dependencies.start.mockResolvedValueOnce({ run: { id: 'normal', mode: 'Normal' } });
  const page = mount(MapEditorPage);
  await flushPromises();
  await page.get('button').trigger('click');
  await flushPromises();
  expect(page.get('[role="alert"]').text()).toContain('partie de test');
  dependencies.character.mockReturnValueOnce('other-character');
  await page.get('button').trigger('click');
  await flushPromises();
  expect(dependencies.start).toHaveBeenCalledOnce();
  expect(dependencies.push).not.toHaveBeenCalled();
  page.unmount();
});
