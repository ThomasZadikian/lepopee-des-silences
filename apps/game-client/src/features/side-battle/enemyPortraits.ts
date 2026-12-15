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

type Portrait = Readonly<{ face: string; figure: string }>;

const portraits = new Map<string, Portrait>([
  ['veilleur-tapis', { face: veilleurFace, figure: veilleurFigure }],
  ['veilleur-lanterne', { face: lanternFace, figure: lanternFigure }],
  ['porteur-plateau', { face: porterFace, figure: porterFigure }],
  ['sentinelle-seuil', { face: sentinelFace, figure: sentinelFigure }],
  ['himlit', { face: himlitFace, figure: himlitFigure }],
  ['majordome', { face: butlerFace, figure: butlerFigure }],
]);

/** Fixed illustrations for UI only; neither rigs nor map renderers use this registry. */
export function enemyPortrait(figure: string | null | undefined) {
  return figure ? portraits.get(figure) : undefined;
}
