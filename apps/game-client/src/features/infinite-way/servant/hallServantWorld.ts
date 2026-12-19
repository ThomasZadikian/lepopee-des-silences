import {
  CircleGeometry, DoubleSide, Group, Mesh, MeshBasicMaterial, NearestFilter, PlaneGeometry, SRGBColorSpace, TextureLoader,
} from 'three';
import { hallServantFrame, type HallServantCue } from '../hallServant';
import sheetUrl from './servante-poses.webp';

type Point = { x: number; z: number };
export function createHallServantWorld(group: Group, floor: number, redraw: () => void) {
  const atlas = new TextureLoader().load(sheetUrl, redraw);
  atlas.colorSpace = SRGBColorSpace;
  atlas.magFilter = atlas.minFilter = NearestFilter;
  atlas.generateMipmaps = false;
  // Match the source atlas: feet at y=553 out of 627 in every cell.
  const extent = 1.63 * 627 / 500;
  const geometry = new PlaneGeometry(extent, extent);
  geometry.translate(0, extent * (553 / 627 - .5), 0);
  const material = new MeshBasicMaterial({ map: atlas, alphaTest: .14, toneMapped: false });
  const actor = new Mesh(geometry, material);
  actor.name = 'hall-servant';
  const rim = new MeshBasicMaterial({ color: '#ded4be', toneMapped: false, side: DoubleSide });
  const porcelain = new MeshBasicMaterial({ color: '#aeb8ca', toneMapped: false, side: DoubleSide });
  const plate = new Group();
  const plateGeometry = new CircleGeometry(.125, 12);
  const inner = new Mesh(plateGeometry, porcelain);
  inner.scale.setScalar(.78);
  inner.position.z = .002;
  plate.add(new Mesh(plateGeometry, rim), inner);
  actor.visible = plate.visible = false;
  group.add(actor, plate);
  const uv = geometry.attributes.uv!;
  let point: Point | undefined, cue: HallServantCue = 'offstage', started = 0, priorPose = -1;
  return {
    set(next: Point | undefined, nextCue: HallServantCue, now: number) {
      if (next !== point || nextCue !== cue) started = now;
      point = next;
      cue = nextCue;
    },
    draw(camera: Point, now: number) {
      actor.visible = !!point && cue !== 'offstage' && !!atlas.image;
      plate.visible = false;
      if (!actor.visible || !point) return;
      const frame = cue === 'loop' ? hallServantFrame(now - started)
        : { pose: cue === 'dialogue' ? 3 : 0, fall: null };
      if (frame.pose !== priorPose) {
        const col = frame.pose % 2, row = Math.floor(frame.pose / 2);
        uv.setXY(0, col * .5, (2 - row) * .5);
        uv.setXY(1, (col + 1) * .5, (2 - row) * .5);
        uv.setXY(2, col * .5, (1 - row) * .5);
        uv.setXY(3, (col + 1) * .5, (1 - row) * .5);
        uv.needsUpdate = true;
        priorPose = frame.pose;
      }
      const yaw = Math.atan2(camera.x - point.x, camera.z - point.z);
      actor.position.set(point.x, floor, point.z);
      actor.rotation.y = yaw;
      if (frame.fall !== null) {
        const f = frame.fall;
        const horizontal = .31 + .28 * f;
        plate.visible = true;
        plate.position.set(point.x + Math.cos(yaw) * horizontal + .045 * Math.sin(yaw),
          floor + .035 + .9 * (1 - f * f), point.z - Math.sin(yaw) * horizontal + .045 * Math.cos(yaw));
        plate.rotation.set(-Math.PI / 2 * f, yaw, Math.PI * 1.2 * (1 - f));
      }
    },
    dispose() {
      actor.removeFromParent(); plate.removeFromParent();
      geometry.dispose(); plateGeometry.dispose(); material.dispose(); rim.dispose(); porcelain.dispose(); atlas.dispose();
    },
  };
}
