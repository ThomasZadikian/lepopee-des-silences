// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { createPinia } from 'pinia';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import type { PlayerCharacterView } from '../party/types/playerTypes';
import { usePlayerStore } from '../party/stores/playerStore';
import ExplorerNotebook from './ExplorerNotebook.vue';

const catalogue = vi.hoisted(() => vi.fn());
vi.mock('../party/api/itemsApi', () => ({ itemsApi: { listActive: catalogue } }));
vi.mock('../account/selectedCharacter', () => ({ getSelectedCharacterId: () => 'hero' }));

const hero: PlayerCharacterView = {
  id: 'hero', definitionKey: 'character.player.self', displayName: 'Alix Hisore', characterType: 'Standard',
  stats: { maxVitality: 49, attackPower: 23, defense: 8, startingGuard: 0, speed: 9, focus: 6, mana: 0, charge: 0 },
  skills: [], maxEquippedSkills: 4, maxEquippedItems: 3, items: [],
};
const makeItem = (itemKey: string, slot?: string): PlayerCharacterView['items'][number] => ({
  itemKey, slot, isEquipped: true, source: null, acquiredAtUtc: '2026-12-22T00:00:00Z',
});
const hizumi: PlayerCharacterView = {
  ...hero, id: 'mage', characterType: 'Companion', definitionKey: 'character.mane', displayName: 'Mané',
  stats: { ...hero.stats, maxVitality: 33, mana: 12 },
  items: [makeItem('rod', 'Weapon'), makeItem('scarf', 'Accessory'), makeItem('token', 'Relic'), makeItem('kit'), {
    ...makeItem('ring'), itemInstanceId: 'ring-1', position: 'Ring1',
  }, { ...makeItem('unworn', 'Weapon'), isEquipped: false }],
};
function setup() {
  const pinia = createPinia();
  const store = usePlayerStore(pinia);
  const load = vi.spyOn(store, 'loadProfile').mockResolvedValue();
  const wrapper = mount(ExplorerNotebook, { global: { plugins: [pinia] } });
  const dialog = wrapper.get('dialog');
  const toggle = wrapper.get('button[aria-haspopup=dialog]');
  const tab = (name: string) => dialog.get('nav').findAll('button').find(button => button.text() === name)!;
  return { store, load, wrapper, dialog, toggle, tab };
}
beforeEach(() => {
  catalogue.mockReset();
  Object.defineProperty(HTMLDialogElement.prototype, 'showModal', {
    configurable: true, value(this: HTMLDialogElement) { this.open = true; },
  });
});
afterEach(() => { Reflect.deleteProperty(HTMLDialogElement.prototype, 'showModal'); });
it('keeps the selected character across chapters and lists only equipped items even if the catalogue fails', async () => {
  catalogue.mockRejectedValueOnce(new Error('Hors ligne')).mockResolvedValue({ items: [
    { key: 'rod', displayName: 'Sceptre de veille', description: 'Un sceptre court.' },
  ] });
  const { store, load, wrapper, dialog, toggle, tab } = setup();
  store.profile = { id: 'player', displayName: 'Profil', permanentItems: [], progression: { palaceShardCount: 0 }, characters: [hero, hizumi] };
  await toggle.trigger('click');
  expect(dialog.get('h2').text()).toBe('Alix Hisore');
  expect(dialog.text()).toContain('23');
  expect(load).toHaveBeenCalledOnce();
  await tab('Équipement').trigger('click');
  await flushPromises();
  expect(dialog.text()).toContain('Aucun objet équipé.');
  await dialog.get('[aria-label="Hizumi Mastore"]').trigger('click');
  expect(dialog.findAll('.profile-item')).toHaveLength(5);
  expect(dialog.text()).toContain('Arme');
  expect(dialog.text()).toContain('Accessoire');
  expect(dialog.text()).toContain('Relique');
  expect(dialog.text()).not.toContain('unworn');
  await tab('Équipe').trigger('click');
  expect(dialog.text()).toContain('33 PV · 12 PM');
  await tab('Équipement').trigger('click');
  await flushPromises();
  expect(dialog.get('h2').text()).toBe('Hizumi Mastore');
  expect(dialog.text()).toContain('Sceptre de veille');
  expect(dialog.text()).toContain('Un sceptre court.');
  await tab('Statistiques').trigger('click');
  expect(dialog.findAll('progress')).toHaveLength(2);
  await tab('Équipement').trigger('click');
  expect(catalogue).toHaveBeenCalledTimes(2);
  wrapper.unmount();
});
it('distinguishes loading, profile failure and an empty roster', async () => {
  const { store, wrapper, dialog, toggle } = setup();
  store.isLoading = true;
  await toggle.trigger('click');
  expect(dialog.get('[role=status]').text()).toContain('Chargement');
  store.isLoading = false;
  store.error = 'Erreur';
  await flushPromises();
  expect(dialog.get('[role=alert]').text()).toContain('indisponibles');
  store.error = null;
  await flushPromises();
  expect(dialog.text()).toContain('Aucun personnage disponible');
  wrapper.unmount();
});
