import archives from '../../assets/palier/archives.webp';
import copisteCarte from '../../assets/palier/sprites/copiste-carte.png';
import pageCarte from '../../assets/palier/sprites/page-carte.png';
import echoCarte from '../../assets/palier/sprites/echo-carte.png';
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

// Carte : les figurines de combat viennent exclusivement du registre illustré.
// La hauteur reste la référence de présentation pour le portrait et le secours.
type PalierEnemyVisual = Readonly<{
  mapUrl: string; mapHeight: number; height: number;
  idle: 'breath' | 'flutter' | 'drift';
}>;

const fighterArt = new Map<string, PalierEnemyVisual>([
  ['copiste-aveugle', { mapUrl: copisteCarte, mapHeight: 1.85, height: 1.34, idle: 'breath' }],
  ['page-inachevee', { mapUrl: pageCarte, mapHeight: 1.25, height: .94, idle: 'flutter' }],
  ['echo-politesse', { mapUrl: echoCarte, mapHeight: 2.1, height: 1.86, idle: 'drift' }],
]);

export function palierEnemyVisual(figure: string) {
  return fighterArt.get(figure);
}
