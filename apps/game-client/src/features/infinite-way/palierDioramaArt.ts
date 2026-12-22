import {
  AdditiveBlending, Box3, BoxGeometry, CanvasTexture, DirectionalLight, DoubleSide,
  Group, HemisphereLight, MathUtils, Mesh, MeshBasicMaterial, MeshStandardMaterial,
  PlaneGeometry, Ray, Sprite, SpriteMaterial, SRGBColorSpace, TextureLoader,
  Vector3, type BufferGeometry, type Camera, type Material, type Object3D, type Texture,
} from 'three';
import { explorationScale } from './spatial/spatialRoomProfile';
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
import stairRise from '../../assets/palier/painted/marche-contremarche.webp';
import stairTread from '../../assets/palier/painted/marche-giron.webp';
import stairStone from '../../assets/palier/painted/marche-pierre.webp';
import columnCapital from '../../assets/palier/painted/pilier-chapiteau.webp';
import columnBase from '../../assets/palier/painted/pilier-socle.webp';
import lantern from '../../assets/palier/painted/lanterne.webp';
import hangingLantern from '../../assets/palier/painted/suspension.webp';
import doorLintel from '../../assets/palier/painted/portail-linteau.webp';
import doorJamb from '../../assets/palier/painted/portail-montant.webp';
import { framePaintedFlames, paintedExplorationUrls, createPaintedIslandRim } from './paintedExplorationModules';
import implantation from '../../assets/palier/implantation.json';
import { createPalierTome, disposePalierTomeTextures, loadPalierTomeTextures } from '../side-battle/palierTome';
import { PALIER_FURNITURE, PALIER_SIDE_LIGHTS, PALIER_TOME } from './palierDioramaLayout';

const urls = { alcoves, bench, rightLeaf, leftLeaf, library, desk, inlay, wainscot, marble, pillar, rail, paintedLamp, paintedFlame: paintedExplorationUrls.flames, stairRise, stairTread,
  stairStone, columnCapital, columnBase, lantern, hangingLantern, doorLintel, doorJamb, rimStone: paintedExplorationUrls.stone, rimCorner: paintedExplorationUrls.corner, rimOrnament: paintedExplorationUrls.ornament };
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
  const stairFront = new MeshBasicMaterial({ map: maps.stairRise, toneMapped: false });
  const stairTop = new MeshBasicMaterial({ map: maps.stairTread, toneMapped: false });
  const stairSide = new MeshBasicMaterial({ map: maps.stairStone, toneMapped: false, color: 0xcbbfbd });
  for (const material of [stairFront, stairTop, stairSide]) materials.add(material);
  // Faces from the flat bands of the painted steps, on the original slabs:
  // +X, −X, +Y, −Y, +Z (the leading edge), −Z.
  const stairMaterials = [stairSide, stairSide, stairTop, stairSide, stairFront, stairSide];
  function step(x: number, y: number, z: number, width: number, height: number, depth: number) {
    geometry.add(cube);
    const volume = add(steps, new Mesh(cube, stairMaterials), x, y, z);
    volume.name = 'palier-painted-step';
    volume.scale.set(width, height, depth);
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
  const fixtures: Array<{
    mount: Group; support: Mesh<BufferGeometry, MeshBasicMaterial>; ember: Group; halo: Sprite; followYaw: boolean;
  }> = [];
  const sides: Array<{ index: number; art: Group[] }> = [];
  const pillars: Array<{ root: Group; bounds: Box3; materials: { value: Material; alphaTest: number }[]; opacity: number }> = [];

  function paintedLight(mount: Group, support: Mesh<BufferGeometry, MeshBasicMaterial>,
    emberX: number, emberY: number, followYaw = false) {
    const ember = add(mount, new Group(), emberX, emberY, .055);
    ember.name = 'palier-light-ember';
    card(ember, maps.paintedFlame, 0, 0, .009, .10, .12, { toneMapped: false, alphaTest: .36 });
    const m = new SpriteMaterial({ map: soft, color: 0xff9a32, transparent: true,
      depthWrite: false, blending: AdditiveBlending, toneMapped: false });
    materials.add(m);
    const halo = add(ember, new Sprite(m), 0, 0, .027);
    halo.scale.setScalar(1.7);
    fixtures.push({ mount, support, ember, halo, followYaw });
    return ember;
  }
  function wallLamp(parent: Group, x: number, y: number, z: number) {
    const mount = add(parent, new Group(), x, y, z);
    mount.name = 'palier-hanging-lamp';
    // The top cap sits closer to the wall; its chain and shade remain visible
    // when the flames are off. Keep the light at the old palette/height.
    const support = card(mount, maps.hangingLantern, 0, .74, -.12, .76, 1.52,
      { toneMapped: false, alphaTest: .40 });
    support.rotation.x = -.20;
    paintedLight(mount, support, 0, .13);
  }
  function entranceLantern(x: number, z: number) {
    const mount = add(furniture, new Group(), x, 2.01, z);
    mount.name = 'palier-entrance-lantern';
    const support = card(mount, maps.lantern, 0, .19, 0, .51, .38, { toneMapped: false, alphaTest: .40 });
    paintedLight(mount, support, 0, .11, true);
  }
  function readingLamp(x: number, z: number, h: number, facesInward: -1 | 1) {
    const mount = add(furniture, new Group(), x, .025, z);
    mount.name = 'palier-reading-lamp';
    // The asymmetric illustration is anchored under its foot, not its shade.
    const width = h * 228 / 463;
    const support = card(mount, maps.paintedLamp, facesInward * .11 * width, h / 2, 0, width, h,
      { toneMapped: false, alphaTest: .40 });
    support.scale.x = facesInward;
    paintedLight(mount, support, facesInward * .36 * width, h * .79, true).name = 'palier-reading-lamp-light';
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
  const rim = createPaintedIslandRim({
    stone: maps.rimStone, corner: maps.rimCorner, ornament: maps.rimOrnament,
  }, width, depth, -.8, 1.45);
  floor.add(rim.group);
  for (const [y, h, w, d, c] of [
    [-.8, 1.54, width, depth, base], [-.12, .1, width + .13, depth + .13, gold],
    [-1.42, .09, width + .14, depth + .14, gold], [-1.64, .25, width - .3, depth - .3, stone],
  ] as const) box(floor, 0, y, 0, w, h, d, c);
  // Five courses keep the stone grain close to its original world density.
  const courses = 5;
  const w = width / courses, d = depth / courses;
  for (let col = 0; col < courses; col++) for (let row = 0; row < courses; row++)
    ground(floor, 'marble', (col + .5) * w - width / 2, 0, (row + .5) * d - halfDepth, w, d);
  ground(floor, 'inlay', 0, .012, 0, 10.3, 12.5, { color: 0xc2b0bc });
  const stair = implantation.diorama.escalier;
  for (let i = 0; i < stair.marches; i++) {
    const y = -i * stair.hauteur, z = halfDepth + stair.profondeur * i;
    step(0, y - .13, z + .16, stair.largeur, .25, stair.profondeur + .025);
  }
  for (let i = 0; i < 3; i++) {
    const d = 3.45 - i * .49;
    step(0, .1 + i * .2, -halfDepth + d / 2, 8.4 - i * .64, .2, d);
  }

  const height = implantation.diorama.hauteurMur;
  for (const index of [-1, 0, 1] as const) {
    const wall = add(walls, new Group()), decor = add(furniture, new Group());
    const columns = add(foreground, new Group());
    const art = [wall, decor, columns];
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
      for (const [texture, y, h, finish] of [
        [maps.columnBase, .215, .43, 'socle'],
        [maps.columnCapital, height - .21, .42, 'chapiteau'],
      ] as const) {
        const z = -d + .12;
        box(column, x, y, z, .84, h, .78, stone);
        const bands = card(column, texture, x, y, z + .392, .84, h, { toneMapped: false, alphaTest: .4 });
        bands.name = 'palier-column-' + finish;
        for (const side of [-1, 1]) {
          const face = card(column, texture, x + .422 * side, y, z, .78, h,
            { toneMapped: false, alphaTest: .4, color: 0xc5babc });
          face.rotation.y = side * Math.PI / 2;
        }
      }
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
      for (const z of PALIER_SIDE_LIGHTS[index]) wallLamp(decor, index * z, 3.55, -d + .67);
    }
  }

  const backWall = sides.find(side => side.index === 0)!.art[0]!;
  for (const [i, door] of implantation.diorama.portes.entries()) {
    const [x, y, z] = door.xyz as [number, number, number];
    box(backWall, x, 1.96, z - .18, 3.1, 3.92, .17, 0x0d0915);
    for (const jamb of [-1, 1]) {
      box(backWall, x + jamb * 1.65, 2, z + .01, .24, 4, .5, stone);
      card(backWall, maps.doorJamb, x + jamb * 1.65, 2, z + .264, .32, 4,
        { toneMapped: false, alphaTest: .40 }).name = 'palier-door-painted-jamb';
    }
    box(backWall, x, 4.11, z + .01, 3.8, .32, .52, stone);
    card(backWall, maps.doorLintel, x, 4.11, z + .273, 3.87, .34,
      { toneMapped: false, alphaTest: .40 }).name = 'palier-door-painted-lintel';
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
    entranceLantern(sign * 3.35, 10);
  }

  const tome = createPalierTome(tomeTextures);
  add(tomeLayer, tome.root, PALIER_TOME.x, PALIER_TOME.y, PALIER_TOME.z);
  tome.root.scale.setScalar(PALIER_TOME.width / explorationScale(true));
  shadow(tomeLayer, 0, PALIER_TOME.z, 5 / explorationScale(true), 2 / explorationScale(true), .619);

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
  let flameTime = 0;
  framePaintedFlames(maps.paintedFlame);
  return {
    group,
    tomeRoot: tome.root,
    update(camera: Camera, dt: number, _time: number, lit: boolean, requested: readonly [number, number], targets: readonly OcclusionTarget[]) {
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
      if (dt > 0) flameTime += dt;
      framePaintedFlames(maps.paintedFlame, flameTime);
      fixtures.forEach(({ mount, support, ember, halo, followYaw }, i) => {
        if (followYaw) mount.rotation.y = yaw;
        support.material.color.setScalar(lit ? .88 : .56);
        ember.visible = lit;
        halo.material.opacity = .76 + .08 * Math.sin(flameTime * 8 + i * 12);
      });

      // Pillar bounds are baked in the original diorama coordinates.
      ray.origin.copy(camera.position).divideScalar(group.scale.x);
      for (const pillar of pillars) {
        const isOcclusion = pillar.root.parent?.visible && targets.some(target => {
          const distance = targetVector.set(target.x, target.y, target.z).divideScalar(group.scale.x).sub(ray.origin).length();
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
      rim.dispose();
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
