import {
  AdditiveBlending, Box3, BoxGeometry, CanvasTexture, DirectionalLight, DoubleSide,
  Group, HemisphereLight, MathUtils, Mesh, MeshBasicMaterial, MeshStandardMaterial,
  PlaneGeometry, Ray, SphereGeometry, Sprite, SpriteMaterial, SRGBColorSpace, TextureLoader,
  Vector3, type BufferGeometry, type Camera, type Material, type Object3D, type Texture,
} from 'three';
import { palierPixelFinish } from '../side-battle/palierPixelFinish';
import alcoves from '../../assets/palier/textures/alcoves.png';
import bench from '../../assets/palier/textures/banquette.png';
import rightLeaf from '../../assets/palier/textures/battant-d.png';
import leftLeaf from '../../assets/palier/textures/battant-g.png';
import library from '../../assets/palier/textures/bibliotheque.png';
import desk from '../../assets/palier/textures/bureau.png';
import inlay from '../../assets/palier/textures/incrustation.png';
import wainscot from '../../assets/palier/textures/lambris.png';
import marble from '../../assets/palier/textures/marbre.png';
import pillar from '../../assets/palier/textures/pilier.png';
import rail from '../../assets/palier/textures/rampe.png';
import paintedLamp from '../../assets/palier/painted/pied-de-lampe.webp';
import paintedFlame from '../../assets/hall-diorama/painted/flamme.webp';
import implantation from '../../assets/palier/implantation.json';
import { createPalierTome, disposePalierTomeTextures, loadPalierTomeTextures } from '../side-battle/palierTome';
import { PALIER_FURNITURE, PALIER_SIDE_LIGHTS, PALIER_TOME } from './palierDioramaLayout';

const urls = { alcoves, bench, rightLeaf, leftLeaf, library, desk, inlay, wainscot, marble, pillar, rail, paintedLamp, paintedFlame };
type MapKey = keyof typeof urls;
type OcclusionTarget = Readonly<{ x: number; y: number; z: number }>;

/** Native port of the authorised Palier/src/palier.mjs, using the game's Three instance. */
export async function loadPalierDioramaArt() {
  const loader = new TextureLoader();
  const maps = {} as Record<MapKey, Texture>;
  const [results, book] = await Promise.all([
    Promise.allSettled((Object.keys(urls) as MapKey[]).map(async key => {
      const map = await loader.loadAsync(urls[key]);
      map.colorSpace = SRGBColorSpace;
      map.anisotropy = 4;
      maps[key] = map;
    })), loadPalierTomeTextures().then(textures => ({ textures }), error => ({ error })),
  ]);
  const failure = results.find(result => result.status === 'rejected');
  if (failure?.status === 'rejected' || 'error' in book) {
    Object.values(maps).forEach(map => map.dispose());
    if ('textures' in book) disposePalierTomeTextures(book.textures);
    throw failure?.reason ?? ('error' in book ? book.error : new Error('Diorama du Palier indisponible'));
  }
  try {
    return createPalierDioramaArt(maps, book.textures);
  } catch (error) {
    Object.values(maps).forEach(map => map.dispose());
    disposePalierTomeTextures(book.textures);
    throw error;
  }
}

function createPalierDioramaArt(
  maps: Record<MapKey, Texture>, tomeTextures: Awaited<ReturnType<typeof loadPalierTomeTextures>>,
) {
  const group = new Group();
  group.name = 'palier-diorama';
  const geometry = new Set<BufferGeometry>();
  const materials = new Set<Material>();
  const solids = new Map<number, MeshStandardMaterial>();
  const cube = new BoxGeometry();
  const sphere = new SphereGeometry(.062, 10, 8);
  const gold = 0xb0854f, stone = 0x594348, base = 0x32262f;

  function add<T extends Object3D>(parent: Group, value: T, x = 0, y = 0, z = 0): T {
    value.position.set(x, y, z);
    parent.add(value);
    return value;
  }
  function layer(name: string) {
    const value = add(group, new Group());
    value.name = name;
    return value;
  }
  function tracked<G extends BufferGeometry, M extends Material>(g: G, material: M) {
    geometry.add(g);
    materials.add(material);
    return new Mesh(g, material);
  }
  function solid(color: number) {
    let material = solids.get(color);
    if (!material) {
      material = new MeshStandardMaterial({ color, roughness: .7, metalness: color === gold ? .38 : .04 });
      solids.set(color, material);
    }
    return material;
  }
  function box(p: Group, x: number, y: number, z: number, w: number, h: number, d: number, c: number) {
    const shape = add(p, tracked(cube, solid(c)), x, y, z);
    shape.scale.set(w, h, d);
    return shape;
  }
  function card(p: Group, key: MapKey | Texture, x: number, y: number, z: number, w: number, h: number,
    options?: ConstructorParameters<typeof MeshBasicMaterial>[0]) {
    const map = typeof key === 'string' ? maps[key] : key;
    const material = new MeshBasicMaterial({ map, side: DoubleSide, alphaTest: .28, ...options });
    if (typeof key === 'string') palierPixelFinish(material, w * 32, h * 32);
    return add(p, tracked(new PlaneGeometry(w, h), material), x, y, z);
  }
  function ground(p: Group, key: MapKey | Texture, x: number, y: number, z: number, w: number, d: number,
    options?: ConstructorParameters<typeof MeshBasicMaterial>[0]) {
    const shape = card(p, key, x, y, z, w, d, options);
    shape.rotation.x = -Math.PI / 2;
    return shape;
  }
  function cut(p: Group, key: MapKey, x: number, y: number, z: number, height: number, rot = 0) {
    const { width, height: sourceHeight } = maps[key].image as HTMLImageElement;
    const shape = card(p, key, x, y + height / 2, z, height * width / sourceHeight, height);
    shape.rotation.y = rot;
    return shape;
  }

  const canvas = document.createElement('canvas');
  canvas.width = canvas.height = 128;
  const ctx = canvas.getContext('2d');
  if (ctx) {
    const gradient = ctx.createRadialGradient(64, 64, 0, 64, 64, 64);
    gradient.addColorStop(0, '#fff');
    gradient.addColorStop(.24, '#ffffff8a');
    gradient.addColorStop(1, '#ffffff00');
    ctx.fillStyle = gradient;
    ctx.fillRect(0, 0, 128, 128);
  }
  const soft = new CanvasTexture(canvas);
  const shadow = (p: Group, x: number, z: number, w: number, d: number, y = .024) =>
    ground(p, soft, x, y, z, w, d, { transparent: true, opacity: .94, depthWrite: false, alphaTest: 0, color: 0x100915 });

  const floor = layer('sol'), steps = layer('marches'), walls = layer('murs'), doors = layer('portes');
  const furniture = layer('mobilier'), foreground = layer('occlusion'), flames = layer('flammes');
  const tomeLayer = layer('tome');
  const gates: Group[] = [];
  const paintedLamps: Array<{ mount: Group; support: Mesh<BufferGeometry, MeshBasicMaterial>; ember: Group; halo: Sprite }> = [];
  const lights: Array<{ glow: Sprite; flame: Mesh }> = [];
  const sides: Array<{ index: number; art: Group[] }> = [];
  const pillars: Array<{ root: Group; bounds: Box3; materials: { value: Material; alphaTest: number }[]; opacity: number }> = [];

  function lamp(parent: Group, x: number, y: number, z: number) {
    const mount = add(parent, new Group(), x, y, z);
    box(mount, 0, -.17, 0, .26, .12, .26, gold);
    box(mount, 0, -.041, 0, .09, .19, .09, 0xffcd86);
    const material = new SpriteMaterial({ map: soft, color: 0xff9a32, transparent: true,
      depthWrite: false, blending: AdditiveBlending });
    materials.add(material);
    const glow = add(mount, new Sprite(material), 0, .16, .03);
    glow.scale.setScalar(1.7);
    const flame = add(mount, tracked(sphere, new MeshBasicMaterial({ color: 0xfff0a8 })), 0, .155, 0);
    lights.push({ glow, flame });
  }
  function readingLamp(x: number, z: number, h: number, facesInward: -1 | 1) {
    const mount = add(furniture, new Group(), x, .025, z);
    mount.name = 'palier-reading-lamp';
    // The asymmetric illustration is anchored under its foot, not its shade.
    const width = h * 228 / 463;
    const support = card(mount, maps.paintedLamp, facesInward * .11 * width, h / 2, 0, width, h,
      { toneMapped: false, alphaTest: .40 });
    support.scale.x = facesInward;
    const ember = add(mount, new Group(), facesInward * .36 * width, h * .79, .035);
    ember.name = 'palier-reading-lamp-light';
    card(ember, maps.paintedFlame, 0, 0, .009, .10, .12, { toneMapped: false, alphaTest: .36 });
    const m = new SpriteMaterial({ map: soft, color: 0xffa04e, transparent: true,
      depthWrite: false, blending: AdditiveBlending, toneMapped: false });
    materials.add(m);
    const halo = add(ember, new Sprite(m), 0, 0, .027);
    halo.scale.setScalar(1.7);
    paintedLamps.push({ mount, support, ember, halo });
    ground(flames, soft, x, .028, z, 3.8, 3.8,
      { transparent: true, opacity: .27, depthWrite: false, alphaTest: 0, color: 0xff8837, blending: AdditiveBlending });
  }
  function occluder(parent: Group, name: string) {
    const object = add(parent, new Group());
    object.name = name;
    pillars.push({ root: object, bounds: new Box3(), materials: [], opacity: 1 });
    return object;
  }

  const sky = add(group, new HemisphereLight(0xffe6d9, 0x8977c0, 1.35));
  const keyLight = add(group, new DirectionalLight(0xffdaae, 2), -4, 9, 7);
  const [width, depth] = implantation.diorama.solXZ as [number, number];
  const halfDepth = depth / 2;
  for (const [y, h, w, d, c] of [
    [-.8, 1.54, width, depth, base], [-.12, .1, width + .13, depth + .13, gold],
    [-1.42, .09, width + .14, depth + .14, gold], [-1.64, .25, width - .3, depth - .3, stone],
  ] as const) box(floor, 0, y, 0, w, h, d, c);
  for (const x of [-9, -3, 3, 9]) for (const z of [-7.5, -2.5, 2.5, 7.5])
    ground(floor, 'marble', x, 0, z, 6, 5);
  ground(floor, 'inlay', 0, .012, 0, 10.3, 12.5, { color: 0xc2b0bc });
  const stair = implantation.diorama.escalier;
  for (let i = 0; i < stair.marches; i++) {
    const y = -i * stair.hauteur, z = halfDepth + stair.profondeur * i;
    box(steps, 0, y - .13, z + .16, stair.largeur, .25, stair.profondeur + .025, stone);
    box(steps, 0, y - .036, z + .34, stair.largeur + .03, .046, .045, gold);
  }
  for (let i = 0; i < 3; i++) {
    const d = 3.45 - i * .49;
    box(steps, 0, .1 + i * .2, -halfDepth + d / 2, 8.4 - i * .64, .2, d, stone);
    box(steps, 0, .18 + i * .2, -halfDepth + d, 8.41 - i * .64, .043, .05, gold);
  }

  const height = implantation.diorama.hauteurMur;
  for (const index of [-1, 0, 1] as const) {
    const wall = add(walls, new Group()), decor = add(furniture, new Group());
    const fixtures = add(flames, new Group()), columns = add(foreground, new Group());
    const art = [wall, decor, fixtures, columns];
    for (const item of art) item.rotation.y = -index * Math.PI / 2;
    sides.push({ index, art });
    const back = index === 0;
    const d = back ? halfDepth : width / 2, span = back ? width : depth;
    box(wall, 0, height / 2, -d - .18, span + .28, height, .32, base);
    for (const tile of [-1, 0, 1])
      card(wall, index === 1 ? 'alcoves' : 'wainscot', tile * span / 3, height / 2, -d + .01, span / 3 + .01, height);
    for (const y of [.15, height - .12, height + .06])
      box(wall, 0, y, -d, span + .24, .12, .32, y > height ? stone : gold);
    for (const t of [-1, -.6667, -.3333, 0, .3333, .6667, 1]) {
      if (back && t === 0) continue;
      const x = back && Math.abs(Math.abs(t) - .6667) < 1e-4 ? Math.sign(t) * 9.83 : t * span / 2;
      const column = occluder(columns, `pilier-${index}-${t}`);
      box(column, x, height / 2, -d + .11, .47, height, .47, stone);
      card(column, 'pillar', x, height / 2, -d + .36, .88, height + .02);
      for (const y of [.2, height - .15]) box(column, x, y, -d + .12, .84, .16, .78, gold);
    }
    if (index !== 0) {
      // The side groups rotate out with their walls during the orbit. Convert
      // the authored room coordinates to local space without re-spacing props.
      for (const prop of PALIER_FURNITURE) {
        if (Math.sign(prop.x) !== index) continue;
        const x = index * prop.z, z = -index * prop.x;
        const yaw = prop.yaw + index * Math.PI / 2;
        cut(decor, prop.art, x, .015, z, prop.height, yaw);
        if (prop.art !== 'library') {
          const footprint = shadow(decor, x, z, prop.art === 'bench' ? 3.5 : 2.7, 1.5);
          footprint.rotateZ(yaw);
        }
      }
      for (const z of PALIER_SIDE_LIGHTS[index]) lamp(fixtures, index * z, 3.55, -d + .67);
    }
  }

  const backWall = sides.find(side => side.index === 0)!.art[0]!;
  for (const [i, door] of implantation.diorama.portes.entries()) {
    const [x, y, z] = door.xyz as [number, number, number];
    box(backWall, x, 1.96, z - .18, 3.1, 3.92, .17, 0x0d0915);
    for (const jamb of [-1, 1]) box(backWall, x + jamb * 1.65, 2, z + .01, .24, 4, .5, stone);
    box(backWall, x, 4.09, z + .01, 3.8, .28, .52, stone);
    box(backWall, x, 4.24, z + .01, 3.87, .07, .55, gold);
    const gate = add(doors, new Group(), x, y, z);
    gate.name = door.nom;
    gates.push(gate);
    for (const side of [-1, 1]) {
      const hinge = add(gate, new Group(), side * 1.55, 0, 0);
      card(hinge, side < 0 ? 'leftLeaf' : 'rightLeaf', -side * .777, 1.97, 0, 1.554, 3.94);
    }
    const sign = i === 0 ? -1 : 1;
    readingLamp(sign * 4.68, -8.35, 2.75, i === 0 ? 1 : -1);
    for (let railIndex = 0; railIndex < 3; railIndex++)
      card(occluder(foreground, `rampe-${sign}-${railIndex}`), 'rail', sign * (4.5 + 3 * railIndex), .76, 9.95, 3.04, 1.52);
    const post = occluder(foreground, `poteau-${sign}`);
    box(post, sign * 3.35, .2, 10, .78, 3.35, .78, stone);
    for (const plinthY of [0, 1.74]) box(post, sign * 3.35, plinthY, 10, .89, .12, .89, gold);
    lamp(flames, sign * 3.35, 2.01, 10);
  }

  const tome = createPalierTome(tomeTextures);
  add(tomeLayer, tome.root, PALIER_TOME.x, PALIER_TOME.y, PALIER_TOME.z);
  tome.root.scale.setScalar(PALIER_TOME.width);
  shadow(tomeLayer, 0, PALIER_TOME.z, 5, 2, .619);

  // Independent material instances allow one overlapping pillar to fade
  // without affecting another pillar or the furniture sharing the base material.
  group.updateMatrixWorld(true);
  for (const pillar of pillars) {
    pillar.bounds.setFromObject(pillar.root);
    pillar.root.traverse(object => {
      if (!(object instanceof Mesh) || Array.isArray(object.material)) return;
      const clone = object.material.clone();
      object.material = clone;
      materials.add(clone);
      pillar.materials.push({ value: clone, alphaTest: clone.alphaTest });
    });
  }

  const direction = new Vector3(), targetVector = new Vector3(), intersection = new Vector3();
  const ray = new Ray();
  const opening = [0, 0];
  let disposed = false;
  return {
    group,
    tomeRoot: tome.root,
    update(camera: Camera, dt: number, time: number, lit: boolean, requested: readonly [number, number], targets: readonly OcclusionTarget[]) {
      if (disposed) return;
      camera.getWorldDirection(direction).negate();
      const yaw = Math.atan2(direction.x, direction.z);
      for (const { index, art } of sides) {
        const visible = Math.cos(yaw + index * Math.PI / 2) > -.29;
        for (const item of art) item.visible = visible;
      }
      doors.visible = backWall.visible;
      for (const [i, gate] of gates.entries()) {
        const current = MathUtils.lerp(opening[i] ?? 0, requested[i] ?? 0, dt > 0 ? 1 - Math.exp(-7 * dt) : 1);
        opening[i] = current;
        gate.children.forEach((hinge, side) => { hinge.rotation.y = (side ? 1 : -1) * 1.46 * current; });
      }
      tome.root.rotation.y = yaw;
      tome.update(Math.cos(yaw) < 0 ? 'dos' : 'face', 0);
      sky.intensity = lit ? 1.35 : .8;
      keyLight.intensity = lit ? 2 : 1.2;
      flames.visible = lit;
      for (const { mount, support, ember, halo } of paintedLamps) {
        mount.rotation.y = yaw;
        support.material.color.setScalar(lit ? 1 : .68);
        ember.visible = lit;
        halo.material.opacity = .76 + .08 * Math.sin(time * 8);
      }
      lights.forEach(({ glow, flame }, i) => {
        const pulse = .88 + .09 * Math.sin(time * 8 + i * 12) + .045 * Math.sin(time * 14 + i);
        glow.material.opacity = pulse;
        flame.scale.set(1, pulse * 2.35, 1);
      });

      ray.origin.copy(camera.position);
      for (const pillar of pillars) {
        const isOcclusion = pillar.root.parent?.visible && targets.some(target => {
          const distance = targetVector.set(target.x, target.y, target.z).sub(ray.origin).length();
          ray.direction.copy(targetVector).normalize();
          return ray.intersectBox(pillar.bounds, intersection) !== null
            && intersection.distanceTo(ray.origin) + .2 < distance;
        });
        pillar.opacity = MathUtils.lerp(pillar.opacity, isOcclusion ? .15 : 1, dt > 0 ? 1 - Math.exp(-11 * dt) : 1);
        for (const { value, alphaTest } of pillar.materials) {
          value.opacity = pillar.opacity > .995 ? 1 : pillar.opacity;
          // Keep the original painted cutout as its opacity drops. A fixed
          // alpha test would instead make the entire pillar pop out at .28.
          value.alphaTest = alphaTest * value.opacity;
          value.transparent = value.opacity < 1;
          value.depthWrite = !value.transparent;
        }
      }
    },
    dispose() {
      if (disposed) return;
      disposed = true;
      tome.dispose();
      disposePalierTomeTextures(tomeTextures);
      Object.values(maps).forEach(map => map.dispose());
      soft.dispose();
      geometry.forEach(item => item.dispose());
      materials.forEach(item => item.dispose());
      group.removeFromParent();
      group.clear();
    },
  };
}

export type PalierDioramaArt = Awaited<ReturnType<typeof loadPalierDioramaArt>>;
