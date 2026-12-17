// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import BattleTalentStageEffect from './BattleTalentStageEffect.vue';

const point = { x: 27, y: 51, groundX: 29, feet: 68, fxScale: .93 };
const source = { x: 74, y: 28, groundX: 72, feet: 51, fxScale: 1.06 };

describe('Vue Watcher signature staging', () => {
  it('draws the two real ground anchors for protection and reflects only with the mirror variant', async () => {
    const view = mount(BattleTalentStageEffect, { props: {
      cue: { kind: 'watcher-signature', variant: 'ward', anchorId: 'target', sourceId: 'watcher', id: 1 },
      point, trailFrom: source, animated: true,
    } });
    expect(view.get('.watcher-connection__filament').attributes('d')).toMatch(/^M720 306Q.*290 408$/);
    expect(view.find('.ward-mirror').exists()).toBe(false);
    await view.setProps({ cue: { kind: 'watcher-signature', variant: 'ward-mirror', anchorId: 'target', id: 2 } });
    expect(view.get('.ward-mirror').exists()).toBe(true);
    expect(view.findAll('.watcher-mote')).toHaveLength(5);
    view.unmount();
  });

  it('keeps vulnerability and the transferred protective seal different without animation', async () => {
    const view = mount(BattleTalentStageEffect, { props: {
      cue: { kind: 'watcher-signature', variant: 'vigil', anchorId: 'watcher', id: 1 },
      point, animated: false,
    } });
    expect(view.get('.vigil-fissure').exists()).toBe(true);
    expect(view.find('.ward-shell').exists()).toBe(false);
    expect(view.get('[data-watcher-signature="vigil"]').classes()).not.toContain('watcher-signature--animated');
    await view.setProps({ cue: { kind: 'watcher-signature', variant: 'grace', anchorId: 'target', id: 2 } });
    expect(view.find('.vigil-fissure').exists()).toBe(false);
    expect(view.get('.ward-grace').exists()).toBe(true);
    view.unmount();
  });
});
