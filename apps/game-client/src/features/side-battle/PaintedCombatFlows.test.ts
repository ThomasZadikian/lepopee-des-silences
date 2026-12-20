// @vitest-environment jsdom
import { enableAutoUnmount, mount } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { nextTick } from 'vue';
import type { TacticalImpactDto } from '../combat/types/combatContracts';
import type { Fighter } from './battle';
import type { BattleAnchors } from './formation';
import PaintedFxLayer from './PaintedFxLayer.vue';
import PaintedPorteurTrace from './PaintedPorteurTrace.vue';
import { paintBattleBeat, type PaintedBeat } from './paintedFxTracks';
import { porteurFlow } from './paintedPorteurFlow';

enableAutoUnmount(afterEach);
const points: BattleAnchors = {
  mane: { x: 21, groundX: 20, y: 33, feet: 53 },
  mina: { x: 31, groundX: 32, y: 44, feet: 63 },
  porteur: { x: 24, groundX: 25, y: 33, feet: 55 },
  veilleur: { x: 68, groundX: 67, y: 34, feet: 55 },
  echo: { x: 83, groundX: 81, y: 31, feet: 46 },
};
const unit = (id: string, side: Fighter['side'], rank: Fighter['rank']): Fighter => ({
  id, name: id, side, rank, hp: 80, maxHp: 100, figure: 'mane-canon',
});
const roster = [
  unit('mane', 'ally', 'middle'), unit('mina', 'ally', 'front'), unit('porteur', 'ally', 'back'),
  unit('veilleur', 'enemy', 'front'), unit('echo', 'enemy', 'back'),
];
function impact(id: string, delta: number, extra?: Partial<TacticalImpactDto>): TacticalImpactDto {
  return { combatantId: id, vitalityDelta: delta, missed: false, defeated: false, ...extra };
}
function maneBeat(skillKey: string, target: string, impacts: TacticalImpactDto[]): PaintedBeat {
  return {
    id: 1, start: 100, event: {
      kind: 'Skill', skillKey, skillName: 'Mané', actorId: 'mane', actorName: 'Mané', targetId: target, impacts,
    },
    pose: { actor: 'mane', target, action: 'strike', message: '', timing: { contactMs: 980, durationMs: 1740 } },
  };
}

let now: number;
let frames: Map<number, FrameRequestCallback>;
async function at(time: number) {
  now = time;
  const snapshot = [...frames.values()];
  frames.clear();
  for (const tick of snapshot) tick(now);
  await nextTick();
}
beforeEach(() => {
  now = 100;
  let next = 0;
  frames = new Map();
  vi.spyOn(performance, 'now').mockImplementation(() => now);
  vi.stubGlobal('requestAnimationFrame', (tick: FrameRequestCallback) => { frames.set(++next, tick); return next; });
  vi.stubGlobal('cancelAnimationFrame', (id: number) => frames.delete(id));
});
afterEach(() => {
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
});

describe('Chorégraphies peintes en combat', () => {
  it('sweeps past the last enemy on Jugement without repurposing the allied heal anchor', async () => {
    const beat = maneBeat('skill.mane.judgement', 'mina', [impact('mina', -18), impact('veilleur', 25), impact('echo', 19)]);
    const tracks = paintBattleBeat(beat, roster, [], true);
    const wrapper = mount(PaintedFxLayer, { props: { tracks, points, width: 1000, height: 600, motion: true } });
    const wave = () => wrapper.get('[data-spell-choreography="judgement"]');
    expect(wrapper.get('[data-painted-fx="wave"]').attributes('data-painted-target')).toBe('echo');
    expect(Number(wave().attributes('data-wave-front-x'))).toBe(200);
    await at(950);
    expect(Number(wave().attributes('data-wave-front-x'))).toBeGreaterThan(810);
    expect(wave().findAll('path').length).toBeGreaterThan(20);

    await wrapper.setProps({ motion: false });
    expect(Number(wave().attributes('data-wave-front-x'))).toBe(200);
    expect(wave().findAll('path')).toHaveLength(2);
    expect(frames.size).toBe(0);
  });

  it('uses the green healing flow only for a real heal and a red trail only for a resolved offensive hit', async () => {
    now = 600;
    const healing = maneBeat('skill.mane.compassion', 'mina', [impact('mina', -18)]);
    const wrapper = mount(PaintedFxLayer, { props: {
      tracks: paintBattleBeat(healing, roster, [], true), points, width: 1000, height: 600, motion: true,
    } });
    const flow = () => wrapper.find('[data-spell-choreography="compassion"]');
    expect(flow().get('path[stroke="#adffcb"]').attributes('d')).toMatch(/M213 .* 320 /);
    await wrapper.setProps({ tracks: paintBattleBeat(maneBeat('skill.mane.compassion', 'veilleur', [impact('veilleur', 21)]), roster, [], true) });
    expect(flow().get('path[stroke="#ff7258"]').attributes('d')).toMatch(/M213 .* 670 /);
    await wrapper.setProps({ tracks: paintBattleBeat(maneBeat('skill.mane.compassion', 'veilleur', [impact('veilleur', 0, { dodged: true })]), roster, [], true) });
    expect(flow().exists()).toBe(false);

    await wrapper.setProps({ motion: false, tracks: paintBattleBeat(healing, roster, [], true) });
    expect(flow().exists()).toBe(false);
  });

  it('waits for the server-revealed target before showing a Bond hit, distinguishes Guard and clears the effect on exit', async () => {
    const beat: PaintedBeat = {
      id: 3, start: 100, event: { kind: 'Skill', actorId: 'porteur', actorName: 'Porteur',
        skillKey: 'skill.porteur.rank-bond', skillName: 'Bond de rang', impacts: [impact('veilleur', 25)] },
      pose: { actor: 'porteur', target: 'veilleur', action: 'strike', message: '',
        timing: { contactMs: 700, durationMs: 1300 }, porteurArt: { variant: 'rank-bond', contactIds: ['veilleur'] } },
    };
    now = 560;
    const flow = porteurFlow(beat)!;
    const wrapper = mount(PaintedPorteurTrace, { props: { flow, stable: points, live: points } });
    expect(wrapper.get('[data-porteur-choreography="rank-bond"]').classes()).toContain('porteur-trace--gold');
    expect(wrapper.find('.trace-seam').exists()).toBe(true);
    expect(wrapper.find('[data-porteur-contact-kind]').exists()).toBe(false);

    const reveal = { targetId: 'veilleur', step: 0, at: 800 };
    await wrapper.setProps({ flow: porteurFlow({ ...beat, impact: reveal })! });
    await at(780);
    expect(wrapper.find('[data-porteur-contact-kind]').exists()).toBe(false);
    await at(840);
    const hit = wrapper.get('[data-porteur-hit-target="veilleur"]');
    expect(hit.attributes('data-porteur-contact-kind')).toBe('hit');
    expect(hit.findAll('.fleck')).toHaveLength(9);
    expect(hit.get('ellipse').attributes('cx')).toBe('670');

    const guarded = { ...beat, id: 4, event: { ...beat.event, impacts: [impact('veilleur', 0, { guardAbsorbed: 7 })] } };
    await wrapper.setProps({ flow: porteurFlow({ ...guarded, impact: reveal })! });
    expect(wrapper.find('[data-porteur-hit-target]').exists()).toBe(false);
    expect(wrapper.find('[data-porteur-contact-kind="guard"]').exists()).toBe(true);
    await at(1400);
    expect(wrapper.find('[data-porteur-contact-kind]').exists()).toBe(false);

    await wrapper.setProps({ flow: porteurFlow({ ...beat, id: 5, start: 1350 })! });
    expect(frames.size).toBe(1);
    wrapper.unmount();
    expect(frames.size).toBe(0);
  });
});
