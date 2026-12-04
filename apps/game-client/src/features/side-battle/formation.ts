import { initialRankOf, type Battle, type Fighter } from './battle';
import { rankDistance } from './ranks';
import { actionPose } from './poses';

function cameraGeometry(height: number, distanceZ: number, aim: number, width: number) {
  const offset = height - aim;
  const distance = Math.hypot(offset, distanceZ);
  return { height, distanceZ, aim, width, distance, sin: offset / distance, cos: distanceZ / distance };
}

const comparisonCamera = cameraGeometry(5.3, 15, 1.64, 6.5);
const wideCamera = cameraGeometry(6.0, 17.6, 1.69, 7.65);
export const cameraFor = (formation: EnemyFormation) => formation === 'depth' ? wideCamera : comparisonCamera;

export type BattleAnchors = Record<string, { x: number; y: number; feet: number; width?: number }>;

export const enemyFormations = [
  { id: 'original', label: 'Actuel', slots: [{ x: 2.08, z: 1.65 }, { x: 4.25, z: -.40 }, { x: 6.05, z: -2.40 }] },
  { id: 'diagonal', label: 'Diagonale ouverte', slots: [{ x: 1.25, z: 1.35 }, { x: 4.32, z: -1.05 }, { x: 6.36, z: -2.20 }] },
  { id: 'depth', label: 'Deux plans', slots: [{ x: 4.50, z: -4.95 }, { x: 2.65, z: 1.92 }, { x: 6.38, z: .05 }] },
] as const;
export type EnemyFormation = typeof enemyFormations[number]['id'];
export const defaultEnemyFormation: EnemyFormation = 'depth';

export function fighterPosition(fighters: Fighter[], fighter: Fighter, formation: EnemyFormation = 'original') {
  const index = fighters.filter(other => other.side === fighter.side).findIndex(other => other.id === fighter.id);
  // The chosen visual formation supplies each actor’s home slot. The combat rank
  // displaces that slot without changing permissions when the view changes.
  const shift = rankDistance(initialRankOf(fighter)) - rankDistance(fighter.rank);
  const towards = fighter.side === 'ally' ? 1 : -1;
  const dx = shift * towards * .28, dz = shift * .96;
  if (fighter.side === 'enemy') {
    const slots = (enemyFormations.find(option => option.id === formation) ?? enemyFormations[0]).slots;
    const slot = slots[index] ?? slots[2]!;
    const pos = { x: slot.x + dx, z: slot.z + dz };
    if (fighter.id === 'clay') return { ...pos, scale: .80, head: 1.43, width: 2.20 };
    if (fighter.id === 'mask') return { ...pos, scale: .74, head: 2.17, width: 1.68 };
    return { ...pos, scale: formation === 'depth' ? .92 : .66, head: 3.24, width: 4.15 };
  }
  return {
    x: -1.05 - index * 1.57 - (formation === 'depth' ? .48 : 0) + dx, z: 1.68 - index * 1.30 + dz,
    scale: .61, head: fighter.id === 'pilgrim' ? 2.26 : fighter.id === 'wayfinder' ? 2.55 : 2.08,
    width: fighter.id === 'pilgrim' ? 2.68 : fighter.id === 'wayfinder' ? 1.68 : 1.55,
  };
}

function verticalFraming(aspect: number, width: number) {
  return Math.max(3.2 * (width / comparisonCamera.width), width / aspect);
}

export function fieldOfView(aspect: number, formation: EnemyFormation = 'original') {
  const camera = cameraFor(formation);
  return (2 * Math.atan(verticalFraming(aspect, camera.width) / camera.distance)) * 180 / Math.PI;
}

export function projectFormation(fighters: Fighter[], aspect: number, formation: EnemyFormation = 'original'): BattleAnchors {
  const { aim, width, distance, sin, cos } = cameraFor(formation);
  const vertical = verticalFraming(aspect, width) / distance;
  function project(x: number, y: number, z: number) {
    const dy = y - aim;
    const depth = distance - dy * sin - z * cos;
    return { x: 50 + 50 * x / (depth * vertical * aspect), y: 50 - 50 * (dy * cos - z * sin) / (depth * vertical) };
  }
  return Object.fromEntries(fighters.map(fighter => {
    const { x, z, scale, head, width } = fighterPosition(fighters, fighter, formation);
    const top = project(x, head * scale, z);
    const feet = project(x, .05, z);
    const centerY = (head * scale + .05) / 2;
    const center = project(x, centerY, z);
    const right = project(x + width * scale / 2, centerY, z);
    return [fighter.id, { x: center.x, y: top.y, feet: feet.y, width: 2 * (right.x - center.x) }];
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
