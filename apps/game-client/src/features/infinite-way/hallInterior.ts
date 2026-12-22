import { Vector3, type PerspectiveCamera } from 'three';

import { HALL_VANISHING_POINT } from './hallPerspective';
import type { HallDoorAnchor } from './hallDecor';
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
