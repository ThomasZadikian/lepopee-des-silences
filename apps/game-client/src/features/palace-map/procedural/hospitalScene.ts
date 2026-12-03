import {
  BoxGeometry, Color, CylinderGeometry, DataTexture, Group, LinearFilter,
  Mesh, MeshStandardMaterial, PlaneGeometry, RepeatWrapping, RGBAFormat,
  SRGBColorSpace, Vector3, type BufferGeometry,
} from 'three';
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js';
import { SPRITE_W, TILE } from '../composables/tilecraft';
import type { SpriteKey } from '../composables/useTerrainSprites';
import { isHospitalFigureId } from './hospitalCharacters';

import { HOSPITAL_ROOM } from './hospitalTheme';
const FURNITURE = ['cot', 'medicineCabinet', 'IVStand', 'surgicalTray', 'bandageRoll', 'driedFlowers',
  'windowDrape', 'nightstandCandle'] as const;
type Furniture = typeof FURNITURE[number];
export type HospitalSpriteKey = SpriteKey & { theme?: string; wardWindow?: 'left' | 'right'; quiet?: boolean; battle?: boolean; lamp?: boolean };
export type HospitalRecipe =
  | { kind: 'floor'; variant: number; farLeft: boolean; farRight: boolean;
      window?: 'left' | 'right'; quiet?: true; battleElevation?: number }
  | { kind: 'obstacle'; variant: number; elevation: number; lamp: boolean }
  | { kind: 'prop'; prop: Furniture }
  | { kind: 'actor'; figureId: string; variant: number };

function isHospitalFloor(key: Extract<HospitalSpriteKey, { kind: 'floor' }>): boolean {
  return !key.resolved && !key.glow
    && (!key.hidden || key.hidden === 'none')
    && (!key.danger || key.danger === 'none')
    && (!key.surface || key.surface === 'clinic');
}

export function hospitalRecipe(key: HospitalSpriteKey): HospitalRecipe | null {
  if (key.kind === 'actor' && isHospitalFigureId(key.figureId)) {
    return { kind: 'actor', figureId: key.figureId, variant: Math.abs(key.variant % 3) };
  }
  if (key.theme !== HOSPITAL_ROOM) return null;
  if (key.kind === 'prop' && (FURNITURE as readonly string[]).includes(key.prop)) {
    return { kind: 'prop', prop: key.prop as Furniture };
  }
  if (key.kind === 'obstacle' && key.battle) {
    return { kind: 'obstacle', variant: (((key.variant ?? 0) % 3) + 3) % 3,
      elevation: Math.max(0, Math.min(TILE.MAX, key.elevation ?? 0)), lamp: !!key.lamp };
  }
  if (key.kind !== 'floor' || !isHospitalFloor(key)) return null;
  const seed = key.surfaceSeed ?? 0;
  return { kind: 'floor', variant: ((seed % 5) + 5) % 5,
    farLeft: !!key.cliffFarLeft, farRight: !!key.cliffFarRight,
    ...((key.wardWindow === 'left' && key.cliffFarLeft) || (key.wardWindow === 'right' && key.cliffFarRight)
      ? { window: key.wardWindow } : {}),
    ...(key.quiet ? { quiet: true as const } : {}),
    ...(key.battle ? { battleElevation: Math.max(0, Math.min(TILE.MAX, key.elevation)) } : {}) };
}

type Surface = 'stone' | 'quietStone' | 'wall' | 'enamel' | 'iron' | 'linen' | 'wood' | 'glass' | 'leaf' | 'curtain' | 'bulb' | 'window' | 'brass' | 'grout' | 'sheet';
const surfaces: Record<Surface, [number, number, number]> = {
  stone: [0x65746b, .78, .02], quietStone: [0x66786d, .79, 0], wall: [0x49635c, .86, 0],
  enamel: [0xadad91, .54, .06], iron: [0x394b48, .45, .35],
  linen: [0xcfc09f, .92, 0], wood: [0x755034, .77, 0],
  glass: [0x629384, .30, .1], leaf: [0x736344, .83, 0],
  curtain: [0x344c47, .94, 0], bulb: [0xebc19b, .49, 0], window: [0x527f89, .35, .02],
  brass: [0xab7845, .47, .42], grout: [0x293d39, .95, 0], sheet: [0x6b7762, .95, 0],
};

/** A tileable, deterministic two-scale material. No input image is decoded. */
function materialPixels(surface: Surface) {
  const size = 64;
  let state = 0x31a25b67 + (surface.codePointAt(0) ?? 0);
  const seeds = Array.from({ length: 64 }, () => {
    state = (Math.imul(state, 1664525) + 1013904223) >>> 0;
    return state / 0x100000000;
  });
  const result = new Uint8Array(size * size * 4);
  const smooth = (v: number) => v * v * (3 - 2 * v);
  const sample = (x: number, y: number) => seeds[(y % 8) * 8 + (x % 8)];
  for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
    const ix = x >>> 3, iy = y >>> 3, tx = smooth((x % 8) / 8), ty = smooth((y % 8) / 8);
    const top = sample(ix, iy) * (1 - tx) + sample(ix + 1, iy) * tx;
    const bottom = sample(ix, iy + 1) * (1 - tx) + sample(ix + 1, iy + 1) * tx;
    state = (Math.imul(state, 1664525) + 1013904223) >>> 0;
    const cloud = top * (1 - ty) + bottom * ty;
    const grain = state / 0x100000000;
    // The grain follows the material: veins in stone, vertical grain in timber,
    // a regular weave in cloth and a quieter oxide patina on cast metal.
    let detail: number;
    switch (surface) {
      case 'stone': case 'quietStone': case 'wall': {
        const seam = Math.pow(.5 + .5 * Math.sin((x + y * 2) * Math.PI / 32 + 3 * cloud), 17);
        const amplitude = surface === 'quietStone' ? .45 : 1;
        detail = amplitude * (29 * cloud + 22 * grain - 20 * seam);
        break;
      }
      case 'wood':
        detail = 26 * cloud + 15 * Math.sin(x * Math.PI / 4 + cloud * 3) + 10 * grain;
        break;
      case 'linen': case 'sheet': case 'curtain':
        detail = 12 * cloud + 8 * Math.cos(x * Math.PI / 2) * Math.cos(y * Math.PI / 2) + 9 * grain;
        break;
      default:
        detail = 18 * cloud + 13 * grain;
    }
    const value = Math.round(206 + detail);
    const i = (y * size + x) * 4;
    result.set([value, value, value, 255], i);
  }
  return result;
}

export function makeHospitalKit() {
  function makeTexture(data: Uint8Array) {
    const t = new DataTexture(data, 64, 64, RGBAFormat);
    t.colorSpace = SRGBColorSpace;
    t.wrapS = t.wrapT = RepeatWrapping;
    t.minFilter = t.magFilter = LinearFilter;
    t.needsUpdate = true;
    return t;
  }
  const textures = new Map<Surface, DataTexture>();

  const materials = new Map<string, MeshStandardMaterial>();
  const geometries = new Map<string, BufferGeometry>();
  const box = new BoxGeometry(1, 1, 1);
  const bevel = new RoundedBoxGeometry(1, 1, 1, 1, .075);
  const cylinder = new CylinderGeometry(1, 1, 1, 12);
  const blanket = new PlaneGeometry(1, 1, 14, 18);
  blanket.rotateX(-Math.PI / 2);
  const verts = blanket.attributes.position;
  for (let i = 0; i < verts.count; i++) {
    const x = verts.getX(i), z = verts.getZ(i);
    verts.setY(i, .010 * Math.sin(x * 70 + z * 10) + .008 * Math.cos(z * 29)
      - Math.max(0, Math.abs(x) - .38) * .17);
  }
  blanket.computeVertexNormals();
  geometries.set('box', box);
  geometries.set('bevel', bevel);
  geometries.set('tube', cylinder);
  geometries.set('blanket', blanket);
  const curtain = new PlaneGeometry(1, 1, 36, 16);
  const curtainVertices = curtain.attributes.position;
  for (let i = 0; i < curtainVertices.count; i++) {
    const x = curtainVertices.getX(i), y = curtainVertices.getY(i);
    curtainVertices.setZ(i, .030 * Math.cos(x * 43) + .008 * Math.cos(x * 72 + y * 4));
  }
  curtain.computeVertexNormals();
  geometries.set('curtain', curtain);

  function material(surface: Surface, variant = 0) {
    const key = surface + ':' + variant;
    let m = materials.get(key);
    if (!m) {
      const [color, roughness, metalness] = surfaces[surface];
      let map = textures.get(surface);
      if (!map) {
        map = makeTexture(materialPixels(surface));
        textures.set(surface, map);
      }
      m = new MeshStandardMaterial({ color: new Color(color).multiplyScalar(1 + variant * .042),
        map, roughness, metalness,
        ...(surface === 'bulb' ? { emissive: 0xd98036, emissiveIntensity: .95 } : {}),
        ...(surface === 'window' ? { emissive: 0x5baab4, emissiveIntensity: .54 } : {}) });
      materials.set(key, m);
    }
    return m;
  }
  type Vec3 = readonly [number, number, number];
  function part(g: Group, geometry: BufferGeometry, surface: Surface, at: Vec3, size: Vec3, variant = 0) {
    const mesh = new Mesh(geometry, material(surface, variant));
    mesh.position.set(...at);
    mesh.scale.set(...size);
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    g.add(mesh);
    return mesh;
  }
  const block = (g: Group, m: Surface, at: Vec3, size: Vec3, variant = 0) =>
    part(g, m === 'grout' ? box : bevel, m, at, size, variant);
  function bar(g: Group, m: Surface, a: [number, number, number], b: [number, number, number], r: number) {
    const start = new Vector3(...a), end = new Vector3(...b);
    const axis = end.clone().sub(start);
    const center = end.add(start).multiplyScalar(.5);
    const mesh = part(g, cylinder, m, [center.x, center.y, center.z], [r, axis.length(), r]);
    mesh.quaternion.setFromUnitVectors(new Vector3(0, 1, 0), axis.normalize());
  }
  function wall(g: Group, perpendicular: boolean, hasWindow: boolean) {
    const w = new Group();
    // Only the two back planes are tall enough to enclose the room. Foreground stays cut away.
    block(w, 'wall', [0, .404, -.48], [1.01, .79, .08]);
    block(w, 'iron', [0, .034, -.424], [1.01, .068, .038]);
    for (let i = 0; i < 4; i++) block(w, 'stone', [-.375 + i * .25, .156, -.43], [.237, .184, .033], i);
    block(w, 'enamel', [0, .265, -.420], [1.01, .026, .045]);
    block(w, 'iron', [0, .797, -.48], [1.01, .056, .106]);
    block(w, 'brass', [0, .297, -.434], [1.0, .014, .025]);
    if (hasWindow) {
      block(w, 'iron', [0, .556, -.426], [.55, .35, .038]);
      for (const x of [-.137, .137]) block(w, 'window', [x, .555, -.402], [.23, .266, .018]);
      block(w, 'enamel', [0, .387, -.378], [.58, .039, .107]);
      block(w, 'brass', [0, .558, -.384], [.023, .284, .020]);
      block(w, 'brass', [0, .56, -.384], [.51, .018, .020]);
    }
    if (perpendicular) w.rotation.y = Math.PI / 2;
    g.add(w);
  }
  // The existing grid lifts by TILE.STEP in screen pixels. Convert that lift to
  // world-height for the 30-degree isometric camera; the Canvas hit map is unchanged.
  const heightPerStep = TILE.STEP / ((SPRITE_W / Math.SQRT2) * Math.cos(Math.PI / 6));
  function platform(g: Group, lift: number, surface: Surface, variant: number) {
    block(g, 'grout', [0, (lift - .06) / 2, 0], [1, lift + .06, 1]);
    // Two porcelain terrazzo cuts read at game zoom without the old four bright squares.
    for (const x of [-.245, .245]) {
      block(g, surface, [x, lift - .009, 0], [.478, .032, .976], variant);
    }
    if (lift > 0) {
      block(g, 'wall', [.488, lift - .062, 0], [.023, .085, .978]);
      block(g, 'wall', [0, lift - .062, .488], [.978, .085, .023]);
    }
  }
  function floor(g: Group, r: Extract<HospitalRecipe, {kind: 'floor'}>) {
    const lift = (r.battleElevation ?? 0) * heightPerStep;
    platform(g, lift, r.quiet ? 'quietStone' : 'stone', r.quiet ? 1 : r.variant);
    if (r.farLeft || r.farRight) {
      const partition = new Group();
      partition.position.y = lift;
      if (r.farLeft) wall(partition, true, r.window === 'left');
      if (r.farRight) wall(partition, false, r.window === 'right');
      g.add(partition);
    }
  }
  function obstacle(g: Group, r: Extract<HospitalRecipe, { kind: 'obstacle' }>) {
    const lift = r.elevation * heightPerStep;
    platform(g, lift, 'quietStone', 1);
    const fixture = new Group();
    // Distinct silhouettes: an iron bed, work cabinet or privacy screen.
    if (r.lamp) furniture(fixture, 'nightstandCandle');
    else if (r.variant === 0) furniture(fixture, 'cot');
    else if (r.variant === 1) furniture(fixture, 'medicineCabinet');
    else furniture(fixture, 'windowDrape');
    fixture.position.y = lift;
    fixture.rotation.y = Math.PI / 2;
    g.add(fixture);
  }
  function furniture(g: Group, prop: Furniture) {
    switch (prop) {
      case 'cot':
        for (const x of [-.222, .222]) {
          for (const z of [-.388, .388]) bar(g, 'iron', [x, .006, z], [x, z > 0 ? .43 : .51, z], .021);
          bar(g, 'iron', [x, .215, -.388], [x, .215, .388], .022);
        }
        for (const [z, y] of [[-.388, .51], [.388, .43]]) {
          bar(g, 'enamel', [-.222, y, z], [.222, y, z], .019);
          for (const x of [-.145, 0, .145]) bar(g, 'iron', [x, .23, z], [x, y, z], .012);
        }
        block(g, 'enamel', [0, .23, 0], [.45, .061, .76]);
        block(g, 'linen', [0, .286, 0], [.428, .062, .737]);
        block(g, 'linen', [0, .334, -.264], [.28, .04, .155], 2);
        // The fabric must not intersect the mattress: at game zoom that produces
        // a repeating bright grid instead of folds.
        part(g, blanket, 'sheet', [0, .359, .079], [.446, 1, .54]);
        for (const x of [-.221, .221]) {
          block(g, 'brass', [x, .272, 0], [.021, .016, .735]);
        }
        block(g, 'linen', [0, .377, -.162], [.441, .014, .042]);
        break;
      case 'medicineCabinet':
        block(g, 'wood', [0, .357, .035], [.56, .71, .35]);
        block(g, 'enamel', [0, .723, .035], [.585, .046, .372]);
        for (let i = 0; i < 3; i++) {
          const y = .145 + i * .195;
          block(g, 'enamel', [0, y, .22], [.50, .157, .044], i);
          block(g, 'brass', [0, y + .021, .251], [.135, .024, .044]);
          block(g, 'linen', [-.154, y - .018, .244], [.085, .033, .018], -2);
        }
        for (let i = 0; i < 4; i++) {
          const x = -.19 + i * .125, y = .746 + i * .019;
          bar(g, 'glass', [x, .738, .038], [x, y + .09, .038], .033);
          bar(g, 'iron', [x, y + .09, .038], [x, y + .116, .038], .028);
        }
        break;
      case 'IVStand':
        for (const [x, z] of [[.20, 0], [-.10, .171], [-.10, -.171]]) {
          bar(g, 'iron', [0, .05, 0], [x, .023, z], .017);
        }
        bar(g, 'iron', [0, .045, 0], [0, .91, 0], .022);
        bar(g, 'iron', [-.102, .91, 0], [.117, .91, 0], .015);
        bar(g, 'iron', [.087, .91, 0], [.087, .85, 0], .009);
        block(g, 'glass', [.087, .752, 0], [.09, .18, .045]);
        bar(g, 'enamel', [.087, .67, 0], [.06, .36, 0], .008);
        break;
      case 'surgicalTray':
        block(g, 'enamel', [0, .48, 0], [.435, .044, .35]);
        for (const x of [-.176, .176]) for (const z of [-.138, .138]) {
          bar(g, 'iron', [x, .01, z], [x, .48, z], .018);
        }
        for (const x of [-.12, 0, .12]) {
          bar(g, 'iron', [x, .51, -.085], [x + .035, .51, .078], .011);
        }
        break;
      case 'bandageRoll':
        for (const [x, z, r] of [[-.073, .045, .048], [.068, -.06, .041]]) {
          bar(g, 'linen', [x, r, z - .061], [x, r, z + .061], r);
          bar(g, 'wood', [x, r, z + .060], [x, r, z + .063], r * .34);
        }
        break;
      case 'windowDrape': {
        for (const x of [-.30, .30]) {
          bar(g, 'iron', [x, .018, -.18], [x, .77, -.18], .016);
          bar(g, 'iron', [x, .027, -.25], [x, .027, -.06], .022);
        }
        bar(g, 'brass', [-.32, .769, -.18], [.32, .769, -.18], .019);
        for (const x of [-.24, -.12, 0, .12, .24]) {
          bar(g, 'iron', [x, .746, -.175], [x, .78, -.175], .011);
        }
        part(g, curtain, 'curtain', [0, .454, -.163], [.585, .590, 1]);
        part(g, curtain, 'curtain', [0, .454, -.187], [.585, .590, -1]).rotation.y = Math.PI;
        break;
      }
      case 'nightstandCandle':
        block(g, 'wood', [0, .18, 0], [.32, .32, .27]);
        block(g, 'enamel', [0, .354, 0], [.34, .043, .29]);
        block(g, 'iron', [0, .241, .14], [.12, .025, .04]);
        bar(g, 'iron', [0, .38, 0], [0, .61, 0], .022);
        bar(g, 'bulb', [0, .568, 0], [0, .63, 0], .060);
        block(g, 'enamel', [0, .655, 0], [.173, .061, .165]);
        break;
      case 'driedFlowers':
        bar(g, 'glass', [0, .013, 0], [0, .18, 0], .055);
        for (const [x, y, z] of [[-.08, .35, .02], [.044, .41, -.061], [.091, .31, .035], [-.025, .42, .03]]) {
          bar(g, 'leaf', [0, .14, 0], [x, y, z], .006);
          block(g, 'linen', [x, y, z], [.043, .031, .035], -2);
        }
        break;
    }
  }
  return {
    build(r: Exclude<HospitalRecipe, { kind: 'actor' }>): Group {
      const g = new Group();
      if (r.kind === 'floor') floor(g, r);
      else if (r.kind === 'obstacle') obstacle(g, r);
      else furniture(g, r.prop);
      return g;
    },
    dispose() {
      for (const t of textures.values()) t.dispose();
      for (const material of materials.values()) material.dispose();
      for (const g of geometries.values()) g.dispose();
    },
  };
}
