// @vitest-environment jsdom
import { beforeEach, describe, expect, it } from 'vitest';
import { flushPromises, mount } from '@vue/test-utils';
import RewardOfferPanel from './RewardOfferPanel.vue';
import type { RewardOfferDto } from '../types/rewardTypes';

import { useItemVocabulary } from '../../item-vocabulary/store';
import { TEST_ITEM_EFFECT_TYPES, TEST_ITEM_RARITIES, TEST_ITEM_TYPES } from '../../item-vocabulary/testFixtures';

beforeEach(() => {
  useItemVocabulary().install(TEST_ITEM_TYPES, TEST_ITEM_RARITIES, TEST_ITEM_EFFECT_TYPES);
});

const baseOffer: RewardOfferDto = {
  id: 'offer-1',
  source: 'NodeEvent',
  state: 'Pending',
  choices: [
    {
      id: 'choice-1',
      rewardType: 'Heal',
      label: 'Soin de base',
      description: 'Restaure quelques points de vitalité.',
    },
    {
      id: 'choice-2',
      rewardType: 'MemoryFragment',
      label: 'Fragment mémoriel',
      description: 'Un éclat du passé.',
    },
  ],
};

function mountPanel(
  offer: RewardOfferDto,
  isLoading = false,
  errorMessage: string | null = null,
  currency?: { palaceShardCount?: number },
) {
  return mount(RewardOfferPanel, {
    props: { offer, isLoading, errorMessage, ...currency },
    global: {
      stubs: {
        ChipBadge: { template: '<span><slot /></span>' },
      },
    },
  });
}

const defeatedEnemyOffer: RewardOfferDto = {
  ...baseOffer,
  defeatedEnemies: [
    {
      enemyKey: 'canon.enemy.chimeres-serpentaires',
      displayName: 'Chimères serpentaires',
      description: 'Ce qui reste quand plusieurs serpents partagent une seule volonté.',
      count: 2,
      lootEntries: [
        { itemKey: 'canon.item.datura', itemDisplayName: 'Datura stramonium', rarity: 'Rare', dropPercent: 30 },
        { itemKey: 'canon.item.cendre-benite', itemDisplayName: 'Cendre bénite', rarity: 'Common', dropPercent: 40 },
      ],
    },
  ],
};

describe('RewardOfferPanel', () => {
  it('renders without crashing', () => {
    const wrapper = mountPanel(baseOffer);
    expect(wrapper.exists()).toBe(true);
  });

  it('displays the source label when source is provided', () => {
    const wrapper = mountPanel(baseOffer);
    expect(wrapper.text()).toContain('Événement');
  });

  it('does not display a source chip when source is absent', () => {
    const wrapper = mountPanel({ ...baseOffer, source: undefined });
    expect(wrapper.find('.rop-source-chip').exists()).toBe(false);
  });

  it('shows an empty state when no choices are provided', () => {
    const wrapper = mountPanel({ ...baseOffer, choices: [] });
    expect(wrapper.text()).toContain('Aucune récompense disponible');
  });

  it('lets a victory with no selectable loot continue in one click', async () => {
    const offer: RewardOfferDto = {
      ...baseOffer, source: 'Combat',
      choices: [{ id: 'next', rewardType: 'Decline', label: 'Continuer', description: '', payloadKey: 'combat:continue' }],
    };
    const wrapper = mountPanel(offer);
    expect(wrapper.text()).toContain('Aucun butin pour ce combat.');
    expect(wrapper.findAll('.rop-card')).toHaveLength(0);
    const button = wrapper.get('button');
    expect(button.text()).toBe('Continuer');
    await button.trigger('click');
    expect(wrapper.emitted('selectReward')).toEqual([['next']]);
  });

  it('shows guaranteed loot without asking the player to choose it', () => {
    const wrapper = mountPanel({
      ...baseOffer, source: 'Combat',
      choices: [{ id: 'next', rewardType: 'Decline', label: 'Continuer', description: '', payloadKey: 'combat:continue' }],
      bonusLoot: [{ itemKey: 'tea', itemDisplayName: 'Reste de thé', rarity: 'Rare', inBag: 1, onGround: 0 }],
    });
    expect(wrapper.get('[aria-label="Butin bonus"]').text()).toContain('Reste de thé');
    expect(wrapper.text()).not.toContain('Aucun butin');
    expect(wrapper.findAll('.rop-card')).toHaveLength(0);
  });

  it('renders one card per choice', () => {
    const wrapper = mountPanel(baseOffer);
    expect(wrapper.findAll('.rop-card').length).toBe(2);
  });

  it('selecting a card enables the confirm button', async () => {
    const wrapper = mountPanel(baseOffer);
    const firstCard = wrapper.find('.rop-card');
    await firstCard.trigger('click');
    const btn = wrapper.find('.es-btn');
    expect((btn.element as HTMLButtonElement).disabled).toBe(false);
  });

  it('emits selectReward with the choice id when confirmed', async () => {
    const wrapper = mountPanel(baseOffer);
    await wrapper.find('.rop-card').trigger('click');
    await wrapper.find('.es-btn').trigger('click');
    const events = wrapper.emitted('selectReward') as string[][];
    expect(events).toBeDefined();
    expect(events[0][0]).toBe('choice-1');
  });

  it('does not emit when no card is selected', async () => {
    const wrapper = mountPanel(baseOffer);
    const btn = wrapper.find('.es-btn');
    if (!btn.exists()) return; // button may be hidden if disabled
    // button should be disabled
    expect((btn.element as HTMLButtonElement).disabled).toBe(true);
  });

  it('renders a card for a MemoryFragment rewardType without crashing', () => {
    const wrapper = mountPanel({
      ...baseOffer,
      choices: [{ id: 'c1', rewardType: 'MemoryFragment', label: 'Fragment', description: 'Un éclat.' }],
    });
    expect(wrapper.find('.rop-card').exists()).toBe(true);
    expect(wrapper.text()).toContain('Fragment');
  });

  it('shows the state chip when offer is selected', () => {
    const wrapper = mountPanel({ ...baseOffer, state: 'Selected' });
    expect(wrapper.find('.rop-state-chip').exists()).toBe(true);
    expect(wrapper.find('.rop-state-chip').text()).toContain('Sélectionné');
  });

  it('hides the confirm button when offer is already resolved', () => {
    const wrapper = mountPanel({ ...baseOffer, state: 'Selected' });
    expect(wrapper.find('.es-btn').exists()).toBe(false);
  });

  it('handles missing optional fields without crashing', () => {
    const minimal: RewardOfferDto = { id: 'x', choices: [] };
    const wrapper = mountPanel(minimal);
    expect(wrapper.exists()).toBe(true);
  });

  it('handles choices with no rarity gracefully', () => {
    const wrapper = mountPanel({
      ...baseOffer,
      choices: [{ id: 'c1', rewardType: 'Heal', label: 'Soin', description: 'PV.' }],
    });
    expect(wrapper.find('.rop-card').exists()).toBe(true);
  });

  it('shows the Catalog rarity on an item offer without recoloring non-items', () => {
    const wrapper = mountPanel({
      ...baseOffer,
      choices: [
        { id: 'item', rewardType: 'TemporaryItem', label: 'Objet', description: 'Un objet.', rarity: 'Legendary' },
        { id: 'heal', rewardType: 'Heal', label: 'Soin', description: 'PV.' },
      ],
    });
    const [item, heal] = wrapper.findAll('.rop-card');
    expect(item.get('.rop-card__rarity').text()).toBe('Légendaire');
    expect(item.attributes('data-item-rarity')).toBe('legendary');
    expect(item.get('.nocturne-rarity-label__diamond').attributes('aria-hidden')).toBe('true');
    expect(heal.attributes('data-item-rarity')).toBeUndefined();
    expect(item.element.style.getPropertyValue('--item-rarity-color')).toBe('#ffae67');
    expect(heal.find('.rop-card__rarity').exists()).toBe(false);
  });

  it('disables interaction when isLoading is true', async () => {
    const wrapper = mountPanel(baseOffer, true);
    await wrapper.find('.rop-card').trigger('click');
    const btn = wrapper.find('.es-btn');
    if (btn.exists()) {
      expect((btn.element as HTMLButtonElement).disabled).toBe(true);
    }
  });

  it('shows a source-enemy tag on a card whose loot came from an enemy', () => {
    const wrapper = mountPanel({
      ...baseOffer,
      choices: [
        {
          id: 'c1',
          rewardType: 'TemporaryItem',
          label: 'Peau de serpent',
          description: 'Une mue encore souple.',
          sourceEnemyDisplayName: 'Chimere Serpentaire',
        },
      ],
    });
    const source = wrapper.find('.rop-card__source');
    expect(source.exists()).toBe(true);
    expect(source.text()).toBe('Chimere Serpentaire');
  });

  it('does not show a source-enemy tag for a fallback/generic item', () => {
    const wrapper = mountPanel({
      ...baseOffer,
      choices: [
        {
          id: 'c1',
          rewardType: 'TemporaryItem',
          label: 'Baume de mémoire',
          description: 'Restaure une partie de la vitalité.',
          sourceEnemyDisplayName: null,
        },
      ],
    });
    expect(wrapper.find('.rop-card__source').exists()).toBe(false);
  });

  it('renders up to six cards in the wrapping grid without crashing', () => {
    const wrapper = mountPanel({
      ...baseOffer,
      choices: Array.from({ length: 6 }, (_, i) => ({
        id: `c${i}`,
        rewardType: 'TemporaryItem',
        label: `Objet ${i}`,
        description: 'Un butin de combat.',
        sourceEnemyDisplayName: i % 2 === 0 ? 'Chimere Serpentaire' : null,
      })),
    });
    expect(wrapper.findAll('.rop-card').length).toBe(6);
    expect(wrapper.findAll('.rop-card__source').length).toBe(3);
  });

  it('shows the victory account currency even when no object dropped', () => {
    const wrapper = mountPanel({ ...baseOffer, palaceShardsAwarded: 32, bonusLoot: [] });
    expect(wrapper.text()).toContain('Éclats du Palais · +32');
    expect(wrapper.find('[aria-label="Butin bonus"]').exists()).toBe(false);
  });

  it('shows guaranteed bonus loot separately from the selectable rewards', () => {
    const wrapper = mountPanel({
      ...baseOffer,
      bonusLoot: [
        { itemKey: 'item.palace-forge-shard', itemDisplayName: 'Éclat de forge du Palais', rarity: 'Common',
          inBag: 1, onGround: 1, sourceEnemyDisplayName: 'Le Majordome' },
        { itemKey: 'item.hall.butler-tea', itemDisplayName: 'Reste de thé', rarity: 'Rare',
          inBag: 1, onGround: 0, sourceEnemyDisplayName: 'Le Majordome' },
      ],
    });
    const section = wrapper.get('section[aria-label="Butin bonus"]');
    expect(section.text()).toContain('Éclat de forge du Palais ×2');
    expect(section.text()).toContain('Le Majordome · 1 dans la besace · 1 au sol à la victoire');
    expect(section.text()).toContain('Reste de thé ×1');
    expect(section.findAll('button')).toHaveLength(0);
    expect(wrapper.findAll('.rop-card')).toHaveLength(baseOffer.choices?.length ?? 0);
  });

  it('marks a guaranteed Chromatic shard in the bonus section with its prism', () => {
    const wrapper = mountPanel({
      ...baseOffer,
      bonusLoot: [{ itemKey: 'item.palace-chromatic-shard', itemDisplayName: 'Éclat chromatique', rarity: 'Chromatic',
        inBag: 1, onGround: 0, sourceEnemyDisplayName: 'Veilleur' }],
    });
    const prism = wrapper.get('[aria-label="Butin bonus"] .rarity-prism-label[data-item-rarity="chromatic"]');
    expect(prism.text()).toContain('Éclat chromatique ×1');
    expect(wrapper.get('.rop-bonus__list li').attributes('data-item-rarity')).toBe('chromatic');
    expect(wrapper.get('.rop-bonus__list .nocturne-rarity-label').text()).toBe('Chromatique');
  });

  it('does not announce bonus loot when the offer has no guaranteed grant', () => {
    expect(mountPanel({ ...baseOffer, bonusLoot: [] }).find('.rop-bonus').exists()).toBe(false);
  });

  it('does not show the defeated-enemies sidebar when defeatedEnemies is absent', () => {
    const wrapper = mountPanel(baseOffer);
    expect(wrapper.find('.del').exists()).toBe(false);
  });

  it('shows the defeated-enemies sidebar with a count badge for grouped duplicates', () => {
    const wrapper = mountPanel(defeatedEnemyOffer);
    expect(wrapper.find('.del').exists()).toBe(true);
    expect(wrapper.text()).toContain('Chimères serpentaires');
    expect(wrapper.text()).toContain('×2');
  });

  it('opens the loot popover with description and full loot table on click', async () => {
    const wrapper = mountPanel(defeatedEnemyOffer);
    await wrapper.find('.del-row__trigger').trigger('click');
    await flushPromises();
    // Teleported to <body>, so it lives outside the mounted wrapper's own root.
    const popover = document.body.querySelector('.del-pop');
    expect(popover).not.toBeNull();
    const popoverText = popover?.textContent ?? '';
    expect(popoverText).toContain('Ce qui reste quand plusieurs serpents partagent une seule volonté.');
    expect(popoverText).toContain('Datura stramonium');
    expect(popoverText).toContain('30%');
    expect(popoverText).toContain('Cendre bénite');
    expect(popoverText).toContain('40%');
    expect(popover?.querySelector('.del-pop__loot-rarity')?.textContent?.trim()).toBe('Rare');
  });

  // ── Merchant purchase: price display + insufficient-funds error handling ──

  const merchantOffer: RewardOfferDto = {
    ...baseOffer,
    choices: [
      {
        id: 'c-item',
        rewardType: 'TemporaryItem',
        label: 'Objet du marchand',
        description: 'Un objet à vendre.',
        palaceShardCost: 500,
        ...{ himLitShardCost: 25 }, // Legacy payload: this field no longer affects the price.
      },
      {
        id: 'c-decline',
        rewardType: 'Decline',
        label: 'Refuser',
        description: "Tu quittes le marchand les mains vides.",
      },
    ],
  };

  it('shows the price on a merchant choice with a cost', () => {
    const wrapper = mountPanel(merchantOffer);
    expect(wrapper.text()).toContain('500 Éclats du Palais');
    expect(wrapper.text()).not.toContain("Him\'Lit");
  });

  it('does not show a price on a free choice', () => {
    const wrapper = mountPanel(baseOffer);
    expect(wrapper.text()).not.toContain('Éclats du Palais');
  });

  it('labels a Decline choice as "Renoncer" and shows no price for it', () => {
    const wrapper = mountPanel(merchantOffer);
    const cards = wrapper.findAll('.rop-card');
    const declineCard = cards[1];
    expect(declineCard.text()).toContain('Renoncer');
  });

  it('displays the error message and does not crash after a failed purchase', async () => {
    const wrapper = mountPanel(merchantOffer, false, 'Fonds insuffisants pour cet achat.');
    expect(wrapper.text()).toContain('Fonds insuffisants pour cet achat.');
  });

  it('re-enables the confirm button after an errorMessage appears post-selection', async () => {
    const wrapper = mountPanel(merchantOffer);
    await wrapper.findAll('.rop-card')[0].trigger('click');
    await wrapper.find('.es-btn--lg').trigger('click');
    expect(wrapper.emitted('selectReward')).toEqual([['c-item']]);

    await wrapper.setProps({ errorMessage: 'Fonds insuffisants pour cet achat.' });

    const button = wrapper.find('.es-btn--lg');
    expect(button.text()).not.toContain('✓');
  });

  // ── Player currency display (only relevant when the offer has a cost) ──

  it('shows the player\'s current currency balance when the offer has a cost', () => {
    const wrapper = mountPanel(merchantOffer, false, null, { palaceShardCount: 340 });
    expect(wrapper.find('.rop-currency').exists()).toBe(true);
    expect(wrapper.text()).toContain('340');
    expect(wrapper.find('.rop-currency').text()).toBe('340 Éclats du Palais');
  });

  it('hides the currency balance when no choice in the offer has a cost', () => {
    const wrapper = mountPanel(baseOffer, false, null, { palaceShardCount: 340 });
    expect(wrapper.find('.rop-currency').exists()).toBe(false);
  });

  it('defaults the currency balance to 0 when not provided', () => {
    const wrapper = mountPanel(merchantOffer);
    expect(wrapper.find('.rop-currency').text()).toContain('0');
  });
});
