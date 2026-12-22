import porteur from '../../assets/exploration-walk/walk-porteur.webp';
import mina from '../../assets/exploration-walk/walk-mina.webp';
import satyr from '../../assets/exploration-walk/walk-thomas.webp';
import hizumi from '../../assets/exploration-walk/walk-mane-canon.webp';
import { createGait } from './gait';
import { drawHero } from './hero';
const sheets = [porteur, mina, satyr, hizumi];

export function heroIndex(id: string) {
  return ['porteur', 'mina', 'thomas', 'mane-canon'].indexOf(id === 'mane' ? 'mane-canon' : id);
}
export const bearingRows = [0, 1, 2, 4, 3, 4, 2, 1] as const;
const images = new Map<string, HTMLImageElement>();

export function sourceImage(url: string) {
  let image = images.get(url);
  if (!image) {
    image = new Image();
    image.src = url;
    images.set(url, image);
  }
  return image;
}

export function explorationSheetImages() {
  return sheets.map(sourceImage);
}

export function createActor(canvas: HTMLCanvasElement, id: string, onReady?: () => void, onError?: () => void) {
  const n = heroIndex(id);
  const image = sourceImage(sheets[n]!);
  if (!image.complete) {
    if (onReady)
      image.addEventListener('load', onReady, { once: true });
    if (onError)
      image.addEventListener('error', onError, { once: true });
  }
  else if (!image.naturalWidth)
    onError?.();
  const gait = createGait(n);
  const g = canvas.getContext('2d')!;
  let last = '';
  return function render(dt: number, travel: number, row: number, flip: boolean, motion: boolean) {
    if (!image.naturalWidth)
      return false;
    const key = row + ':' + flip;
    if (!motion && last === key)
      return false;
    last = motion ? '' : key;
    const pose = gait.advance(dt, travel, motion);
    g.setTransform(1, 0, 0, 1, 0, 0);
    g.clearRect(0, 0, canvas.width, canvas.height);
    const scale = canvas.width / 128;
    g.setTransform(flip ? -scale : scale, 0, 0, scale, flip ? canvas.width : 0, 0);
    drawHero(g, image, n, row, pose);
    return true;
  };
}
