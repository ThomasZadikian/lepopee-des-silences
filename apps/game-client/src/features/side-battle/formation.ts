import { himlitDuelPosition } from './himlitDuel';
import type { Battle, Fighter } from './battle';
import type { SpellFootprintShape } from './spellFootprint';
import { combatRanks, rankDistance, type CombatRank } from './ranks';
import { actionPose, keepsMotionPose, motionForCue, type InterposePlacement } from './poses';
import { battleFigureMetrics } from './battleArtRegistry';
import { enemyLevelScale, fighterVisualHeight } from './fighterVisualScale';
import { allyFloorSpan, sentinelFloorCrack, sentinelFloorHeight } from './sentinelFloorPaths';

function cameraGeometry(height: number, distanceZ: number) {
  const aim = 1.2;
  const distance = Math.hypot(height - aim, distanceZ);
  return { height, distanceZ, aim, distance, sin: (height - aim) / distance, cos: distanceZ / distance };
}

export const battleCamera = cameraGeometry(16, 25);
const wideBattleCamera = cameraGeometry(19.5, 27);
const normalEnemyDepth = 3.6;
const maxEnemyDepth = 7.3;
const isBoss = (fighter: Fighter) => fighter.side === 'enemy' && fighter.isBoss === true;


function hasEnlargedEnemy(fighters: readonly Fighter[]) {
  return fighters.some(fighter => isBoss(fighter) || enemyLevelScale(fighter) > 1);
}

function hasWideEnemyFormation(fighters: readonly Fighter[]) {
  const enemySlots = new Set(fighters.filter(fighter => fighter.side === 'enemy')
    .map((fighter, index) => fighter.slot ?? index));
  return enemySlots.size >= 3 && hasEnlargedEnemy(fighters);
}

function enemyVisualSlot(slot: number, bossSlot: number) {
  // Reserve the central depth slot for the boss without changing the rank or
  // reassigning slots on KO/reinforcement.
  if (bossSlot < 0) return slot;
  return slot === bossSlot ? 2 : slot === 2 ? bossSlot : slot;
}

function bossFormationSlot(enemies: readonly Fighter[]) {
  const bossIndex = enemies.findIndex(isBoss);
  return enemies[bossIndex]?.slot ?? bossIndex;
}

function enemyFormationDepths(fighters: readonly Fighter[]) {
  if (!hasWideEnemyFormation(fighters)) return { near: normalEnemyDepth, far: normalEnemyDepth };
  const enemies = fighters.filter(fighter => fighter.side === 'enemy');
  const bossSlot = bossFormationSlot(enemies);
  let foregroundHeight = 0, middleHeight = 0;
  for (const [index, fighter] of enemies.entries()) {
    const slot = enemyVisualSlot(fighter.slot ?? index, bossSlot);
    if (slot !== 1 && slot !== 2) continue;
    const height = fighterVisualHeight(fighter);
    if (slot === 1) foregroundHeight = Math.max(foregroundHeight, height);
    else middleHeight = Math.max(middleHeight, height);
  }
  const gap = (height: number) => Math.min(maxEnemyDepth, 4.25 + 2.15 * Math.max(0, height - 2.42));
  // Each pair needs room for the member in front of it. A tall central boss
  // pushes its rear escort back, not the small foreground escort down-screen.
  return { near: gap(foregroundHeight), far: gap(middleHeight) };
}

export function battleCameraFor(fighters: readonly Fighter[]) {
  return hasWideEnemyFormation(fighters) ? wideBattleCamera : battleCamera;
}

export type BattleAnchors = Record<string, { x: number; y: number; feet: number; groundX: number; width?: number; fxScale?: number }>;

type Side = Fighter['side'];
const rankX = (side: Side, rank: CombatRank) => (side === 'ally' ? -1 : 1) * (3.15 + rankDistance(rank) * 2.95);
export const allyFloorRankCenters = { front: rankX('ally', 'front'), middle: rankX('ally', 'middle'), back: rankX('ally', 'back') };

export function fighterPosition(fighters: readonly Fighter[], fighter: Fighter) {
  const team = fighters.filter(other => other.side === fighter.side);
  const index = fighter.slot ?? team.findIndex(other => other.id === fighter.id);
  const x = rankX(fighter.side, fighter.rank);
  let z = 4.65 - index * 3.1;
  if (fighter.side === 'enemy') {
    const slot = enemyVisualSlot(index, bossFormationSlot(team));
    const { near, far } = enemyFormationDepths(fighters);
    z = slot === 0 ? -far : slot === 1 ? near : 0;
  }
  const { head, width } = battleFigureMetrics(fighter.figure, fighter.side);
  return { x, z, scale: fighterVisualHeight(fighter) / head, head, width };
}

function verticalFraming(aspect: number, fighters: readonly Fighter[], camera: typeof battleCamera) {
  const baseline = Math.max(5.65, 12.45 / aspect);
  if (!hasEnlargedEnemy(fighters)) return baseline;

  // Fit the outer edges of every enlarged silhouette at the furthest rank it
  // may occupy. This keeps the camera stable when a unit moves or falls K.O.
  const { distance, aim, sin, cos } = camera;
  let fit = baseline;
  for (const fighter of fighters) {
    if (fighter.side !== 'enemy') continue;
    const { z, scale, head, width } = fighterPosition(fighters, fighter);
    const outerEdge = rankX('enemy', 'back') + width * scale / 2;
    const depth = distance - (head * scale - aim) * sin - z * cos;
    fit = Math.max(fit, distance * outerEdge / (depth * aspect * .92));
  }
  return fit;
}

export function fieldOfView(aspect: number, fighters: readonly Fighter[] = []) {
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

export function projectRankLanes(aspect: number, fighters: readonly Fighter[] = []) {
  const project = projection(aspect, fighters);
  const floor = (x: number, z: number) => { const { x: sx, y } = project(x, .05, z); return { x: sx, y }; };
  const depth = enemyFormationDepths(fighters);
  return (['ally', 'enemy'] as const).flatMap(side => combatRanks.map(rank => {
    const x = rankX(side, rank);
    // Keep both ends next to their actual foreground/background slots.
    const near = side === 'ally' ? allyFloorSpan.near : Math.max(5.85, depth.near + .75);
    const far = side === 'ally' ? allyFloorSpan.far : -Math.max(5.3, depth.far + .65);
    const pendingPath = side === 'ally' ? sentinelFloorCrack.map(points => points.map((point, index) => {
      const p = project(point.x + x, sentinelFloorHeight, point.z);
      return `${index === 0 ? 'M' : 'L'}${p.x.toFixed(3)} ${p.y.toFixed(3)}`;
    }).join('')).join('') : undefined;
    return { side, rank, near: floor(x, near), far: floor(x, far), pendingPath };
  }));
}

type Offset = { x: number; z: number; lift?: number };
export type StageOffsets = Readonly<Record<string, Offset>>;

export function projectFormation(fighters: readonly Fighter[], aspect: number, offsets: StageOffsets = {}, now?: number): BattleAnchors {
  const project = projection(aspect, fighters);
  const referenceDepth = project(0, .05, 0).depth;
  return Object.fromEntries(fighters.map(fighter => {
    const world = fighterPosition(fighters, fighter);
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
export function projectSpellGroundWave(fighters: readonly Fighter[], aspect: number, casterId: string) {
  const caster = fighters.find(fighter => fighter.id === casterId);
  if (!caster) return undefined;
  const { x, z } = fighterPosition(fighters, caster);
  const project = projection(aspect, fighters);
  const radius = Math.max(14, ...fighters.map(fighter => {
    const target = fighterPosition(fighters, fighter);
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
  shape: SpellFootprintShape, radius: number) {
  const anchor = fighters.find(fighter => fighter.id === anchorId);
  if (!anchor) return undefined;
  const { x, z } = fighterPosition(fighters, anchor);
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
export function counterGuardOffset(fighters: readonly Fighter[], placement?: InterposePlacement) {
  if (!placement || placement.factor <= 0) return undefined;
  const protector = fighters.find(fighter => fighter.id === placement.protectorId);
  const target = fighters.find(fighter => fighter.id === placement.protectedId);
  if (!protector || !target || protector.id === target.id || protector.side !== 'ally' || target.side !== 'ally') return undefined;
  const origin = fighterPosition(fighters, protector);
  const covered = fighterPosition(fighters, placement.protectedRank ? { ...target, rank: placement.protectedRank } : target);
  return { id: protector.id, x: (covered.x + .68 - origin.x) * placement.factor,
    z: (covered.z + .28 - origin.z) * placement.factor };
}

/** Shared floor-space choreography sampled for non-WebGL silhouettes. */
export function projectActionFrame(fighters: readonly Fighter[], aspect: number,
  cue: Battle['last'], progress: number, placement?: InterposePlacement, now?: number) {
  const subject = counterGuardOffset(fighters, placement);
  const offsets: Record<string, Offset> = {};
  if (subject) offsets[subject.id] = { x: subject.x, z: subject.z };
  const attacker = fighters.find(fighter => fighter.id === cue?.actor);
  const target = fighters.find(fighter => fighter.id === cue?.target);
  const active = cue && attacker && target && (progress < 1 || keepsMotionPose(cue));
  let pose: ReturnType<typeof combatMotion> | undefined;
  if (active && attacker && target) {
    const original = fighterPosition(fighters, attacker);
    const destination = fighterPosition(fighters, target);
    const a = offsets[attacker.id], b = offsets[target.id];
    pose = combatMotion(cue,
      { x: original.x + (a?.x ?? 0), z: original.z + (a?.z ?? 0) },
      { x: destination.x + (b?.x ?? 0), z: destination.z + (b?.z ?? 0) }, progress);
    const previous = (cue.motion === 'back-jump' || cue.watcherPull) && cue.previousRank
      ? fighterPosition(fighters, { ...attacker, rank: cue.previousRank }) : undefined;
    const traveling = 1 - progress * progress * (3 - 2 * progress);
    const shiftX = previous ? (previous.x - original.x) * traveling : 0;
    const shiftZ = cue.watcherPull && previous ? (previous.z - original.z) * traveling : 0;
    offsets[attacker.id] = { x: shiftX + pose.x + (a?.x ?? 0), z: shiftZ + pose.z + (a?.z ?? 0), lift: pose.lift };
    if (attacker.id !== target.id)
      offsets[target.id] = { x: pose.recoil + (b?.x ?? 0), z: b?.z ?? 0 };
  }
  return { points: projectFormation(fighters, aspect, offsets, now), pose };
}
