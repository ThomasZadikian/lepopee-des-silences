import { reachByActor, type Gait } from './gait';
type Brush = CanvasRenderingContext2D;
type Joint = [
  number,
  number,
  number[]
];
const feet = [[54, 98, 61, 103, 69, 114], [60, 100, 70, 105, 78, 114], [55, 100, 61, 104, 72, 114], [42, 107, 47, 110, 56, 114]] as const;

export function drawHero(g: Brush, art: HTMLImageElement, n: number, row: number, m: Gait) {
  const { weight, run, pace, breath } = m;
  const x = row === 2 ? [62, 63, 62, 62][n]! : 64, y = [84, 85, 84, 87][n]!;
  const lateral = row === 2 ? 1 : row === 0 || row === 3 ? 0 : .69;
  const depth = row === 2 ? 0 : (row === 0 || row === 1 ? 1 : -1) * (1 - lateral * .5);
  const phase = 2 * Math.PI * pace;
  const force = weight * [1, .93, .91, .85, 1.04][n]!;
  // Lowest point just after contact. Two weight transfers per full stride.
  const load = Math.cos(phase * 2 - .38);
  const shift = .37 * Math.sin(phase * 2 - .18);
  const hipY = y + force * ((.78 + .18 * run) * load - .36);
  const hipX = x + force * shift;
  const tilt = lateral * force * (.026 + .036 * run + .010 * Math.sin(phase - .65) - .007 * Math.sin(2 * phase - .4));
  g.save();
  g.translate(64 - x, 0);
  g.imageSmoothingEnabled = true;
  g.imageSmoothingQuality = "low";
  drawLegs(g, art, n, m, x, y, hipX, hipY, lateral, depth);
  g.translate(hipX, hipY + (1 - weight) * .32 * Math.sin(breath * 2.35 + n));
  g.rotate(tilt);
  g.translate(-x, -y);
  if (row === 2)
    upper(g, art, n, tilt, m);
  else
    directed(g, art, n, row, m);
  g.restore();
}

// Independent cuts in the characters' native 128-unit coordinate system.
const parts: {
  cloth: Joint;
  hair: Joint;
  arm: Joint;
  prop: Joint;
  core: number[];
}[] = [
  { cloth: [58, 66, [20, 65, 41, 66, 54, 67, 61, 64, 65, 65, 57, 79, 53, 90, 43, 86, 30, 96, 19, 96]],
    hair: [68, 40, [65, 45, 71, 34, 88, 26, 88, 48, 77, 43, 72, 48]],
    arm: [66, 67, [62, 66, 67, 63, 73, 65, 77, 65, 82, 61, 91, 62, 90, 70, 83, 70, 80, 73, 72, 75, 66, 76, 62, 72]],
    prop: [83, 69, [79, 69, 87, 69, 95, 75, 95, 96, 78, 96, 78, 75]],
    core: [20, 15, 99, 15, 99, 60, 74, 60, 68, 64, 68, 70, 75, 74, 75, 87, 72, 94, 65, 96, 48, 92, 42, 82, 57, 70, 53, 66, 22, 64] },
  { cloth: [63, 71, [28, 80, 49, 73, 62, 69, 69, 74, 79, 81, 86, 92, 78, 96, 62, 99, 48, 96, 34, 92]],
    hair: [66, 37, [27, 15, 82, 15, 82, 29, 69, 42, 65, 55, 61, 61, 61, 65, 49, 72, 27, 73]],
    arm: [65, 65, [60, 62, 68, 60, 74, 64, 74, 69, 83, 70, 89, 70, 88, 78, 78, 79, 72, 78, 64, 73]],
    prop: [79, 70, [73, 58, 79, 57, 88, 59, 90, 67, 85, 71, 76, 71, 74, 67]],
    core: [66, 24, 97, 26, 97, 57, 75, 57, 73, 64, 72, 70, 79, 79, 51, 81, 55, 70, 61, 57, 66, 47] },
  { cloth: [64, 72, [20, 74, 53, 72, 61, 69, 65, 73, 62, 91, 61, 101, 54, 98, 45, 94, 25, 95]],
    hair: [66, 39, [34, 21, 80, 17, 84, 38, 72, 38, 68, 46, 61, 54, 42, 53]],
    arm: [65, 67, [60, 65, 68, 62, 71, 65, 71, 72, 82, 73, 86, 74, 83, 81, 74, 81, 67, 77, 62, 73]],
    prop: [78, 74, [70, 63, 75, 60, 85, 55, 95, 59, 86, 73, 79, 75, 71, 74]],
    core: [50, 36, 82, 33, 83, 55, 72, 61, 69, 71, 74, 94, 62, 96, 46, 85, 55, 68, 52, 55] },
  { cloth: [64, 73, [15, 85, 53, 75, 63, 71, 76, 80, 92, 93, 85, 97, 78, 101, 69, 105, 64, 108, 48, 102, 36, 96, 17, 97]],
    hair: [64, 42, [32, 21, 65, 19, 70, 26, 63, 42, 61, 56, 35, 59]],
    arm: [66, 71, [60, 71, 65, 67, 70, 68, 74, 72, 80, 70, 83.5, 71, 83, 75.2, 74, 80, 68, 78, 61, 75]],
    prop: [81.5, 73, []],
    core: [52, 32, 76, 19, 83, 48, 82, 56, 74, 59, 74, 68, 71, 75, 75, 85, 57, 86, 48, 78, 51, 61, 59, 56] }
];

function part(g: Brush, art: HTMLImageElement, points: number[]) {
  g.save();
  g.beginPath();
  for (let i = 0; i < points.length; i += 2)
    g.lineTo(points[i]!, points[i + 1]!);
  g.closePath();
  g.clip();
  g.drawImage(art, 256, 256, 128, 128, 0, 0, 128, 128);
  g.restore();
}

function pivot(g: Brush, x: number, y: number, angle: number) { g.translate(x, y); g.rotate(angle); g.translate(-x, -y); }

// The wrist is the origin. A single solid shaft carries the crown and counterweight.

function royalSceptre(g: Brush, x: number, y: number) {
  g.save();
  g.translate(x, y);
  g.rotate(.345);
  function poly(pts: number[], color: string, edge?: string, width = .72) {
    g.beginPath();
    for (let i = 0; i < pts.length; i += 2)
      g.lineTo(pts[i]!, pts[i + 1]!);
    g.closePath();
    if (edge) {
      g.lineJoin = 'round';
      g.lineWidth = width;
      g.strokeStyle = edge;
      g.stroke();
    }
    g.fillStyle = color;
    g.fill();
  }
  const ink = '#301622', gold = '#de9242', rim = '#ffe696', shade = '#844521';
  poly([-1.38, 11, -1.06, -17, 1.15, -17, 1.42, 11], shade, ink, 1.35);
  g.fillStyle = gold;
  g.fillRect(-.98, -17, 1.25, 28);
  g.fillStyle = rim;
  g.fillRect(-.88, -16, .52, 24);
  for (const z of [-14, -11, 6, 9]) {
    poly([-1.95, z - 1, 1.95, z - 1, 1.62, z + .6, -1.62, z + .6], gold, ink);
    g.fillStyle = rim;
    g.fillRect(-1.32, z - .8, 1.95, .58);
  }
  poly([0, 8, -2.1, 10.6, 0, 14, 2.1, 10.6], gold, ink, 1);
  poly([0, 9, -1.3, 10.5, 0, 11.8], rim);
  for (const sign of [-1, 1]) {
    g.save();
    g.scale(sign, 1);
    poly([0, -13, 1.8, -18, 6.6, -23, 5.6, -17, 2, -14], gold, ink, 1.2);
    poly([1, -15, 5.9, -21, 4.7, -17.8], rim);
    g.restore();
  }
  poly([0, -30, -4, -22, -2.9, -18, 0, -15, 2.9, -18, 4, -22], gold, ink, 1.25);
  poly([0, -28.3, -2.9, -21, 0, -17.1, 2.9, -21], '#14534f', '#6c391c');
  poly([0, -27, -2.28, -21, 0, -19.8], '#71d5ae');
  poly([0, -27, 2.2, -21, 0, -19.8], '#338c73');
  poly([-2.28, -21, 0, -19.8, 0, -17.8], '#3ca490');
  poly([-.5, -24.4, -1.8, -21.5, -.4, -21], '#fff4bf');
  poly([-2, -16.2, 2, -16.2, 1.6, -14, -1.6, -14], gold, ink);
  g.fillStyle = rim;
  g.fillRect(-1.56, -16, 2.35, .8);
  g.restore();
}

function upper(g: Brush, art: HTMLImageElement, n: number, tilt: number, m: Gait) {
  const p = parts[n]!;
  function moving(key: "cloth" | "hair", a: number) { const [x, y, outline] = p[key]; g.save(); pivot(g, x, y, a); part(g, art, outline); g.restore(); }
  const cloth = m.cloth.x, hair = m.hair.x, arm = m.arm.x;
  const [sx, sy, hand] = p.arm, [px, py, item] = p.prop;
  g.fillStyle = ['#41212a', '#7f384b', '#263443', '#98283f'][n]!;
  g.beginPath();
  g.ellipse(65, 68, 7, 10, 0, 0, Math.PI * 2);
  g.fill();
  part(g, art, p.core);
  moving('cloth', cloth);
  moving('hair', hair);
  g.save();
  pivot(g, sx, sy, arm);
  g.save();
  pivot(g, px, py, m.item.x - (n === 0 ? tilt + arm : 0));
  if (n === 0) {
    const light = g.createRadialGradient(84, 82, 2, 84, 82, 21);
    light.addColorStop(0, '#ffb43273');
    light.addColorStop(1, '#ff9b1800');
    g.fillStyle = light;
    g.fillRect(62, 60, 44, 44);
    g.strokeStyle = '#7d4720';
    g.lineWidth = 1.6;
    g.beginPath();
    g.moveTo(px, py - 2);
    g.lineTo(84, 75);
    g.stroke();
  }
  if (n === 3)
    royalSceptre(g, px, py);
  else
    part(g, art, item);
  g.restore();
  part(g, art, hand);
  if (n === 3) {
    g.fillStyle = '#653126';
    g.beginPath();
    g.ellipse(81, 73, 2.6, 2.25, -.3, 0, Math.PI * 2);
    g.fill();
    g.fillStyle = '#c37b55';
    g.beginPath();
    g.ellipse(81, 72.55, 2.05, 1.48, -.3, 0, Math.PI * 2);
    g.fill();
    g.fillStyle = '#f0ad6b';
    g.fillRect(80, 71.45, 2, .75);
    g.fillStyle = "#76402b";
    g.fillRect(81, 73.6, 1.9, .45);
  }
  g.restore();
}

// Front, three-quarter, rear, rear three-quarter. Coordinates follow the

// atlas rows. The last three bearings are reflected by the caller.
const wrists = [
  [[48, 82], [83, 81], [], [89, 80], [89, 76]],
  [[64, 76], [73, 79], [], [82, 80], [83, 77]],
  [[56, 73], [73, 75], [], [80, 70], [85, 65]],
  [[75, 81], [77, 76], [], [82, 77], [83, 65]]
] as const;

function directed(g: Brush, art: HTMLImageElement, n: number, row: number, m: Gait) {
  const [wx, wy] = wrists[n]![row]!;
  const x = wx!, y = wy!;
  const rear = row >= 3;
  const edge = [97, 99, 102, 107][n]!;
  const from = row * 128;
  const side = x < 64 ? -1 : 1;
  const clip = (left: number, top: number, right: number, bottom: number) => {
    g.drawImage(art, left, from + top, right - left, bottom - top, left, top, right - left, bottom - top);
  };
  // Split at the belt and collar, retaining a one-pixel overlap at each seam.
  const belt = rear ? 71 : 78;
  // Remove the old oval finial across every layer, keeping the wrist and sleeve.
  const finial = [[77, 66, 6.6, 7.6], [81, 65, 6, 8.5], [], [86, 67, 6.2, 8.2], [89, 50, 7.8, 11]] as const;
  function torso(a: number, b: number) {
    if (n === 3) {
      const [cx, cy, rx, ry] = finial[row]!;
      g.save();
      g.beginPath();
      g.rect(0, 0, 128, 128);
      g.moveTo(cx! + rx!, cy!);
      g.ellipse(cx!, cy!, rx!, ry!, .35, 0, Math.PI * 2);
      g.clip('evenodd');
      clip(0, a, 128, b);
      g.restore();
    }
    else if (n === 0 && b > y + 1) {
      const cut = x - side * 7;
      if (a < y + 1)
        clip(0, a, 128, y + 1);
      clip(side < 0 ? cut : 0, Math.max(a, y + 1), side < 0 ? 128 : cut, b);
    }
    else
      clip(0, a, 128, b);
  }
  g.save();
  pivot(g, 64, belt, m.cloth.x * (rear ? .72 : .38));
  torso(belt - 1, edge);
  g.restore();
  g.save();
  pivot(g, 64, 61, m.arm.x * .31);
  torso(56, belt);
  g.restore();
  g.save();
  pivot(g, 64, 53, m.hair.x * (rear ? .54 : .27));
  torso(0, 57);
  g.restore();
  if (n === 0) {
    g.save();
    pivot(g, x, y, m.item.x + m.arm.x * .35);
    clip(x - 7, y - 1, x + 8, y + 24);
    g.restore();
  }
  else if (n === 3) {
    g.save();
    pivot(g, x, y, m.arm.x * .55 + m.item.x);
    royalSceptre(g, x, y);
    g.fillStyle = '#aa613a';
    g.beginPath();
    g.ellipse(x, y, 3, 2.4, -.3, 0, Math.PI * 2);
    g.fill();
    g.restore();
  }
}

function strokeBoot(g: Brush, color: string) {
  g.lineWidth = 1.6;
  g.strokeStyle = '#21151f';
  g.fillStyle = color;
  g.beginPath();
  g.moveTo(-5, -6);
  g.lineTo(4, -6);
  g.lineTo(5, 1);
  g.lineTo(10, 4);
  g.lineTo(10, 7);
  g.lineTo(-5, 7);
  g.closePath();
  g.fill();
  g.stroke();
  g.fillStyle = '#835238';
  g.fillRect(-4, -5, 8, 2);
  g.fillRect(4, 3, 4, 1);
}

export function drawLegs(g: Brush, art: HTMLImageElement, n: number, m: Gait, x: number, y: number, hipX: number, hipY: number, lateral: number, depth: number, base = 114) {
  const { weight, run, pace } = m;
  const phase = 2 * Math.PI * pace;
  const [bx, by, ax, ay, ex, ey] = feet[n] ?? [0, 0, 0, 0, 0, 8];
  const reach = reachByActor[n]!;
  function leg(far: boolean) {
    const t = (pace + (far ? .5 : 0)) % 1, u = Math.max(0, 2 * t - 1);
    const swing = Math.sin(u * Math.PI);
    const along = weight * reach * (t < .5 ? 1 - 4 * t : -Math.cos(u * Math.PI) - .32 * Math.sin(2 * u * Math.PI));
    const px = x + lateral * along + (far ? 1 : -1) * (6.6 * (1 - lateral) + 3 * lateral * (1 - weight));
    const py = base - (ey - ay) + along * depth * .28 - weight * swing * (3.8 + 2 * run);
    const dx = px - hipX, dy = py - hipY, L = Math.hypot(dx, dy), half = Math.hypot(reach, base - (ey - ay) - y) / 2 + .15;
    const bend = Math.sqrt(Math.max(.12, half * half - L * L / 4));
    const kneeX = hipX + dx / 2 + lateral * dy * bend / L, kneeY = hipY + dy / 2 - lateral * dx * bend / L;
    const color = ['#6f3a29', '#6b3428', '#5a3230', '#693632', '#342c38'][n]!;
    g.save();
    if (far)
      g.filter = 'brightness(.67)';
    function stroke(width: number, paint: string) {
      g.beginPath();
      g.moveTo(hipX, hipY);
      g.lineTo(kneeX, kneeY);
      g.lineTo(px, py);
      g.lineJoin = 'round';
      g.lineCap = 'round';
      g.lineWidth = width;
      g.strokeStyle = paint;
      g.stroke();
    }
    stroke(11, "#241421");
    stroke(9, color);
    stroke(4, "#492633");
    g.translate(px, py);
    if (lateral < 1)
      g.scale((far || lateral > 0 ? 1 : -1) * (.78 + .22 * lateral), .97);
    g.rotate(weight * .26 * swing * Math.cos(u * Math.PI));
    if (n === 4) {
      strokeBoot(g, color);
      g.restore();
      return;
    }
    if (n === 3) {
      g.beginPath();
      g.moveTo(-5, -3);
      g.lineTo(3, -3);
      g.lineTo(9, 0);
      g.lineTo(9, 4);
      g.lineTo(-5, 4);
      g.closePath();
      g.clip();
    }
    const ox = n === 3 ? 256 : 0;
    if (n < 3) {
      g.beginPath();
      g.moveTo(-5, by - ay);
      g.lineTo(5, by - ay);
      g.lineTo(5, 1);
      g.lineTo(ex - ax, ey - ay - 4);
      g.lineTo(ex - ax, ey - ay);
      g.lineTo(-6, ey - ay);
      g.closePath();
      g.clip();
    }
    g.drawImage(art, ox + bx, 256 + by, ex - bx, ey - by, bx - ax, by - ay, ex - bx, ey - by);
    g.restore();
  }
  const first = depth === 0 || Math.cos(phase) * depth > 0;
  leg(first);
  leg(!first);
}
