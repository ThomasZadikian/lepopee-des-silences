import porteurFace from '../../assets/hero-portraits/porteur-face.webp';
import porteurBust from '../../assets/hero-portraits/porteur-bust.webp';
import porteurFigure from '../../assets/hero-portraits/porteur-figure.webp';
import minaFace from '../../assets/hero-portraits/mina-face.webp';
import minaFigure from '../../assets/hero-portraits/mina-figure.webp';
import thomasFace from '../../assets/hero-portraits/thomas-face.webp';
import thomasFigure from '../../assets/hero-portraits/thomas-figure.webp';

type Portrait = Readonly<{ face: string; figure: string; bust?: string }>;

const portraits = new Map<string, Portrait>([
  ['porteur', { face: porteurFace, bust: porteurBust, figure: porteurFigure }],
  ['mina', { face: minaFace, figure: minaFigure }],
  ['thomas', { face: thomasFace, figure: thomasFigure }],
]);

/** UI illustrations only: never consumed by a stage, rig or map renderer. */
export function heroPortrait(figure: string | null | undefined) {
  return figure ? portraits.get(figure) : undefined;
}
