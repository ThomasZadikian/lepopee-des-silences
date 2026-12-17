// @vitest-environment jsdom
import { beforeEach, describe, expect, it } from 'vitest';
import { mount } from '@vue/test-utils';
import ItemsDevToolsWindow from './ItemsDevToolsWindow.vue';
import type { ItemDefinitionView } from '../../party/types/itemTypes';
import { useItemVocabulary } from '../../item-vocabulary/store';
import { TEST_ITEM_EFFECT_TYPES, TEST_ITEM_RARITIES, TEST_ITEM_TYPES } from '../../item-vocabulary/testFixtures';

beforeEach(() => {
  useItemVocabulary().install(TEST_ITEM_TYPES, TEST_ITEM_RARITIES, TEST_ITEM_EFFECT_TYPES);
});

const allItems: ItemDefinitionView[] = [
  {
    key: 'item.the-seuil', displayName: 'Thé du seuil', description: 'Restaure 25% de Vitalité.',
    category: 'Consumable', flavorTag: 'Consumable', rarity: 'Common', effectRunType: 'HealPercent', effectValue: 25,
  },
  {
    key: 'item.sceau-invite', displayName: "Sceau de l'invité reconnu", description: 'Souvenir d’une visite au Palais.',
    category: 'Relic', flavorTag: 'Trophée', rarity: 'Epic', effectRunType: null, effectValue: 0,
  },
];

function mountWindow(disabled = false, isLoading = false) {
  return mount(ItemsDevToolsWindow, { props: { disabled, isLoading, allItems } });
}

describe('ItemsDevToolsWindow', () => {
  it('lists every item in the catalog grid', () => {
    const wrapper = mountWindow();
    expect(wrapper.text()).toContain('Thé du seuil');
    expect(wrapper.text()).toContain("Sceau de l'invité reconnu");
  });

  it('shows the Catalog rarity label and accent on the list and selected item', async () => {
    const wrapper = mountWindow();
    const card = wrapper.findAll('.devtools-catalog-cell')[1];
    const label = card.get('.devtools-item-rarity');
    expect(label.text()).toBe('Épique');
    expect(label.attributes('style')).toContain('--item-rarity-color: #c7a2ff');
    await card.trigger('click');
    expect(wrapper.get('.devtools-catalog-sheet .devtools-item-rarity').text()).toBe('Épique');
  });

  it('filters items by search query', async () => {
    const wrapper = mountWindow();
    await wrapper.find('input.devtools-input').setValue('sceau');
    expect(wrapper.text()).toContain('Sceau');
    expect(wrapper.text()).not.toContain('Thé du seuil');
  });

  it('shows the description sheet only once an item is selected', async () => {
    const wrapper = mountWindow();
    expect(wrapper.text()).not.toContain('Restaure 25% de Vitalité.');
    const cell = wrapper.findAll('.devtools-catalog-cell').find((c) => c.text().includes('Thé du seuil'));
    await cell!.trigger('click');
    expect(wrapper.text()).toContain('Restaure 25% de Vitalité.');
  });

  it('emits addItem with the selected key and default quantity', async () => {
    const wrapper = mountWindow();
    const cell = wrapper.findAll('.devtools-catalog-cell').find((c) => c.text().includes('Thé du seuil'));
    await cell!.trigger('click');

    const btn = wrapper.findAll('button').find((b) => b.text().includes('Ajouter'));
    await btn!.trigger('click');

    expect(wrapper.emitted('addItem')).toEqual([['item.the-seuil', 1]]);
  });

  it('emits addItem with the chosen quantity, clamped to [1,99]', async () => {
    const wrapper = mountWindow();
    const cell = wrapper.findAll('.devtools-catalog-cell').find((c) => c.text().includes('Thé du seuil'));
    await cell!.trigger('click');

    await wrapper.find('input[type="number"]').setValue(150);
    const btn = wrapper.findAll('button').find((b) => b.text().includes('Ajouter'));
    await btn!.trigger('click');

    expect(wrapper.emitted('addItem')).toEqual([['item.the-seuil', 99]]);
  });

  it('shows nothing to add when no item is selected', () => {
    const wrapper = mountWindow();
    expect(wrapper.findAll('button').find((b) => b.text().includes('Ajouter'))).toBeUndefined();
  });
});
