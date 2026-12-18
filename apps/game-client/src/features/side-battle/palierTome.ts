import { CanvasTexture, DoubleSide, Group, Mesh, MeshBasicMaterial,
  PlaneGeometry, SRGBColorSpace, TextureLoader, type Texture } from 'three';
import { palierPixelFinish } from './palierPixelFinish';
import { palierTomeArt } from './palierCombatArt';

export type PalierTomeAction = 'face' | 'dos' | 'ferme' | 'ecrire' | 'raturer' | 'tourner';
type TextureKey = Exclude<keyof typeof palierTomeArt, 'tourne'>;
export type PalierTomeTextures = Record<TextureKey, Texture>;
export const palierTomeDuration = { ecrire: 1.85, raturer: .54, tourner: 1.38 } as const;

export function disposePalierTomeTextures(textures: Partial<PalierTomeTextures>) {
  for (const texture of Object.values(textures)) texture.dispose();
}

export async function loadPalierTomeTextures(): Promise<PalierTomeTextures> {
  const loader = new TextureLoader();
  const keys: readonly TextureKey[] = ['face', 'ferme', 'dos', 'feuillet', 'pupitre'];
  const textures: Partial<PalierTomeTextures> = {};
  const results = await Promise.allSettled(keys.map(async key => {
    const texture = await loader.loadAsync(palierTomeArt[key]);
    texture.colorSpace = SRGBColorSpace;
    textures[key] = texture;
  }));
  const failure = results.find(result => result.status === 'rejected');
  if (failure?.status === 'rejected') {
    disposePalierTomeTextures(textures);
    throw failure.reason;
  }
  return textures as PalierTomeTextures;
}

const clamp = (x: number) => Math.max(0, Math.min(1, x));

export function samplePalierTome(action: PalierTomeAction, seconds: number) {
  const elapsed = Math.max(0, Number.isFinite(seconds) ? seconds : 0);
  const leaf = action === 'tourner' ? clamp(elapsed / palierTomeDuration.tourner) : 1;
  return {
    pose: action === 'dos' || action === 'ferme' ? action : 'face',
    leaf: leaf === 1 ? null : leaf * leaf * (3 - 2 * leaf),
    writing: action === 'ecrire' ? clamp(elapsed / palierTomeDuration.ecrire) : action === 'raturer' ? 1 : 0,
    strike: action === 'raturer' ? clamp(elapsed / palierTomeDuration.raturer) : 0,
  } as const;
}

/** Adaptation of the supplied Tome module. Root origin is the foot of the
 * stand; one local unit is the open book width. Input textures belong to the caller. */
export function createPalierTome(textures: PalierTomeTextures) {
  const root = new Group();
  root.name = 'Tome Ouvert';
  const book = new Group();
  book.position.y = .69;
  root.add(book);
  const parts: Mesh<PlaneGeometry, MeshBasicMaterial>[] = [];

  function plane(parent: Group, key: TextureKey, width: number, height: number, y: number, z: number,
    geometry = new PlaneGeometry(width, height)) {
    const mesh = new Mesh(geometry, new MeshBasicMaterial({
      map: textures[key], side: DoubleSide, alphaTest: .16, toneMapped: false,
    }));
    palierPixelFinish(mesh.material, width * 152, height * 152);
    mesh.position.set(0, y, z);
    parent.add(mesh);
    parts.push(mesh);
    return mesh;
  }
  const stand = plane(root, 'pupitre', .69, .82, .41, 0);
  const open = plane(book, 'face', 1, 338 / 485, .249, .025);
  const closed = plane(book, 'ferme', .62, .608, .23, .026);
  const back = plane(book, 'dos', .95, .9, .28, .02);
  const paper = plane(book, 'feuillet', 1, 1, 0, .041, new PlaneGeometry(1, 1, 32, 12));
  paper.frustumCulled = false;

  const canvas = document.createElement('canvas');
  canvas.width = 1024;
  canvas.height = 256;
  const g = canvas.getContext('2d');
  const texture = new CanvasTexture(canvas);
  texture.colorSpace = SRGBColorSpace;
  const ink = new Mesh(new PlaneGeometry(.31, .076), new MeshBasicMaterial({
    map: texture, transparent: true, depthWrite: false, side: DoubleSide, toneMapped: false,
  }));
  ink.position.set(.192, .259, .037);
  book.add(ink);
  parts.push(ink);

  let lastInkFrame = -1;
  function write(writing: number, strike: number) {
    if (!g) return;
    const frame = Math.floor(writing * 110) + Math.floor(strike * 55) * 200;
    if (frame === lastInkFrame) return;
    lastInkFrame = frame;
    g.clearRect(0, 0, 1024, 256);
    g.lineCap = 'round';
    g.lineJoin = 'round';
    g.strokeStyle = '#60078a';
    g.shadowColor = '#9d19ed';
    g.shadowBlur = 15;
    g.lineWidth = 11;
    g.beginPath();
    g.moveTo(20, 178);
    for (let j = 0; j <= writing * 1100; j++) {
      const t = j / 1100;
      const u = t * 46 * Math.PI;
      g.lineTo(22 + t * 944 + 15 * Math.sin(u),
        150 - 33 * t + 23 * Math.sin(u + .8) - Math.pow(Math.max(0, Math.sin(.252 * u)), 7) * 68);
    }
    g.stroke();
    if (strike > 0) {
      g.strokeStyle = '#4b006e';
      g.lineWidth = 17;
      g.beginPath();
      g.moveTo(992, 158);
      g.lineTo(992 - 967 * Math.min(strike * 1.6, 1), 158 - 76 * Math.min(strike * 1.6, 1));
      if (strike > .625) g.lineTo(25 + 952 * (strike - .625) / .375, 82 + 100 * (strike - .625) / .375);
      g.stroke();
    }
    texture.needsUpdate = true;
  }
  function turn(t: number) {
    const points = paper.geometry.getAttribute('position');
    const uv = paper.geometry.getAttribute('uv');
    for (let i = 0; i < points.count; i++) {
      const u = uv.getX(i), v = uv.getY(i);
      const theta = Math.PI * t + .48 * Math.sin(Math.PI * t) * (1 - u + .28 * (v - .5));
      points.setXYZ(i, u * (.425 - .085 * v) * Math.cos(theta), .13 + .402 * v + .045 * u + .07 * Math.sin(Math.PI * t) * u,
        .39 * u * Math.sin(theta));
    }
    points.needsUpdate = true;
  }

  function update(action: PalierTomeAction, seconds: number) {
    const { pose, leaf, writing, strike } = samplePalierTome(action, seconds);
    open.visible = pose === 'face';
    back.visible = pose === 'dos';
    closed.visible = pose === 'ferme';
    paper.visible = leaf !== null;
    if (leaf !== null) turn(leaf);
    ink.visible = writing > 0;
    if (ink.visible) write(writing, strike);
  }

  function tone(muted: boolean, highlight?: 'ally' | 'enemy') {
    for (const part of parts) {
      part.material.color.set(muted ? '#9a969f' : highlight === 'enemy' ? '#ffc6c6' : '#ffffff');
    }
  }

  function dispose() {
    root.removeFromParent();
    texture.dispose();
    for (const part of parts) {
      part.geometry.dispose();
      part.material.dispose();
    }
  }
  update('face', 0);
  return { root, stand, book, ink, paper, update, tone, dispose };
}
