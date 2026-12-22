import implantation from '../../assets/palier/implantation.json';

export const PALIER_MERCHANT = { x: -7.45, z: 7.6 };
export const PALIER_ENTRY = { x: 0, z: 8.18 };
export const PALIER_FRAMING = implantation.diorama.camera;
export const PALIER_ORBIT = {
  yaw: PALIER_FRAMING.azimutRad, pitch: PALIER_FRAMING.elevationRad, zoom: 1, mode: 'wide', framing: 'palier',
} as const;
