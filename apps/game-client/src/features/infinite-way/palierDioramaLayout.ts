import implantation from '../../assets/palier/implantation.json';

const [tomeX, tomeY, tomeZ] = implantation.diorama.tome.xyz as [number, number, number];
export const PALIER_TOME = { x: tomeX, y: tomeY, z: tomeZ, width: implantation.diorama.tome.largeur };
export const PALIER_MERCHANT = { x: -7.45, z: 7.6 };
export const PALIER_DOORS = implantation.diorama.portes.map(door => ({
  x: door.xyz[0]!, z: door.xyz[2]! + .81,
}));
export const PALIER_ENTRY = { x: 0, z: 8.18 };
export const PALIER_FRAMING = implantation.diorama.camera;
export const PALIER_ORBIT = {
  yaw: PALIER_FRAMING.azimutRad, pitch: PALIER_FRAMING.elevationRad, zoom: 1, mode: 'wide', framing: 'palier',
} as const;

// Small authored groups keep the middle of the room and the door landings free.
export const PALIER_FURNITURE = [
  { art: 'library', x: -11.42, z: -6.9, yaw: 1.53, height: 4.35 },
  { art: 'library', x: -11.28, z: -3.4, yaw: 1.39, height: 3.8 },
  { art: 'library', x: -11.5, z: 3.9, yaw: 1.57, height: 4.2 },
  { art: 'desk', x: -10.25, z: -4.85, yaw: .96, height: 1.87 },
  { art: 'desk', x: -10.03, z: 1.18, yaw: 1.08, height: 1.78 },
  { art: 'bench', x: 10.64, z: -5.3, yaw: -.78, height: 2.26 },
  { art: 'bench', x: 10.46, z: -.87, yaw: -1.24, height: 2.18 },
  { art: 'desk', x: 10.42, z: 4.8, yaw: -.91, height: 1.76 },
] as const;

export const PALIER_SIDE_LIGHTS = {
  '-1': [-6.4, -2.6, 4.55],
  '1': [-5.62, .2, 5.35],
} as const;
