import type { Battle, Fighter } from './battle';
import { actionPose } from './poses';

export const cameraHeight = 5.3;
export const cameraDistance = 15;
export const cameraAim = 1.64;
const cameraOffset = cameraHeight - cameraAim;
const distance = Math.hypot(cameraOffset, cameraDistance);
const sin = cameraOffset / distance;
const cos = cameraDistance / distance;

export type BattleAnchors = Record<string, { x: number; y: number; feet: number; width?: number }>;

export const enemyFormations = [
  { id: 'original', label: 'Actuel', slots: [{ x: 2.08, z: 1.65 }, { x: 4.25, z: -.40 }, { x: 6.05, z: -2.40 }] },
  { id: 'diagonal', label: 'Diagonale ouverte', slots: [{ x: 1.25, z: 1.35 }, { x: 4.32, z: -1.05 }, { x: 6.36, z: -2.20 }] },
  { id: 'depth', label: 'Deux plans', slots: [{ x: 3.63, z: -3.60 }, { x: 1.30, z: 1.67 }, { x: 5.12, z: .62 }] },
] as const;
export type EnemyFormation = typeof enemyFormations[number]['id'];

export function fighterPosition(fighters: Fighter[], fighter: Fighter, formation: EnemyFormation = 'original') {
  const index = fighters.filter(other => other.side === fighter.side).findIndex(other => other.id === fighter.id);
  if (fighter.side === 'enemy') {
    const slots = (enemyFormations.find(option => option.id === formation) ?? enemyFormations[0]).slots;
    const pos = slots[index] ?? slots[2]!;
    if (fighter.id === 'clay') return { ...pos, scale: .80, head: 1.43, width: 2.20 };
    if (fighter.id === 'mask') return { ...pos, scale: .74, head: 2.17, width: 1.68 };
    return { ...pos, scale: .66, head: 3.24, width: 4.15 };
  }
  return {
    x: -1.05 - index * 1.57, z: 1.68 - index * 1.30,
    scale: .61, head: fighter.id === 'pilgrim' ? 2.26 : fighter.id === 'wayfinder' ? 2.55 : 2.08,
    width: fighter.id === 'pilgrim' ? 2.68 : fighter.id === 'wayfinder' ? 1.68 : 1.55,
  };
}

export function verticalFraming(aspect: number) {
  return Math.max(3.2, 6.5 / aspect);
}

export function fieldOfView(aspect: number) {
  return (2 * Math.atan(verticalFraming(aspect) / distance)) * 180 / Math.PI;
}

export function projectFormation(fighters: Fighter[], aspect: number, formation: EnemyFormation = 'original'): BattleAnchors {
  const vertical = verticalFraming(aspect) / distance;
  function project(x: number, y: number, z: number) {
    const dy = y - cameraAim;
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
