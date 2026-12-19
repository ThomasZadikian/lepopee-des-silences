import { paintedModule } from './paintedFxCatalog';
import type { PaintedBeat, PaintedTrack } from './paintedFxTracks';
import type { BattleAnchors } from './formation';

type Motif = 'echo-jab' | 'index-prism' | 'lantern' | 'bastion' | 'embrace' | 'compass' | 'vigil' | 'expose'
  | 'thread' | 'eclipse' | 'petals' | 'embers' | 'sparks' | 'summon';
export type InkStroke = {
  id: string; motif: Motif; actor: string; target: string;
  color: string; start: number; duration: number;
};

const petals = new Set(['mint', 'lily', 'leaf', 'glass', 'grace', 'teaheal', 'bloom', 'bless', 'mercy']);
const metal = new Set(['blade', 'heavy', 'cut', 'punch', 'brass', 'wood', 'hit', 'claws', 'staff', 'arc', 'finish']);
const seals = new Set(['ward', 'blueguard', 'shield', 'catch', 'node', 'confirm', 'pageglow', 'mirror']);
const dark = new Set(['shadow', 'eye', 'ghost', 'inkhit', 'mist', 'quiet', 'fear', 'weaken']);

/** A single short flourish per revealed contact. No prediction from the target list.
 * Retained atlas tails preserve their own start times during a multi-target action. */
export function palaceInk(beat: PaintedBeat, tracks: readonly PaintedTrack[]): InkStroke[] {
  const { event, pose, start } = beat;
  if (event.kind !== 'Skill' && event.kind !== 'Item') return [];
  const key = event.skillKey;
  const strokes: InkStroke[] = [];
  const lead = pose.timing?.contactMs ?? 518;
  const stroke = (motif: Motif, target: string, color: string, at: number, duration: number) => {
    strokes.push({ id: [beat.id, motif, target, at].join(':'), actor: pose.actor, target, motif, color, start: at, duration });
  };
  if (pose.basicSignature) {
    const motif = pose.basicSignature === 'mina' ? 'echo-jab' : 'index-prism';
    stroke(motif, pose.target, motif === 'echo-jab' ? '#fa77c8' : '#50edff', start, lead + 275);
  }
  if (pose.lanternStrike) stroke('lantern', pose.target, '#ffb34e', start, lead);
  if (key === 'skill.porteur.counter-guard') stroke('bastion', pose.actor, '#ffbd58', start, lead + 490);
  if (key === 'skill.thomas.tactical-alert') stroke('compass', pose.actor, '#65e5ef', start, lead + 230);
  if (key === 'skill.mane.brotherly-love') stroke('embrace', pose.target, '#88efbb', start, lead + 380);
  if (pose.standProud && pose.standProud !== 'gold-guard')
    stroke('summon', pose.target, pose.standProud.startsWith('gold') ? '#ffbe55'
      : pose.standProud === 'heal' ? '#85ffdf' : '#f880df', start, lead + 340);

  const drawn = new Set<string>();
  for (const track of tracks) {
    if (track.phase !== 'impact' || !track.contact || track.loop || !track.id.startsWith(beat.id + ':')) continue;
    const { target, module, start: at } = track;
    const slot = target + ':' + at;
    if (drawn.has(slot)) continue;
    const color = paintedModule(module)?.color ?? '#ffcd88';
    if (key === 'skill.thomas.tactical-alert' && (module === 'ward' || module === 'weaken')) {
      const guard = module === 'ward';
      stroke(guard ? 'vigil' : 'expose', target, guard ? '#ffd07d' : '#87baff', at, 790);
    } else if (key === 'skill.thomas.mutual-link' && module === 'node') {
      stroke('thread', target, '#63e8eb', at + 140, 665);
    } else if (key === 'skill.hall.watcher.inquisition' && (module === 'shadow' || module === 'eye')) {
      stroke('eclipse', target, '#bd93fd', at + 170, 660);
    } else if (pose.lanternStrike && metal.has(module)) {
      stroke('embers', target, '#ffa442', at, 645);
    } else if (petals.has(module)) {
      stroke('petals', target, color, at + 155, 640);
    } else if (metal.has(module) || seals.has(module) || dark.has(module)) {
      const motif = dark.has(module) ? 'eclipse' : seals.has(module) ? 'thread' : 'sparks';
      stroke(motif, target, color, at + 80, 510);
    } else continue;
    drawn.add(slot);
  }
  return strokes;
}

const clamp = (n: number) => Math.min(1, Math.max(0, n));
const smooth = (n: number) => clamp(n) ** 2 * (3 - 2 * clamp(n));
/** Local space is 100 units per projected silhouette. Do not use global viewport scale. */
export function inkFrame(stroke: InkStroke, points: BattleAnchors, width: number, height: number, now: number) {
  const a = points[stroke.actor], b = points[stroke.target];
  const t = (now - stroke.start) / stroke.duration;
  if (!a || !b || !width || !height || t < 0 || t >= 1) return;
  const h = Math.max(24, (b.feet - b.y) * height / 100);
  const x = b.x * width / 100, y = b.feet * height / 100 - h * .49;
  const dir = (Math.abs(b.x - a.x) * width / 100 < .42 * h) ? (b.x < 54 ? -1 : 1) : Math.sign(b.x - a.x);
  const open = smooth(t / .49);
  const rise = 1 - (1 - t) ** 2;
  const alpha = smooth(t / .14) * (1 - smooth((t - .54) / .46));
  const offset = stroke.motif === 'summon' ? -dir * .62 * h : 0;
  const transform = `translate(${x + offset} ${y}) scale(${h / 100})`;
  // A low sweeping lantern path, with a much shorter tapering afterglow.
  const dx = (a.x * width - x * 100) / h;
  const dy = ((a.feet * .55 + a.y * .45) * height - y * 100) / h;
  const ribbon = `M${dx + dir * 29} ${dy - 9} C${dx + dir * 77} ${dy + 32} ${dx * .28} 35 0 -10`;
  return { ...stroke, transform, alpha, t, open, rise, dir, dx, dy, ribbon };
}
