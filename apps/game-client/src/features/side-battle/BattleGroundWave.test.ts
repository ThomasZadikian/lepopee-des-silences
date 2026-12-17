// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import { makeBattleFixture } from './battle.fixture';
import BattleGroundWave from './BattleGroundWave.vue';
import { projectSpellGroundWave } from './formation';

const { fighters } = makeBattleFixture();
const geometry = projectSpellGroundWave(fighters, 16 / 9, fighters[0]!.id)!;

describe('projected floor wave', () => {
  it('reveals the ground-contact silhouette without animation in still mode', () => {
    const view = mount(BattleGroundWave, { props: { geometry, duration: 1800, animated: false } });
    expect(view.get('.wave-still .wave-crest').attributes('d')).toBe(geometry.still.curl);
    expect(view.find('animate').exists()).toBe(false);
    view.unmount();
  });

  it('animates four bounded projected layers for one full cast', () => {
    const view = mount(BattleGroundWave, { props: { geometry, duration: 1800, animated: true } });
    expect(view.findAll('animate')).toHaveLength(4);
    expect(view.get('.wave-travel .wave-crest animate').attributes('dur')).toBe('1800ms');
    expect(view.get('.wave-travel .wave-crest animate').attributes('values').split(';')).toEqual(geometry.frames.map(frame => frame.curl));
    view.unmount();
  });
});
