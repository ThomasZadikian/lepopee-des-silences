import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import type { BattleAnchors } from './formation';
import { minaSignatureImpact } from './minaSignatureImpact';

export type PaintedMinaState = 'stitch' | 'lattice' | 'lattice-floor'
  | 'burst-primary' | 'burst-spread' | 'burst-miniature'
  | 'gold-travel' | 'gold-rise' | 'gold-lift' | 'gold-ember' | 'gold-shield';

type Point = BattleAnchors[string];
const limit = (n: number) => Math.min(1, Math.max(0, n));
const lerp = (a: number, b: number, p: number) => a + (b - a) * p;
const ease = (n: number) => limit(n) ** 2 * (3 - 2 * limit(n));
const clean = (impact: TacticalImpactDto) => !impact.missed && !impact.dodged
  && impact.effectiveness !== 'Immune' && !impact.vitalityCapacityOnly;
export const minaMotionAffected = (impact: TacticalImpactDto, key: string) => clean(impact)
  && impact.appliedEffects?.some(effect => effect.key === key) === true;

export function minaAtlasBeam(event: TacticalCombatEventDto): { targetId: string; state: PaintedMinaState } | undefined {
  if (event.kind !== 'Skill') return;
  for (const impact of event.impacts) {
    if (!clean(impact)) continue;
    const variant = minaSignatureImpact(event, impact);
    if (variant === 'echo-armed') {
      // Refreshing an already visible badge doesn't spawn a second traveling miniature.
      if (impact.nonVitalityEffectsBefore?.some(effect => effect.key === 'mina.miniature')
        || impact.periodicEffectsBefore?.some(effect => effect.key === 'mina.miniature')) continue;
      return {targetId:impact.combatantId, state:'stitch'};
    }
    if (variant === 'gold-guard') return {targetId:impact.combatantId, state:'gold-rise'};
    if (variant === 'gold-heal' || variant === 'gold-damage') return {targetId:impact.combatantId, state:'gold-travel'};
  }
}

/** Keep art independent of a HP animation: these are badges the engine actually applied. */
export function minaResultState(event: TacticalCombatEventDto, impact: TacticalImpactDto, module: string): PaintedMinaState | undefined {
  if (!clean(impact)) return;
  if (event.skillKey === 'skill.mina.restoration' && minaMotionAffected(impact, 'mina.diamond.immobile'))
    return module === 'cage' ? 'lattice' : module === 'violet' ? 'lattice-floor' : undefined;
  const variant = minaSignatureImpact(event, impact);
  if (variant === 'gold-guard' && module === 'wings') return 'gold-shield';
  if (variant === 'gold-heal' && module === 'bless') return 'gold-lift';
  if (variant === 'gold-damage' && module === 'burn') return 'gold-ember';
}

export function minaStatePlacement(state: PaintedMinaState, from: Point, to: Point, width: number, height: number,
  progress: number, widthInHeights: number, motion = true) {
  if (!width || !height) return;
  const figure = (p: Point) => Math.max(24, (p.feet - p.y) * height / 100);
  const sx = from.x * width / 100, tx = to.x * width / 100;
  const torso = (p: Point) => (p.y * .53 + p.feet * .47) * height / 100;
  const sf = figure(from), tf = figure(to), sy = torso(from), ty = torso(to);
  const sign = tx === sx ? (to.x < 52 ? 1 : -1) : Math.sign(tx - sx);
  const t = motion ? limit(progress) : .20;
  const w = tf * widthInHeights;
  const base = { x:tx,y:ty,w,h:w,rotation:0,flip:false,opacity:1 };
  if (state === 'stitch') {
    // At reveal swap seamlessly to the ordinary held miniature's shoulder anchor.
    const arrive = ease(t);
    const shoulder = to.x >= 50 ? 1 : -1;
    return { ...base, x:lerp(sx + sign * .24 * sf, tx + shoulder * .30 * tf, arrive),
      y:lerp(sy - .03 * sf, ty - .18 * tf, arrive) - Math.sin(Math.PI * arrive) * .52 * tf,
      rotation:sign * .17 * Math.cos(Math.PI * arrive) * Math.sin(Math.PI * arrive),
      flip:sign < 0, opacity:ease(t * 7) };
  }
  if (state === 'gold-travel') {
    const arrive = .88 * ease((t - .12) / .56) + .12 * ease((t - .48) / .28);
    const margin = Math.min(tf * .53, Math.abs(tx - sx) * .65);
    const self = tx === sx;
    const end = tx + sign * (self ? .55 * tf : -margin);
    return { ...base, x:motion ? lerp(sx + sign * Math.min(sf * .34, Math.abs(tx - sx) * .26), end, arrive)
      - sign * tf * .11 * ease((t - .68) / .32) : end,
      y:motion ? lerp(sy,ty,arrive) - tf * (.64 * Math.sin(Math.PI * arrive) + .24) : ty - .13 * tf,
      rotation: motion ? sign * (.09 * Math.sin(Math.PI * arrive)) : 0, flip:self ? sign > 0 : sign < 0,
      opacity:motion ? ease(t * 6) * (1 - ease((t - .80) / .20)) : .88 };
  }
  if (state === 'gold-rise') {
    return { ...base, x:tx + sign * .60 * tf,
      y:ty - (motion ? lerp(-.22,.31,ease(t * 2.2)) : .17) * tf,
      flip:sign > 0, opacity:motion ? ease(t * 7) * (1 - ease((t - .80) / .20)) : .86 };
  }
  if (state === 'lattice-floor') return { ...base, x:to.groundX * width / 100, y:to.feet * height / 100 };
  return base;
}

export type MinaStateTrace = {
  rays: string[];
  flashes: string[];
  rings: { rx:number; ry:number; y:number; opacity:number }[];
  pigment: string;
  shine: string;
  opacity: number;
};

const coord = (x: number) => Number(x.toFixed(2));
function shard(x:number,y:number,dx:number,dy:number,w:number,l:number) {
  return `${coord(x)},${coord(y)} ${coord(x - dy*w-dx*l*.22)},${coord(y + dx*w-dy*l*.22)} ${coord(x-dx*l)},${coord(y-dy*l)} ${coord(x+dy*w-dx*l*.20)},${coord(y-dx*w-dy*l*.20)}`;
}

/** Thin secondary motion: the native painted atlas stays the primary shape. */
export function minaStateTrace(state: PaintedMinaState, progress: number, motion: boolean): MinaStateTrace | undefined {
  const phase = motion ? limit(progress) : .43;
  const tail = motion ? 1 - ease((phase - .68) / .32) : .46;
  const trace: MinaStateTrace = {rays:[],flashes:[],rings:[],pigment:'#ed87db',shine:'#ffd8f1',opacity:tail};
  if (state === 'stitch') {
    if (!motion) return;
    trace.rays = ['M-65 12 Q-31 31 -8 3', 'M-44 2 Q-25 16 -14 5', 'M-72 20 Q-47 35 -28 19'];
    trace.flashes = [shard(-46,12,1,0,2,7), shard(-62,19,1,0,1.3,5)];
    trace.opacity *= ease(phase * 5) * (1 - ease((phase - .76) / .24));
  } else if (state.startsWith('burst-')) {
    const main = state === 'burst-primary', small = state === 'burst-miniature';
    const count = main ? 8 : small ? 3 : 5;
    const strength = main ? 1 : small ? .65 : .86;
    const open = ease(phase / .72);
    trace.pigment = main ? '#fa85d7' : small ? '#ff887d' : '#bb95ff';
    trace.shine = main ? '#ffd4ad' : small ? '#ffeac5' : '#e5cfff';
    trace.rings.push({rx: strength * lerp(12,86,open),ry: strength * lerp(7,38,open),y:15,opacity:.61});
    if (main) trace.rings.push({rx:lerp(9,65,open),ry:lerp(4,20,open),y:19,opacity:.44});
    trace.flashes = Array.from({length:count}, (_,i) => {
      const a = i / count * Math.PI*2 + (main ? .21 : .52);
      const c = Math.cos(a), s = Math.sin(a), r = strength * (lerp(22,79,open) - (i%2)*9);
      return shard(c*r, s*r*.72,c,s,i%2 ? 1.2 : 2.5,lerp(9,18,open)*strength);
    });
  } else if (state === 'lattice' || state === 'lattice-floor') {
    const join = ease(phase / .66);
    trace.pigment = '#a886ff';
    trace.shine = '#ffe5ff';
    if (state === 'lattice-floor') {
      trace.rings = [{rx:lerp(17,70,join),ry:lerp(7,20,join),y:0,opacity:.85},{rx:lerp(9,53,join),ry:lerp(3,13,join),y:1,opacity:.62}];
      trace.rays = ['M-29 5 L-12 5 -2 -4 17 2 31 -2','M-14 -7 L0 -1 9 -3 24 6'];
    } else {
      const former = [[-53,25,-31,-37],[-28,-32,-51,-9],[29,-28,47,-42],[51,30,31,9], [28,42,18,14],[-8,-53,-13,-22]];
      for (const [i,[tx,ty,dx,dy]] of former.entries()) {
        const slide = ease((phase - i * .023) / .55);
        const x = tx + dx * (1-slide), y = ty + dy * (1-slide) + 32*(1-slide);
        trace.flashes.push(shard(x,y,tx<0 ? -.38 : .38,-.9,lerp(1,5,join),lerp(11,28,join)));
        trace.rays.push(`M${coord(x)} ${coord(y + 21)} Q${coord(x + dx*.20)} ${coord(y+11)} ${coord(x+4)} ${coord(y)}`);
      }
      trace.opacity *= .50 + .50 * join;
    }
  } else {
    trace.pigment = state === 'gold-ember' ? '#f48e57' : '#f2bf75';
    trace.shine = '#fff1be';
    if (state === 'gold-travel' || state === 'gold-rise') {
      if (!motion) return;
      trace.rays = state === 'gold-rise'
        ? ['M-36 29 Q-43 7 -8 -29', 'M4 35 Q27 17 34 -5', 'M-24 34 Q-25 17 -16 3']
        : ['M-71 20 Q-46 39 -8 7', 'M-62 7 Q-36 20 -22 -7'];
      trace.opacity *= ease(phase * 5) * (1 - ease((phase - .66) / .34));
    } else if (state === 'gold-ember') {
      const rise = 29 * ease(phase);
      trace.rays = [`M-28 39 Q-37 ${coord(23-rise)} -17 ${coord(4-rise)}L-17 ${coord(-6-rise)}`,
        `M20 42 Q33 ${coord(28-rise)} 30 ${coord(1-rise)}`,'M-41 22 Q-28 37 -17 22'];
      trace.flashes = [shard(-24,14-rise,-.1,-.9,2,18), shard(18,34-rise,.2,-.8,2,11)];
    } else if (state === 'gold-lift') {
      const petals = 38 * ease(phase);
      trace.rays = [`M-40 24 Q-45 ${coord(16-petals)} -19 ${coord(-16-petals*.8)}`,
        `M40 23 Q47 ${coord(10-petals)} 20 ${coord(-18-petals*.8)}`];
      trace.flashes = [shard(-34,3-petals,-.4,-.9,4,11),shard(29,9-petals,.35,-.65,4,14)];
      trace.rings.push({rx:lerp(26,52,ease(phase)),ry:13,y:38,opacity:.75});
    } else if (state === 'gold-shield') {
      trace.rays = ['M0 -59 Q37 -53 58 -31 L57 -5 Q49 34 0 56 Q-48 38 -57 -5 L-58 -31 Q-39 -53 0 -59',
        'M0 -46 Q36 -43 47 -27 L46 -4 M1 43 Q-38 28 -46 -4 L-47 -27'];
      trace.rings.push({rx:63,ry:19,y:43,opacity:.55});
      trace.flashes = [shard(0,-62,0,-1,3,13), shard(-57,-10,0,-1,2.4,11), shard(57,-10,0,-1,2.4,11)];
      trace.opacity *= motion ? ease(phase * 5) : .95;
    }
  }
  return trace;
}
