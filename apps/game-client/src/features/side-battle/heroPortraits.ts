import { knownAllyFigure } from './battleArtRegistry';
import porteurFace from '../../assets/hero-portraits/porteur-face.webp';
import porteurBust from '../../assets/dialogue-portraits/porteur-neutral.webp';
import porteurFigure from '../../assets/hero-portraits/porteur-figure.webp';
import minaFace from '../../assets/hero-portraits/mina-face.webp';
import minaFigure from '../../assets/hero-portraits/mina-figure.webp';
import thomasFace from '../../assets/hero-portraits/thomas-face.webp';
import thomasFigure from '../../assets/hero-portraits/thomas-figure.webp';
import maneFace from '../../assets/hero-portraits/mane-face.webp';
import maneFigure from '../../assets/hero-portraits/mane-figure.webp';

import eliseFace from '../../assets/hero-portraits/elise-face.webp';
import eliseFigure from '../../assets/hero-portraits/elise-figure.webp';

type Portrait = Readonly<{ face: string; figure: string; bust?: string }>;

const portraits = new Map<string, Portrait>([
  ['porteur', { face: porteurFace, bust: porteurBust, figure: porteurFigure }],
  ['mina', { face: minaFace, figure: minaFigure }],
  ['thomas', { face: thomasFace, figure: thomasFigure }],
  ['mane-canon', { face: maneFace, figure: maneFigure }],
  ['elise-canon', { face: eliseFace, figure: eliseFigure }],
]);

/** UI illustrations only: never consumed by a stage, rig or map renderer. */
export function heroPortrait(figure: string | null | undefined) {
  return figure ? portraits.get(figure) : undefined;
}

/** Static UI lookup by identity, not display name. Unknown speakers stay unillustrated. */
export function heroPortraitForDefinition(definitionKey: string | null | undefined) {
  return heroPortrait(knownAllyFigure(definitionKey));
}
