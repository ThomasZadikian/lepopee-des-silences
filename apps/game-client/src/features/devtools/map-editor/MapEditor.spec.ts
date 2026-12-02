// @vitest-environment jsdom
import { afterEach, describe, expect, it } from 'vitest';
import { mount } from '@vue/test-utils';
import MapEditor from './MapEditor.vue';
import type { MapDraft } from './mapDraft';

const char = 'editor-test-alpha';
const alternate = 'editor-test-beta';
const key = (id: string) => `leds:devtools:map-draft:v1:${id}`;

afterEach(() => {
  localStorage.removeItem(key(char));
  localStorage.removeItem(key(alternate));
});

describe('MapEditor', () => {
  it('paints accessible cell buttons and emits a valid draft for playtest', async () => {
    const app = mount(MapEditor, { props: { characterId: char } });
    const tool = (label: string) => app.findAll('button').find((button) => button.text() === label)!;
    await tool('Obstacle').trigger('click');
    await app.get('[data-cell="1,1"]').trigger('click');
    expect(app.get('[data-cell="1,1"]').attributes('aria-label')).toContain('Obstacle');
    await tool('Jouer la salle').trigger('click');

    const payload = app.emitted('playtest')?.[0][0] as MapDraft;
    expect(payload.cells.find(({ x, y }) => x === 1 && y === 1)?.blocked).toBe(true);
    expect(payload.start).not.toEqual(payload.exit);
    app.unmount();
  });

  it('isolates local drafts by character and restores the previous one', async () => {
    const app = mount(MapEditor, { props: { characterId: char } });
    await app.get('input[type="text"]').setValue('Salle propre à Alpha');
    await app.setProps({ characterId: alternate });
    expect(app.get<HTMLInputElement>('input[type="text"]').element.value).toBe('Carte sans titre');
    await app.get('input[type="text"]').setValue('Salle propre à Beta');
    await app.setProps({ characterId: char });
    expect(app.get<HTMLInputElement>('input[type="text"]').element.value).toBe('Salle propre à Alpha');
    app.unmount();
  });

  it('provides arrow navigation and refuses to launch a disconnected exit', async () => {
    const app = mount(MapEditor, { props: { characterId: char }, attachTo: document.body });
    const start = app.get('[data-cell="1,3"]');
    expect(start.attributes('tabindex')).toBe('0');
    await start.trigger('keydown', { key: 'ArrowRight' });
    expect(app.get('[data-cell="2,3"]').attributes('tabindex')).toBe('0');

    await app.findAll('button').find((button) => button.text() === 'Vide')!.trigger('click');
    for (let y = 0; y < 8; y++) await app.get(`[data-cell="2,${y}"]`).trigger('click');
    expect(app.text()).toContain('La sortie est inaccessible');
    const launch = app.findAll('button').find((button) => button.text() === 'Jouer la salle')!;
    expect(launch.attributes('disabled')).toBeDefined();
    await launch.trigger('click');
    expect(app.emitted('playtest')).toBeUndefined();
    app.unmount();
  });
});
