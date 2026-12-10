// @vitest-environment jsdom
import { describe, expect, it } from 'vitest';
import { mount } from '@vue/test-utils';

import TeamOverviewTab from './TeamOverviewTab.vue';
import type { PlayerCharacterView } from '../../../party/types/playerTypes';

function baseCharacter(overrides: Partial<PlayerCharacterView> = {}): PlayerCharacterView {
  return {
    id: 'char-1',
    definitionKey: 'character.player.self',
    displayName: 'Le Porteur',
    maxEquippedSkills: 4,
    items: [],
    maxEquippedItems: 3,
    characterType: 'Standard',
    skills: [
      { skillKey: 'skill.a', unlockedAtUtc: '2026-01-01T00:00:00Z', source: 'default', isEquipped: true },
    ],
    stats: {
      maxVitality: 100, attackPower: 12, defense: 6, startingGuard: 0,
      speed: 10, focus: 0, mana: 0, charge: 0,
      magicAttack: 0, magicDefense: 0, movement: 4,
    },
    ...overrides,
  };
}

describe('TeamOverviewTab', () => {
  it('renders a card per character', () => {
    const wrapper = mount(TeamOverviewTab, { props: { characters: [baseCharacter()] } });
    expect(wrapper.findAll('.tov-card')).toHaveLength(1);
    expect(wrapper.text()).toContain('Le Porteur');
  });

  it('renders the nine stats and charge, without an initiative score', () => {
    const wrapper = mount(TeamOverviewTab, { props: { characters: [baseCharacter()] } });
    expect(wrapper.findAll('.tov-stat')).toHaveLength(10);
    expect(wrapper.text()).not.toContain('Initiative');
    expect(wrapper.text()).not.toContain('Déplacement');
    expect(wrapper.text()).toContain('Charge');
  });

  it('does not present a retired profile spell loadout', () => {
    const wrapper = mount(TeamOverviewTab, { props: { characters: [baseCharacter()] } });
    expect(wrapper.text()).not.toContain('Sorts équipés');
    expect(wrapper.text()).not.toContain('skill.a');
  });

  it('shows an empty-state message when no characters exist', () => {
    const wrapper = mount(TeamOverviewTab, { props: { characters: [] } });
    expect(wrapper.text()).toContain('Aucun personnage disponible.');
  });

  it('shows a "Compagnon" badge for recruited companions', () => {
    const wrapper = mount(TeamOverviewTab, {
      props: { characters: [baseCharacter({ characterType: 'Companion' })] },
    });
    expect(wrapper.text()).toContain('Compagnon');
  });

  it('does not show a "Compagnon" badge for the protagonist', () => {
    const wrapper = mount(TeamOverviewTab, {
      props: { characters: [baseCharacter({ characterType: 'Standard' })] },
    });
    expect(wrapper.text()).not.toContain('Compagnon');
  });
});
