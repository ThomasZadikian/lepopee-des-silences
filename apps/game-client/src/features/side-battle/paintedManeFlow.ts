import type { Fighter } from './battle';
import type { BattleAnchors } from './formation';
import { rankDistance } from './ranks';
import type { PaintedTrack } from './paintedFxTracks';

type XY = readonly [number, number];
const clip = (value: number, lo = 0, hi = 1) => Math.min(hi, Math.max(lo,value));
const smooth = (value: number) => {const t = clip(value);return t * t * (3 - 2 * t);};
const mix = (a:number,b:number,t:number) => a+(b-a)*t;

/** A room-wide visual never inherits the replay's first heal/damage label as its destination. */
export function judgementDestination(roster: readonly Fighter[], caster: string) {
  const subject = roster.find(unit => unit.id === caster);
  if (!subject) return caster;
  return roster.filter(unit => unit.side !== subject.side && unit.hp > 0)
    .sort((a,b) => rankDistance(b.rank) - rankDistance(a.rank) || (a.slot ?? 0)-(b.slot ?? 0) || a.id.localeCompare(b.id))[0]?.id ?? caster;
}

export function judgementCrest(track: Pick<PaintedTrack,'source'|'target'>, points: BattleAnchors, progress: number) {
  const source = points[track.source], target = points[track.target] ?? source;
  if (!source || !target) return;
  const fromX = source.groundX * 10;
  const side = source === target || source.x === target.x ? (source.x < 50 ? 1 : -1) : Math.sign(target.x - source.x);
  const fromY = source.feet * 6;
  const floorEnd = side > 0 ? Math.max(850,Math.min(978,target.groundX*10+86)) : Math.min(150,Math.max(22,target.groundX*10-86));
  const laneMin = Math.min(...Object.values(points).map(p=>p.feet*6));
  const laneMax = Math.max(...Object.values(points).map(p=>p.feet*6));
  const charge = 1 - smooth((progress - .20)/.19);
  const flight = smooth((progress - .19)/.69);
  const tail = 1 - smooth((progress - .73)/.26);
  const present = smooth((progress-.12)/.12)*tail;
  const center: XY = [mix(fromX, floorEnd, flight),mix(fromY, (laneMin+laneMax)/2-12,flight)];
  const halfSpan = 12 + 67 * smooth(flight * 1.65) + Math.min(38,(laneMax-laneMin)*.37)*flight;
  const cut = Math.min(54, 6 + flight*65);
  return { origin:[fromX,fromY] as XY, center, side, halfSpan, cut, present, charge:smooth(progress/.12)*charge, flight };
}

export function compassionFlow(track: Pick<PaintedTrack,'source'|'target'>, points: BattleAnchors, progress: number) {
  const caster = points[track.source], target = points[track.target];
  if (!caster || !target) return;
  const sign = Math.sign(target.groundX - caster.groundX) || 1;
  const a:XY = [caster.groundX*10 + sign*13,(caster.y*.45+caster.feet*.55)*6];
  const b:XY = [target.groundX*10,(target.y*.35 + target.feet*.65)*6];
  const c:XY = [(a[0]+b[0])/2+sign*11,Math.min(a[1],b[1])-48];
  const at = (t: number): XY => [mix(mix(a[0],c[0],t),mix(c[0],b[0],t),t),mix(mix(a[1],c[1],t),mix(c[1],b[1],t),t)];
  const t = smooth((progress-.21)/.76);
  return { a,b,c,at,t, alpha:smooth((progress-.15)/.23)*(1-smooth((progress-.88)/.14)),sign };
}
