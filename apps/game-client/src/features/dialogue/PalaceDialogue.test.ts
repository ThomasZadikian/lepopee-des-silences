// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it, vi } from 'vitest';
import PalaceDialogue from './PalaceDialogue.vue';
import { palaceDialoguePortraits, palaceExpressionSources, palaceSpeakerName, type PalaceDialogueLine } from './palaceDialogue';
import { preloadDialogueExpressions } from './dialoguePortraitPreload';
import { heroPortraitForDefinition } from '../side-battle/heroPortraits';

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

  it('keeps only the provided preceding line while switching painted expression', async () => {
    const view = mount(PalaceDialogue, { props: { line: first } });
    expect(view.get('img').attributes('src')).toContain('mane-pensive.webp');
    await view.setProps({ line: second, previous: first });
    expect(view.get('[data-dialogue-previous]').text()).toContain(first.text);
    expect(view.get('[data-dialogue-active]').text()).toContain(second.text);
    expect(view.get('img').attributes('src')).toContain('mina-neutral.webp');
    expect(view.findAll('img')).toHaveLength(1);
  });

  it('shares the Porteur’s neutral illustration with the wardrobe bust', () => {
    const speakerId = 'character.player.self';
    expect(palaceDialoguePortraits({ speakerId, text: 'PLACEHOLDER' })[0])
      .toBe(heroPortraitForDefinition(speakerId)?.bust);
  });

  it('uses the dedicated Écho portraits for both speakers of the Hall encounter', async () => {
    expect(heroPortraitForDefinition('character.elise')?.face).toContain('elise-face.webp');
    const view = mount(PalaceDialogue, { props: { line: { speakerId: 'npc.himlit', text: 'PLACEHOLDER' } } });
    expect(view.get('[data-dialogue-active]').text()).toContain('Him’Lit');
    expect(view.get('img').attributes('src')).toContain('himlit-neutral.webp');
    await view.setProps({ line: { speakerId: 'npc.elise', text: 'PLACEHOLDER' } });
    expect(view.get('[data-dialogue-active]').text()).toContain('Élise');
    expect(view.get('img').attributes('src')).toContain('elise-neutral.webp');
    view.unmount();
  });

  it('uses the new names with old story IDs, and keeps the selected first name', () => {
    expect(palaceSpeakerName({ ...first, speakerName: 'Mané' })).toBe('Hizumi Mastore');
    expect(palaceSpeakerName(second)).toBe('Mina Rastre');
    expect(palaceSpeakerName({ speakerId: 'thomas', text: 'PLACEHOLDER' })).toBe('Satyr Rastre');
    const porteur = { speakerId: 'character.player.self', text: 'PLACEHOLDER' };
    expect(palaceSpeakerName(porteur, 'Elyas')).toBe('Elyas Hisore');
    expect(palaceSpeakerName(porteur, 'Elyas Hisore')).toBe('Elyas Hisore');
    expect(palaceSpeakerName({ ...porteur, speakerName: 'Toi' }, 'Elyas')).toBe('Toi');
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

  it.each([
    ['character.player.self', 'porteur'],
    ['character.mina', 'mina'],
    ['character.thomas', 'thomas'],
    ['character.mane', 'mane'],
    ['character.elise', 'elise'],
    ['canon.enemy.himlit.weakened', 'himlit'],
  ])('resolves all four explicit expressions for %s and defaults to the same neutral face', (speakerId, file) => {
    const line = { speakerId, text: 'PLACEHOLDER !?' };
    for (const expression of ['neutral', 'pensive', 'alert', 'reassuring']) {
      const expected = file + '-' + expression + '.webp';
      expect(palaceDialoguePortraits({ ...line, expression })[0]).toContain(expected);
      expect(palaceExpressionSources(speakerId).some(source => source.endsWith(expected))).toBe(true);
    }
    expect(palaceDialoguePortraits(line)[0]).toContain(file + '-neutral.webp');
    expect(palaceDialoguePortraits({ ...line, expression: 'invalid' })[0]).toContain(file + '-neutral.webp');
    expect(palaceExpressionSources(speakerId)).toHaveLength(4);
  });

  it('falls back from a painted expression to the same neutral expression, then the same figure', async () => {
    const view = mount(PalaceDialogue, { props: { line: { ...second, expression: 'alert' } } });
    expect(view.get('img').classes()).toContain('palace-echo__portrait--expression');
    expect(view.get('img').attributes('src')).toContain('mina-alert.webp');
    await view.get('img').trigger('error');
    expect(view.get('img').classes()).toContain('palace-echo__portrait--expression');
    expect(view.get('img').attributes('src')).toContain('mina-neutral.webp');
    await view.get('img').trigger('error');
    expect(view.get('img').classes()).not.toContain('palace-echo__portrait--expression');
    expect(view.get('img').attributes('src')).toContain('mina-figure.webp');
    view.unmount();
  });

  it('warms each speaker’s four variants once when a scene starts, regardless of aliases', () => {
    const started: string[] = [];
    vi.stubGlobal('Image', class {
      set src(value: string) { started.push(value); }
    });
    try {
      preloadDialogueExpressions(['character.thomas', 'npc.unknown']);
      preloadDialogueExpressions(['thomas']);
      expect(started).toEqual(palaceExpressionSources('character.thomas'));
      expect(started).toHaveLength(4);
    } finally { vi.unstubAllGlobals(); }
  });

  it('lets narrative dialogue continue but has no focusable control for a combat bark', async () => {
    const view = mount(PalaceDialogue, { props: { line: first, motion: false } });
    await view.get('[data-dialogue-advance]').trigger('click');
    expect(view.emitted('advance')).toHaveLength(1);
    await view.setProps({ advanceable: false, compact: true });
    expect(view.find('button').exists()).toBe(false);
  });
  it('reveals letters in order, and the first click completes the text without advancing', async () => {
    vi.useFakeTimers();
    const view = mount(PalaceDialogue, { props: { line: { ...first, text: 'E\u0301cho' }, motion: true } });
    try {
      const shown = () => view.get('[data-dialogue-text]').text();
      expect(shown()).toBe('');
      expect(view.get('[data-dialogue-spoken]').text()).toBe('E\u0301cho');
      await vi.advanceTimersByTimeAsync(30);
      expect(shown()).toBe('E\u0301');
      expect(view.get('[data-dialogue-advance]').text()).toBe('Afficher la réplique');
      await view.get('[data-dialogue-advance]').trigger('click');
      expect(shown()).toBe('E\u0301cho');
      expect(view.emitted('advance')).toBeUndefined();
      await view.get('[data-dialogue-advance]').trigger('click');
      expect(view.emitted('advance')).toHaveLength(1);
    } finally { view.unmount(); vi.useRealTimers(); }
  });

  it('can keep Continuer visible while the first key or click only finishes typing', async () => {
    vi.useFakeTimers();
    const view = mount(PalaceDialogue, { props: { line: first, motion: true, keepAdvanceLabel: true } });
    try {
      const advance = view.get('[data-dialogue-advance]');
      expect(view.get('[data-dialogue-text]').text()).toBe('');
      expect(advance.text()).toBe('Continuer');
      await advance.trigger('click');
      expect(view.get('[data-dialogue-text]').text()).toBe(first.text);
      expect(view.emitted('advance')).toBeUndefined();
      await advance.trigger('click');
      expect(view.emitted('advance')).toHaveLength(1);
    } finally { view.unmount(); vi.useRealTimers(); }
  });

  it('restarts identical consecutive lines and finishes compact non-interactive barks promptly', async () => {
    vi.useFakeTimers();
    const view = mount(PalaceDialogue, { props: { line: first, motion: true, compact: true, advanceable: false } });
    try {
      const shown = () => view.get('[data-dialogue-text]').text();
      await vi.advanceTimersByTimeAsync(750);
      expect(shown()).toBe(first.text);
      expect(view.find('button').exists()).toBe(false);
      await view.setProps({ line: { ...first }, previous: first });
      expect(shown()).toBe('');
      expect(view.get('[data-dialogue-previous]').text()).toContain(first.text);
      await view.setProps({ motion: false });
      expect(shown()).toBe(first.text);
      expect(vi.getTimerCount()).toBe(0);
    } finally { view.unmount(); vi.useRealTimers(); }
  });

  it('displays the full line immediately when the browser requests reduced motion', async () => {
    const media = { matches: true, addEventListener: vi.fn(), removeEventListener: vi.fn() };
    vi.stubGlobal('matchMedia', () => media);
    const view = mount(PalaceDialogue, { props: { line: first, motion: true } });
    try {
      expect(view.get('[data-dialogue-text]').text()).toBe(first.text);
      expect(view.get('[data-dialogue-advance]').text()).toBe('Continuer');
      await view.get('[data-dialogue-advance]').trigger('click');
      expect(view.emitted('advance')).toHaveLength(1);
    } finally { view.unmount(); vi.unstubAllGlobals(); }
  });

});
