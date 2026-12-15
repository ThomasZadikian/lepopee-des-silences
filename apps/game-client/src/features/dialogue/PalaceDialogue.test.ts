// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import PalaceDialogue from './PalaceDialogue.vue';
import type { PalaceDialogueLine } from './palaceDialogue';

const first: PalaceDialogueLine = { speakerId: 'mane', text: 'PLACEHOLDER 01', expression: 'pensive', kind: 'thought' };
const second: PalaceDialogueLine = { speakerId: 'mina', text: 'PLACEHOLDER 02', expression: 'unavailable' };

describe('L’Écho', () => {
  it('renders no previous row for the first line or a blank line', async () => {
    const view = mount(PalaceDialogue, { props: { line: first } });
    expect(view.get('[data-dialogue-active]').text()).toContain(first.text);
    expect(view.find('[data-dialogue-previous]').exists()).toBe(false);
    await view.setProps({ previous: { ...second, text: '  ' } });
    expect(view.find('[data-dialogue-previous]').exists()).toBe(false);
  });

  it('keeps only the provided preceding line while switching full-body portrait', async () => {
    const view = mount(PalaceDialogue, { props: { line: first } });
    expect(view.get('img').attributes('src')).toContain('mane-figure.webp');
    await view.setProps({ line: second, previous: first });
    expect(view.get('[data-dialogue-previous]').text()).toContain(first.text);
    expect(view.get('[data-dialogue-active]').text()).toContain(second.text);
    expect(view.get('img').attributes('src')).toContain('mina-figure.webp');
    expect(view.findAll('img')).toHaveLength(1);
  });

  it('does not lend the Porteur to an unknown NPC or another speaker with the same name', () => {
    const view = mount(PalaceDialogue, { props: { line: { speakerId: 'npc.other', speakerName: 'Mané', text: 'PLACEHOLDER' } } });
    expect(view.get('[data-dialogue-active]').text()).toContain('Mané');
    expect(view.find('img').exists()).toBe(false);
  });

  it('differentiates the Majordome’s welcome from his call and falls back to his own neutral art on error', async () => {
    const line: PalaceDialogueLine = { speakerId: 'majordome', text: 'Bienvenu chez moi !', expression: 'welcoming' };
    const view = mount(PalaceDialogue, { props: { line } });
    expect(view.get('img').attributes('src')).toContain('majordome-welcoming.webp');
    await view.setProps({ line: { ...line, text: 'Venez m’aider, mes amis !', expression: 'calling' }, previous: line });
    expect(view.get('img').attributes('src')).toContain('majordome-calling.webp');
    await view.get('img').trigger('error');
    expect(view.get('img').attributes('src')).toContain('majordome-figure.webp');
    await view.get('img').trigger('error');
    expect(view.find('img').exists()).toBe(false);
  });

  it('lets narrative dialogue continue but has no focusable control for a combat bark', async () => {
    const view = mount(PalaceDialogue, { props: { line: first } });
    await view.get('[data-dialogue-advance]').trigger('click');
    expect(view.emitted('advance')).toHaveLength(1);
    await view.setProps({ advanceable: false, compact: true });
    expect(view.find('button').exists()).toBe(false);
  });
});
