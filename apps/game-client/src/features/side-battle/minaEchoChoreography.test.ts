import { describe, expect, it } from 'vitest';
import { minaEchoPlacement, minaEchoSample, type MinaEchoChoreography } from './minaEchoChoreography';
import type { BattleAnchors } from './formation';

const timing: MinaEchoChoreography = { variant: 'strike', expectedContact: 450, outcome: 'contact' };
const anchors: BattleAnchors = {
  mina: { x: 25, y: 29, feet: 42, groundX: 25 },
  target: { x: 74, y: 33, feet: 48, groundX: 74 },
};
const place = (elapsed: number, cue: MinaEchoChoreography = timing, reduced = false, reverse = false, target = 'target') => {
  const snapshot = minaEchoSample(cue, elapsed, 820, reduced);
  return { ...snapshot, ...minaEchoPlacement(snapshot, anchors[reverse ? 'target' : 'mina']!,
    anchors[reverse ? 'mina' : target]!, 1440, 810, 1.65) };
};

describe('Rémanence choreography', () => {
  it('comes from Mina, recoils for the wind-up, and accelerates visibly toward the target', () => {
    const emerged = place(80), crouch = place(157), launch = place(270), approach = place(390);
    expect(emerged.x).toBeLessThan(460);
    expect(crouch.x).toBeLessThan(emerged.x!);
    expect(crouch.h).toBeLessThan(emerged.h!);
    expect(launch.x).toBeGreaterThan(crouch.x!);
    expect(approach.x! - launch.x!).toBeGreaterThan(launch.x! - crouch.x!);
    expect(approach.y).toBeLessThan(launch.y!);
  });
  it('holds a non-contact pose until the actual reveal, then strikes once and dissolves away', () => {
    const resolved = { ...timing, actualContact: 520 };
    expect(place(519, resolved).frame).toBeLessThan(12);
    expect(place(520, resolved).frame).toBe(12);
    const at = place(520, resolved), tail = place(660, resolved);
    expect(at.x).toBeLessThan(1440 * .74);
    expect(at.x).toBeGreaterThan(1440 * .65);
    expect(tail.x).toBeLessThan(at.x!);
    expect(tail.frame).toBeLessThan(12);
    expect(tail.opacity).toBeLessThan(at.opacity);
    expect(place(820, resolved).opacity).toBe(0);
  });
  it.each(['avoid', 'none'] as const)('never reaches the punch cell for %s', outcome => {
    const cue: MinaEchoChoreography = { ...timing, outcome, actualContact: 450 };
    const x = place(450, cue).x;
    expect(x).toBeLessThan(place(450, { ...timing, actualContact: 450 }).x! - 20);
    for (let t = 0; t < 820; t += 10) expect(place(t, cue).frame).toBeLessThan(12);
  });
  it('keeps ghost trail on the non-contact atlas cells and off during anticipation or fade', () => {
    const cue = { ...timing, actualContact: 450, trail: true };
    expect(place(50, cue).opacity).toBe(0);
    const active = place(400, cue);
    expect(active.opacity).toBeGreaterThan(0);
    expect(active.opacity).toBeLessThan(.25);
    expect(active.frame).toBeLessThan(12);
    expect(place(700, cue).opacity).toBe(0);
  });
  it('mirrors the traveling echo, but close-range self-aid does not cross the avatar', () => {
    expect(place(290, timing, false, true).flip).toBe(true);
    expect(place(290).flip).toBe(false);
    const selfHeal = place(450, { ...timing, variant: 'heal', actualContact: 450 }, false, false, 'mina');
    expect(selfHeal.x).toBeGreaterThan(1440 * .25);
    expect(selfHeal.x).toBeLessThan(1440 * .35);
    expect(selfHeal.frame).toBeLessThan(12);
  });
  it('reduced motion is a fixed accent without ghost travel (including a failed swipe)', () => {
    const resolved = { ...timing, actualContact: 450 };
    expect(place(50, resolved, true).x).toBe(place(500, resolved, true).x);
    expect(place(500, { ...resolved, trail: true }, true).opacity).toBe(0);
    expect(place(500, { ...resolved, outcome: 'avoid' }, true).frame).toBeLessThan(12);
  });
});
