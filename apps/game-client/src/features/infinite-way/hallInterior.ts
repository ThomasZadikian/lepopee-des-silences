import {
  BoxGeometry, BufferGeometry, ConeGeometry, CylinderGeometry, DoubleSide,
  Group, IcosahedronGeometry, InstancedMesh, Matrix4, Mesh, MeshStandardMaterial,
  PerspectiveCamera, PointLight, Shape, ShapeGeometry, TorusGeometry, Vector3,
} from 'three';
import { applyCelLighting } from '../../shared/graphics/celLighting';

import { finishHallHd2dMaterial, type HallSurface } from './hallHd2dMaterials';
import { HALL_VANISHING_POINT } from './hallPerspective';
import { HALL_DECOR_ASPECT, type HallDoorAnchor } from './hallDecor';
export type { HallDoorAnchor } from './hallDecor';
const cameraHeight = 5.05;
const cameraDepth = 14.2;
const rearDoorDepth = -12.43;

/** Keep all parallel tracks on the Hall's central axis; do not tilt verticals. */
export function frameHallInterior(camera: PerspectiveCamera, width: number, height: number) {
  camera.position.set(0, cameraHeight, cameraDepth);
  camera.rotation.set(0, 0, 0);
  camera.fov = 42;
  camera.setViewOffset(width, height,
    width * (.5 - HALL_VANISHING_POINT.x / 100), height * (.5 - HALL_VANISHING_POINT.y / 100),
    width, height);
  camera.updateMatrixWorld();
}

export function hallDoorThreshold(camera: PerspectiveCamera, anchor: HallDoorAnchor) {
  const sightLine = new Vector3(anchor.x / 50 - 1, 1 - anchor.y / 50, .5)
    .unproject(camera)
    .sub(camera.position);
  return sightLine.multiplyScalar((rearDoorDepth - camera.position.z) / sightLine.z).add(camera.position);
}

type XYZ = [number, number, number];
type Part = 'box' | 'rod' | 'cone' | 'bowl' | 'orb' | 'ring';

export function createHallInterior(exitAnchors: readonly HallDoorAnchor[] = [], hd2d = false) {
  const hall = new Group();
  hall.name = 'Hall · salon du seuil';
  const geometry: Record<Part, BufferGeometry> = {
    box: new BoxGeometry(),
    rod: new CylinderGeometry(.48, .5, 1, 10),
    cone: new ConeGeometry(.5, 1, 7),
    bowl: new CylinderGeometry(.5, .34, 1, 10),
    orb: new IcosahedronGeometry(.5, 0),
    ring: new TorusGeometry(.5, .022, 5, 44),
  };
  const supplemental: BufferGeometry[] = [];
  const instances: InstancedMesh[] = [];
  const palette = new Map<string, MeshStandardMaterial>();
  const roomFromWorld = new Matrix4();
  function paint(color: string, light = 0) {
    const key = color + ':' + light;
    if (!palette.has(key)) palette.set(key, new MeshStandardMaterial({
      color, side: DoubleSide, roughness: .88, flatShading: true,
      emissive: light ? color : '#000000', emissiveIntensity: light,
    }));
    return palette.get(key)!;
  }
  function part(group: Group, shape: Part, color: string, xyz: XYZ, size: XYZ, glow = 0) {
    const mesh = new Mesh(geometry[shape], paint(color, glow));
    mesh.position.set(...xyz);
    mesh.scale.set(...size);
    group.add(mesh);
    return mesh;
  }
  const ivory = '#c9c6a9', highlightedIvory = '#e9d8b2', brass = '#bd9659', gold = '#e1be77';
  const jade = '#256871', teal = '#2c6067', shadow = '#164053', deep = '#123448';
  const wine = '#783853', warm = '#a65368', carpetDark = '#3e263c';

  // Floor grid and rug run along true room-space parallels and visibly converge.
  const floor = new Group();
  floor.name = 'Dalles et tapis du seuil';
  hall.add(floor);
  part(floor, 'box', shadow, [0, -.18, .4], [23.9, .34, 29]);
  const tiling = [teal, '#3c7c80', '#4b8888', '#316874'];
  const batches = tiling.map((): Matrix4[] => []);
  for (let x = -7; x <= 7; x++) {
    for (let z = -8; z <= 9; z++) {
      const index = (x + (z % 2 + 2) % 2 + 8) % 4;
      batches[index]!.push(new Matrix4().makeScale(1.57, .025, 1.57).setPosition(x * 1.6, -.002, z * 1.6));
    }
  }
  batches.forEach((batch, index) => {
    const tiles = new InstancedMesh(geometry.box, paint(tiling[index]!), batch.length);
    batch.forEach((tile, i) => tiles.setMatrixAt(i, tile));
    floor.add(tiles);
    instances.push(tiles);
  });
  const rug = new Group();
  rug.name = 'Tapis bordeaux';
  floor.add(rug);
  part(rug, 'box', carpetDark, [0, .026, 2.85], [4.78, .032, 21.7]);
  part(rug, 'box', wine, [0, .046, 2.85], [4.36, .025, 21.42]);
  for (const sign of [-1, 1]) {
    part(rug, 'box', brass, [sign * 2.22, .06, 2.85], [.065, .012, 21.44]);
    part(rug, 'box', warm, [sign * 1.93, .06, 2.85], [.081, .012, 21.44]);
    for (let z = -7.5; z < 13; z += .43) {
      part(rug, 'box', gold, [sign * 2.0, .065, z], [.09, .013, .09]).rotation.y = Math.PI / 4;
    }
  }
  for (let z = -6.1; z < 13; z += 2.3) {
    part(rug, 'box', warm, [0, .067, z], [1.32, .012, 1.32]).rotation.y = Math.PI / 4;
    part(rug, 'box', carpetDark, [0, .076, z], [1.11, .012, 1.11]).rotation.y = Math.PI / 4;
    part(rug, 'box', '#c78385', [0, .085, z], [.54, .011, .54]).rotation.y = Math.PI / 4;
    part(rug, 'box', gold, [0, .091, z], [.23, .008, .23]).rotation.y = Math.PI / 4;
    for (const sign of [-1, 1]) {
      part(rug, 'box', warm, [sign * 1.28, .065, z], [.32, .011, .32]).rotation.y = Math.PI / 4;
      part(rug, 'box', brass, [sign * 1.28, .075, z], [.115, .01, .115]).rotation.y = Math.PI / 4;
    }
  }

  const shell = new Group();
  shell.name = 'Boiseries et murs';
  hall.add(shell);
  part(shell, 'box', '#26606c', [0, 4.77, -13.1], [21, 9.54, .25]);
  part(shell, 'box', deep, [0, 9.62, .2], [21, .22, 27]);
  part(shell, 'box', shadow, [0, .55, -12.88], [21, 1.1, .2]);
  part(shell, 'box', brass, [0, 1.12, -12.73], [21, .057, .11]);
  part(shell, 'box', jade, [0, 6.54, -12.82], [21, .085, .19]);
  part(shell, 'box', gold, [0, 6.61, -12.72], [21, .034, .10]);
  const cutaway: Group[] = [];
  for (const sign of [-1, 1]) {
    const wall = new Group();
    shell.add(wall);
    if (sign > 0) cutaway.push(wall);
    const edge = sign * 10.1;
    part(wall, 'box', sign > 0 ? '#3d777a' : '#2c606c', [edge, 4.78, -.2], [.22, 9.56, 27.1]);
    part(wall, 'box', deep, [edge * .982, .62, -.2], [.24, 1.26, 27.1]);
    part(wall, 'box', brass, [edge * .971, 1.24, -.2], [.11, .064, 27.1]);
    part(wall, 'box', jade, [edge * .980, 4.63, -.2], [.23, .13, 27.1]);
    part(wall, 'box', brass, [edge * .968, 4.73, -.2], [.068, .045, 27.1]);
    part(wall, 'box', ivory, [edge * .979, 9.44, -.2], [.32, .25, 27.1]);
    for (const z of [-8.7, -2.63, 3.44]) {
      part(wall, 'box', deep, [edge * .980, 2.92, z], [.25, 2.58, 4.84]);
      part(wall, 'box', brass, [edge * .963, 2.91, z], [.06, 2.45, 4.63]);
      part(wall, 'box', teal, [edge * .949, 2.91, z], [.035, 2.22, 4.34]);
      part(wall, 'box', shadow, [edge * .944, 2.91, z], [.045, 2.07, 4.10]);
      const inlay = part(wall, 'ring', brass, [edge * .94, 2.91, z], [.92, .92, .85]);
      inlay.rotation.set(0, Math.PI / 2, Math.PI / 4);
    }
    for (const x of [3.77, 7.41]) {
      part(shell, 'box', shadow, [sign * x, 3.74, -12.85], [1.48, 4.66, .22]);
      part(shell, 'box', '#356f76', [sign * x, 3.74, -12.711], [1.38, 4.47, .12]);
      part(shell, 'box', brass, [sign * x, 3.74, -12.632], [1.20, .06, .05]);
    }
  }

  const pillars = new Group();
  pillars.name = 'Quatre piliers';
  hall.add(pillars);
  for (const z of [1.35, -6.00]) {
    for (const sign of [-1, 1]) {
      const x = sign * (z > 0 ? 5.8 : 8.31);
      const column = new Group();
      column.name = 'Pilier';
      if (sign > 0) cutaway.push(column);
      column.position.set(x, 0, z);
      pillars.add(column);
      part(column, 'box', shadow, [0, .13, 0], [1.55, .25, 1.55]);
      part(column, 'box', ivory, [0, .3, 0], [1.36, .23, 1.36]);
      part(column, 'box', brass, [0, .44, 0], [1.29, .11, 1.29]);
      part(column, 'rod', highlightedIvory, [0, .58, 0], [1.13, .23, 1.13]);
      part(column, 'rod', ivory, [0, 4.94, 0], [.905, 8.53, .905]);
      part(column, 'rod', highlightedIvory, [0, 8.55, 0], [1.02, .24, 1.02]);
      part(column, 'box', ivory, [0, 8.87, 0], [1.49, .43, 1.49]);
      part(column, 'box', brass, [0, 9.11, 0], [1.53, .085, 1.53]);
      for (let j = 0; j < 10; j++) {
        const a = j * Math.PI / 5;
        part(column, 'box', '#e3dcb9', [Math.cos(a) * .407, 4.86, Math.sin(a) * .407],
          [.054, 7.63, .054]).rotation.y = a;
      }
    }
  }

  const stairs = new Group();
  stairs.name = 'Escalier du fond';
  hall.add(stairs);
  const stairLevels = Array.from({ length: 7 }, (_, index) => {
    const z = -8.9 - .48 * index;
    return {
      stone: part(stairs, 'box', ivory, [0, 0, z - .25], [1, 1, .59]),
      carpet: part(stairs, 'box', wine, [0, 0, z - .25], [2.26, .02, .534]),
      trim: part(stairs, 'box', gold, [0, 0, z + .01], [1, .037, .045]),
    };
  });
  const landing = part(stairs, 'box', ivory, [0, 0, -12.35], [1, 1, 1.10]);
  stairs.visible = exitAnchors.length > 0;
  const doors = new Group();
  doors.name = 'Portes du fond';
  hall.add(doors);

  function archShape(width: number, spring: number, inset = 0) {
    const r = width / 2 - inset;
    const shape = new Shape();
    shape.moveTo(-r, inset); shape.lineTo(r, inset); shape.lineTo(r, spring);
    shape.absarc(0, spring, r, 0, Math.PI, false);
    shape.lineTo(-r, inset);
    const form = new ShapeGeometry(shape, 20);
    supplemental.push(form);
    return form;
  }
  const archLayers = [[0, '#927c5d', -.164], [.12, highlightedIvory, -.133],
    [.24, brass, -.114], [.32, '#173243', -.094]] as const;
  const archForms = exitAnchors.length ? archLayers.map(([inset]) => archShape(3.21, 1.97, inset)) : [];
  const portals = exitAnchors.map(anchor => {
    const portal = new Group();
    portal.name = anchor.id;
    doors.add(portal);
    for (const [index, [, color, z]] of archLayers.entries()) {
      const form = new Mesh(archForms[index]!, paint(color));
      form.position.z = z;
      portal.add(form);
    }
    part(portal, 'box', wine, [0, 1.05, -.062], [2.54, 2.09, .07]);
    part(portal, 'box', brass, [0, 1.03, -.018], [.026, 2.04, .016]);
    for (const sign of [-1, 1]) {
      part(portal, 'box', '#ac6470', [sign * .62, 1.07, -.014], [1.05, 1.82, .038]);
      part(portal, 'box', '#602f46', [sign * .62, 1.10, .016], [.91, 1.68, .027]);
      part(portal, 'box', brass, [sign * .62, .60, .036], [.77, .027, .025]);
      part(portal, 'ring', gold, [sign * .17, 1.02, .052], [.17, .17, .15], .12);
    }
    part(portal, 'box', highlightedIvory, [0, -.025, 0], [3.27, .05, .32]);
    return { anchor, portal };
  });

  // Longitudinal stone steps lead to a single landing. Its width follows the
  // projected doors rather than drawing a fixed arch behind unrelated exits.
  function placeDoors(camera: PerspectiveCamera) {
    for (const { anchor, portal } of portals) portal.position.copy(hallDoorThreshold(camera, anchor));
    if (!portals.length) return;
    const xs = portals.map(({ portal }) => portal.position.x);
    const min = Math.min(...xs), max = Math.max(...xs);
    const finalWidth = Math.max(4.28, max - min + 4.12);
    const center = (max + min) / 2;
    const height = portals[0]!.portal.position.y;
    landing.position.x = center;
    landing.position.y = height / 2;
    landing.scale.x = finalWidth;
    landing.scale.y = height;
    stairLevels.forEach(({ stone, trim, carpet }, index) => {
      const ratio = (index + 1) / stairLevels.length;
      const y = ratio * height;
      const width = 4.7 + (finalWidth - 4.7) * ratio;
      for (const mesh of [stone, trim, carpet]) mesh.position.x = center * ratio;
      stone.position.y = y / 2;
      stone.scale.x = width;
      stone.scale.y = y;
      trim.position.y = y + .02;
      trim.scale.x = width - .06;
      carpet.position.y = y + .011;
    });
  }

  const candlePins: Group[] = [];
  const wallCandlePins: Group[] = [];
  const candleLights: PointLight[] = [];
  function candle(group: Group, position: XYZ, height = .29) {
    const [x, y, z] = position;
    part(group, 'rod', brass, [x, y + .018, z], [.19, .036, .19]);
    part(group, 'rod', '#efcea0', [x, y + .05 + height / 2, z], [.091, height, .09]);
    const pin = new Group();
    pin.position.set(x, y + height + .08, z);
    group.add(pin);
    candlePins.push(pin);
    return pin;
  }
  const decor = new Group();
  decor.name = 'Lueurs et lanternes';
  hall.add(decor);
  for (const x of [-8.84, -2.05, 2.05, 8.84]) {
    part(decor, 'box', brass, [x, 2.44, -12.54], [.22, .45, .11]);
    part(decor, 'box', '#b08b51', [x, 2.35, -12.35], [.43, .066, .56]);
    wallCandlePins.push(candle(decor, [x, 2.4, -12.22], .27));
    // Keep only a small baked bounce; the visible pool is relit in the composite.
    const glow = new PointLight('#ffc58d', 1.6, 3.2, 2);
    glow.position.set(x, 2.85, -12.10);
    decor.add(glow);
    candleLights.push(glow);
  }

  const salon = new Group();
  salon.name = 'Salon de thé';
  hall.add(salon);
  const wood = '#4f3d41', woodLight = '#75484c', velvet = '#9b5268';
  const table = new Group();
  table.name = 'Grande table';
  table.position.set(-4.50, 0, -2.40);
  salon.add(table);
  part(table, 'rod', wood, [0, .66, 0], [.23, 1.13, .23]);
  part(table, 'rod', woodLight, [0, .11, 0], [.83, .12, .83]);
  part(table, 'rod', brass, [0, 1.21, 0], [1.86, .115, 1.86]);
  part(table, 'rod', woodLight, [0, 1.285, 0], [1.88, .085, 1.88]);
  part(table, 'box', '#c9b297', [0, 1.332, .05], [.47, .021, 1.61]).rotation.y = .3;
  part(table, 'orb', '#e8d8a3', [.18, 1.54, -.11], [.41, .32, .40]);
  part(table, 'rod', brass, [.18, 1.706, -.11], [.078, .041, .075]);
  part(table, 'ring', brass, [-.045, 1.55, -.11], [.24, .24, .24]);
  part(table, 'cone', '#e8d8a3', [.365, 1.57, -.085], [.13, .23, .113]).rotation.z = -1;
  for (const [x, z] of [[-.40, .12], [.32, .39], [-.04, -.40]]) {
    part(table, 'rod', gold, [x!, 1.335, z!], [.27, .036, .25]);
    part(table, 'bowl', '#edddbc', [x!, 1.421, z!], [.19, .151, .174]);
    part(table, 'ring', brass, [x! + .095, 1.416, z!], [.09, .09, .09]);
  }
  candle(table, [-.34, 1.334, -.36], .28);

  const sideTable = new Group();
  sideTable.name = 'Guéridon';
  sideTable.position.set(4.78, 0, -2.14);
  salon.add(sideTable);
  part(sideTable, 'rod', wood, [0, .91, 0], [.91, .095, .91]);
  part(sideTable, 'rod', woodLight, [0, .47, 0], [.20, .84, .20]);
  part(sideTable, 'rod', brass, [0, .085, 0], [.54, .10, .54]);
  candle(sideTable, [0, .969, 0], .22);
  part(sideTable, 'box', '#b98965', [.15, .968, .09], [.26, .045, .32]).rotation.y = .31;

  function chair(x: number, z: number, facing: Group, tint: string) {
    const seat = new Group();
    seat.name = 'Fauteuil';
    seat.position.set(x, 0, z);
    // The cushion opens toward the table (+Z in local space).
    seat.rotation.y = Math.atan2(facing.position.x - x, facing.position.z - z);
    salon.add(seat);
    for (const a of [-.35, .35]) for (const b of [-.35, .35]) {
      part(seat, 'rod', wood, [a, .31, b], [.11, .62, .11]);
    }
    part(seat, 'box', wood, [0, .655, 0], [.98, .21, .92]);
    part(seat, 'box', tint, [0, .79, .04], [.88, .17, .78]);
    part(seat, 'box', woodLight, [0, 1.22, -.45], [.99, .96, .18]).rotation.x = .085;
    part(seat, 'box', tint, [0, 1.21, -.335], [.83, .82, .13]).rotation.x = .085;
    for (const side of [-.44, .44]) {
      part(seat, 'box', woodLight, [side, .975, .03], [.11, .14, .88]);
      part(seat, 'rod', brass, [side, .90, .32], [.10, .22, .104]);
    }
  }
  // The furniture is clear of the main aisle and pillar plinths. Stagger the
  // two chairs per table so their silhouettes don't stack from the entrance.
  chair(-3.35, -.55, table, velvet);
  chair(-6.30, -4.05, table, velvet);
  chair(4.03, -.56, sideTable, '#47767f');
  chair(6.26, -2.91, sideTable, '#47767f');

  const layoutCamera = new PerspectiveCamera();
  frameHallInterior(layoutCamera, HALL_DECOR_ASPECT, 1);
  placeDoors(layoutCamera);
  applyCelLighting(hall);
  if (hd2d) {
    for (const [swatch, material] of palette) {
      const color = swatch.split(':')[0]!;
      const surface: HallSurface = tiling.includes(color) ? 'stone'
        : [wine, warm, carpetDark, '#c78385'].includes(color) ? 'cloth'
        : 'architecture';
      finishHallHd2dMaterial(material, surface, roomFromWorld);
    }
  }
  return {
    group: hall, candlePins, wallCandlePins,
    updateHd2dRoomSpace() { if (hd2d) roomFromWorld.copy(hall.matrixWorld).invert(); },
    setCandlesLit(lit: boolean) { for (const light of candleLights) light.visible = lit; },
    cutAwayNearSide() { for (const part of cutaway) part.visible = false; },
    dispose() {
      for (const mesh of instances) mesh.dispose();
      for (const form of [...Object.values(geometry), ...supplemental]) form.dispose();
      for (const material of palette.values()) material.dispose();
    },
  };
}
