// @vitest-environment jsdom

import { flushPromises, mount } from '@vue/test-utils';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import BesacePanel from './BesacePanel.vue';
import { inventoryApi } from '../../features/inventory/api/inventoryApi';
import { itemsApi } from '../../features/party/api/itemsApi';

const mocks = vi.hoisted(() => ({
  runStore: {
    currentRun: null as any,
    shouldShowCombatScene: false,
    loadRun: vi.fn(),
    grantPermanentItem: vi.fn(),
    syncPartyStats: vi.fn(),
  },

}));

vi.mock('../../features/runs/stores/runStore', () => ({
  useRunStore: () => mocks.runStore,
}));

vi.mock('../../features/inventory/api/inventoryApi', () => ({
  inventoryApi: {
    useItem: vi.fn(),
    changeRunEquipment: vi.fn(),
  },
}));

vi.mock('../../features/party/api/itemsApi', () => ({
  itemsApi: { listActive: vi.fn() },
}));

vi.mock('../theme/typeColors', () => ({
  itemTypeMeta: (type?: string | null) => ({ label: type ?? 'Objet', glyph: '*', color: 'type-color' }),
  itemRarityMeta: (rarity?: string | null) => ({ code: rarity?.toLowerCase(), label: rarity ?? 'Common', glyph: '·', color: '#78b7ff' }),
  itemEffectTypeMeta: (effect?: string | null) => ({ label: effect ?? 'Effet', glyph: '+', color: 'effect-color' }),
}));

function item(overrides: Record<string, unknown> = {}) {
  return {
    id: `item-${Math.random()}`,
    definitionKey: 'item.default',
    displayName: 'Objet',
    description: 'Description',
    type: 'Misc',
    rarity: 'Common',
    quantity: 1,
    isUsable: false,
    effectType: 'None',
    effectAmount: 0,
    tacticalAreaShape: undefined,
    requiresLineOfSight: false,
    equipSlot: undefined,
    ...overrides,
  } as any;
}

function findCell(wrapper: ReturnType<typeof mount>, name: string) {
  const cell = wrapper.findAll('.bp-cell').find((candidate) => candidate.text().includes(name));
  if (!cell) throw new Error(`Cell ${name} not found`);
  return cell;
}

function mountPanel(items: any[], capacity: number | null | undefined = 10) {
  return mount(BesacePanel, {
    props: { items, runId: 'run-1', capacity },
    global: {
      stubs: {
        BookReader: {
          props: ['modelValue', 'title', 'pages'],
          template: '<div data-test="reader">{{ title }}:{{ pages?.length }}</div>',
        },
      },
    },
  });
}

describe('BesacePanel coverage margin', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mocks.runStore.currentRun = {
      id: 'run-1',
      party: {
        members: [
          {
            id: 'char-1',
            displayName: 'Thomas',
            skills: [],
          },
        ],
      },
    };
    mocks.runStore.shouldShowCombatScene = false;
    vi.mocked(itemsApi.listActive).mockResolvedValue({ items: [] } as any);
    vi.mocked(inventoryApi.useItem).mockResolvedValue({} as any);
  });

  it('uses Catalog rarity separately from the checked selection and the item category', async () => {
    const wrapper = mountPanel([item({ id: 'armor', type: 'Equipment', displayName: 'Cape', rarity: 'Rare' })]);
    const cell = findCell(wrapper, 'Cape');
    expect(cell.attributes('data-item-rarity')).toBe('rare');
    expect(cell.attributes('style')).toContain('--item-rarity-color: #78b7ff');
    expect(cell.get('.nocturne-rarity-label__diamond').attributes('aria-hidden')).toBe('true');
    expect(cell.get('.bp-cell__rarity').text()).toBe('Rare');
    expect(cell.attributes('aria-pressed')).toBe('false');
    await cell.trigger('click');
    expect(cell.attributes('aria-pressed')).toBe('true');
    expect(cell.get('.nocturne-rarity-check').attributes('aria-hidden')).toBe('true');
    expect(wrapper.get('.bp-sheet').attributes('data-item-rarity')).toBe('rare');
  });

  it('groups every category and covers effect, rank area, value and readable fallbacks', async () => {
    vi.mocked(itemsApi.listActive).mockResolvedValue({
      items: [
        { key: 'weapon', readablePages: [], palaceShardCost: 4, himLitShardCost: 2 },
        { key: 'book', readablePages: ['p1', 'p2'], palaceShardCost: null },
        { key: 'free', readablePages: null, palaceShardCost: 0 },
      ],
    } as any);
    const items = [
      item({ id: 'w', definitionKey: 'weapon', displayName: 'Arme', equipSlot: 'Weapon', type: 'Weapon', quantity: 2, effectType: 'HealthPercent', effectAmount: 25, tacticalAreaShape: 'Cross', origin: { kind: 'Combat', roomName: 'Hall du Palais', actorName: 'Sentinelle du seuil' } }),
      item({ id: 'a', definitionKey: 'accessory', displayName: 'Accessoire', equipSlot: 'Accessory', type: 'Equipment', effectType: 'NarrativeFragment', effectAmount: 0, tacticalAreaShape: 'Diamond' }),
      item({ id: 'r', definitionKey: 'relic', displayName: 'Relique', equipSlot: 'Relic', type: 'Relic', tacticalAreaShape: 'Map' }),
      item({ id: 'c', definitionKey: 'consumable', displayName: 'Soin', type: 'Consumable', isUsable: true, effectType: 'Heal', effectAmount: 10, tacticalAreaShape: 'Single' }),
      item({ id: 'o', definitionKey: 'free', displayName: 'Autre', type: 'Misc', effectType: 'Heal', effectAmount: 0 }),
      item({ id: 'b', definitionKey: 'book', displayName: 'Livre', type: 'Book' }),
    ];
    const wrapper = mountPanel(items, items.length);
    await flushPromises();

    expect(wrapper.text()).toContain('Accessoires');
    expect(wrapper.text()).toContain('Armes');
    expect(wrapper.text()).toContain('Objets de soin');
    expect(wrapper.text()).toContain('Autres');
    expect(wrapper.find('.bp-capacity').classes()).toContain('bp-capacity--full');

    await findCell(wrapper, 'Arme').trigger('click');
    expect(wrapper.text()).toContain('+25% HealthPercent');
    expect(wrapper.text()).toContain('Zone : Même rang');
    expect(wrapper.find('.bp-sheet__origin').text()).toBe('Provenance : Hall du Palais · Sentinelle du seuil');
    expect(wrapper.text()).not.toContain('ligne de vue');
    expect(wrapper.find('.bp-sheet__value').text()).toContain('4 éclats du Palais');
    expect(wrapper.find('.bp-sheet__value').text()).not.toContain("Him'Lit");

    await findCell(wrapper, 'Accessoire').trigger('click');
    expect(wrapper.text()).toContain('NarrativeFragment');
    expect(wrapper.text()).toContain('Zone : Rang visé et rangs voisins');
    expect(wrapper.text()).not.toContain('ligne de vue');

    await findCell(wrapper, 'Relique').trigger('click');
    expect(wrapper.text()).toContain('Zone : Toute l’arène');
    expect(wrapper.find('.bp-sheet__effect').exists()).toBe(false);

    await findCell(wrapper, 'Soin').trigger('click');
    expect(wrapper.text()).toContain('+10 Heal');
    expect(wrapper.text()).toContain('Zone : Cible unique');

    await findCell(wrapper, 'Autre').trigger('click');
    expect(wrapper.find('.bp-sheet__effect').exists()).toBe(false);
    expect(wrapper.find('.bp-sheet__contract').exists()).toBe(false);
    expect(wrapper.find('.bp-sheet__origin').text()).toBe('Provenance : Non renseignée');
    expect(wrapper.find('.bp-sheet__value').exists()).toBe(false);

    await findCell(wrapper, 'Livre').trigger('click');
    expect(wrapper.find('.bp-btn').text()).toBe('Lire');
    await wrapper.find('.bp-btn').trigger('click');
    expect(wrapper.find('[data-test="reader"]').exists()).toBe(true);

    const firstGroup = wrapper.find('.bp-group-head');
    expect(wrapper.findAll('.bp-grid').length).toBeGreaterThan(0);
    await firstGroup.trigger('click');
    expect(firstGroup.text()).toContain('▸');
    await firstGroup.trigger('click');
    expect(firstGroup.text()).toContain('▾');
  });

  it('uses consumables successfully and exposes both error families', async () => {
    const usable = item({ id: 'use', definitionKey: 'use', displayName: 'Potion', type: 'Consumable', isUsable: true });
    const wrapper = mountPanel([usable], null);
    await flushPromises();
    expect(wrapper.text()).not.toContain('/ 10');

    await findCell(wrapper, 'Potion').trigger('click');
    await wrapper.find('.bp-btn').trigger('click');
    await flushPromises();
    expect(inventoryApi.useItem).toHaveBeenCalledWith('run-1', 'use', 'char-1');
    expect(mocks.runStore.loadRun).toHaveBeenCalledWith('run-1');
    expect(wrapper.find('.bp-sheet').exists()).toBe(false);

    vi.mocked(inventoryApi.useItem).mockRejectedValueOnce(new Error('Impossible'));
    await findCell(wrapper, 'Potion').trigger('click');
    await wrapper.find('.bp-btn').trigger('click');
    await flushPromises();
    expect(wrapper.text()).toContain('Impossible');

    vi.mocked(inventoryApi.useItem).mockRejectedValueOnce('bad');
    await wrapper.find('.bp-btn').trigger('click');
    await flushPromises();
    expect(wrapper.text()).toContain("L'utilisation a échoué.");
  });

  it('targets the selected living companion with a supported potion, never the default character', async () => {
    mocks.runStore.currentRun.party.members.push(
      { id: 'ally', displayName: 'Mané', skills: [] },
      { id: 'ko', displayName: 'Élise', skills: [], isDefeated: true },
    );
    const wrapper = mountPanel([item({
      id: 'potion', displayName: 'Baume', type: 'Consumable', effectType: 'Heal',
      isUsable: true, canTargetCompanionOutsideCombat: true,
    })]);
    await findCell(wrapper, 'Baume').trigger('click');

    const targetSelect = wrapper.get('select');
    expect(wrapper.text()).toContain('Utiliser sur');
    expect(targetSelect.get('option[value="ko"]').attributes('disabled')).toBeDefined();
    await targetSelect.setValue('ally');
    await wrapper.get('.bp-btn').trigger('click');
    await flushPromises();

    expect(inventoryApi.useItem).toHaveBeenCalledExactlyOnceWith('run-1', 'potion', 'ally');
  });

  it('does not present a resurrection item as usable outside combat', async () => {
    const wrapper = mountPanel([item({
      id: 'revive', displayName: 'Baume de dernier recours', type: 'Consumable',
      effectType: 'RevivePercent', isUsable: true,
    })]);
    await findCell(wrapper, 'Baume de dernier recours').trigger('click');

    expect(wrapper.text()).toContain('En combat uniquement, sur un allié K.O.');
    expect(wrapper.find('.bp-btn').exists()).toBe(false);
  });

  it('equips the Gantelet de trempe on a run-only ally from Besace without creating a permanent item', async () => {
    mocks.runStore.currentRun.party.members.push({ id: 'test', displayName: 'Mina', skills: [] });
    vi.mocked(itemsApi.listActive).mockResolvedValue({
      items: [{ key: 'item.gantelet-trempe', allowedSlots: ['Hand'] }],
    } as any);
    vi.mocked(inventoryApi.changeRunEquipment).mockResolvedValue({
      run: { ...mocks.runStore.currentRun, inventoryItems: [] },
    });
    const wrapper = mountPanel([item({
      id: 'gantelet-123', definitionKey: 'item.gantelet-trempe', displayName: 'Gantelet de trempe',
      type: 'Equipment', usageMode: 'Equip',
    })]);
    await flushPromises();

    await findCell(wrapper, 'Gantelet de trempe').trigger('click');
    await wrapper.findAll('select')[0]!.setValue('test');
    expect(wrapper.findAll('select')[1]!.element.value).toBe('Hand');
    expect(wrapper.get('.bp-btn').attributes('disabled')).toBeUndefined();
    await wrapper.get('.bp-btn').trigger('click');
    await flushPromises();

    expect(inventoryApi.changeRunEquipment).toHaveBeenCalledExactlyOnceWith('run-1', 'test', 'Hand', 'gantelet-123');
    expect(mocks.runStore.grantPermanentItem).not.toHaveBeenCalled();
    expect(mocks.runStore.syncPartyStats).not.toHaveBeenCalled();
    expect(wrapper.find('.bp-sheet').exists()).toBe(false);
  });

  it('shows a historical grimoire without offering to learn or use it', async () => {
    const itemInSave = item({ id: 'legacy', definitionKey: 'legacy', displayName: 'Ancien ouvrage', type: 'Grimoire', isUsable: true });
    const wrapper = mountPanel([itemInSave]);
    await flushPromises();

    await findCell(wrapper, 'Ancien ouvrage').trigger('click');
    expect(wrapper.text()).toContain('Cet ancien objet ne permet plus d’apprendre de sort.');
    expect(wrapper.find('.bp-sheet__actions button').exists()).toBe(false);
  });

  it('warns before replacing the selected ring and shows authoritative rejection', async () => {
    mocks.runStore.currentRun.party.members[0].equipmentLoadout = [{ position: 'Ring2', definitionKey: 'old-ring' }];
    vi.mocked(itemsApi.listActive).mockResolvedValue({
      items: [{ key: 'ring', allowedSlots: ['Ring'] }, { key: 'old-ring', displayName: 'Bague portée', rarity: 'Rare' }],
    } as any);
    vi.mocked(inventoryApi.changeRunEquipment).mockRejectedValueOnce(new Error('Seconde bague unique interdite'));
    const wrapper = mountPanel([item({
      id: 'ring-instance', definitionKey: 'ring', displayName: 'Bague', type: 'Equipment', usageMode: 'Equip',
    })]);
    await flushPromises();
    await findCell(wrapper, 'Bague').trigger('click');
    await wrapper.findAll('select')[1]!.setValue('Ring2');
    expect(wrapper.text()).toContain('Remplace l’objet porté');
    expect(wrapper.get('.bp-sheet__previous').attributes('data-item-rarity')).toBe('rare');
    expect(wrapper.get('.bp-sheet__previous').text()).toContain('Bague portée');
    await wrapper.get('.bp-btn').trigger('click');
    await flushPromises();

    expect(inventoryApi.changeRunEquipment).toHaveBeenCalledExactlyOnceWith('run-1', 'char-1', 'Ring2', 'ring-instance');
    expect(wrapper.get('[role="alert"]').text()).toBe('Seconde bague unique interdite');
  });

  it('handles empty bags and catalog failures without surfacing an error', async () => {
    vi.mocked(itemsApi.listActive).mockRejectedValue('offline');
    const wrapper = mountPanel([], null);
    await flushPromises();

    expect(wrapper.text()).toContain('Ton sac est vide.');
    expect(wrapper.text()).toContain('0');
  });
});
