// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import PalaceWardrobePortrait from './PalaceWardrobePortrait.vue';

describe('Portraits fixes du Palais', () => {
  it.each([
    ['character.player.self', 'porteur'],
    ['character.mina', 'mina'],
    ['character.thomas', 'thomas'],
  ])('shows the character’s own portrait in the Carnet for %s', (definitionKey, name) => {
    const view = mount(PalaceWardrobePortrait, { props: { definitionKey, bust: true } });
    expect(view.get('img').attributes('src')).toContain(name);
    expect(view.find('svg').exists()).toBe(false);
    expect(view.find('canvas').exists()).toBe(false);
    view.unmount();
  });

  it('uses the full outfit in the Vestiaire and the face for compact tiles', async () => {
    const view = mount(PalaceWardrobePortrait, { props: { definitionKey: 'character.mina' } });
    expect(view.get('img').attributes('src')).toContain('mina-figure');
    await view.setProps({ compact: true });
    expect(view.get('img').attributes('src')).toContain('mina-face');
    view.unmount();
  });

  it('keeps the existing rendering for Mané and falls back on a failed illustration', async () => {
    const view = mount(PalaceWardrobePortrait, { props: { definitionKey: 'character.mane', compact: true } });
    expect(view.find('img').exists()).toBe(false);
    expect(view.find('svg').exists()).toBe(true);
    await view.setProps({ definitionKey: 'character.thomas' });
    await view.get('img').trigger('error');
    expect(view.find('svg').exists()).toBe(true);
    await view.setProps({ definitionKey: 'character.mina' });
    expect(view.get('img').attributes('src')).toContain('mina-face');
    view.unmount();
  });
});
