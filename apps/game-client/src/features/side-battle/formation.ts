import type { Battle, Fighter } from './battle';
import { combatRanks, rankDistance, type CombatRank } from './ranks';
import { actionPose, keepsMotionPose, motionForCue, type InterposePlacement } from './poses';
import { battleFigureMetrics } from './battleArtRegistry';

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

function enemyLevelScale(fighter: Fighter) {
  const level = fighter.level ?? 1;
  return fighter.side === 'enemy' && Number.isFinite(level) ? 1 + .1 * Math.max(0, level - 1) : 1;
}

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
    const figure = battleFigureMetrics(fighter.figure, fighter.side);
    const height = figure.scale * figure.head * enemyLevelScale(fighter);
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

export type BattleAnchors = Record<string, { x: number; y: number; feet: number; groundX: number; width?: number }>;

type Side = Fighter['side'];
const rankX = (side: Side, rank: CombatRank) => (side === 'ally' ? -1 : 1) * (3.15 + rankDistance(rank) * 2.95);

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
  const { scale, head, width } = battleFigureMetrics(fighter.figure, fighter.side);
  return { x, z, scale: scale * enemyLevelScale(fighter), head, width };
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
    return { x: 50 + 50 * x / (depth * vertical * aspect), y: 50 - 50 * (dy * cos - z * sin) / (depth * vertical) };
  };
}

export function projectRankLanes(aspect: number, fighters: readonly Fighter[] = []) {
  const project = projection(aspect, fighters);
  const depth = enemyFormationDepths(fighters);
  return (['ally', 'enemy'] as const).flatMap(side => combatRanks.map(rank => {
    const x = rankX(side, rank);
    // Keep both ends next to their actual foreground/background slots.
    const spacing = side === 'enemy' ? depth : { near: normalEnemyDepth, far: normalEnemyDepth };
    return { side, rank, near: project(x, .05, Math.max(5.85, spacing.near + .75)), far: project(x, .05, -Math.max(5.3, spacing.far + .65)) };
  }));
}

type Offset = { x: number; z: number; lift?: number };
export type StageOffsets = Readonly<Record<string, Offset>>;

export function projectFormation(fighters: readonly Fighter[], aspect: number, offsets: StageOffsets = {}): BattleAnchors {
  const project = projection(aspect, fighters);
  return Object.fromEntries(fighters.map(fighter => {
    const world = fighterPosition(fighters, fighter);
    const offset = offsets[fighter.id];
    const x = world.x + (offset?.x ?? 0), z = world.z + (offset?.z ?? 0);
    const { scale, head, width } = world;
    const lift = offset?.lift ?? 0;
    const top = project(x, head * scale + lift, z);
    const feet = project(x, .05 + lift, z);
    const centerY = (head * scale + .05) / 2 + lift;
    const center = project(x, centerY, z);
    const right = project(x + width * scale / 2, centerY, z);
    return [fighter.id, { x: center.x, y: top.y, feet: feet.y, groundX: feet.x, width: 2 * (right.x - center.x) }];
  }));
}

export function combatMotion(action: Battle['last'], actor: { x: number; z: number }, target: { x: number; z: number }, progress: number) {
  const motion = motionForCue(action);
  const pose = actionPose(action?.action ?? 'pass', progress, motion, action?.riposteChain ?? action?.flurryChain);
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
  cue: Battle['last'], progress: number, placement?: InterposePlacement) {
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
    const previous = cue.motion === 'back-jump' && cue.previousRank
      ? fighterPosition(fighters, { ...attacker, rank: cue.previousRank }) : undefined;
    const jump = previous ? (previous.x - original.x) * (1 - progress * progress * (3 - 2 * progress)) : 0;
    offsets[attacker.id] = { x: jump + pose.x + (a?.x ?? 0), z: pose.z + (a?.z ?? 0), lift: pose.lift };
    if (attacker.id !== target.id)
      offsets[target.id] = { x: pose.recoil + (b?.x ?? 0), z: b?.z ?? 0 };
  }
  return { points: projectFormation(fighters, aspect, offsets), pose };
}
