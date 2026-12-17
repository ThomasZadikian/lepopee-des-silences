// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { describe, expect, it, vi } from 'vitest';
import { shallowReactive } from 'vue';
import { useItemVocabulary } from '../../../item-vocabulary/store';
import { TEST_ITEM_EFFECT_TYPES, TEST_ITEM_RARITIES, TEST_ITEM_TYPES } from '../../../item-vocabulary/testFixtures';
import type { RunDto, RunItemDto, RunPartyMemberDto } from '../../types/runTypes';
import RunEquipmentTab from './RunEquipmentTab.vue';
import { allowedEquipmentPositions } from './runEquipment';

const mocks = vi.hoisted(() => ({ change: vi.fn(), catalogue: vi.fn(), useRunStore: vi.fn() }));

vi.mock('../../stores/runStore', () => ({ useRunStore: mocks.useRunStore }));
vi.mock('../../../party/api/itemsApi', () => ({ itemsApi: { listActive: mocks.catalogue } }));
vi.mock('../../../inventory/api/inventoryApi', () => ({ inventoryApi: { changeRunEquipment: mocks.change } }));

describe('RunEquipmentTab', () => {
  it('lists catalog slots using the same concrete locations as the server', () => {
    expect(allowedEquipmentPositions(['weapon', 'Ring', 'Hand'])).toEqual(['MainWeapon', 'Hand', 'Ring1', 'Ring2']);
    expect(allowedEquipmentPositions(['Unsupported'])).toEqual([]);
  });

  it('displays and removes a companion’s actual live assignment, leaving profile equipment intact', async () => {
    const member: RunPartyMemberDto = {
      id: 'hero-2', displayName: 'Mina', definitionKey: 'mina', currentVitality: 10, maxVitality: 12,
      guard: 0, mana: 2, charge: 0, isActive: false, isDefeated: false, skills: [],
      equipmentLoadout: [
        { itemId: 'loaned-weapon', definitionKey: 'weapon', position: 'MainWeapon', isProfileItem: true, origin: { kind: 'Starter' } },
        { itemId: 'run-glove', definitionKey: 'gantelet', position: 'Hand', isProfileItem: false, origin: { kind: 'Combat', roomName: 'Hall du Palais', actorName: 'Sentinelle du seuil' } },
      ],
    };
    const original = { id: 'run-1', party: { members: [member] } } as RunDto;
    const store = shallowReactive({ currentRun: original, shouldShowCombatScene: false });
    mocks.useRunStore.mockReturnValue(store);
    mocks.catalogue.mockResolvedValue({
      items: [
        { key: 'gantelet', displayName: 'Gantelet de trempe', allowedSlots: ['Hand'] },
        { key: 'weapon', displayName: 'Arme de départ', allowedSlots: ['MainWeapon'] },
      ],
    });
    mocks.change.mockResolvedValue({
      run: { ...original, party: { members: [{ ...member, equipmentLoadout: member.equipmentLoadout?.filter(item => item.isProfileItem) }] } },
    });

    const wrapper = mount(RunEquipmentTab, { props: { runId: 'run-1', member, items: [] as RunItemDto[] } });
    await flushPromises();
    expect(wrapper.text()).toContain('Gantelet de trempe');
    await wrapper.get('[data-equipment-slot=MainWeapon]').trigger('click');
    expect(wrapper.text()).toContain('Équipement de départ');
    expect(wrapper.findAll('[data-equipment-slot]')).toHaveLength(10);
    const hand = wrapper.get('[data-equipment-slot=Hand]');
    expect(hand.text()).toContain('Gantelet de trempe');
    await hand.trigger('click');
    expect(wrapper.text()).toContain('Hall du Palais · Sentinelle du seuil');
    await wrapper.findAll('button').find((button) => button.text() === 'Retirer')!.trigger('click');
    await flushPromises();

    expect(mocks.change).toHaveBeenCalledExactlyOnceWith('run-1', 'hero-2', 'Hand', null);
    expect(wrapper.get('[data-equipment-slot=Hand]').text()).toContain('Vide');
    expect(wrapper.findAll('[data-equipment-slot]')).toHaveLength(10);
    expect(wrapper.text()).toContain('Arme de départ');
  });

  it("uses only a chromatic shard on legendary gear, confirms the irreversible roll, and displays the actual bonus", async () => {
    useItemVocabulary().install(TEST_ITEM_TYPES, TEST_ITEM_RARITIES, TEST_ITEM_EFFECT_TYPES);
    const legendaryKey = 'item.palace-starter.head.legendary';
    const chromaticKey = 'item.palace-starter.head.chromatic.magicdefense';
    const assignment = { itemId: 'helme', definitionKey: legendaryKey, position: 'Head', isProfileItem: false, origin: { kind: 'Starter' } };
    const member: RunPartyMemberDto = {
      id: 'hero-2', displayName: 'Mina', definitionKey: 'mina', currentVitality: 10, maxVitality: 12,
      guard: 0, mana: 2, charge: 0, isActive: false, isDefeated: false, skills: [], equipmentLoadout: [assignment],
    };
    const original = { id: 'run-1', party: { members: [member] } } as RunDto;
    const store = shallowReactive({ currentRun: original, shouldShowCombatScene: false });
    mocks.useRunStore.mockReturnValue(store);
    const primary = { kind: 'StatBonus', statKind: 'Defense', amount: 15 };
    const secondary = { kind: 'StatBonus', statKind: 'MagicDefense', amount: 5 };
    mocks.catalogue.mockResolvedValue({
      items: [
        { key: legendaryKey, displayName: 'Heaume du Palais', description: '+15 Défense', rarity: 'Legendary', equipmentEffects: [primary] },
        { key: chromaticKey, displayName: 'Heaume du Palais', description: '+15 Défense et +5 Défense magique',
          rarity: 'Chromatic', equipmentEffects: [primary, secondary] },
      ],
    });
    mocks.change.mockClear();
    mocks.change.mockResolvedValue({
      run: { ...original, party: { members: [{ ...member, equipmentLoadout: [{ ...assignment, definitionKey: chromaticKey }] }] } },
    });
    const forge = { definitionKey: 'item.palace-forge-shard', quantity: 3 } as RunItemDto;
    const chromatic = { definitionKey: 'item.palace-chromatic-shard', quantity: 1 } as RunItemDto;
    const wrapper = mount(RunEquipmentTab, { props: { runId: 'run-1', member, items: [forge] } });
    await flushPromises();

    const button = (label: string) => wrapper.findAll('button').find((entry) => entry.text() === label);
    expect(wrapper.get('[data-equipment-slot=Head]').get('.nocturne-rarity-label').text()).toBe('Légendaire');
    expect(wrapper.get('[data-equipment-slot=Head]').get('.nocturne-rarity-check').attributes('aria-hidden')).toBe('true');
    expect(wrapper.get('[data-equipment-slot=MainWeapon]').attributes('data-item-rarity')).toBeUndefined();
    expect(wrapper.get('.run-equipment__tier[data-item-rarity=chromatic]').text()).toContain('Chromatique');
    expect(button('Passer en chromatique')?.attributes('disabled')).toBeDefined();
    expect(wrapper.text()).toContain('seconde caractéristique aléatoire');
    expect(wrapper.text()).not.toContain('Bonus chromatique obtenu');

    await wrapper.setProps({ items: [forge, chromatic] });
    await button('Passer en chromatique')!.trigger('click');
    expect(mocks.change).not.toHaveBeenCalled();
    await button('Annuler')!.trigger('click');
    expect(button('Dépenser 1 éclat chromatique')).toBeUndefined();
    await button('Passer en chromatique')!.trigger('click');
    await button('Dépenser 1 éclat chromatique')!.trigger('click');
    await flushPromises();

    expect(mocks.change).toHaveBeenCalledExactlyOnceWith('run-1', 'hero-2', 'Head', 'helme', legendaryKey);
    expect(wrapper.get('[data-equipment-slot=Head]').attributes('data-item-rarity')).toBe('chromatic');
    expect(wrapper.get('[data-equipment-slot=Head]').get('.nocturne-rarity-label').text()).toBe('Chromatique');
    expect(wrapper.text()).toContain('Bonus chromatique obtenu : +5 Défense magique');
    expect(button('Passer en chromatique')).toBeUndefined();
  });
});
