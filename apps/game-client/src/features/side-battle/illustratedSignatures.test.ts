// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { defineComponent, h, shallowRef } from 'vue';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { Fighter } from './battle';
import { basicSignature } from './nativeStrikeArt';
import { paintBattleBeat, type PaintedBeat } from './paintedFxTracks';
import { palaceInk } from './palaceInk';
import { usePaintedBattleFx } from './usePaintedBattleFx';
import { projectRankLanes } from './formation';
import { motionTiming, sentinelFractureMs } from './poses';
import PalaceInk from './PalaceInk.vue';
import MinaTimeSuspension from './MinaTimeSuspension.vue';
import LastGateFloor from './LastGateFloor.vue';

const beat = (key: string): PaintedBeat => ({
  id: 8, start: 0,
  pose: { actor: 'caster', target: 'other', action: 'strike', message: '', timing: motionTiming('magic', false, true) },
  event: { kind: 'Skill', actorId: 'caster', actorName: 'Héros', targetId: 'other', skillKey: key,
    visual: 'magic', impacts: [{ combatantId: 'other', missed: false, defeated: false, vitalityDelta: 23 }] },
});
const points = {
  caster: { x: 21, groundX: 21, feet: 56, y: 40 },
  other: { x: 70, groundX: 70, feet: 60, y: 45 },
};

afterEach(() => vi.unstubAllGlobals());

describe('illustrated battle signatures', () => {
  it.each([
    ['thomas', 'action.basic.attack', 'index-prism', 'bluehit'],
    ['mina', 'skill.basic.strike', 'echo-jab', 'pink'],
  ] as const)('animates %s from the actual pose, including when equipped with a bow', (figure,key,motif,hit) => {
    const b = beat(key);
    b.event.visual = 'bow';
    b.pose.basicSignature = basicSignature(b.event, {side:'ally',figure});
    expect(b.pose.basicSignature).toBe(figure);
    expect(basicSignature(b.event, {side:'enemy',figure})).toBeUndefined();
    expect(basicSignature(beat('skill.mina.stand-proud').event, {side:'ally',figure})).toBeUndefined();
    expect(paintBattleBeat(b,[],[],true)).toEqual([]);
    const strokes = palaceInk(b,[]);
    const view = mount(PalaceInk,{props:{ strokes, points, width:1200, height:600, now:310 }});
    expect(view.get('[data-ink]').attributes('data-ink')).toBe(motif);
    expect(view.get('[data-signature]').attributes('data-signature')).toBe(figure);
    expect(view.findAll('image').length).toBeGreaterThan(1);
    view.unmount();
    b.impact = { targetId:'other', step:0, at:405 };
    const contact = () => paintBattleBeat(b,[],[],true).filter(t=>t.contact);
    expect(contact()).toMatchObject([{ module:hit, start:405, target:'other' }]);
    const raw = b.event.impacts[0]!;
    for (const flags of [{missed:true}, {dodged:true}, {effectiveness:'Immune'}] as const) {
      b.event.impacts = [{ ...raw, ...flags }];
      expect(contact().some(track=>track.module===hit)).toBe(false);
    }
    b.event.impacts = [{...raw,vitalityDelta:0,guardAbsorbed:23}];
    expect(contact().map(t=>t.module)).toEqual(['catch']);
  });

  it('draws the full dial, stops its hands at the supplied contact and clears its frame on exit', async () => {
    vi.useFakeTimers();
    const view = mount(MinaTimeSuspension,{ props:{ point:points.caster, duration:2000, contactMs:800, animated:true } });
    try {
      expect(view.get('.time-dial image').attributes('href')).toContain('clock.webp');
      const hand = () => view.get('.time-dial g[stroke] path').attributes('transform');
      await vi.advanceTimersByTimeAsync(400);
      const moving = hand();
      await vi.advanceTimersByTimeAsync(460);
      const held = hand();
      expect(held).not.toEqual(moving);
      await vi.advanceTimersByTimeAsync(540);
      expect(hand()).toBe(held);
      await vi.advanceTimersByTimeAsync(640);
      expect(view.get('.stopped-clock').attributes('style')).toContain('opacity: 0');
    } finally { view.unmount(); vi.useRealTimers(); }
  });

  it.each([
    { skill: 'skill.hall.sentinel.gate', ranks: ['front', 'back'] as const, safeRank: 'middle' as const },
    { skill: 'skill.hall.sentinel.seal', ranks: ['middle'] as const, safeRank: undefined },
  ])('projects the same painted gate on only the marked ranks for $skill', async ({skill, ranks: marked, safeRank}) => {
    vi.stubGlobal('Image', class {
      onload: (() => void) | null = null;
      set src(url: string) { if (url.includes('gate.webp')) queueMicrotask(() => this.onload?.()); }
      removeAttribute() {}
    });
    const actor: Fighter = { id:'caster',figure:'sentinel',side:'enemy',name:'Sentinelle',rank:'front',hp:50,maxHp:50 };
    const mark = beat(skill);
    const seal = { casterId:'caster', ranks:[...marked], safeRank };
    mark.event.sentinelSeal = seal;
    const active = shallowRef<PaintedBeat|null>(mark);
    const seals = shallowRef<typeof seal[]>([]);
    const fighters = shallowRef([actor]);
    const lanes = projectRankLanes(16/9);
    let painted!: ReturnType<typeof usePaintedBattleFx>;
    const wrapper = mount(defineComponent({setup() {
      painted = usePaintedBattleFx({beat:active, fighters:()=>fighters.value, lanes:()=>lanes,
        seals:()=>seals.value, canPaint:()=>true, motion:()=>true, cues:()=>[], rewrite:()=>null});
      return ()=>h('div');
    }}));
    const ranks = () => painted.below.value.filter(track=>track.gate).map(track=>track.rank);
    expect(ranks()).toEqual([]); // The stage never draws a different mark while its art loads.
    await flushPromises();
    expect(ranks()).toEqual(marked);
    const first = painted.below.value[0]!;
    const element = mount(LastGateFloor, { props:{ gate:first.gate!, age:600, duration:first.duration, breaking:false } });
    expect(element.get('image').attributes('href')).toContain('gate.webp');
    element.unmount();
    seals.value = [seal];
    active.value = null;
    expect(ranks()).toEqual(marked);
    expect(painted.below.value[0]?.start).toEqual(first.start);
    fighters.value = [{...actor,hp:0}];
    expect(ranks()).toEqual([]);
    fighters.value = [actor];
    seals.value = [];
    const release = beat(skill + '.release');
    release.event.groundRanks = [...marked];
    release.event.impacts = [];
    active.value = {...release, settled:500};
    expect(ranks()).toEqual(marked);
    expect(painted.below.value.every(track=>track.duration===sentinelFractureMs && !track.loop)).toBe(true);
    const broken = mount(LastGateFloor, { props:{ gate:painted.below.value[0]!.gate!, age:425, duration:sentinelFractureMs, breaking:true } });
    expect(broken.findAll('image').map(image => image.attributes('href'))).toEqual(
      expect.arrayContaining([expect.stringContaining('gate.webp')]));
    broken.unmount();
    wrapper.unmount();
  });
});
