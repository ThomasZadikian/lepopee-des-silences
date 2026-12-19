// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it, vi } from 'vitest';
import { returnGate } from './hallCombatSpiralTiming';
import HallCombatHandoff from './HallCombatHandoff.vue';
import BattleOpeningCard from '../side-battle/BattleOpeningCard.vue';
import type { Fighter } from '../side-battle/battle';

describe('combat transitions', () => {
  it.each([true, false])('waits for store and final projection, GPU first = %s', gpuFirst => {
    const reveal = vi.fn();
    const gate = returnGate('palier', reveal);
    gate.present('old');
    if (gpuFirst) gate.present('palier');
    else gate.confirm();
    expect(reveal).not.toHaveBeenCalled();
    if (gpuFirst) gate.confirm();
    else gate.present('palier');
    gate.present('palier');
    expect(reveal).toHaveBeenCalledTimes(1);
  });

  it('ignores a late frame after cancelling the transition', () => {
    const reveal = vi.fn();
    const gate = returnGate('hall', reveal);
    gate.confirm();
    gate.cancel();
    gate.present('hall');
    expect(reveal).not.toHaveBeenCalled();
  });

  it('keeps the incoming map covered instead of restarting the fade from transparent', async () => {
    const view = mount(HallCombatHandoff, {props:{direction:'return',frame:'cover',insideDialog:true}});
    expect(view.classes()).toContain('closing');
    await view.setProps({insideDialog:false});
    expect(view.classes()).not.toContain('closing');
    view.unmount();
  });

  it.each([
    ['majordome','Common','ink'], ['majordome','Rare','ink'], ['majordome','Epic','portrait'],
    ['majordome','Legendary','duel'], ['majordome','Chromatic','duel'],
    ['himlit','Legendary','boss'], ['tome-ouvert','Epic','pages'],
  ])('stages %s at %s with %s and remains skippable', async (figure, rarity, mode) => {
    const fighters = [
      {id:'a', side:'ally', hp:1, figure:'porteur'},
      {id:'b', side:'enemy', hp:1, figure, rarity, isBoss:figure !== 'majordome'},
    ] as Fighter[];
    const view = mount(BattleOpeningCard, {props:{roomName:'Palais',motion:true,phase:'faceoff',fighters}});
    expect(view.attributes('data-mode')).toBe(mode);
    const scene = view.get('.scene').element;
    await view.setProps({phase:'rarity'});
    expect(view.get('.scene').element).toBe(scene);
    await view.get('button').trigger('click');
    expect(view.emitted('skip')).toHaveLength(1);
    view.unmount();
  });
});
