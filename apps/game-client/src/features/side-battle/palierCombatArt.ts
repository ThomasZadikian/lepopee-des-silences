import archives from '../../assets/palier/archives.webp';
import copisteCarte from '../../assets/palier/sprites/copiste-carte.png';
import copisteCombat from '../../assets/palier/sprites/copiste-combat.png';
import pageCarte from '../../assets/palier/sprites/page-carte.png';
import pageCombat from '../../assets/palier/sprites/page-combat.png';
import echoCarte from '../../assets/palier/sprites/echo-carte.png';
import echoCombat from '../../assets/palier/sprites/echo-combat.png';
import tomeFace from '../../assets/palier/tome/face.png';
import tomeClosed from '../../assets/palier/tome/ferme.png';
import tomeBack from '../../assets/palier/tome/dos.png';
import tomeLeaf from '../../assets/palier/tome/feuillet.png';
import tomeStand from '../../assets/palier/tome/pupitre.png';
import tomeTurning from '../../assets/palier/tome/tourne.png';

export { PALIER_ROOM_KEY } from '../infinite-way/palierRoomKey';
export const TOME_FIGURE = 'tome-ouvert';
export const palierCombatBackdropUrl = archives;
export const palierTomeArt = {
  face: tomeFace, ferme: tomeClosed, dos: tomeBack, feuillet: tomeLeaf, pupitre: tomeStand, tourne: tomeTurning,
} as const;

// Dimensions of the supplied alpha-trimmed cards, before the existing stage zoom.
type PalierEnemyVisual = Readonly<{
  mapUrl: string; combatUrl: string; mapHeight: number; height: number; aspect: number;
  idle: 'breath' | 'flutter' | 'drift';
}>;

const fighterArt = new Map<string, PalierEnemyVisual>([
  ['copiste-aveugle', { mapUrl: copisteCarte, combatUrl: copisteCombat,
    mapHeight: 1.85, height: 1.34, aspect: 437 / 431, idle: 'breath' }],
  ['page-inachevee', { mapUrl: pageCarte, combatUrl: pageCombat,
    mapHeight: 1.25, height: .94, aspect: 276 / 438, idle: 'flutter' }],
  ['echo-politesse', { mapUrl: echoCarte, combatUrl: echoCombat,
    mapHeight: 2.1, height: 1.86, aspect: 382 / 444, idle: 'drift' }],
]);

export function palierEnemyVisual(figure: string) {
  return fighterArt.get(figure);
}
