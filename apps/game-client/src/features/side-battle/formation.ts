import type { Battle, Fighter } from './battle';
import { combatRanks, rankDistance, type CombatRank } from './ranks';
import { actionPose } from './poses';
import { battleFigureMetrics } from './battleArtRegistry';

function cameraGeometry(height: number, distanceZ: number) {
  const aim = 1.2;
  const distance = Math.hypot(height - aim, distanceZ);
  return { height, distanceZ, aim, distance, sin: (height - aim) / distance, cos: distanceZ / distance };
}

export const battleCamera = cameraGeometry(16, 25);
const wideBattleCamera = cameraGeometry(19.5, 27);
const normalEnemyDepth = 3.6;
const wideEnemyDepth = 6.35;
const rareScale = 1.5;
const isRareEnemy = (fighter: Fighter) =>
  fighter.side === 'enemy' && fighter.rarity?.trim().toLowerCase() === 'rare';

function hasWideEnemyFormation(fighters: readonly Fighter[]) {
  // Three enlarged silhouettes on one rank need more separation in screen
  // space. Keep the floor lanes unchanged and widen along their depth only.
  let enemies = 0;
  let hasRare = false;
  for (const fighter of fighters) {
    if (fighter.side !== 'enemy') continue;
    enemies++;
    hasRare ||= isRareEnemy(fighter);
  }
  return enemies >= 3 && hasRare;
}

export function battleCameraFor(fighters: readonly Fighter[]) {
  return hasWideEnemyFormation(fighters) ? wideBattleCamera : battleCamera;
}

export type BattleAnchors = Record<string, { x: number; y: number; feet: number; groundX: number; width?: number }>;

type Side = Fighter['side'];
const rankX = (side: Side, rank: CombatRank) => (side === 'ally' ? -1 : 1) * (3.15 + rankDistance(rank) * 2.95);

export function fighterPosition(fighters: readonly Fighter[], fighter: Fighter) {
  const index = fighter.slot ?? fighters.filter(other => other.side === fighter.side).findIndex(other => other.id === fighter.id);
  // A rank is a real lane on the floor; moving changes lanes, not a relative offset from home.
  const x = rankX(fighter.side, fighter.rank);
  const enemyDepth = fighter.side === 'enemy' && hasWideEnemyFormation(fighters) ? wideEnemyDepth : normalEnemyDepth;
  const z = fighter.side === 'enemy' ? (index === 0 ? -enemyDepth : index === 1 ? enemyDepth : 0) : 4.65 - index * 3.1;
  const { scale, head, width } = battleFigureMetrics(fighter.figure, fighter.side);
  return { x, z, scale: scale * (isRareEnemy(fighter) ? rareScale : 1), head, width };
}

function verticalFraming(aspect: number, fighters: readonly Fighter[], camera: typeof battleCamera) {
  const baseline = Math.max(5.65, 12.45 / aspect);
  if (!fighters.some(isRareEnemy)) return baseline;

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
  const wide = hasWideEnemyFormation(fighters);
  return (['ally', 'enemy'] as const).flatMap(side => combatRanks.map(rank => {
    const x = rankX(side, rank);
    // Keep the lane endpoint next to the deepest foreground silhouette.
    const spacing = wide && side === 'enemy' ? wideEnemyDepth : normalEnemyDepth;
    return { side, rank, near: project(x, .05, Math.max(5.85, spacing + .75)), far: project(x, .05, -Math.max(5.3, spacing + .65)) };
  }));
}

export function projectFormation(fighters: readonly Fighter[], aspect: number): BattleAnchors {
  const project = projection(aspect, fighters);
  return Object.fromEntries(fighters.map(fighter => {
    const { x, z, scale, head, width } = fighterPosition(fighters, fighter);
    const top = project(x, head * scale, z);
    const feet = project(x, .05, z);
    const centerY = (head * scale + .05) / 2;
    const center = project(x, centerY, z);
    const right = project(x + width * scale / 2, centerY, z);
    return [fighter.id, { x: center.x, y: top.y, feet: feet.y, groundX: feet.x, width: 2 * (right.x - center.x) }];
  }));
}

export function combatMotion(action: Battle['last'], actor: { x: number; z: number }, target: { x: number; z: number }, progress: number) {
  const pose = actionPose(action?.action ?? 'pass', progress);
  const dx = target.x - actor.x, dz = target.z - actor.z;
  const reach = Math.min(.38, 1.6 / Math.max(1, Math.hypot(dx, dz)));
  return { x: dx * reach * pose.drive, z: dz * reach * pose.drive,
    tilt: -Math.sign(dx) * (.16 * pose.drive + (action?.action === 'cover' ? .09 * pose.swing : 0)), recoil: Math.sign(dx) * pose.contact * .24,
    ...pose };
}
