import {
  BufferAttribute, BufferGeometry, CircleGeometry, DoubleSide, Group, Mesh, MeshBasicMaterial, NearestFilter, PlaneGeometry, Points, PointsMaterial, SRGBColorSpace, TextureLoader, type Texture,
} from 'three';
import { HALL_SERVANT_REPORT_ARRIVAL_MS, HALL_SERVANT_REPORT_VANISH_MS, hallServantFrame, type HallServantCue } from '../hallServant';
import butlerSheetUrl from '../../../assets/hall-pixel/majordome.webp';
import sheetUrl from './servante-poses.webp';

type Point = { x: number; z: number };
export function createHallServantWorld(group: Group, floor: number, redraw: () => void) {
  const loader = new TextureLoader();
  const atlas = loader.load(sheetUrl, redraw);
  atlas.colorSpace = SRGBColorSpace;
  atlas.magFilter = atlas.minFilter = NearestFilter;
  atlas.generateMipmaps = false;
  // Match the source atlas: feet at y=553 out of 627 in every cell.
  const extent = 1.63 * 627 / 500;
  const geometry = new PlaneGeometry(extent, extent);
  geometry.translate(0, extent * (553 / 627 - .5), 0);
  const material = new MeshBasicMaterial({ map: atlas, alphaTest: .14, toneMapped: false, transparent: true });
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
  const butlerGeometry = new PlaneGeometry(1.78 * 192 / 104, 1.78 * 144 / 104);
  butlerGeometry.translate(0, 1.78 * 60 / 104, 0);
  const butlerMaterial = new MeshBasicMaterial({ alphaTest: .42, toneMapped: false });
  const butler = new Mesh(butlerGeometry, butlerMaterial);
  butler.name = 'hall-servant-majordome';
  const ashGeometry = new BufferGeometry();
  const ashPositions = new BufferAttribute(new Float32Array(36 * 3), 3);
  ashGeometry.setAttribute('position', ashPositions);
  const ashMaterial = new PointsMaterial({ color: '#17111f', size: .082, opacity: .8, transparent: true, depthWrite: false });
  const ash = new Points(ashGeometry, ashMaterial);
  ash.frustumCulled = false;
  ash.name = 'hall-servant-black-ash';
  butler.visible = ash.visible = false;
  let butlerAtlas: Texture | undefined, previousButlerFrame = -1;
  group.add(actor, plate, butler, ash);
  const uv = geometry.attributes.uv!;
  let point: Point | undefined, cue: HallServantCue = 'offstage', started = 0, sceneStarted = 0, priorPose = -1;
  return {
    set(next: Point | undefined, nextCue: HallServantCue, now: number) {
      if (next !== point || nextCue !== cue) { started = now; sceneStarted = performance.now(); }
      if (!butlerAtlas && next && (nextCue === 'arrival' || nextCue === 'exchange')) {
        butlerAtlas = loader.load(butlerSheetUrl, redraw);
        butlerAtlas.magFilter = butlerAtlas.minFilter = NearestFilter;
        butlerAtlas.colorSpace = SRGBColorSpace;
        butlerAtlas.generateMipmaps = false;
        butlerMaterial.map = butlerAtlas;
        butlerMaterial.needsUpdate = true;
      }
      point = next;
      cue = nextCue;
    },
    draw(camera: Point, now: number) {
      const sceneMs = performance.now() - sceneStarted;
      const showingButler = cue === 'arrival' || cue === 'exchange' || cue === 'vanish' || cue === 'done';
      actor.visible = !!point && cue !== 'offstage' && cue !== 'done' && !!atlas.image;
      plate.visible = ash.visible = butler.visible = false;
      if (!point) return;
      if (showingButler && butlerAtlas?.image) {
        const p = cue === 'arrival' ? Math.min(sceneMs / HALL_SERVANT_REPORT_ARRIVAL_MS, 1) : 1;
        const move = p * p * (3 - 2 * p);
        const towardMiddle = point.x > 0 ? -1 : 1;
        const x = point.x + towardMiddle * (1.21 + (1 - move) * 1.3);
        const z = point.z - .48 - (1 - move) * 2.7;
        butler.position.set(x, floor + (cue === 'arrival' ? .036 * Math.sin(sceneMs / 71) ** 2 : 0), z);
        butler.rotation.y = Math.atan2(camera.x - x, camera.z - z);
        const index = cue === 'arrival' ? Math.floor(sceneMs / 138) % 4 : 0;
        if (previousButlerFrame !== index) {
          const u = butlerGeometry.attributes.uv!;
          u.setXY(0, index / 4, 1); u.setXY(1, (index + 1) / 4, 1);
          u.setXY(2, index / 4, .75); u.setXY(3, (index + 1) / 4, .75);
          u.needsUpdate = true;
          previousButlerFrame = index;
        }
        butler.visible = true;
      }
      if (!actor.visible) return;
      const fade = cue === 'vanish' ? Math.min(sceneMs / HALL_SERVANT_REPORT_VANISH_MS, 1) : 0;
      material.opacity = 1 - fade;
      if (cue === 'vanish') {
        ash.visible = true;
        ashMaterial.opacity = .82 * (1 - fade);
        for (let i = 0; i < ashPositions.count; i++) {
          const angle = i * 2.39996;
          const radius = .11 + fade * (.23 + (i % 7) * .096);
          ashPositions.setXYZ(i, point.x + Math.cos(angle) * radius,
            floor + .28 + (i % 13) * .092 + fade * (.43 + (i % 5) * .13),
            point.z + Math.sin(angle) * radius);
        }
        ashPositions.needsUpdate = true;
      }
      const frame = cue === 'loop' ? hallServantFrame(now - started)
        : { pose: cue === 'dialogue' || showingButler ? 3 : 0, fall: null };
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
      actor.removeFromParent(); plate.removeFromParent(); butler.removeFromParent(); ash.removeFromParent();
      butlerGeometry.dispose(); butlerMaterial.dispose(); butlerAtlas?.dispose();
      ashGeometry.dispose(); ashMaterial.dispose();
      geometry.dispose(); plateGeometry.dispose(); material.dispose(); rim.dispose(); porcelain.dispose(); atlas.dispose();
    },
  };
}
