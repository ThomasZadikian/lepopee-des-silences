import archives from '../../assets/palier/archives.webp';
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

// Les figurines de combat viennent du registre illustré. Ces données restent
// la référence de hauteur pour la présentation en combat.
type PalierEnemyVisual = Readonly<{
  height: number;
}>;

const fighterArt = new Map<string, PalierEnemyVisual>([
  ['copiste-aveugle', { height: 1.34 }],
  ['page-inachevee', { height: .94 }],
  ['echo-politesse', { height: 1.86 }],
]);

export function palierEnemyVisual(figure: string) {
  return fighterArt.get(figure);
}
