import {
  BoxGeometry, CircleGeometry, ConeGeometry, CylinderGeometry, Group, IcosahedronGeometry, InstancedMesh,
  Matrix4, Mesh, MeshBasicMaterial, MeshStandardMaterial, TorusGeometry, type Material,
  PerspectiveCamera,
} from 'three';
import { applyCelLighting } from '../../shared/graphics/celLighting';
import { HALL_DECOR_ASPECT, type HallDoorAnchor } from './hallDecor';
import { frameHallInterior, hallDoorThreshold } from './hallInterior';
import { ISLAND_PALETTE as c } from './islandDecor';

type XYZ = [number, number, number];
type Shape = 'circle' | 'box' | 'rod' | 'cone' | 'rock' | 'ring';

export const frameIslandInterior = frameHallInterior;
export const ISLAND_BATTLE_SCALE = 1.12;

/** The same terrace serves both travel and battle. Placement of interactive
 * waypoints stays authoritative in the graph; only the real doors use anchors. */
export function createIslandInterior(doors: readonly HallDoorAnchor[] = []) {
  const group = new Group();
  group.name = 'Île · terrasse des essais';
  const geometry = {
    circle: new CircleGeometry(1, 32),
    box: new BoxGeometry(),
    rod: new CylinderGeometry(.48, .5, 1, 8),
    cone: new ConeGeometry(.5, 1, 7),
    rock: new IcosahedronGeometry(.5, 0),
    ring: new TorusGeometry(1, .105, 5, 24, Math.PI),
  };
  const materials = new Map<string, Material>();
  const instanced: InstancedMesh[] = [];
  function paint(color: string, light = false) {
    const key = color + (light ? ':flat' : '');
    if (!materials.has(key)) materials.set(key, light ? new MeshBasicMaterial({ color })
      : new MeshStandardMaterial({ color, roughness: .88, flatShading: true }));
    return materials.get(key)!;
  }
  function piece(parent: Group, shape: Shape, color: string, position: XYZ, size: XYZ, light = false) {
    const mesh = new Mesh(geometry[shape], paint(color, light));
    mesh.position.set(...position);
    mesh.scale.set(...size);
    parent.add(mesh);
    return mesh;
  }
  function section(name: string) {
    const result = new Group();
    result.name = name;
    group.add(result);
    return result;
  }

  const water = section('Mer et falaises');
  piece(water, 'box', c.sea, [0, -3.4, -26], [185, .3, 150], true);
  piece(water, 'box', '#4b9697', [0, -3.236, -48], [160, .025, 37], true);
  piece(water, 'box', '#76aaa3', [0, -3.227, -64], [155, .021, 16], true);
  for (let i = 0; i < 13; i++) {
    const x = Math.sin(i * 42.6) * 44;
    const z = -18 - i * 3.45;
    piece(water, 'box', i % 2 ? '#9eb6a1' : '#6aa6a2', [x, -3.19, z], [2 + i * .83, .02, .10], true);
  }
  for (const [x, z, s] of [[-25, -39, 13], [-41, -48, 23], [30, -47, 21], [45, -54, 17]] as const) {
    piece(water, 'rock', '#508184', [x, -.2, z], [s * 1.62, s * .47, s], true);
    piece(water, 'rock', '#789b91', [x + 1, .3, z], [s * 1.1, s * .43, s * .82], true).rotation.y = .3;
  }
  // The keeper's silhouette and lighthouse share the same warm lantern trait.
  const phare = new Group();
  phare.name = 'Phare de l’Île';
  phare.position.set(-25.5, 1.8, -39.5);
  water.add(phare);
  piece(phare, 'rod', '#d2c49e', [0, 2.45, 0], [1.32, 4.9, 1.32]);
  piece(phare, 'rod', '#b86d59', [0, 2.88, 0], [1.36, .86, 1.36]);
  piece(phare, 'rod', c.deep, [0, 4.95, 0], [1.64, .26, 1.64]);
  piece(phare, 'rod', c.gold, [0, 5.4, 0], [.98, .67, .98], true);
  piece(phare, 'cone', c.deep, [0, 5.96, 0], [1.44, .68, 1.44]);
  const sun = piece(water, 'circle', '#ffe8ad', [-19, 9.5, -63], [3.8, 3.8, 1], true);
  (sun.material as MeshBasicMaterial).fog = false;
  for (const [x, y, z, width] of [[-22, 8.5, -46, 7], [5, 6.2, -42, 8], [16, 11.4, -45, 10.5]] as const) {
    piece(water, 'rock', '#c4cbb0', [x, y, z], [width, 1.12, .48], true).rotation.z = .028;
    piece(water, 'rock', '#b0c1ae', [x + width * .36, y - .27, z + .08], [width * .53, .58, .48], true);
  }

  const floor = section('Dallage calcaire et piste des essais');
  // A segmented slab avoids an enormous triangle crossing the near plane of
  // the forward camera at a shallow angle below the fine masonry.
  for (let z = -11.2; z < 12; z += 1.64) {
    piece(floor, 'box', c.deep, [0, -.52, z], [24.8, .89, 1.64]);
  }
  const tones = [c.stone, '#bac0a7', '#a2b3a3', '#abb39d'];
  const batches = tones.map(() => [] as Matrix4[]);
  for (let x = -7; x <= 7; x++)
    for (let z = -7; z <= 8; z++)
      batches[(x * x + z * z + z + 128) % tones.length]!.push(
        new Matrix4().makeScale(1.59, .10, 1.59).setPosition(x * 1.64, -.065, z * 1.64));
  batches.forEach((batch, index) => {
    const tiles = new InstancedMesh(geometry.box, paint(tones[index]!), batch.length);
    batch.forEach((transform, i) => tiles.setMatrixAt(i, transform));
    instanced.push(tiles);
    floor.add(tiles);
  });
  // Low inlaid race stripes and engraved markers never occlude unit silhouettes.
  piece(floor, 'box', '#396d70', [0, .003, 1.9], [5.4, .014, 23.8]);
  for (const sign of [-1, 1]) {
    piece(floor, 'box', '#bb8d57', [sign * 2.64, .014, 1.9], [.075, .017, 23.77]);
    piece(floor, 'box', '#a8cabe', [sign * 2.36, .014, 1.9], [.04, .011, 23.75]);
  }
  for (let z = -8.7; z <= 13; z += 1.75) {
    piece(floor, 'box', '#78a99b', [0, .015, z], [.44, .012, .44]).rotation.y = Math.PI / 4;
    piece(floor, 'box', '#d2b37a', [0, .024, z], [.17, .013, .17]).rotation.y = Math.PI / 4;
  }

  const rails = section('Balustrades de la terrasse');
  const railHeights = [.2, .95];
  for (const sign of [-1, 1]) {
    for (const height of railHeights) piece(rails, 'box', height < .5 ? c.shadow : c.lightStone,
      [sign * 11.85, height, 1.1], [.28, .17, 26.2]);
    for (let z = -11.6; z < 14; z += 2.02) {
      piece(rails, 'rod', c.stone, [sign * 11.85, .55, z], [.30, .98, .30]);
      if ((Math.round(z + 12) % 4) < 2) piece(rails, 'box', c.brass, [sign * 11.85, 1.02, z], [.51, .08, .51]);
    }
  }

  const dressing = section('Jardins, fanions et feu de guet');
  const cutaway: Group[] = [];
  function lantern(parent: Group, x: number, floorY: number, z: number) {
    piece(parent, 'rod', c.shadow, [x, floorY + .61, z], [.19, 1.22, .19]);
    piece(parent, 'rod', c.brass, [x, floorY + 1.27, z], [.34, .12, .34]);
    piece(parent, 'rock', c.gold, [x, floorY + 1.52, z], [.35, .50, .35], true);
    piece(parent, 'cone', c.brass, [x, floorY + 1.84, z], [.62, .25, .62]);
  }
  for (const sign of [-1, 1]) {
    const shore = new Group();
    shore.name = sign > 0 ? 'Mobilier du bord est' : 'Mobilier du bord ouest';
    dressing.add(shore);
    if (sign > 0) cutaway.push(shore);
    for (const z of [-8.4, -.4, 6.4]) {
      lantern(shore, sign * 8.6, 0, z);
      piece(shore, 'rod', c.lightStone, [sign * 9.9, .26, z + .78], [1.35, .53, 1.35]);
      piece(shore, 'rod', c.deep, [sign * 9.9, .54, z + .78], [1.31, .035, 1.31]);
      for (let index = 0; index < 3; index++) piece(shore, 'rock', index % 2 ? c.needle : c.pine,
        [sign * (9.9 + (index - 1) * .19), .75 + index * .11, z + .84], [.80, .57, .79]);
    }
    const bx = sign * 6.3;
    piece(shore, 'box', c.brass, [bx, .48, 8.9], [2.4, .19, .76]);
    piece(shore, 'box', c.enamel, [bx, .83, 9.24], [2.4, .36, .12]);
    for (const x of [bx - .86, bx + .86]) piece(shore, 'box', c.shadow, [x, .23, 8.9], [.25, .46, .63]);
    for (const z of [-6.4, 3.45]) {
      const px = sign * 10.96;
      const pine = piece(shore, 'rod', c.brass, [px, 1.2, z], [.27, 2.4, .27]);
      pine.rotation.z = .055 * sign;
      for (const [i, sc] of [1, .75, .51].entries()) {
        const canopy = piece(shore, 'cone', i === 1 ? c.needle : c.pine, [px + sign * .15 * i, 1.96 + .52 * i, z],
          [2.28 * sc, 1.28, 1.55 * sc]);
        canopy.rotation.z = -.15 * sign;
      }
    }
  }

  const rear = section('Belvédère et passages d’essai');
  // Match each actual exit threshold in the canonical camera. Both WebGL and
  // the rectified SVG/HTML use the same normalized x/y anchors.
  const camera = new PerspectiveCamera();
  frameIslandInterior(camera, HALL_DECOR_ASPECT * 100, 100);
  const gates = doors.map(anchor => ({ anchor, threshold: hallDoorThreshold(camera, anchor) }));
  const landingY = gates[0]?.threshold.y ?? 1.37;
  for (let i = 0; i < 4; i++) {
    const y = (i + 1) * landingY / 4;
    piece(rear, 'box', i === 3 ? c.lightStone : c.stone, [0, y / 2, -9.84 - i * .57],
      [20.4, y, .63]);
    piece(rear, 'box', c.brass, [0, y + .022, -9.55 - i * .57], [20.4, .04, .042]);
  }
  piece(rear, 'box', c.lightStone, [0, landingY / 2, -12.56], [20.4, landingY, 2.18]);
  for (const [x, poleColor] of [[-8.6, '#488480'], [8.6, '#b26053']] as const) {
    lantern(rear, x, landingY, -12.47);
    piece(rear, 'rod', c.brass, [x, landingY + 2.12, -12.95], [.10, 4.24, .10]);
    piece(rear, 'box', poleColor, [x - Math.sign(x) * .65, landingY + 3.75, -12.95], [1.25, .69, .08]);
    piece(rear, 'box', c.brass, [x - Math.sign(x) * .65, landingY + 3.47, -12.89], [1.25, .058, .027]);
  }
  for (const { anchor, threshold } of gates) {
    const arch = new Group();
    arch.name = 'passage:' + anchor.id;
    arch.position.copy(threshold);
    rear.add(arch);
    piece(arch, 'box', c.shadow, [0, .038, .16], [2.61, .075, .79]).name = 'threshold';
    for (const side of [-1, 1]) {
      piece(arch, 'box', c.stone, [side * 1.18, .98, -.07], [.39, 1.96, .39]);
      piece(arch, 'box', c.lightStone, [side * 1.18, .16, -.07], [.55, .28, .49]);
      piece(arch, 'box', c.brass, [side * 1.18, 1.87, .165], [.40, .12, .08]);
    }
    piece(arch, 'ring', c.lightStone, [0, 1.94, -.05], [1.18, 1.13, 1.32]);
    piece(arch, 'ring', c.brass, [0, 1.94, .12], [1.18, 1.13, .50]);
    piece(arch, 'rock', c.gold, [0, 3.04, .20], [.24, .37, .22], true);
  }
  applyCelLighting(group);
  return {
    group,
    cutAwayNearSide() { cutaway.forEach(object => { object.visible = false; }); },
    dispose() {
      instanced.forEach(mesh => mesh.dispose());
      Object.values(geometry).forEach(shape => shape.dispose());
      materials.forEach(color => color.dispose());
    },
  };
}

export function createIslandBattleStage(doors: readonly HallDoorAnchor[]) {
  const stage = createIslandInterior(doors);
  // Swing across the terrace while leaving the belvédère in shot. The
  // formation camera and fighter coordinates remain independent of decor.
  stage.group.rotation.y = -.48;
  stage.group.scale.setScalar(ISLAND_BATTLE_SCALE);
  stage.group.position.set(.9, -.029, 2.8);
  stage.cutAwayNearSide();
  stage.group.updateMatrixWorld(true);
  return stage;
}
