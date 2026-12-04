import type { Battle, Fighter } from './battle';

export const cameraHeight = 5.3;
export const cameraDistance = 15;
export const cameraAim = 1.64;
const cameraOffset = cameraHeight - cameraAim;
const distance = Math.hypot(cameraOffset, cameraDistance);
const sin = cameraOffset / distance;
const cos = cameraDistance / distance;
export const actionDuration = 350;

export type BattleAnchors = Record<string, { x: number; y: number; feet: number; width?: number }>;

export function fighterPosition(fighters: Fighter[], fighter: Fighter) {
  const index = fighters.filter(other => other.side === fighter.side).findIndex(other => other.id === fighter.id);
  if (fighter.side === 'enemy') return { x: 3.42 + index * .92, z: .30 - index * 1.15, scale: 1.12, head: 3.28, width: 3.95 };
  return {
    x: -1.32 - index * 1.75, z: 1.52 - index * 1.64,
    scale: .72, head: fighter.id === 'pilgrim' ? 2.26 : 2.08, width: fighter.id === 'pilgrim' ? 2.52 : 1.55,
  };
}

export function verticalFraming(aspect: number) {
  return Math.max(3.2, 6.5 / aspect);
}

export function fieldOfView(aspect: number) {
  return (2 * Math.atan(verticalFraming(aspect) / distance)) * 180 / Math.PI;
}

export function projectFormation(fighters: Fighter[], aspect: number): BattleAnchors {
  const vertical = verticalFraming(aspect) / distance;
  function project(x: number, y: number, z: number) {
    const dy = y - cameraAim;
    const depth = distance - dy * sin - z * cos;
    return { x: 50 + 50 * x / (depth * vertical * aspect), y: 50 - 50 * (dy * cos - z * sin) / (depth * vertical) };
  }
  return Object.fromEntries(fighters.map(fighter => {
    const { x, z, scale, head, width } = fighterPosition(fighters, fighter);
    const top = project(x, head * scale, z);
    const feet = project(x, .05, z);
    const centerY = (head * scale + .05) / 2;
    const center = project(x, centerY, z);
    const right = project(x + width * scale / 2, centerY, z);
    return [fighter.id, { x: center.x, y: top.y, feet: feet.y, width: 2 * (right.x - center.x) }];
  }));
}

export function combatMotion(action: Battle['last'], actor: { x: number; z: number }, target: { x: number; z: number }, progress: number) {
  const pulse = (t: number) => t > 0 && t < 1 ? Math.sin(t * Math.PI) : 0;
  const bodyHit = action?.action === 'strike' || action?.action === 'enemy';
  const advance = bodyHit ? pulse(progress) ** 2 : 0;
  const brace = action?.action === 'cover' || action?.action === 'interrupt';
  const impact = bodyHit || action?.action === 'interrupt' ? pulse((progress - .44) / .56) : 0;
  const dx = target.x - actor.x, dz = target.z - actor.z;
  const reach = Math.min(.38, 1.65 / Math.max(1, Math.hypot(dx, dz)));
  return { x: dx * reach * advance, z: dz * reach * advance,
    tilt: -Math.sign(dx) * (.21 * advance + (brace ? .16 * pulse(progress) : 0)),
    recoil: Math.sign(dx) * impact * .20 };
}
