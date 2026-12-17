// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';

import GroundPickupDialog from './GroundPickupDialog.vue';

describe('échange de butin lorsque la besace est pleine', () => {
  const deposit = { id: 'crystal', definitionKey: 'item.crystal', displayName: 'Éclat de forge du Palais', rarity: 'Rare', quantity: 1 };
  const tea = {
    id: 'tea', definitionKey: 'item.tea', description: '', displayName: 'Reste de thé',
    rarity: 'Rare', type: 'Consumable', quantity: 2, effectType: 'Heal', effectAmount: 35,
  };

  it('donne le focus à la décision sûre, laisse choisir un objet puis rend le focus à l’ouvreur', async () => {
    const opener = document.createElement('button');
    document.body.append(opener);
    opener.focus();
    const view = mount(GroundPickupDialog, {
      attachTo: document.body, props: { item: deposit, candidates: [tea], busy: false },
    });
    try {
      expect(view.get('dialog').attributes('open')).toBeDefined();
      const safe = view.get('footer button');
      expect(document.activeElement).toBe(safe.element);
      expect(view.get('.ground-choice__item').text()).toContain('Reste de thé');
      expect(view.get('.ground-choice__meta').text()).toContain('×2');
      await view.get('.ground-choice__item').trigger('click');
      expect(view.emitted('swap')).toEqual([['tea']]);
      await view.get('dialog').trigger('cancel');
      expect(view.emitted('leave')).toHaveLength(1);
    } finally {
      view.unmount();
      expect(document.activeElement).toBe(opener);
      opener.remove();
    }
  });

  it('empêche une deuxième décision pendant l’échange et décrit une besace sans objet déposable', async () => {
    const view = mount(GroundPickupDialog, { props: { item: deposit, candidates: [], busy: true } });
    try {
      expect(view.text()).toContain('Aucun objet de la besace ne peut être déposé.');
      expect(view.get('footer button').attributes('disabled')).toBeDefined();
      await view.get('dialog').trigger('cancel');
      expect(view.emitted('leave')).toBeUndefined();
      await view.setProps({ busy: false });
      await view.get('footer button').trigger('click');
      expect(view.emitted('leave')).toHaveLength(1);
    } finally { view.unmount(); }
  });
});
