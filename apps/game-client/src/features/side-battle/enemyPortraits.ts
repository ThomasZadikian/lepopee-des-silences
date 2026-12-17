import veilleurFace from '../../assets/enemy-portraits/veilleur-face.webp';
import veilleurFigure from '../../assets/enemy-portraits/veilleur-figure.webp';
import lanternFace from '../../assets/enemy-portraits/veilleur-lanterne-face.webp';
import lanternFigure from '../../assets/enemy-portraits/veilleur-lanterne-figure.webp';
import porterFace from '../../assets/enemy-portraits/porteur-plateau-face.webp';
import porterFigure from '../../assets/enemy-portraits/porteur-plateau-figure.webp';
import sentinelFace from '../../assets/enemy-portraits/sentinelle-face.webp';
import sentinelFigure from '../../assets/enemy-portraits/sentinelle-figure.webp';
import butlerFace from '../../assets/enemy-portraits/majordome-face.webp';
import butlerFigure from '../../assets/enemy-portraits/majordome-figure.webp';

import himlitFace from '../../assets/enemy-portraits/himlit-face.webp';
import himlitFigure from '../../assets/enemy-portraits/himlit-figure.webp';

import copisteFace from '../../assets/palier/portraits/copiste-face.webp';
import copisteFigure from '../../assets/palier/portraits/copiste-figure.webp';
import pageFace from '../../assets/palier/portraits/page-face.webp';
import pageFigure from '../../assets/palier/portraits/page-figure.webp';
import echoFace from '../../assets/palier/portraits/echo-face.webp';
import echoFigure from '../../assets/palier/portraits/echo-figure.webp';
import tomeFace from '../../assets/palier/portraits/tome-face.webp';
import tomeFigure from '../../assets/palier/portraits/tome-figure.webp';

type Portrait = Readonly<{ face: string; figure: string }>;

const portraits = new Map<string, Portrait>([
  ['veilleur-tapis', { face: veilleurFace, figure: veilleurFigure }],
  ['veilleur-lanterne', { face: lanternFace, figure: lanternFigure }],
  ['porteur-plateau', { face: porterFace, figure: porterFigure }],
  ['sentinelle-seuil', { face: sentinelFace, figure: sentinelFigure }],
  ['himlit', { face: himlitFace, figure: himlitFigure }],
  ['copiste-aveugle', { face: copisteFace, figure: copisteFigure }],
  ['page-inachevee', { face: pageFace, figure: pageFigure }],
  ['echo-politesse', { face: echoFace, figure: echoFigure }],
  ['tome-ouvert', { face: tomeFace, figure: tomeFigure }],
  ['majordome', { face: butlerFace, figure: butlerFigure }],
]);

/** Fixed illustrations for UI only; neither rigs nor map renderers use this registry. */
export function enemyPortrait(figure: string | null | undefined) {
  return figure ? portraits.get(figure) : undefined;
}
