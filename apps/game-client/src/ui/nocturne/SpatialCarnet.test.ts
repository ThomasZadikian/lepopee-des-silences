// @vitest-environment jsdom
import { createPinia } from 'pinia';
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { createMemoryHistory, createRouter } from 'vue-router';
import { nextTick } from 'vue';
import type { HallSpatialRunInfo } from '../../features/infinite-way/spatial/hallSpatialPreviewApi';
import type { RunDto, RunPartyMemberDto } from '../../features/runs/types/runTypes';
import type { PalaceView } from '../../features/infinite-way/palace/palaceLife';
import { useRunStore } from '../../features/runs/stores/runStore';
import SpatialCarnet from './SpatialCarnet.vue';

const remote = vi.hoisted(() => ({
  catalogue: vi.fn(),
  equipment: vi.fn(),
  talents: vi.fn(),
  availability: vi.fn(),
  account: vi.fn(),
  token: vi.fn<() => string | null>(),
  devtools: vi.fn<() => boolean>(),
}));

vi.mock('../../features/party/api/itemsApi', () => ({ itemsApi: { listActive: remote.catalogue } }));
vi.mock('../../features/inventory/api/inventoryApi', () => ({ inventoryApi: { changeRunEquipment: remote.equipment } }));
vi.mock('../../features/runs/api/runApi', async importOriginal => {
  const actual = await importOriginal<typeof import('../../features/runs/api/runApi')>();
  return { ...actual, runApi: { ...actual.runApi, updatePartyTalents: remote.talents } };
});
vi.mock('../../features/runs/api/traversalAvailability', () => ({ getTraversalAvailability: remote.availability }));
vi.mock('../../shared/api/playerApi', async importOriginal => {
  const actual = await importOriginal<typeof import('../../shared/api/playerApi')>();
  return { ...actual, playerApi: { ...actual.playerApi, getAccount: remote.account } };
});
vi.mock('../../features/account/authSession', async importOriginal => ({
  ...await importOriginal<typeof import('../../features/account/authSession')>(),
  getAccessToken: remote.token,
}));
vi.mock('../../features/devtools/utils/isDevToolsEnabled', () => ({ isDevToolsEnabled: remote.devtools }));

const objective = 'Présenter le laissez-passer au seuil';
const node = (key: string, name: string) => ({ key, name, description: name });
const glove = { id: 'glove', definitionKey: 'item.gants-de-veille', displayName: 'Gants de veille', description: 'Gants du Palais.', quantity: 1 };

function hero(id: string, name: string): RunPartyMemberDto {
  return {
    id, displayName: name, definitionKey: id === 'mina' ? 'mina' : 'porteur', currentVitality: 29,
    maxVitality: 40, mana: 3, maxMana: id === 'mina' ? 8 : 0, guard: 2, charge: 0,
    isActive: true, isDefeated: false, skills: [], talentKeys: [],
    combatStats: [{ stat: 'AttackPower', base: 6, equipment: 1, talents: 0, total: 7 }],
    talentTree: {
      innate: node(id + '.innate', 'Talent inné'),
      rings: [[{ talent: node(id + '.starter', id === 'mina' ? 'Frappe des reflets' : 'Garde du seuil'), family: 'Première veille', requires: [] }]],
    },
  };
}

function fixture(options: Partial<RunDto> = {}): HallSpatialRunInfo {
  const party = [hero('porteur', 'Le Porteur'), hero('mina', 'Mina')];
  const hall = { id: 'hall', catalogRoomKey: 'room.halldentree', catalogName: 'Le Hall' } as RunDto['currentRoom'];
  const run = {
    id: 'traversal', status: 'Active', explorationMode: 'spatial', mode: 'Normal',
    currentRoom: hall, rooms: [hall, { id: 'palier', catalogName: 'Le Palier' }],
    party: { members: party }, inventoryItems: [], runItemCapacity: 8, activePalaceLaws: [], ...options,
  } as RunDto;
  return { id: run.id, roomId: run.currentRoom.id, roomName: run.currentRoom.catalogName ?? '', roomKey: 'room.halldentree', party: run.party?.members ?? [], lit: true, run };
}

const wrappers: VueWrapper[] = [];
async function render(info = fixture(), mood?: PalaceView) {
  const pinia = createPinia();
  const router = createRouter({ history: createMemoryHistory(), routes: [
    { path: '/', name: 'threshold', component: { template: '<div />' } },
    { path: '/tutoriel', name: 'tutoriel', component: { template: '<div />' } },
    { path: '/atelier', name: 'developer-island', component: { template: '<div />' } },
  ] });
  await router.push('/');
  const wrapper = mount(SpatialCarnet, { attachTo: document.body, props: { info, mood, objective }, global: { plugins: [pinia, router] } });
  wrappers.push(wrapper);
  return { wrapper, store: useRunStore(pinia), info, open: (tab: string, heroId?: string) =>
    (wrapper.vm as { open(tab: string, heroId?: string): void }).open(tab, heroId) };
}
// Wait for the lazy chapter and its initial Vue updates, not a polling deadline.
async function loadChapter() {
  await nextTick();
  await vi.dynamicImportSettled();
  await flushPromises();
}

function button(wrapper: VueWrapper, name: string) {
  const found = wrapper.findAll('button').find(element => element.text() === name);
  if (!found) throw new Error('Missing button: ' + name);
  return found;
}

beforeEach(() => {
  vi.resetAllMocks();
  remote.token.mockReturnValue(null);
  remote.devtools.mockReturnValue(false);
  remote.catalogue.mockResolvedValue({ items: [{ key: glove.definitionKey, displayName: glove.displayName, allowedSlots: ['Hand'] }] });
  // jsdom does not implement modal dialog state; preserve its observable state here.
  Object.defineProperties(HTMLDialogElement.prototype, {
    showModal: { configurable: true, value: function (this: HTMLDialogElement) { this.open = true; } },
    close: { configurable: true, value: function (this: HTMLDialogElement) { this.open = false; } },
  });
});

afterEach(() => {
  while (wrappers.length) wrappers.pop()!.unmount();
  Reflect.deleteProperty(HTMLDialogElement.prototype, 'showModal');
  Reflect.deleteProperty(HTMLDialogElement.prototype, 'close');
  vi.restoreAllMocks();
});

describe('Carnet pendant l’exploration libre', () => {
  it('inspects the selected hero, distinguishes empty and filled inventory, and reads only published journal entries', async () => {
    const { wrapper, open, info } = await render(fixture(), {
      history: ['Le Palais a gardé le pli.'], traces: ['Sceau du Hall'],
    } as PalaceView);
    open('carnet', 'mina');
    await nextTick();
    expect((wrapper.get('dialog').element as HTMLDialogElement).open).toBe(true);
    expect(wrapper.get('h2').text()).toBe('Mina');
    const mana = wrapper.get('.nv-vitals label:last-child');
    expect(mana.text()).toContain('Mana');
    expect(mana.get('progress').attributes()).toMatchObject({value:'3',max:'8'});
    expect(wrapper.get('.nv-stats').text()).toMatch(/Attaque\s*7/);

    await button(wrapper, 'Besace').trigger('click');
    expect(wrapper.text()).toContain('La besace est vide.');
    await button(wrapper, 'Lois').trigger('click');
    expect(wrapper.text()).toContain('Aucune loi active.');
    await button(wrapper, 'Journal').trigger('click');
    expect(wrapper.text()).toContain('Le Carnet de bord est nécessaire');
    expect(wrapper.text()).toContain('Le Palais a gardé le pli.');

    await wrapper.setProps({ info: { ...info, run: {
      ...info.run, inventoryItems: [glove as RunDto['inventoryItems'][number]], journalEnabled: true,
      journalEntries: [{ roomIndex: 0, roomNumber: 1, roomDisplayName: 'Le Hall', text: 'Le registre a été signé.' }],
      activePalaceLaws: [{ key: 'law', displayName: 'Loi du Seuil', description: 'Respecte le seuil.' } as RunDto['activePalaceLaws'][number]],
    } } });
    expect(wrapper.text()).toContain('Le Hall · Le registre a été signé.');
    expect(wrapper.text()).not.toContain('Le Carnet de bord est nécessaire');
    await button(wrapper, 'Lois').trigger('click');
    expect(wrapper.get('summary').text()).toBe('Loi du Seuil');
    await button(wrapper, 'Besace').trigger('click');
    expect(wrapper.text()).toContain('Besace · 1 / 8');
    expect(wrapper.get('summary').text()).toBe('Gants de veille × 1');
    await button(wrapper, 'Atlas').trigger('click');
    expect(wrapper.text()).toContain('✦ Le Hall');
    expect(wrapper.text()).toContain('◇ Le Palier');
    expect(wrapper.text()).toContain('Sceau du Hall');
    await wrapper.get('[aria-label="Fermer le carnet"]').trigger('click');
    expect((wrapper.get('dialog').element as HTMLDialogElement).open).toBe(false);
    expect(remote.equipment).not.toHaveBeenCalled();
    expect(remote.talents).not.toHaveBeenCalled();
  });

  it('keeps a refused equip retryable, updates the actual companion only once on confirmation and ignores another traversal', async () => {
    const initial = fixture({ inventoryItems: [glove as RunDto['inventoryItems'][number]] });
    const { wrapper, open, info, store } = await render(initial);
    const equipped = { ...info.party[1]!, equipmentLoadout: [{ itemId: glove.id, definitionKey: glove.definitionKey, position: 'Hand', isProfileItem: false }] };
    const accepted = { ...info.run, revision: 3, party: { members: [info.party[0]!, equipped] } };
    remote.equipment.mockRejectedValueOnce(new Error('La tenue a changé, réessaie.')).mockResolvedValueOnce({ run: accepted });
    open('equipment');
    await loadChapter();
    expect(wrapper.find('[data-equipment-slot=Hand]').exists()).toBe(true);
    await button(wrapper, 'Mina').trigger('click');
    await loadChapter();
    expect(wrapper.find('[data-equipment-slot=Hand]').exists()).toBe(true);
    await wrapper.get('[data-equipment-slot="Hand"]').trigger('click');
    await wrapper.get('select').setValue(glove.id);
    await wrapper.get('.run-equipment__form').trigger('submit');
    await flushPromises();
    expect(wrapper.get('[role="alert"]').text()).toContain('La tenue a changé');
    expect(wrapper.get('[data-equipment-slot="Hand"]').text()).toContain('Vide');
    expect(wrapper.emitted('changed')).toBeUndefined();

    await wrapper.get('.run-equipment__form').trigger('submit');
    await flushPromises();
    expect(remote.equipment.mock.calls).toEqual([
      ['traversal', 'mina', 'Hand', glove.id],
      ['traversal', 'mina', 'Hand', glove.id],
    ]);
    expect(wrapper.get('[data-equipment-slot="Hand"]').text()).toContain('Gants de veille');
    expect(wrapper.emitted('changed')).toHaveLength(1);
    expect(store.currentRun?.party?.members[0]?.equipmentLoadout).toBeUndefined();

    store.currentRun = { ...info.run, id: 'autre-traversée' };
    await nextTick();
    store.currentRun = { ...info.run, currentRoom: { ...info.run.currentRoom, id: 'palier' } };
    await nextTick();
    expect(wrapper.emitted('changed')).toHaveLength(1);
  });

  it('keeps a talent draft across chapters and publishes it for its own hero only after applying', async () => {
    const { wrapper, open, info, store } = await render();
    const talentKey = 'mina.starter';
    const accepted = { ...info.run, revision: 2, party: { members: [info.party[0]!, { ...info.party[1]!, talentKeys: [talentKey] }] } };
    remote.talents.mockResolvedValue({ run: accepted });
    open('talents', 'mina');
    await loadChapter();
    expect(wrapper.find('[data-talent-star="mina.starter"]').exists()).toBe(true);
    await wrapper.get('[data-talent-star="mina.starter"]').trigger('click');
    await wrapper.get('[data-talent-equip]').trigger('click');
    expect(wrapper.get('[data-talent-star="mina.starter"]').attributes('data-state')).toBe('draft');

    await button(wrapper, 'Besace').trigger('click');
    await button(wrapper, 'Talents').trigger('click');
    await flushPromises();
    expect(wrapper.get('[data-talent-star="mina.starter"]').attributes('data-state')).toBe('draft');
    await wrapper.get('[data-talent-member="porteur"]').trigger('click');
    expect(wrapper.get('[data-talent-star="porteur.starter"]').attributes('data-state')).toBe('available');
    expect(remote.talents).not.toHaveBeenCalled();
    await wrapper.get('[data-talent-member="mina"]').trigger('click');
    await wrapper.get('form').trigger('submit');
    await flushPromises();
    expect(remote.talents).toHaveBeenCalledExactlyOnceWith('traversal', 'mina', [talentKey]);
    expect(wrapper.get('[data-talent-star="mina.starter"]').attributes('data-state')).toBe('equipped');
    expect(store.currentRun?.party?.members[0]?.talentKeys).toEqual([]);
    expect(wrapper.emitted('changed')).toHaveLength(1);
  });

  it('shows real prerequisites, unlocks the final talent through the classic path and keeps the heroic order', async () => {
    const porteur = hero('porteur', 'Le Porteur');
    const guard = node('porteur.deni.1', 'Garde du seuil');
    const effroi = node('porteur.effroi.1', 'Présence du Porteur');
    const denial = node('porteur.deni.4', 'Dernier rempart');
    const stride = node('porteur.effroi.4', 'Bond de rang');
    const final = node('porteur.final', 'Dernier serment');
    const firstHeroic = node('porteur.heroic.1', 'Garde héroïque');
    const secondHeroic = node('porteur.heroic.2', 'Riposte héroïque');
    porteur.talentTree = {
      innate: node('skill.porteur.counter-guard', 'Contre-garde'),
      rings: [
        [
          { talent: guard, family: 'Déni', requires: [] },
          { talent: effroi, family: 'Effroi', requires: [] },
        ],
        [
          { talent: denial, family: 'Déni', requires: [guard.key] },
          { talent: stride, family: 'Effroi', requires: [effroi.key] },
        ],
      ],
      capstone: final, heroic: firstHeroic, heroicContinuation: [secondHeroic],
    };
    const { wrapper, open, info } = await render(fixture({ party: { members: [porteur] } }));
    open('talents', porteur.id);
    const star = (key: string) => wrapper.get(`[data-talent-star="${key}"]`);
    const detail = () => wrapper.get('[aria-label="Détail du talent"]');
    const choose = async (key: string) => {
      await star(key).trigger('click');
      await wrapper.get('[data-talent-equip]').trigger('click');
    };
    const mode = async (label: string) => {
      const tabs = wrapper.get('[aria-label="Constellation"]').findAll('button');
      await tabs.find(tab => tab.text().startsWith(label))!.trigger('click');
    };
    await loadChapter();
    expect(wrapper.find('[data-talent-innate]').exists()).toBe(true);
    await wrapper.get('[data-talent-innate]').trigger('click');
    expect(detail().text()).toContain('Talent inné · Toujours actif');
    expect(detail().find('[data-talent-equip]').exists()).toBe(false);
    await wrapper.get('[data-talent-final]').trigger('click');
    expect(detail().text()).toContain('Débloqué automatiquement en équipant un talent au rang 2');
    await mode('Héroïque');
    await star(firstHeroic.key).trigger('click');
    expect(detail().text()).toContain('Requiert le talent final : Dernier serment');
    expect(wrapper.get('[data-talent-equip]').attributes('disabled')).toBeDefined();

    await mode('Classique');
    await star(denial.key).trigger('click');
    expect(detail().text()).toContain('Requiert Garde du seuil.');
    expect(wrapper.findAll('[data-atlas-prerequisite]')).toHaveLength(1);
    expect(wrapper.findAll('.atlas-synergy')).toHaveLength(1);
    await choose(guard.key);
    await choose(denial.key);
    expect(wrapper.get('[data-talent-final]').text()).toContain('À appliquer');
    await star(effroi.key).trigger('click');
    expect(detail().text()).toContain('Remplace');
    expect(detail().text()).toContain('Garde du seuil');
    expect(detail().text()).toContain('Ce changement retire aussi 2');
    expect(remote.talents).not.toHaveBeenCalled();

    await mode('Héroïque');
    await star(secondHeroic.key).trigger('click');
    expect(detail().text()).toContain('Requiert Garde héroïque.');
    await choose(firstHeroic.key);
    await choose(secondHeroic.key);
    const acceptedKeys = [guard.key, denial.key, final.key, firstHeroic.key, secondHeroic.key];
    remote.talents.mockResolvedValue({ run: { ...info.run, party: { members: [{ ...porteur, talentKeys: acceptedKeys }] } } });
    await wrapper.get('form').trigger('submit');
    await flushPromises();
    expect(remote.talents).toHaveBeenCalledExactlyOnceWith('traversal', porteur.id, acceptedKeys);
    expect(wrapper.get('[data-talent-final]').text()).toContain('Actif');
    expect(star(secondHeroic.key).attributes('data-state')).toBe('equipped');

    await mode('Classique');
    await choose(effroi.key);
    expect(star(guard.key).attributes('data-state')).toBe('removed');
    expect(star(denial.key).attributes('data-state')).toBe('removed');
    expect(wrapper.get('[data-talent-final]').attributes('data-state')).toBe('removed');
    await button(wrapper, 'Annuler les modifications').trigger('click');
    expect(star(guard.key).attributes('data-state')).toBe('equipped');
    expect(star(denial.key).attributes('data-state')).toBe('equipped');
    expect(remote.talents).toHaveBeenCalledTimes(1);
  });

  it('lets a keyboard player inspect a neighboring rank and returns focus after closing the detail', async () => {
    const mina = hero('mina', 'Mina');
    mina.talentTree!.rings.push([{
      talent: node('mina.second', 'Écho du miroir'), family: 'Première veille', requires: [],
    }]);
    const { wrapper, open } = await render(fixture({ party: { members: [mina] } }));
    open('talents', mina.id);
    await loadChapter();
    expect(wrapper.find('[data-talent-star="mina.starter"]').exists()).toBe(true);
    const first = wrapper.get('[data-talent-star="mina.starter"]');
    const second = wrapper.get('[data-talent-star="mina.second"]');
    (first.element as HTMLButtonElement).focus();
    await first.trigger('keydown', { key: 'ArrowRight' });
    await nextTick();
    expect(second.attributes('aria-current')).toBe('true');
    expect(document.activeElement).toBe(second.element);
    await wrapper.get('[aria-label="Fermer le détail du talent"]').trigger('click');
    await nextTick();
    expect(second.attributes('aria-current')).toBeUndefined();
    expect(document.activeElement).toBe(second.element);
    await second.trigger('click');
    expect(wrapper.get('[data-talent-equip]').attributes('disabled')).toBeDefined();
    expect(wrapper.text()).toContain('Équipe d’abord un talent au rang précédent.');
    await button(wrapper, 'Héroïque').trigger('click');
    expect(wrapper.text()).toContain('Aucun talent héroïque n’est disponible pour ce personnage.');
    expect(remote.talents).not.toHaveBeenCalled();
  });

  it('keeps unsaved talents on a server refusal, then applies them when the retry succeeds', async () => {
    const { wrapper, open, info } = await render();
    let refuse: (error: Error) => void = () => {};
    remote.talents.mockReturnValueOnce(new Promise((_, reject) => { refuse = reject; })).mockResolvedValueOnce({ run: {
      ...info.run, party: { members: [info.party[0]!, { ...info.party[1]!, talentKeys: ['mina.starter'] }] },
    } });
    open('talents', 'mina');
    await loadChapter();
    expect(wrapper.find('[data-talent-star="mina.starter"]').exists()).toBe(true);
    await wrapper.get('[data-talent-star="mina.starter"]').trigger('click');
    await wrapper.get('[data-talent-equip]').trigger('click');
    await wrapper.get('form').trigger('submit');
    expect(wrapper.get('[data-talent-save]').attributes('disabled')).toBeDefined();
    expect(wrapper.get('[data-talent-member="porteur"]').attributes('disabled')).toBeDefined();
    await wrapper.get('form').trigger('submit');
    expect(remote.talents).toHaveBeenCalledTimes(1);
    refuse(new Error('La traversée a changé.'));
    await flushPromises();
    expect(wrapper.get('[data-talent-alert]').text()).toContain('La traversée a changé');
    expect(wrapper.get('[data-talent-star="mina.starter"]').attributes('data-state')).toBe('draft');
    expect(wrapper.emitted('changed')).toBeUndefined();
    await wrapper.get('form').trigger('submit');
    await flushPromises();
    expect(wrapper.find('[data-talent-alert]').exists()).toBe(false);
    expect(wrapper.get('[data-talent-star="mina.starter"]').attributes('data-state')).toBe('equipped');
    expect(wrapper.emitted('changed')).toHaveLength(1);
  });

  it('never offers the atelier to a player or during a pending purchase; exposes a Hall return for a verified developer', async () => {
    remote.devtools.mockReturnValue(true);
    remote.token.mockReturnValue('session');
    remote.availability.mockResolvedValue({ developerTrainingEnabled: true });
    remote.account.mockResolvedValueOnce({ role: 'Player' }).mockResolvedValue({ role: 'Developer' });
    const { wrapper, open, info } = await render();
    open('pause');
    await flushPromises();
    expect(wrapper.text()).not.toContain('Atelier de combat');
    await button(wrapper, 'Équipe').trigger('click');
    await button(wrapper, 'Pause').trigger('click');
    await flushPromises();
    expect(wrapper.get('a[href="/atelier?hall=traversal"]').text()).toBe('Atelier de combat');

    await wrapper.setProps({ info: { ...info, run: { ...info.run, spatialMerchantAttemptId: 'purchase' } } });
    expect(wrapper.text()).not.toContain('Atelier de combat');
    await wrapper.setProps({ info: { ...info, run: { ...info.run, currentRoom: { ...info.run.currentRoom, catalogRoomKey: 'room.palier' } } } });
    await button(wrapper, 'Équipe').trigger('click');
    await button(wrapper, 'Pause').trigger('click');
    await flushPromises();
    expect(wrapper.text()).not.toContain('Atelier de combat');
    expect(remote.account).toHaveBeenCalledTimes(2);
  });
});

it('turns the nine chapters from the keyboard and presents Hizumi without changing the saved identity', async () => {
  const info = fixture();
  const mage = info.party[1]!;
  mage.displayName = 'Mané';
  mage.definitionKey = 'character.mane';
  const { wrapper, open } = await render(info);
  open('party', mage.id);
  await nextTick();
  expect(wrapper.get('h2').text()).toBe('Hizumi Mastore');
  expect(mage.displayName).toBe('Mané');
  const nav = wrapper.get('nav[aria-label="Chapitres"]');
  expect(nav.findAll('button')).toHaveLength(9);
  await nav.trigger('keydown', { key: 'ArrowLeft' });
  expect(nav.get('[aria-current]').text()).toBe('Pause');
  expect(document.activeElement).toBe(nav.get('[aria-current]').element);
  await nav.trigger('keydown', { key: 'ArrowRight' });
  expect(wrapper.get('h2').text()).toBe('Hizumi Mastore');
});
