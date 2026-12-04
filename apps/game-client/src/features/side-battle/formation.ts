import type { Battle, Fighter } from './battle';
import { combatRanks, rankDistance, type CombatRank } from './ranks';
import { actionPose } from './poses';
import { battleFigureMetrics } from './battleArtRegistry';

const height = 16, distanceZ = 25, aim = 1.2;
const distance = Math.hypot(height - aim, distanceZ);
export const battleCamera = { height, distanceZ, aim, distance, sin: (height - aim) / distance, cos: distanceZ / distance };

export type BattleAnchors = Record<string, { x: number; y: number; feet: number; groundX: number; width?: number }>;

type Side = Fighter['side'];
const rankX = (side: Side, rank: CombatRank) => (side === 'ally' ? -1 : 1) * (3.15 + rankDistance(rank) * 2.95);

export function fighterPosition(fighters: Fighter[], fighter: Fighter) {
  const index = fighter.slot ?? fighters.filter(other => other.side === fighter.side).findIndex(other => other.id === fighter.id);
  // A rank is a real lane on the floor; moving changes lanes, not a relative offset from home.
  const x = rankX(fighter.side, fighter.rank);
  const z = fighter.side === 'enemy' ? ([-3.6, 3.6, 0][index] ?? 0) : 4.65 - index * 3.1;
  return { x, z, ...battleFigureMetrics(fighter.figure, fighter.side) };
}

function verticalFraming(aspect: number) {
  return Math.max(5.65, 12.45 / aspect);
}

export function fieldOfView(aspect: number) {
  return (2 * Math.atan(verticalFraming(aspect) / distance)) * 180 / Math.PI;
}

function projection(aspect: number) {
  const { sin, cos } = battleCamera;
  const vertical = verticalFraming(aspect) / distance;
  return (x: number, y: number, z: number) => {
    const dy = y - aim;
    const depth = distance - dy * sin - z * cos;
    return { x: 50 + 50 * x / (depth * vertical * aspect), y: 50 - 50 * (dy * cos - z * sin) / (depth * vertical) };
  };
}

export function projectRankLanes(aspect: number) {
  const project = projection(aspect);
  return (['ally', 'enemy'] as const).flatMap(side => combatRanks.map(rank => {
    const x = rankX(side, rank);
    return { side, rank, near: project(x, .05, 5.85), far: project(x, .05, -5.3) };
  }));
}

export function projectFormation(fighters: Fighter[], aspect: number): BattleAnchors {
  const project = projection(aspect);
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
