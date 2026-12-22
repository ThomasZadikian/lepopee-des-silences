import { MathUtils, PerspectiveCamera, Vector3 } from 'three';
import { HALL_MARBLE_TILE } from './hallFloorLayout';
import { PALIER_FRAMING } from './palierDioramaLayout';

export const HALL_DIORAMA = {
  halfSide: 7,
  stairFoot: -5.24,
  entrance: 5.96,
  laneScale: 1.16,
  firstRow: 4.26,
  lastRow: -4.50,
  floorY: .045,
} as const;

/** Hall exploration matches the Palier V2 footprint, in world units.
 * It does not set combat-map dimensions or override bespoke room art. */
export const EXPLORATION_ROOM_FOOTPRINT = { width: 24, depth: 20 } as const;
const widthRatio = EXPLORATION_ROOM_FOOTPRINT.width / 14;
const depthRatio = EXPLORATION_ROOM_FOOTPRINT.depth / 14;
const nearMarginOffset = (depthRatio - 1) * 1.75;
// Three courses toward the open threshold; the first playable rank stays put.
export const HALL_DIORAMA_ENTRY = HALL_DIORAMA.entrance + nearMarginOffset + 3 * HALL_MARBLE_TILE;
export const HALL_DIORAMA_EXIT = HALL_DIORAMA.stairFoot * depthRatio;
export interface HallDioramaOrbit {
  yaw: number;
  pitch: number;
  zoom: number;
}

export function createHallDioramaCamera(aspect: number, orbit: HallDioramaCameraOrbit) {
  const camera = new PerspectiveCamera(orbit.framing === 'palier' ? PALIER_FRAMING.fovVerticalDeg : 39, aspect, .1, 320);
  placeHallDioramaCamera(camera, orbit);
  return camera;
}

export function placeHallDioramaCamera(camera: PerspectiveCamera, { yaw, pitch, zoom, mode, framing }: HallDioramaCameraOrbit, focus?: { x: number; z: number }, followBlend = mode === 'follow' ? 1 : 0, panoramic = false, roomScale = 1) {
  const elevation = MathUtils.clamp(pitch, .10, 1.21);
  // Nocturne brings the normal desktop view closer, but leaves enough width
  // for the full play surface on narrow canvases. Free zoom still works.
  // Full-screen exploration reserves a safe area for the floating HUD.
  // Move the real camera so picking, sprites and DOM labels still share the same projection.
  const entranceFacing = framing === 'nocturne' ? Math.max(0, Math.cos(yaw)) : 0;
  const wideDistance = panoramic && framing === 'nocturne'
    ? nocturneHallWideOrbit.zoom * Math.max(35.6, 12 + 48 / camera.aspect) * (1 + .06 * entranceFacing)
    : panoramic && framing === 'palier' ? Math.max(.82 * PALIER_FRAMING.distance, 64 / camera.aspect)
    : framing === 'palier' ? Math.max(PALIER_FRAMING.distance, 60 / camera.aspect)
    : framing === 'nocturne' ? Math.max(26.55 * (1 + .57 * (depthRatio - 1)), 63 / camera.aspect) : Math.max(37, 45 / camera.aspect);
  const followDistance = panoramic ? Math.max(framing === 'palier' ? 29 : 26, 34 / camera.aspect) : framing === 'palier' ? Math.max(25, 29 / camera.aspect) : Math.max(15, 15 / camera.aspect);
  // Reserve space for the cart at the entrance without scaling the tracking
  // distance with the floor. Manual zoom and the wide preset stay independent.
  const tracking = roomScale > 1 && framing === 'nocturne' ? Math.max(followDistance, 21.5) : followDistance;
  const baseDistance = MathUtils.lerp(wideDistance * roomScale, tracking, followBlend);
  const distance = Math.max(MathUtils.lerp(10.7, 14.8, followBlend), baseDistance / MathUtils.clamp(zoom, .7, 2.55));
  const horizontal = distance * Math.cos(elevation);
  // Keep the new threshold and the party’s feet clear of the lower HUD.
  const entranceBias = (panoramic ? 2.06 : 1.55) * entranceFacing * (1 - followBlend);
  const trackEdges = panoramic || roomScale > 1;
  // Look toward the lectern as it enters the central HUD strip.
  const lectern = framing === 'palier' && roomScale > 1 && focus
    ? MathUtils.smoothstep(-focus.z, 1, 7) * (1 - MathUtils.smoothstep(Math.abs(focus.x), 2, 8))
      * Math.max(0, Math.cos(yaw)) : 0;
  const depthTracking = trackEdges ? (framing === 'nocturne' && (focus?.z ?? 0) > 0 ? .79 : .93) : .73;
  const pivot = { x: (framing === 'nocturne' ? (panoramic ? -1.02 : -.36) * (1 - followBlend) : 0) + (trackEdges ? .93 : .65) * (focus?.x ?? 0) * followBlend,
    z: (framing === 'palier' ? PALIER_FRAMING.cible[2]! * (1 - followBlend) : 0) + (depthTracking * (focus?.z ?? 0) - 3.2 * lectern) * followBlend };
  const y = MathUtils.lerp(framing === 'palier' ? PALIER_FRAMING.cible[1]! : framing === 'nocturne' ? (panoramic ? .51 : 1.23) : 1.1, .34 + 1.25 * lectern, followBlend);
  camera.position.set(pivot.x + horizontal * Math.sin(yaw), y + distance * Math.sin(elevation), pivot.z + horizontal * Math.cos(yaw));
  camera.lookAt(pivot.x, y, pivot.z + entranceBias);
  camera.updateMatrixWorld();
}

export function projectHallDioramaPoint(
  camera: import("three").Camera,
  point: { x: number; z: number },
  height: number = HALL_DIORAMA.floorY,
) {
  const clip = new Vector3(point.x, height, point.z).project(camera);
  if (!Number.isFinite(clip.z) || clip.z < -1 || clip.z > 1) return undefined;
  return { x: 50 + 50 * clip.x, y: 50 - 50 * clip.y };
}

export const HALL_DIORAMA_MERCHANT = { x: -5 * widthRatio, z: EXPLORATION_ROOM_FOOTPRINT.depth / 2 - 1.92 } as const;
export const HALL_DIORAMA_EXIT_REST = { x: 3.42 * widthRatio, z: -5.14 * depthRatio } as const;

export const hallOrbitPresets = {
  wide: { yaw: .29, pitch: .68, zoom: 1, mode: 'wide' },
  follow: { yaw: 0, pitch: .56, zoom: 1, mode: 'follow' },
} as const;

export const nocturneHallWideOrbit = { ...hallOrbitPresets.wide, yaw: .15, pitch: .455, zoom: 1.51, framing: 'nocturne' } as const;

export type HallDioramaCameraOrbit = HallDioramaOrbit & { mode?: 'wide' | 'follow'; framing?: 'nocturne' | 'palier' };
