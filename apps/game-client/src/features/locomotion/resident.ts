import { createGait } from './gait';
import { drawLegs } from './hero';

export function createResident(canvas: HTMLCanvasElement, walk: HTMLImageElement, gestures: HTMLImageElement, role = -1, silas = false) {
  const gait = createGait(4);
  const g = canvas.getContext('2d')!;
  return (dt: number, distance: number, row: number, flip: boolean, motion: boolean) => {
    if (!walk.naturalWidth || !gestures.naturalWidth)
      return false;
    const rear = row >= 3, side = row === 2, diagonal = row === 1 || row === 4;
    const lateral = side ? 1 : diagonal ? .71 : 0;
    const depth = side ? 0 : (rear ? -1 : 1) * (diagonal ? .71 : 1);
    const patrol = role >= 0;
    const front = row === 0 || (patrol && row === 1);
    const sheet = front ? gestures : walk;
    const line = silas ? 0 : patrol ? role : [0, 1, 0, 3, 2][row]!;
    const column = silas ? (side ? 1 : rear ? 3 : 0) : patrol && front ? (row === 0 ? 0 : 3) : 1;
    const w = sheet.naturalWidth / 4, h = sheet.naturalHeight / (silas ? 1 : 4);
    const m = gait.advance(dt, distance, motion);
    const scale = canvas.width / 128;
    g.resetTransform();
    g.clearRect(0, 0, canvas.width, canvas.height);
    g.setTransform(flip ? -scale : scale, 0, 0, scale, flip ? canvas.width : 0, 0);
    const phase = 2 * Math.PI * m.pace;
    const rise = m.weight * (.85 * Math.cos(2 * phase - .38) - .35) + .28 * Math.sin(m.breath * 2.35);
    const sway = m.weight * Math.sin(phase);
    const base = silas ? 119 : 121;
    drawLegs(g, walk, 4, m, 64, 82, 64 + sway, 82 + rise, lateral, depth, base);
    g.translate(64 + sway, 82 + rise);
    g.rotate(lateral * m.weight * .03);
    g.translate(-64, -82);
    // Silas carries his basket on the far side when leaving camp.
    if ((silas && row === 1) || (patrol && front)) {
      g.translate(128, 0);
      g.scale(-1, 1);
    }
    function band(a: number, b: number, left = 0, right = 128) {
      g.drawImage(sheet, (column + left / 128) * w, (line + a / 128) * h, (right - left) * w / 128, (b - a) * h / 128, left, a, right - left, b - a);
    }
    // Patrol sheets only have profiles. Join the embroidered outer panels
    // along the spine and keep the original crest, bun or feather on one side.
    if (patrol && rear) {
      const axis = diagonal ? 68 : 64;
      const crown = [78, 68, 68, 66][role]!;
      const collar = [39, 39, 39, 42][role]!;
      const seam = [65, 64, 60, 68][role]!;
      const hem = [92, 95, 93, 105][role]!;
      const spread = diagonal ? 1.13 : 1;
      function panel(a: number, b: number, center: number, left: number, scale: number) {
        g.save();
        g.translate(axis, 0);
        g.scale(scale, 1);
        g.translate(-center, 0);
        band(a, b, left, center + .45);
        g.restore();
      }
      if (diagonal)
        band(collar, hem, axis, 128);
      if (role === 1)
        band(60, 90, 82, 105);
      g.save();
      g.translate(axis, collar);
      g.rotate(m.cloth.x * .52);
      g.translate(-axis, -collar);
      panel(collar - 2, hem, seam, 0, spread);
      panel(collar - 2, hem, seam, role === 3 ? 46 : 0, diagonal ? -.55 : -1);
      g.restore();
      g.save();
      g.translate(axis, collar);
      g.rotate(m.hair.x * .47);
      g.translate(-axis, -collar);
      panel(0, collar + 1, crown, 0, spread);
      panel([15, 0, 14, 0][role]!, collar + 1, crown, [63, 0, 49, 47][role]!, diagonal ? -.78 : -1);
      g.restore();
      return true;
    }
    const skirt = role === 3 || walk.src.includes('invitee') || walk.src.includes('serveuse');
    g.save();
    g.translate(64, 72);
    g.rotate(m.cloth.x * .52);
    g.translate(-64, -72);
    band(71, skirt ? 107 : 91);
    g.restore();
    g.save();
    g.translate(64, 44);
    g.rotate(m.arm.x * .44);
    g.translate(-64, -44);
    band(39, 73);
    g.restore();
    g.save();
    g.translate(64, 40);
    g.rotate(m.hair.x * .47);
    g.translate(-64, -40);
    if (silas && diagonal)
      g.translate(3, 0);
    band(0, 41);
    g.restore();
    if (silas) {
      const left = side ? 68 : rear ? 71 : 24;
      g.save();
      g.translate(left + 13, 74);
      g.rotate(m.item.x + m.arm.x * .4);
      g.translate(-left - 13, -74);
      band(72, side ? 100 : 115, left, left + 35);
      g.restore();
    }
    return true;
  };
}
