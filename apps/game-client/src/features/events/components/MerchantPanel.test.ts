// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import MerchantPanel from './MerchantPanel.vue';
import type { RewardOfferDto } from '../../rewards/types/rewardTypes';

const decline = { id: 'exit', rewardType: 'Decline', label: 'Refuser', description: '', payloadKey: 'decline:merchant' };
const potion = { id: 'buy', rewardType: 'TemporaryItem', label: 'Potion', description: 'Rend 20 PV.', palaceShardCost: 150, rarity: 'Common' };
const tea = { id: 'sell', rewardType: 'MerchantSale', label: 'Reste de thé', description: 'Rend 35 % des PV et du mana.', palaceShardSalePrice: 75, rarity: 'Common' };
const offer = { id: 'offer', choices: [decline, potion, tea] } satisfies RewardOfferDto;
const open = (props: Partial<{ offer: RewardOfferDto; balance: number | null; busy: boolean }> = {}) =>
  mount(MerchantPanel, { props: { offer, balance: 180, busy: false, ...props } });
const button = (wrapper: ReturnType<typeof open>, text: string) => wrapper.findAll('button').find(b => b.text().startsWith(text))!;

describe('Comptoir du Hall', () => {
  it('ouvre le dialogue et présente un achat sans le confirmer sur la sélection', async () => {
    const wrapper = open();
    expect(wrapper.text()).toContain('Avant de reprendre la route');
    await button(wrapper, 'Montre-moi').trigger('click');
    expect(wrapper.text()).toContain('Rend 20 PV.');
    expect(wrapper.emitted('select')).toBeUndefined();
    await button(wrapper, 'Acheter 1').trigger('click');
    expect(wrapper.emitted('select')).toEqual([['buy']]);
  });

  it('affiche l’Écho dans Discuter sans ajouter de second portrait ni écrire dans la partie', async () => {
    const wrapper = open();
    expect(wrapper.find('[data-dialogue-previous]').exists()).toBe(false);
    expect(wrapper.get('[data-dialogue-active]').text()).toContain('Avant de reprendre la route');
    await button(wrapper, 'Qu’est-ce qu’on raconte').trigger('click');
    expect(wrapper.get('[data-dialogue-previous]').text()).toContain('Qu’est-ce qu’on raconte dans le Hall ?');
    expect(wrapper.get('[data-dialogue-active]').text()).toContain('Le Hall a ses habitudes');
    expect(wrapper.findAll('img')).toHaveLength(1);
    expect(wrapper.emitted('select')).toBeUndefined();
    await button(wrapper, 'Revenir à la conversation').trigger('click');
    expect(wrapper.find('[data-dialogue-previous]').exists()).toBe(false);
  });

  it('bloque un achat trop cher et affiche la description', async () => {
    const wrapper = open({ balance: 149 });
    await button(wrapper, 'Acheter').trigger('click');
    expect(wrapper.text()).toContain('Solde insuffisant');
    expect(button(wrapper, 'Acheter 1').attributes('disabled')).toBeDefined();
  });

  it('distingue la revente de l’achat et ne vend qu’après confirmation', async () => {
    const wrapper = open();
    await button(wrapper, 'Vendre').trigger('click');
    expect(wrapper.text()).toContain('Reste de thé');
    expect(wrapper.text()).not.toContain('Potion');
    await button(wrapper, 'Vendre 1').trigger('click');
    expect(wrapper.emitted('select')).toEqual([['sell']]);
  });

  it('affiche les onglets vides et quitte sans achat via Échap', async () => {
    const wrapper = open({ offer: { id: 'empty', choices: [decline] } });
    await button(wrapper, 'Acheter').trigger('click');
    expect(wrapper.text()).toContain('Aucun article en stock');
    await button(wrapper, 'Vendre').trigger('click');
    expect(wrapper.text()).toContain('Aucun objet à revendre');
    await wrapper.find('[role=dialog]').trigger('keydown', { key: 'Escape' });
    expect(wrapper.emitted('select')).toEqual([['exit']]);
  });
});
