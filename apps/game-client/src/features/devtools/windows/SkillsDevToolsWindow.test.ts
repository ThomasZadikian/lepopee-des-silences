// @vitest-environment jsdom
import { describe, expect, it } from 'vitest';
import { mount } from '@vue/test-utils';
import SkillsDevToolsWindow from './SkillsDevToolsWindow.vue';
import type { DevToolsSkillTarget } from '../types/devToolsTypes';
import type { SkillDefinitionView } from '../../party/types/skillTypes';

const characters: DevToolsSkillTarget[] = [
  { id: 'char-1', displayName: 'Héros', skills: [] },
  { id: 'char-2', displayName: 'Thomas', skills: [] },
];

const allSkills: SkillDefinitionView[] = [
  {
    key: 'canon.skill.strike', displayName: 'Frappe', description: 'Un coup simple.',
    skillType: 'Damage', targetingType: 'SingleEnemy', effectType: 'Damage',
    manaCost: 2, chargeCost: 0, basePower: 10, category: 'Physical',
    basePowerIsPercentOfMaxVitality: false, effects: [], acquisitionHints: [],
    compatibleCharacterDefinitionKeys: ['character.player.self'],
  },
  {
    key: 'canon.skill.ultimate', displayName: 'Ultime', description: 'Un coup dévastateur.',
    skillType: 'Damage', targetingType: 'SingleEnemy', effectType: 'Damage',
    manaCost: 20, chargeCost: 5, basePower: 100, category: 'Magic',
    basePowerIsPercentOfMaxVitality: false, effects: [], acquisitionHints: [], isUltimate: true,
    compatibleCharacterDefinitionKeys: ['character.player.self'],
  },
];

function mountWindow(disabled = false, isLoading = false, chars = characters) {
  return mount(SkillsDevToolsWindow, {
    props: { disabled, isLoading, characters: chars, allSkills },
  });
}

describe('SkillsDevToolsWindow', () => {
  it('lists every skill in the catalog grid', () => {
    const wrapper = mountWindow();
    expect(wrapper.text()).toContain('Frappe');
    expect(wrapper.text()).toContain('Ultime');
  });

  it('filters skills by search query', async () => {
    const wrapper = mountWindow();
    await wrapper.find('input.devtools-input').setValue('ultime');
    expect(wrapper.text()).toContain('Ultime');
    expect(wrapper.text()).not.toContain('Frappe');
  });

  it('shows the description sheet only once a skill is selected', async () => {
    const wrapper = mountWindow();
    expect(wrapper.text()).not.toContain('Un coup simple.');
    const cell = wrapper.findAll('.devtools-catalog-cell').find((c) => c.text().includes('Frappe'));
    await cell!.trigger('click');
    expect(wrapper.text()).toContain('Un coup simple.');
  });

  it('emits unlockSkill with the selected character and skill key', async () => {
    const wrapper = mountWindow();
    const cell = wrapper.findAll('.devtools-catalog-cell').find((c) => c.text().includes('Frappe'));
    await cell!.trigger('click');

    const select = wrapper.find('select');
    await select.setValue('char-2');

    const btn = wrapper.findAll('button').find((b) => b.text().includes('Ajouter pour'));
    await btn!.trigger('click');

    expect(wrapper.emitted('unlockSkill')).toEqual([['char-2', 'canon.skill.strike']]);
  });

  it('returns to an existing party member when the selected ally leaves the run', async () => {
    const wrapper = mountWindow();
    await wrapper.find('select').setValue('char-2');
    await wrapper.setProps({ characters: [characters[0]!] });
    await wrapper.get('.devtools-catalog-cell').trigger('click');

    await wrapper.get('.devtools-catalog-sheet button').trigger('click');

    expect(wrapper.emitted('unlockSkill')).toEqual([['char-1', 'canon.skill.strike']]);
  });

  it('names the only character and explains how to add a companion', () => {
    const wrapper = mountWindow(false, false, [characters[0]!]);
    expect(wrapper.get('select').attributes('disabled')).toBeDefined();
    expect(wrapper.get('option').text()).toBe('Héros');
    expect(wrapper.text()).toContain('Compagnons');
  });

  it('disables the unlock button while no skill is selected', () => {
    const wrapper = mountWindow();
    const btn = wrapper.findAll('button').find((b) => b.text().includes('Ajouter pour'));
    expect(btn).toBeUndefined();
  });
  it('does not offer to grant a skill already present on the selected character', async () => {
    const wrapper = mountWindow(false, false, [
      { ...characters[0]!, skills: [{ ...allSkills[0]!, targetingMode: 'SingleEnemy', temporarySlot: 'DevToolsReserve' }] },
      characters[1]!,
    ]);
    await wrapper.get('.devtools-catalog-cell').trigger('click');
    expect(wrapper.get('.devtools-catalog-sheet button').attributes('disabled')).toBeDefined();
    await wrapper.get('select').setValue('char-2');
    expect(wrapper.get('.devtools-catalog-sheet button').text()).toContain('Ajouter pour Thomas');
  });

  it('does not offer enemy-only spells', async () => {
    const wrapper = mountWindow();
    await wrapper.setProps({ allSkills: [{ ...allSkills[0]!, audience: 'Enemy' }] });
    expect(wrapper.find('.devtools-catalog-cell').exists()).toBe(false);
  });

});
