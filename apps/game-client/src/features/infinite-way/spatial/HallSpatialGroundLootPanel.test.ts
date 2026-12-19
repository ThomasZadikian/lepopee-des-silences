// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import type { GroundItemDto } from '../../runs/types/runTypes';
import HallSpatialGroundLootPanel from './HallSpatialGroundLootPanel.vue';

const loot = { id: 'existing-drop', displayName: 'Médaillon du Veilleur', quantity: 1, rarity: 'Rare' } as GroundItemDto;
describe('Hall spatial ground loot panel', () => {
  it('requires an explicit approach and collection, and does not infer reach from item presence', async () => {
    const card = mount(HallSpatialGroundLootPanel, { props: { items: [loot], canApproach: true, canCollect: false, busy: false } });
    expect(card.find('[data-spatial-ground-collect]').attributes('disabled')).toBeDefined();
    await card.get('[data-spatial-ground-approach]').trigger('click');
    expect(card.emitted('approach')).toEqual([[]]);
    expect(card.emitted('collect')).toBeUndefined();
    await card.setProps({ canCollect: true });
    expect(card.find('[data-spatial-ground-approach]').exists()).toBe(false);
    await card.get('[data-spatial-ground-collect]').trigger('click');
    expect(card.emitted('collect')).toEqual([['existing-drop']]);
  });

  it('does not present collection for consumed loot and keeps errors readable', async () => {
    const card = mount(HallSpatialGroundLootPanel, { props: { items: [], canApproach: false, canCollect: false, busy: false, error: 'Le butin a changé.' } });
    expect(card.find('[data-spatial-ground-collect]').exists()).toBe(false);
    expect(card.get('[role=alert]').text()).toBe('Le butin a changé.');
    await card.get('[data-spatial-ground-close]').trigger('click');
    expect(card.emitted('close')).toEqual([[]]);
  });
});
