import { himlitDuelPosition } from './himlitDuel';
import type { Battle, Fighter } from './battle';
import type { SpellFootprintShape } from './spellFootprint';
import { combatRanks, rankDistance, type CombatRank } from './ranks';
import { actionPose, keepsMotionPose, motionForCue, type InterposePlacement } from './poses';
import { battleFigureMetrics } from './battleArtRegistry';
import { fighterIllustration } from './illustratedCombat';
import { fighterVisualHeight } from './fighterVisualScale';
import { openRankAxis, rankDepth, referenceAspect, referenceFeet, type ReferencePoint } from './rankBoard';
import { allyFloorSpan, sentinelFloorCrack, sentinelFloorHeight } from './sentinelFloorPaths';

function cameraGeometry(height: number, distanceZ: number) {
  const aim = 1.2;
  const distance = Math.hypot(height - aim, distanceZ);
  return { height, distanceZ, aim, distance, sin: (height - aim) / distance, cos: distanceZ / distance };
}

export const battleCamera = cameraGeometry(16, 25);
const wideBattleCamera = cameraGeometry(19.5, 27);
const isBoss = (fighter: Fighter) => fighter.side === 'enemy' && fighter.isBoss === true;

export function battleCameraFor(fighters: readonly Fighter[]) {
  // Retain the boss camera throughout the encounter, even when an escort falls.
  return new Set(fighters.filter(f => f.side === 'enemy').map(f => f.slot ?? f.id)).size >= 3 && fighters.some(isBoss)
    ? wideBattleCamera : battleCamera;
}

// A shared stage zoom makes pixel silhouettes legible without tying height to rarity or level.
export const tacticalFigureMagnification = 1.5;

export type BattleAnchors = Record<string, { x: number; y: number; feet: number; groundX: number; width?: number; fxScale?: number }>;

type Side = Fighter['side'];
const rankX = (side: Side, rank: CombatRank) => (side === 'ally' ? -1 : 1) * (3.72 + rankDistance(rank) * 2.83);
export const allyFloorRankCenters = { front: rankX('ally', 'front'), middle: rankX('ally', 'middle'), back: rankX('ally', 'back') };

// Back-project the approved 1600 × 900 composition onto the floor using a
// fixed reference camera so aspect changes do not alter world coordinates.
function groundAtReference(point: ReferencePoint) {
  const { distance, aim, sin, cos } = battleCamera;
  const vertical = Math.max(5.65, 12.45 / referenceAspect) / distance;
  const slope = (point.y / 450 - 1) * vertical;
  const dy = .05 - aim;
  const z = (slope * (distance - dy * sin) + dy * cos) / (sin + slope * cos);
  const depth = distance - dy * sin - z * cos;
  const x = (point.x / 800 - 1) * depth * vertical * referenceAspect;
  // Keep the open setup on the existing Hall floors, including the entrance run-up.
  const projectedX = Math.min(Math.abs(x), 6) + Math.max(0, Math.abs(x) - 6) * .70;
  const edge = 8.5;
  const apron = .65;
  const onFloor = projectedX > edge ? edge - apron * Math.expm1(-(projectedX - edge) / apron) : projectedX;
  return { x: Math.sign(x) * onFloor, z };
}

function fighterDimensions(fighter: Fighter, illustrated: boolean) {
  const metrics = battleFigureMetrics(fighter.figure, fighter.side);
  const art = illustrated ? fighterIllustration(fighter) : undefined;
  const { head } = metrics;
  return { scale: tacticalFigureMagnification * fighterVisualHeight(fighter, illustrated) / head,
    head, width: art ? head * art.aspect : metrics.width };
}

export function fighterPosition(fighters: readonly Fighter[], fighter: Fighter, illustrated = false) {
  return { ...groundAtReference(referenceFeet(fighters, fighter)), ...fighterDimensions(fighter, illustrated) };
}

const framingSeatY = rankDepth(618);
const framingDepth = groundAtReference({ x: 800, y: 635 }).z;
const framingEdges = {
  ally: Math.abs(groundAtReference({ x: openRankAxis('back', framingSeatY, 'ally') - 83, y: framingSeatY }).x),
  enemy: groundAtReference({ x: openRankAxis('back', framingSeatY, 'enemy') + 93, y: framingSeatY }).x,
};

function verticalFraming(aspect: number, fighters: readonly Fighter[], camera: typeof battleCamera) {
  const baseline = Math.max(5.65, 12.45 / aspect);

  // Fit the widest possible rear seat, keeping the view stable across rank changes and K.O.
  const { distance, aim, sin, cos } = camera;
  let fit = baseline;
  for (const fighter of fighters) {
    const base = fighterDimensions(fighter, false), art = fighterDimensions(fighter, true);
    // Fitting the larger visual up front keeps feet pinned when the renderer/art changes.
    const outerEdge = framingEdges[fighter.side] + Math.max(base.width * base.scale, art.width * art.scale) / 2;
    const figureHeight = Math.max(base.head * base.scale, art.head * art.scale);
    const depth = distance - (figureHeight - aim) * sin - framingDepth * cos;
    fit = Math.max(fit, distance * outerEdge / (depth * aspect * .92));
  }
  return fit;
}

export function fieldOfView(aspect: number, fighters: readonly Fighter[] = [], _illustrated = false) {
  const camera = battleCameraFor(fighters);
  return (2 * Math.atan(verticalFraming(aspect, fighters, camera) / camera.distance)) * 180 / Math.PI;
}

function projection(aspect: number, fighters: readonly Fighter[]) {
  const camera = battleCameraFor(fighters);
  const { sin, cos, aim, distance } = camera;
  const vertical = verticalFraming(aspect, fighters, camera) / distance;
  return (x: number, y: number, z: number) => {
    const dy = y - aim;
    const depth = distance - dy * sin - z * cos;
    return { x: 50 + 50 * x / (depth * vertical * aspect), y: 50 - 50 * (dy * cos - z * sin) / (depth * vertical), depth };
  };
}

export function projectRankLanes(aspect: number, fighters: readonly Fighter[] = [], _illustrated = false) {
  const project = projection(aspect, fighters);
  const floor = (x: number, z: number) => { const { x: sx, y } = project(x, .05, z); return { x: sx, y }; };
  return (['ally', 'enemy'] as const).flatMap(side => combatRanks.map(rank => {
    const x = rankX(side, rank);
    // Keep both ends next to their actual foreground/background slots.
    const near = side === 'ally' ? allyFloorSpan.near : 5.85;
    const far = side === 'ally' ? allyFloorSpan.far : -5.3;
    const pendingPath = side === 'ally' ? sentinelFloorCrack.map(points => points.map((point, index) => {
      const p = project(point.x + x, sentinelFloorHeight, point.z);
      return `${index === 0 ? 'M' : 'L'}${p.x.toFixed(3)} ${p.y.toFixed(3)}`;
    }).join('')).join('') : undefined;
    return { side, rank, near: floor(x, near), far: floor(x, far), pendingPath };
  }));
}

export function referenceRankZones() {
  return (['ally', 'enemy'] as const).flatMap(side =>
    (side === 'ally' ? [...combatRanks].reverse() : combatRanks).map(rank => ({
      side, rank,
      corners: ([[378, -90], [378, 90], [630, 100], [630, -100]] as const).map(([referenceY, shift]) =>
        ({ x: openRankAxis(rank, rankDepth(referenceY), side) + shift, y: rankDepth(referenceY) })),
      label: { x: openRankAxis(rank, rankDepth(660), side), y: rankDepth(660) },
      diamond: { x: openRankAxis(rank, rankDepth(630), side), y: rankDepth(630) },
    })));
}

export function projectRankZones(aspect: number, fighters: readonly Fighter[], _illustrated = false) {
  const project = projection(aspect, fighters);
  const screen = (point: ReferencePoint) => {
    const { x, z } = groundAtReference(point);
    const { x: sx, y } = project(x, .05, z);
    return { x: sx, y };
  };
  return referenceRankZones().map(zone => ({
    ...zone, corners: zone.corners.map(screen), label: screen(zone.label), diamond: screen(zone.diamond),
  }));
}

export function worldRankZones() {
  return referenceRankZones().map(zone => ({ side: zone.side, rank: zone.rank, corners: zone.corners.map(groundAtReference) }));
}
export type BattleRankZone = ReturnType<typeof projectRankZones>[number];

type Offset = { x: number; z: number; lift?: number };
export type StageOffsets = Readonly<Record<string, Offset>>;

export function projectFormation(fighters: readonly Fighter[], aspect: number, offsets: StageOffsets = {}, now?: number, illustrated = false): BattleAnchors {
  const project = projection(aspect, fighters);
  const referenceDepth = project(0, .05, 0).depth;
  return Object.fromEntries(fighters.map(fighter => {
    const world = fighterPosition(fighters, fighter, illustrated);
    const offset = offsets[fighter.id];
    const staged = himlitDuelPosition(fighter, world.x, world.z, now);
    const x = staged.x + (offset?.x ?? 0), z = staged.z + (offset?.z ?? 0);
    const { scale, head, width } = world;
    const lift = staged.lift + (offset?.lift ?? 0);
    const top = project(x, head * scale + lift, z);
    const feet = project(x, .05 + lift, z);
    const centerY = (head * scale + .05) / 2 + lift;
    const center = project(x, centerY, z);
    const right = project(x + width * scale / 2, centerY, z);
    return [fighter.id, { x: center.x, y: top.y, feet: feet.y, groundX: feet.x, width: 2 * (right.x - center.x),
      fxScale: Math.min(1.34, Math.max(.72, referenceDepth / feet.depth)) }];
  }));
}

const waveSegments = 24;
const waveSamples = 10;
const pointText = ({ x, y }: { x: number; y: number }) => `${(x * 10).toFixed(2)} ${(y * 6).toFixed(2)}`;
const tracePath = (points: { x: number; y: number }[]) => `M${points.map(pointText).join('L')}`;

/** Sample a front and rear crest on the same ground plane as the formation.
 * Paths share their topology, so SVG can interpolate them without a JS render loop. */
export function projectSpellGroundWave(fighters: readonly Fighter[], aspect: number, casterId: string, illustrated = false) {
  const caster = fighters.find(fighter => fighter.id === casterId);
  if (!caster) return undefined;
  const { x, z } = fighterPosition(fighters, caster, illustrated);
  const project = projection(aspect, fighters);
  const radius = Math.max(14, ...fighters.map(fighter => {
    const target = fighterPosition(fighters, fighter, illustrated);
    return Math.hypot(target.x - x, (target.z - z) / .86) + 1.8;
  }));
  function arc(radius: number, height: number, near: boolean) {
    return Array.from({ length: waveSegments + 1 }, (_, index) => {
      const t = (index / waveSegments + (near ? 0 : 1)) * Math.PI;
      return project(x + Math.cos(t) * radius, height, z + Math.sin(t) * radius * .86);
    });
  }
  const centerDepth = project(0, .05, 0).depth;
  function motes(size: number) {
    return Array.from({ length: 8 }, (_, index) => {
      const t = (index + (index % 2 ? .18 : .46)) * Math.PI / 4;
      const p = project(x + Math.cos(t) * size, .37 + .15 * (index % 3), z + Math.sin(t) * size * .86);
      const sparkle = Math.min(7, 3.2 * centerDepth / p.depth);
      const u = p.x * 10, v = p.y * 6;
      return `M${u.toFixed(2)} ${(v - sparkle).toFixed(2)}l${(sparkle * .8).toFixed(2)} ${sparkle.toFixed(2)}l${(-sparkle * .8).toFixed(2)} ${sparkle.toFixed(2)}l${(-sparkle * .8).toFixed(2)} ${(-sparkle).toFixed(2)}Z`;
    }).join('');
  }
  function frame(size: number) {
    const back = arc(size, .14, false);
    const floor = arc(size, .07, true);
    const crest = arc(size, .47, true);
    return {
      rear: tracePath(back),
      curl: tracePath([...crest, ...floor.slice().reverse()]) + 'Z',
      reflection: tracePath(arc(Math.max(.12, size - .65), .055, true)),
      motes: motes(size),
    };
  }
  return {
    origin: [true, false].map(near => tracePath(arc(1.08, .045, near))).join(''),
    still: frame(4.3),
    frames: Array.from({ length: waveSamples }, (_, index) => frame(.42 + (radius - .42) * index / (waveSamples - 1))),
  };
}
export type BattleGroundWave = NonNullable<ReturnType<typeof projectSpellGroundWave>>;

const fullTurn = Math.PI * 2;
const shapeSides: Record<SpellFootprintShape, number> = { broken: 24, hex: 6, petals: 28, reticle: 4, diamond: 4 };

/** A compact family-specific mark in world space, using the same camera as the wave and fighters. */
export function projectSpellFootprint(fighters: readonly Fighter[], aspect: number, anchorId: string,
  shape: SpellFootprintShape, radius: number, illustrated = false) {
  const anchor = fighters.find(fighter => fighter.id === anchorId);
  if (!anchor) return undefined;
  const { x, z } = fighterPosition(fighters, anchor, illustrated);
  const project = projection(aspect, fighters);
  const sides = shapeSides[shape];
  const phase = shape === 'reticle' ? Math.PI / 4 : 0;
  const at = (turn: number, distance: number, y = .065) => {
    const t = turn * fullTurn + phase;
    const r = shape === 'petals' ? distance * (.87 + .13 * Math.cos(t * 5)) : distance;
    return project(x + Math.cos(t) * r, y, z + Math.sin(t) * r);
  };
  const border = Array.from({ length: sides }, (_, index) => at(index / sides, radius));
  const secondary = shape === 'reticle' ? border.map((p, index) => {
    const next = border[(index + 1) % sides]!;
    return tracePath([p, { x: .69 * p.x + .31 * next.x, y: .69 * p.y + .31 * next.y }]);
  }).join('') : tracePath(Array.from({ length: sides }, (_, index) => at(index / sides, radius * .77))) + 'Z';
  const flecks = Array.from({ length: 6 }, (_, index) => at(index / 6 + .04, radius * (1.07 + (index % 2) * .13),
    .15 + (index % 3) * .09)).map(pointText);
  return { border: tracePath(border) + 'Z', secondary, flecks };
}
export type BattleSpellFootprint = NonNullable<ReturnType<typeof projectSpellFootprint>>;

export function combatMotion(action: Battle['last'], actor: { x: number; z: number }, target: { x: number; z: number }, progress: number) {
  if (action?.watcherPull) return { ...actionPose('pass', progress), x: 0, z: 0,
    tilt: Math.sin(Math.PI * progress) * .17, recoil: 0 };
  const motion = motionForCue(action);
  const pose = actionPose(action?.reading ? 'cover' : action?.action ?? 'pass', progress, motion, action?.riposteChain ?? action?.flurryChain);
  if (action?.reading) return { ...pose, x: 0, z: 0, lift: 0, tilt: 0, recoil: 0 };
  const dx = target.x - actor.x, dz = target.z - actor.z;
  if (action?.basicSignature) {
    // Keep both casters in their rank. The apparition or the crystal covers the distance.
    const mina = action.basicSignature === 'mina';
    const wind = Math.sin(Math.PI * Math.min(1, progress / .45));
    const step = Math.sin(Math.PI * Math.max(0, Math.min(1, (progress - .29) / .64)));
    const sign = Math.sign(dx);
    return { ...pose, x: sign * (step * (mina ? .18 : .28) - .11 * wind), z: -.04 * step,
      tilt: sign * (.09 * wind - .13 * step), lift: (mina ? .16 : .055) * step - .038 * wind,
      rotation: sign * (.12 * wind - .15 * step), recoil: sign * pose.contact * .24 };
  }
  if (action?.lanternStrike) {
    // Load the back foot, step into a short rising stroke, settle on the heel.
    // The light carries the reach, so the step never scales with the rank gap.
    const ease = (n: number) => .5 - .5 * Math.cos(Math.PI * Math.min(1, Math.max(0, n)));
    const load = ease(progress / .24) * (1 - ease((progress - .24) / .22));
    const sweep = ease((progress - .27) / .27) * (1 - ease((progress - .59) / .41));
    const lift = Math.sin(Math.PI * Math.min(1, Math.max(0, (progress - .28) / .36)));
    const sign = Math.sign(dx);
    return { ...pose, x: sign * (.43 * sweep - .13 * load), z: -.10 * lift,
      lift: .115 * lift - .032 * load, tilt: sign * (.10 * load - .14 * sweep),
      rotation: sign * (.16 * load - .23 * sweep), recoil: sign * pose.contact * .24 };
  }
  if (action?.tomeAction) {
    // The effect is animated on the book, not by moving its pedestal.
    return { ...actionPose('pass', progress), x: 0, z: 0, tilt: 0, recoil: Math.sign(dx) * pose.contact * .24 };
  }
  if (action?.standProud) {
    // The projected figure makes the strike, not the source unit. Only the
    // target can take the usual contact recoil from this decorative action.
    const recoil = Math.sign(dx) * pose.contact * .24;
    return { ...actionPose('pass', progress), x: 0, z: 0, tilt: 0, recoil };
  }
  const distance = Math.max(1, Math.hypot(dx, dz));
  const reach = motion === 'leap' || motion?.startsWith('spin') ? Math.max(0, 1 - 1.15 / distance) : Math.min(.38, 1.9 / distance);
  return { x: dx * reach * pose.drive, z: dz * reach * pose.drive,
    tilt: -Math.sign(dx) * pose.lean, recoil: Math.sign(dx) * pose.contact * .24,
    ...pose };
}

/** The Porteur takes the near edge of his ally's space, leaving both silhouettes visible. */
export function counterGuardOffset(fighters: readonly Fighter[], placement?: InterposePlacement, illustrated = false) {
  if (!placement || placement.factor <= 0) return undefined;
  const protector = fighters.find(fighter => fighter.id === placement.protectorId);
  const target = fighters.find(fighter => fighter.id === placement.protectedId);
  if (!protector || !target || protector.id === target.id || protector.side !== 'ally' || target.side !== 'ally') return undefined;
  const origin = fighterPosition(fighters, protector, illustrated);
  const covered = fighterPosition(fighters, placement.protectedRank ? { ...target, rank: placement.protectedRank } : target, illustrated);
  return { id: protector.id, x: (covered.x + .68 - origin.x) * placement.factor,
    z: (covered.z + .28 - origin.z) * placement.factor };
}

/** Shared floor-space choreography sampled for non-WebGL silhouettes. */
export function projectActionFrame(fighters: readonly Fighter[], aspect: number,
  cue: Battle['last'], progress: number, placement?: InterposePlacement, now?: number, formation: StageOffsets = {}, illustrated = false) {
  const subject = counterGuardOffset(fighters, placement, illustrated);
  const offsets: Record<string, Offset> = { ...formation };
  if (subject) offsets[subject.id] = { x: subject.x + (formation[subject.id]?.x ?? 0), z: subject.z + (formation[subject.id]?.z ?? 0) };
  const attacker = fighters.find(fighter => fighter.id === cue?.actor);
  const target = fighters.find(fighter => fighter.id === cue?.target);
  const active = cue && attacker && target && (progress < 1 || keepsMotionPose(cue));
  let pose: ReturnType<typeof combatMotion> | undefined;
  if (active && attacker && target) {
    const original = fighterPosition(fighters, attacker, illustrated);
    const destination = fighterPosition(fighters, target, illustrated);
    const a = offsets[attacker.id], b = offsets[target.id];
    pose = combatMotion(cue,
      { x: original.x + (a?.x ?? 0), z: original.z + (a?.z ?? 0) },
      { x: destination.x + (b?.x ?? 0), z: destination.z + (b?.z ?? 0) }, progress);
    offsets[attacker.id] = { x: pose.x + (a?.x ?? 0), z: pose.z + (a?.z ?? 0), lift: pose.lift };
    if (attacker.id !== target.id)
      offsets[target.id] = { x: pose.recoil + (b?.x ?? 0), z: b?.z ?? 0 };
  }
  return { points: projectFormation(fighters, aspect, offsets, now, illustrated), pose };
}
