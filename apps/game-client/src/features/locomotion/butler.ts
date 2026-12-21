import { createGait } from './gait';
import { drawLegs } from './hero';

// The 64 px map sheet contains a cane on the right in front views, and
// on the left in the back view. Keep it independent of the walking legs.
export function createButler(canvas: HTMLCanvasElement, sheet: HTMLImageElement) {
  const g = canvas.getContext('2d')!;
  const gait = createGait(4);
  return (dt: number, travel: number, row: number, flip: boolean, motion: boolean) => {
    const m = gait.advance(dt, travel, motion);
    const rear = row >= 3;
    const lateral = row === 2 ? 1 : row === 0 || row === 3 ? 0 : .71;
    const sx = (rear ? 0 : row) * 64;
    const sy = rear ? 64 : 0;
    const scale = canvas.width / 128;
    g.resetTransform();
    g.clearRect(0, 0, canvas.width, canvas.height);
    g.setTransform(flip ? -scale : scale, 0, 0, scale, flip ? canvas.width : 0, 0);
    const y = Math.cos(4 * Math.PI * m.pace) * m.weight;
    drawLegs(g, sheet, 4, m, 64, 77, 64, 77 + y, lateral, (rear ? -1 : 1) * (1 - lateral), 119);
    g.translate(row === 4 ? 2 : 0, y);
    const cane = rear ? 16 : 39;
    const pivot = 2 * cane + 5;
    const left = rear ? 23 : 0;
    const right = rear ? 64 : cane;
    g.drawImage(sheet, sx, sy, 64, 31, 0, 0, 128, 62);
    g.drawImage(sheet, sx + left, sy + 31, right - left, 11, left * 2, 62, (right - left) * 2, 22);
    g.save();
    g.translate(64, 84);
    g.rotate(m.cloth.x * .45);
    g.translate(-64, -84);
    const tail = row === 2 ? 20 : 22;
    g.drawImage(sheet, sx + tail, sy + 42, 7, 9, tail * 2, 84, 14, 18);
    if (row === 0 || rear) g.drawImage(sheet, sx + 35, sy + 42, 5, 9, 70, 84, 10, 18);
    g.restore();
    g.translate(pivot, 62);
    g.rotate(m.arm.x + m.item.x);
    g.drawImage(sheet, sx + cane, sy + 31, 7, 30, -5, 0, 14, 60);
  };
}
