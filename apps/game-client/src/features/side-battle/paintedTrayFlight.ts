import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import type { BattleAnchors } from './formation';
import { paintedEnemyGrandServiceSecondary } from './paintedEnemyFx';

export type TrayStage = 'throw' | 'throw-sweep' | 'rebound' | 'rebound-sweep';
export type TrayRebound = { from: string; to: string; start: number; delay: number; duration: number; shorten: boolean };
const connected = (impact: TacticalImpactDto) => !impact.missed && !impact.dodged && impact.effectiveness !== 'Immune'
  && !impact.vitalityCapacityOnly && !impact.sharedProtectionFor?.length
  && !impact.reflectionCues?.some(cue => cue.phase === 'return')
  && (impact.vitalityDelta > 0 || (impact.guardAbsorbed ?? 0) > 0);

export function planTrayRebound(event: TacticalCombatEventDto, sequence: readonly string[], primaryStep: number,
  at: number, holdAfter: (step: number) => number): TrayRebound | undefined {
  const from = event.targetId;
  if (!from || sequence[primaryStep] !== from) return;
  const to = paintedEnemyGrandServiceSecondary(event);
  if (!to || !event.impacts.some(hit => hit.combatantId === from && connected(hit))) return;
  const next = sequence.indexOf(to, primaryStep + 1);
  if (next < 0) return;
  let gap = 0;
  for (let step = primaryStep; step < next; step++) gap += holdAfter(step);
  if (gap <= 0) return;
  const duration = Math.min(gap, 430);
  return { from, to, start: at + gap - duration, delay: gap - duration, duration,
    shorten: !event.impacts.some(hit => hit.combatantId === to && connected(hit)) };
}

type Anchor = BattleAnchors[string];
export function trayFlightPlacement(stage: TrayStage, from: Anchor, to: Anchor, width: number, height: number,
  progress: number, shorten: boolean, motion: boolean) {
  const rebound = stage.startsWith('rebound');
  const sweep = stage.endsWith('sweep');
  if (!motion && (rebound || sweep)) return;
  const torso = (a: Anchor) => ({ x: a.x * width / 100, y: (a.y * .57 + a.feet * .43) * height / 100 });
  const a = torso(from), b = torso(to);
  const dx = b.x - a.x, dy = b.y - a.y;
  const span = Math.hypot(dx, dy);
  const figure = Math.max(24, ((from.feet - from.y) + (to.feet - to.y)) * height / 200);
  const lift = Math.min(figure * (rebound ? .74 : .53), span * (rebound ? .43 : .15));
  const stop = shorten ? .79 : 1;
  const sample = (p: number) => ({ x: a.x + dx * p, y: a.y + dy * p - lift * 4 * (1 - p) * p });
  const p = progress * stop;
  const head = sample(p);
  const tail = sample(Math.max(0, p - (rebound ? .32 : .22)));
  const angle = Math.atan2(head.y - tail.y, Math.abs(head.x - tail.x)) * Math.sign(dx || 1);
  const size = figure * (rebound ? .69 : .76);
  const present = motion ? Math.min(1, progress * 18, (1 - progress) * 13) : .90;
  if (!sweep) return { x: head.x, y: head.y, w: size, h: size, flip: dx < 0, rotation: angle, opacity: present };
  return { x: (head.x + tail.x) / 2, y: (head.y + tail.y) / 2,
    w: Math.max(1, Math.hypot(head.x - tail.x, head.y - tail.y)), h: figure * .30,
    flip: dx < 0, rotation: angle, opacity: present * (rebound ? .75 : .64) };
}
