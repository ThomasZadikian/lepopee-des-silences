// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import BattleOpeningCard from '../side-battle/BattleOpeningCard.vue';
import type { Fighter } from '../side-battle/battle';

describe('combat transitions', () => {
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
