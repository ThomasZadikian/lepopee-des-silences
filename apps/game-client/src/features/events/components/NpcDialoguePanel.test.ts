// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { enableAutoUnmount, mount } from '@vue/test-utils';
import NpcDialoguePanel from './NpcDialoguePanel.vue';
import type { NpcDialogueViewDto, NarrativeFragmentDto } from '../../runs/types/runTypes';

enableAutoUnmount(afterEach);

function mountPanel(
  dialogue: NpcDialogueViewDto | null = null,
  echoes: NarrativeFragmentDto[] = [],
  ended = false,
  isLoading = false,
) {
  return mount(NpcDialoguePanel, {
    props: { dialogue, echoes, ended, isLoading },
    attachTo: document.body,
  });
}

describe('NpcDialoguePanel', () => {
  const baseDialogue: NpcDialogueViewDto = {
    npcKey: 'npc.ombre',
    encounterActive: true,
    nodeKey: 'npc-1',
    speaker: 'L\'Ombre',
    lines: ['Bienvenue dans le Palais.', 'Tu cherches quelque chose, n\'est-ce pas ?'],
    choices: [
      { choiceId: 'c1', label: 'Oui, je cherche la vérité.', consequencePreview: '' },
      { choiceId: 'c2', label: 'Non, je me suis perdu.', consequencePreview: '' },
    ],
  };

  beforeEach(() => {
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('renders without crashing', () => {
    const wrapper = mountPanel(baseDialogue);
    expect(wrapper.exists()).toBe(true);
  });

  it('uses neutral portraits by stable catalogue identity, not display name', async () => {
    const wrapper = mountPanel({ ...baseDialogue, speaker: 'Nom visible', speakerDefinitionKey: 'character.mina' });
    expect(wrapper.get('img').attributes('src')).toContain('mina-neutral');
    await wrapper.setProps({ dialogue: { ...baseDialogue, npcKey: 'character.thomas' } });
    expect(wrapper.get('img').attributes('src')).toContain('thomas-neutral');
    await wrapper.setProps({ dialogue: { ...baseDialogue, speaker: 'Mina' } });
    expect(wrapper.find('img').exists()).toBe(false);
    expect(wrapper.text()).toContain('Mina');
    wrapper.unmount();
  });

  it('only shows the immediate prior line, with no row before the first', async () => {
    const wrapper = mountPanel({ ...baseDialogue, lines: ['Première.', 'Deuxième.', 'Troisième.'] });
    expect(wrapper.find('[data-dialogue-previous]').exists()).toBe(false);

    for (let index = 0; index < 5; index++) {
      await wrapper.get('[data-dialogue-advance]').trigger('click');
    }
    expect(wrapper.get('[data-dialogue-active]').text()).toContain('Troisième.');
    expect(wrapper.findAll('[data-dialogue-previous]')).toHaveLength(1);
    expect(wrapper.get('[data-dialogue-previous]').text()).toContain('Deuxième.');
    expect(wrapper.text()).not.toContain('Première.');
  });

  it('uses the selected reply as the prior line in the next node and clears it for another encounter', async () => {
    const wrapper = mountPanel({ ...baseDialogue, lines: ['La question ?'] });
    await wrapper.get('[data-dialogue-advance]').trigger('click');
    await wrapper.get('.npc-choice').trigger('click');
    await wrapper.setProps({ dialogue: {
      ...baseDialogue, nodeKey: 'follow-up', speaker: 'Autre voix', lines: ['La réponse.'],
    } });
    await wrapper.get('[data-dialogue-advance]').trigger('click');
    expect(wrapper.get('[data-dialogue-previous]').text()).toContain('Oui, je cherche la vérité.');
    expect(wrapper.get('[data-dialogue-active]').text()).toContain('La réponse.');

    await wrapper.setProps({ dialogue: { ...baseDialogue, npcKey: 'npc.other' } });
    expect(wrapper.find('[data-dialogue-previous]').exists()).toBe(false);
  });

  it('keeps the previous speaker name when the voice changes in an encounter', async () => {
    const wrapper = mountPanel({ ...baseDialogue, speaker: 'Première voix', lines: ['Une phrase.'] });
    await wrapper.get('[data-dialogue-advance]').trigger('click');
    await wrapper.setProps({ dialogue: {
      ...baseDialogue, nodeKey: 'second', speaker: 'Seconde voix', lines: ['Encore une phrase.'],
    } });
    expect(wrapper.get('[data-dialogue-previous]').text()).toContain('Première voix');
    expect(wrapper.get('[data-dialogue-previous]').text()).not.toContain('Seconde voix');
  });

  it('displays the speaker name', () => {
    const wrapper = mountPanel(baseDialogue);
    expect(wrapper.text()).toContain('L\'Ombre');
  });

  it('starts typewriter effect on mount', async () => {
    const wrapper = mountPanel(baseDialogue);
    expect(wrapper.find('.npc-history--typing').exists()).toBe(true);
  });

  it('shows choices after all lines are typed', async () => {
    const singleLineDialogue = { ...baseDialogue, lines: ['Single line.'] };
    const wrapper = mountPanel(singleLineDialogue);
    vi.runAllTimers();
    await wrapper.vm.$nextTick();
    await wrapper.vm.$nextTick();
    expect(wrapper.findAll('.npc-choice').length).toBe(2);
  });

  it('emits selectChoice when a choice is clicked', async () => {
    const singleLineDialogue = { ...baseDialogue, lines: ['Single line.'] };
    const wrapper = mountPanel(singleLineDialogue);
    vi.runAllTimers();
    await wrapper.vm.$nextTick();
    await wrapper.vm.$nextTick();
    await wrapper.find('.npc-choice').trigger('click');
    expect(wrapper.emitted('selectChoice')).toBeDefined();
    expect(wrapper.emitted('selectChoice')![0][0]).toBe('c1');
  });

  it('keeps the last exchange, consequence and exit when the server closes the encounter', async () => {
    const wrapper = mountPanel({ ...baseDialogue, lines: ['La question ?'] });
    await wrapper.get('[data-dialogue-advance]').trigger('click');
    await wrapper.get('.npc-choice').trigger('click');
    await wrapper.setProps({
      dialogue: null,
      ended: true,
      echoes: [{ speaker: "L'Ombre", text: 'Conséquence du choix.' }],
    });
    expect(wrapper.get('[data-dialogue-active]').text()).toContain('Oui, je cherche la vérité.');
    expect(wrapper.get('[data-dialogue-previous]').text()).toContain('La question ?');
    expect(wrapper.text()).toContain('Conséquence du choix.');
    expect(wrapper.find('[data-dialogue-advance]').exists()).toBe(false);
    await wrapper.get('.npc-exit').trigger('click');
    expect(wrapper.emitted('continue')).toHaveLength(1);
  });

  it('shows continue button when dialogue is ended', () => {
    const wrapper = mountPanel(baseDialogue, [], true);
    expect(wrapper.text()).toContain('Se retirer du seuil');
  });

  it('emits continue when ended button is clicked', async () => {
    const wrapper = mountPanel(baseDialogue, [], true);
    await wrapper.find('.npc-exit').trigger('click');
    expect(wrapper.emitted('continue')).toHaveLength(1);
  });

  it('disables choices when isLoading is true', async () => {
    const singleLineDialogue = { ...baseDialogue, lines: ['Single line.'] };
    const wrapper = mountPanel(singleLineDialogue, [], false, true);
    vi.runAllTimers();
    await wrapper.vm.$nextTick();
    await wrapper.vm.$nextTick();
    const choice = wrapper.find('.npc-choice');
    expect((choice.element as HTMLButtonElement).disabled).toBe(true);
  });

  it('displays echoes when provided', () => {
    const echoes = [{ speaker: 'L’Ombre', text: 'Un écho du passé.' }];
    const wrapper = mountPanel(baseDialogue, echoes);
    expect(wrapper.text()).toContain('Un écho du passé.');
  });

  it('uses fallback speaker when dialogue is null', () => {
    const wrapper = mountPanel(null);
    expect(wrapper.text()).toContain('Une présence');
  });

  it('shows empty message when no choices available', async () => {
    const dialogue = { ...baseDialogue, choices: [], lines: ['Single line.'] };
    const wrapper = mountPanel(dialogue);
    vi.runAllTimers();
    await wrapper.vm.$nextTick();
    await wrapper.vm.$nextTick();
    expect(wrapper.text()).toContain('Le silence s\'installe');
  });

  it('still offers a way to leave when choices are empty but the encounter is not formally ended (soft-lock fallback)', async () => {
    const dialogue = { ...baseDialogue, choices: [], lines: ['Single line.'] };
    const wrapper = mountPanel(dialogue, [], false);
    vi.runAllTimers();
    await wrapper.vm.$nextTick();
    await wrapper.vm.$nextTick();
    expect(wrapper.text()).toContain('Se retirer du seuil');
    await wrapper.find('.npc-choices .npc-exit').trigger('click');
    expect(wrapper.emitted('continue')).toHaveLength(1);
  });

  it('skips to full line on click while typing', async () => {
    const wrapper = mountPanel(baseDialogue);
    await wrapper.find('.npc-history').trigger('click');
    // Should show full first line
    expect(wrapper.text()).toContain('Bienvenue dans le Palais.');
  });

  it('offers a native advance button while the line is typing', async () => {
    const wrapper = mountPanel(baseDialogue);
    const history = wrapper.get('.npc-history');
    expect(history.attributes('tabindex')).toBeUndefined();
    const advance = wrapper.get('button[data-dialogue-advance]');
    expect(advance.text()).toContain('Afficher la réplique');
    await advance.trigger('click');
    expect(wrapper.text()).toContain('Bienvenue dans le Palais.');
    expect(advance.text()).toContain('Continuer');
    await advance.trigger('click');
    expect(wrapper.find('.npc-history--typing').exists()).toBe(true);
    wrapper.unmount();
  });

  it('prevents clicking or using Space to reveal a line while loading', async () => {
    const wrapper = mountPanel(baseDialogue, [], false, true);
    expect(wrapper.get('[data-dialogue-advance]').attributes('disabled')).toBeDefined();
    await wrapper.get('.npc-history').trigger('click');
    window.dispatchEvent(new KeyboardEvent('keydown', { code: 'Space' }));
    await wrapper.vm.$nextTick();
    expect(wrapper.get('[data-dialogue-text]').text()).not.toContain('Bienvenue dans le Palais.');
  });

  it('handles space key for advancing', async () => {
    const wrapper = mountPanel(baseDialogue);
    const event = new KeyboardEvent('keydown', { code: 'Space' });
    window.dispatchEvent(event);
    await wrapper.vm.$nextTick();
    expect(wrapper.get('[data-dialogue-active]').text()).toContain('Bienvenue dans le Palais.');
  });

  it('cleans up timer on unmount', () => {
    const wrapper = mountPanel(baseDialogue);
    wrapper.unmount();
    // No error should be thrown
  });

  it('handles empty lines array', () => {
    const dialogue = { ...baseDialogue, lines: [] };
    const wrapper = mountPanel(dialogue);
    expect(wrapper.find('[data-dialogue-previous]').exists()).toBe(false);
    expect(wrapper.find('[data-dialogue-active]').exists()).toBe(false);
    expect(wrapper.findAll('.npc-choice')).toHaveLength(2);
  });
});
