// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { describe, expect, it, vi } from 'vitest';
import { shallowReactive } from 'vue';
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
});
