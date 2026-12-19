import {
  BoxGeometry, BufferGeometry, ConeGeometry, CylinderGeometry, DoubleSide,
  Group, IcosahedronGeometry, InstancedMesh, Matrix4, Mesh, MeshStandardMaterial,
  PerspectiveCamera, PointLight, Shape, ShapeGeometry, TorusGeometry, Vector3, type Material,
} from 'three';
import { applyCelLighting } from '../../shared/graphics/celLighting';

import { HALL_VANISHING_POINT } from './hallPerspective';
import { HALL_DECOR_ASPECT, HALL_MAIN_DOOR_LANE, type HallDoorAnchor } from './hallDecor';
export type { HallDoorAnchor } from './hallDecor';
import { HALL_CAMERA } from './hallFloorLayout';
const rearDoorDepth = -12.43;

/** Keep all parallel tracks on the Hall's central axis; do not tilt verticals. */
export function frameHallInterior(camera: PerspectiveCamera, width: number, height: number) {
  camera.position.set(0, HALL_CAMERA.height, HALL_CAMERA.depth);
  camera.rotation.set(0, 0, 0);
  camera.fov = HALL_CAMERA.fov;
  camera.setViewOffset(width, height,
    width * (.5 - HALL_VANISHING_POINT.x / 100), height * (.5 - HALL_VANISHING_POINT.y / 100),
    width, height);
  camera.updateMatrixWorld();
}

export function hallDoorThreshold(camera: PerspectiveCamera, anchor: HallDoorAnchor) {
  const sightLine = new Vector3(anchor.x / 50 - 1, 1 - anchor.y / 50, .5)
    .unproject(camera)
    .sub(camera.position);
  const travel = anchor.sideWall ? (anchor.sideWall * 9.25 - camera.position.x) / sightLine.x
    : (rearDoorDepth - camera.position.z) / sightLine.z;
  return sightLine.multiplyScalar(travel).add(camera.position);
}

type XYZ = [number, number, number];
type Part = 'box' | 'rod' | 'cone' | 'bowl' | 'orb' | 'ring';

export function createHallInterior(exitAnchors: readonly HallDoorAnchor[] = []) {
  const hall = new Group();
  hall.name = 'Hall · Galerie des Veilles';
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
  const palette = new Map<string, Material>();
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
  const ivory = '#bdb49d', highlightedIvory = '#e4d1ac', brass = '#ac7a49', gold = '#d7ac67';
  const jade = '#3e434c', shadow = '#34303a', deep = '#282536';
  const wine = '#692d43', warm = '#9b5356', carpetDark = '#402334';

  // Floor grid and rug run along true room-space parallels and visibly converge.
  const floor = new Group();
  floor.name = 'Dalles et tapis du seuil';
  hall.add(floor);
  part(floor, 'box', shadow, [0, -.18, .4], [23.9, .34, 29]);
  const tiling = ['#7a6963', '#665b5b', '#84726a', '#5a5159'];
  const batches = tiling.map((): Matrix4[] => []);
  for (let x = -12; x <= 12; x++) {
    for (let z = -13; z <= 14; z++) {
      const index = (x + (z % 2 + 2) % 2 + 12) % 4;
      batches[index]!.push(new Matrix4().makeScale(0.978, .025, 0.978).setPosition(x, -.014, z));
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
  part(rug, 'box', carpetDark, [0, .003, 2.85], [4.78, .009, 21.7]);
  part(rug, 'box', wine, [0, .009, 2.85], [4.36, .007, 21.42]);
  for (const sign of [-1, 1]) {
    part(rug, 'box', brass, [sign * 2.22, .014, 2.85], [.065, .004, 21.44]);
    part(rug, 'box', warm, [sign * 1.93, .014, 2.85], [.081, .004, 21.44]);
    for (let z = -7.5; z < 13; z += .43) {
      part(rug, 'box', gold, [sign * 2.0, .017, z], [.09, .013, .09]).rotation.y = Math.PI / 4;
    }
  }
  for (let z = -6.1; z < 13; z += 2.3) {
    part(rug, 'box', warm, [0, .018, z], [1.32, .012, 1.32]).rotation.y = Math.PI / 4;
    part(rug, 'box', carpetDark, [0, .022, z], [1.11, .012, 1.11]).rotation.y = Math.PI / 4;
    part(rug, 'box', '#c78385', [0, .026, z], [.54, .011, .54]).rotation.y = Math.PI / 4;
    part(rug, 'box', gold, [0, .030, z], [.23, .008, .23]).rotation.y = Math.PI / 4;
    for (const sign of [-1, 1]) {
      part(rug, 'box', warm, [sign * 1.28, .017, z], [.32, .011, .32]).rotation.y = Math.PI / 4;
      part(rug, 'box', brass, [sign * 1.28, .024, z], [.115, .01, .115]).rotation.y = Math.PI / 4;
    }
  }

  const shell = new Group();
  shell.name = 'Boiseries et murs';
  hall.add(shell);
  part(shell, 'box', '#55515a', [0, 4.77, -13.1], [21, 9.54, .25]);
  const roof = new Group();
  roof.name = 'Plafond de la Galerie';
  shell.add(roof);
  part(roof, 'box', deep, [0, 9.62, .2], [21, .22, 27]);
  part(shell, 'box', shadow, [0, .55, -12.88], [21, 1.1, .2]);
  part(shell, 'box', brass, [0, 1.12, -12.73], [21, .057, .11]);
  part(shell, 'box', jade, [0, 6.54, -12.82], [21, .085, .19]);
  part(shell, 'box', gold, [0, 6.61, -12.72], [21, .034, .10]);
  const cutaway = [roof];
  for (const sign of [-1, 1]) {
    const wall = new Group();
    shell.add(wall);
    if (sign > 0) cutaway.push(wall);
    const edge = sign * 10.1;
    part(wall, 'box', sign > 0 ? '#686069' : '#494852', [edge, 4.78, -.2], [.22, 9.56, 27.1]);
    part(wall, 'box', deep, [edge * .982, .62, -.2], [.24, 1.26, 27.1]);
    part(wall, 'box', brass, [edge * .971, 1.24, -.2], [.11, .064, 27.1]);
    part(wall, 'box', jade, [edge * .980, 4.63, -.2], [.23, .13, 27.1]);
    part(wall, 'box', brass, [edge * .968, 4.73, -.2], [.068, .045, 27.1]);
    part(wall, 'box', ivory, [edge * .979, 9.44, -.2], [.32, .25, 27.1]);
    for (const z of [-8.7, -2.63, 3.44]) {
      part(wall, 'box', deep, [edge * .980, 2.92, z], [.25, 2.58, 4.84]);
      part(wall, 'box', brass, [edge * .963, 2.91, z], [.06, 2.45, 4.63]);
      part(wall, 'box', '#4d3236', [edge * .949, 2.91, z], [.035, 2.22, 4.34]);
      part(wall, 'box', '#634247', [edge * .944, 2.91, z], [.045, 2.07, 4.10]);
      for (const delta of [-1.76, 1.76])
        part(wall, 'box', '#72544f', [edge * .94, 2.90, z + delta], [.033, 1.94, .08]);
      part(wall, 'box', '#69323f', [edge * .94, 5.41, z], [.08, 2.21, 1.18]);
      part(wall, 'box', brass, [edge * .934, 6.51, z], [.18, .082, 1.43]);
      part(wall, 'box', brass, [edge * .932, 4.32, z], [.025, .065, 1.16]);
      const inlay = part(wall, 'ring', brass, [edge * .94, 2.91, z], [.92, .92, .85]);
      inlay.rotation.set(0, Math.PI / 2, Math.PI / 4);
    }
    for (const x of [3.77, 7.41]) {
      part(shell, 'box', shadow, [sign * x, 3.74, -12.85], [1.48, 4.66, .22]);
      part(shell, 'box', '#413c52', [sign * x, 3.74, -12.711], [1.38, 4.47, .12]);
      part(shell, 'box', brass, [sign * x, 3.74, -12.632], [1.20, .06, .05]);
    }
  }

  const pillars = new Group();
  pillars.name = 'Quatre piliers';
  hall.add(pillars);
  for (const z of [1.35, -6.00]) {
    for (const sign of [-1, 1]) {
      const x = sign * 8.31;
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

  const vault = new Group();
  vault.name = 'Arcs de la Galerie';
  hall.add(vault);
  function vaultRib(inset: number, thickness: number, color: string) {
    const form = new Shape();
    const span = 8.32 - inset, spring = 5.9, rise = 3.38 - inset;
    for (let i = 0; i <= 28; i++) {
      const t = Math.PI * i / 28;
      const x = span * Math.cos(t), y = spring + rise * Math.sin(t);
      if (i === 0) form.moveTo(x, y); else form.lineTo(x, y);
    }
    for (let i = 28; i >= 0; i--) {
      const t = Math.PI * i / 28;
      form.lineTo((span - thickness) * Math.cos(t), spring + (rise - thickness) * Math.sin(t));
    }
    form.closePath();
    const shape = new ShapeGeometry(form);
    supplemental.push(shape);
    for (const z of [1.35, -6.00, -12.56]) {
      const rib = new Mesh(shape, paint(color));
      rib.position.z = z + (inset > 0 ? .045 : 0);
      vault.add(rib);
    }
  }
  vaultRib(0, .39, '#a78d72');
  vaultRib(.24, .085, highlightedIvory);
  // Narrow, faceted screens and brass mullions lend detail without a texture asset.
  for (const x of [-7.41, -3.77, 3.77, 7.41]) {
    const panel = new Group();
    panel.position.set(x, 2.66, -12.55);
    shell.add(panel);
    part(panel, 'box', '#202b45', [0, 1.15, 0], [1.21, 3.66, .045]);
    for (const side of [-1, 1]) {
      part(panel, 'box', '#82705e', [side * .62, 1.15, .026], [.047, 3.71, .06]);
      for (let j = 0; j < 5; j++) {
        const pane = part(panel, 'box', j % 2 ? '#4a5368' : '#3f4967', [side * .30, -.15 + j * .65, .025], [.42, .42, .03]);
        pane.rotation.z = Math.PI / 4;
      }
    }
    part(panel, 'box', brass, [0, 1.16, .054], [.034, 3.69, .04]);
  }

  const stairs = new Group();
  stairs.name = 'Escalier du fond';
  hall.add(stairs);
  const stairLevels = Array.from({ length: 7 }, (_, index) => {
    const z = -9.48 - .392 * index;
    return {
      stone: part(stairs, 'box', ivory, [0, 0, z - .25], [1, 1, .59]),
      carpet: part(stairs, 'box', wine, [0, 0, z - .25], [2.26, .02, .534]),
      trim: part(stairs, 'box', gold, [0, 0, z + .01], [1, .037, .045]),
    };
  });
  const landing = part(stairs, 'box', ivory, [0, 0, -12.35], [1, 1, 1.10]);
  stairs.visible = exitAnchors.length > 0;
  const doors = new Group();
  doors.name = 'Portes de la Galerie';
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
    if (anchor.sideWall) portal.rotation.y = -anchor.sideWall * Math.PI / 2;
    if (anchor.lane !== undefined && anchor.lane !== HALL_MAIN_DOOR_LANE)
      portal.scale.set(anchor.leaves === 1 ? .74 : .96, .9, 1);
    for (const [index, [, color, z]] of archLayers.entries()) {
      const form = new Mesh(archForms[index]!, paint(color));
      form.position.z = z;
      portal.add(form);
    }
    part(portal, 'box', '#5d3d2c', [0, 1.05, -.062], [2.54, 2.09, .07]);
    if (anchor.leaves !== 1) part(portal, 'box', brass, [0, 1.03, -.018], [.026, 2.04, .016]);
    for (const sign of anchor.leaves === 1 ? [0] : [-1, 1]) {
      const leafWidth = anchor.leaves === 1 ? 2 : 1;
      part(portal, 'box', '#956944', [sign * .62, 1.07, -.014], [1.05 * leafWidth, 1.82, .038]);
      part(portal, 'box', '#594031', [sign * .62, 1.10, .016], [.91 * leafWidth, 1.68, .027]);
      part(portal, 'box', brass, [sign * .62, .60, .036], [.77 * leafWidth, .027, .025]);
      if (anchor.lane !== undefined && anchor.lane !== HALL_MAIN_DOOR_LANE) {
        for (const edge of [-.40, .40])
          part(portal, 'box', brass, [sign * .62 + edge * leafWidth, 1.20, .040], [.023, 1.48, .026]);
        const crest = part(portal, 'ring', gold, [sign * .62, 1.55, .047], [.42, .53, .16]);
        crest.rotation.z = Math.PI / 4;
      }
      part(portal, 'ring', gold, [sign === 0 ? .69 : sign * .17, 1.02, .052], [.17, .17, .15], .12);
    }
    part(portal, 'box', highlightedIvory, [0, -.025, 0], [3.27, .05, .32]);
    return { anchor, portal };
  });

  // Longitudinal stone steps lead to a single landing. Its width follows the
  // projected doors rather than drawing a fixed arch behind unrelated exits.
  function placeDoors(camera: PerspectiveCamera) {
    for (const { anchor, portal } of portals) portal.position.copy(hallDoorThreshold(camera, anchor));
    if (!portals.length) return;
    const main = portals.find(({ anchor }) => anchor.lane === HALL_MAIN_DOOR_LANE);
    const landings = main ? [main] : portals;
    const xs = landings.map(({ portal }) => portal.position.x);
    const min = Math.min(...xs), max = Math.max(...xs);
    const finalWidth = Math.max(4.28, max - min + 4.12);
    const center = (max + min) / 2;
    const height = landings[0]!.portal.position.y;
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

  // The profile camera sees the long gallery wall. Its sconces provide the
  // same warm anchor as the portal lights without washing over the arena.
  for (const z of [-8.7, -2.63, 3.44]) {
    part(decor, 'box', brass, [-9.47, 2.81, z], [.09, .53, .28]);
    part(decor, 'box', '#986741', [-9.30, 2.62, z], [.38, .08, .39]);
    candle(decor, [-9.17, 2.65, z], .27);
    const glow = new PointLight('#ffc18b', 6.4, 4.3, 2);
    glow.position.set(-8.98, 3.09, z);
    decor.add(glow);
    candleLights.push(glow);
  }

  const salon = new Group();
  salon.name = 'Salon de thé';
  hall.add(salon);
  const wood = '#3e2930', woodLight = '#795041', velvet = '#8b394d';
  const table = new Group();
  table.name = 'Grande table';
  table.position.set(-8.38, 0, -2.40);
  table.scale.setScalar(.62);
  salon.add(table);
  part(table, 'rod', wood, [0, .66, 0], [.23, 1.13, .23]);
  part(table, 'rod', woodLight, [0, .11, 0], [.83, .12, .83]);
  part(table, 'rod', brass, [0, 1.21, 0], [1.86, .115, 1.86]);
  part(table, 'rod', woodLight, [0, 1.285, 0], [1.88, .085, 1.88]).name = 'Plateau de table';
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
  sideTable.position.set(8.27, 0, -2.14);
  sideTable.scale.setScalar(.76);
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
    seat.scale.setScalar(.60);
    // The cushion opens toward the table (+Z in local space).
    seat.rotation.y = Math.atan2(facing.position.x - x, facing.position.z - z);
    salon.add(seat);
    for (const a of [-.35, .35]) for (const b of [-.35, .35]) {
      part(seat, 'rod', wood, [a, .31, b], [.11, .62, .11]);
    }
    part(seat, 'box', wood, [0, .655, 0], [.98, .21, .92]);
    part(seat, 'box', tint, [0, .79, .04], [.88, .17, .78]).name = 'Assise';
    part(seat, 'box', woodLight, [0, 1.22, -.45], [.99, .96, .18]).rotation.x = .085;
    part(seat, 'box', tint, [0, 1.21, -.335], [.83, .82, .13]).rotation.x = .085;
    for (const side of [-.44, .44]) {
      part(seat, 'box', woodLight, [side, .975, .03], [.11, .14, .88]);
      part(seat, 'rod', brass, [side, .90, .32], [.10, .22, .104]);
    }
  }
  // The furniture is clear of the main aisle and pillar plinths. Stagger the
  // two chairs per table so their silhouettes don't stack from the entrance.
  chair(-8.1, -1.02, table, velvet);
  chair(-8.2, -4.18, table, velvet);
  chair(8.1, -.72, sideTable, '#465966');
  chair(8.3, -4.12, sideTable, '#465966');

  const layoutCamera = new PerspectiveCamera();
  frameHallInterior(layoutCamera, HALL_DECOR_ASPECT, 1);
  placeDoors(layoutCamera);
  applyCelLighting(hall);
  return {
    group: hall, candlePins, wallCandlePins,
    setCandlesLit(lit: boolean) { for (const light of candleLights) light.visible = lit; },
    cutAwayNearSide() { for (const part of cutaway) part.visible = false; },
    dispose() {
      for (const mesh of instances) mesh.dispose();
      for (const form of [...Object.values(geometry), ...supplemental]) form.dispose();
      for (const material of palette.values()) material.dispose();
    },
  };
}
