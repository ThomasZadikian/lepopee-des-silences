import { Group, Mesh, MeshBasicMaterial, PlaneGeometry, type Texture } from 'three';
import stone from '@/assets/palace-painted/socle-pierre.webp';
import corner from '@/assets/palace-painted/socle-angle.webp';
import ornament from '@/assets/palace-painted/socle-ornement.webp';
import flames from '@/assets/palace-painted/flammes.webp';
import driftingStone from '@/assets/palace-painted/pierre-flottante.webp';

export const paintedExplorationUrls = { stone, corner, ornament, flames, driftingStone };
export type PaintedRimMaps = Record<'stone' | 'corner' | 'ornament', Texture>;

/** Four independent planes, with their normals facing out of the island.
 * The substrate still supplies the silhouette, top surface and cutaway. */
export function createPaintedIslandRim(maps: PaintedRimMaps, width: number, depth: number, y: number, height: number) {
  const group = new Group();
  group.name = 'painted-island-rim';
  const geometry = new PlaneGeometry(1, 1);
  const materials = {
    stone: new MeshBasicMaterial({ map: maps.stone, color: 0xbeb0bb, toneMapped: false, polygonOffset: true, polygonOffsetFactor: -1 }),
    corner: new MeshBasicMaterial({ map: maps.corner, color: 0xcbb9c3, alphaTest: .40, toneMapped: false }),
    ornament: new MeshBasicMaterial({ map: maps.ornament, color: 0xb3a3b6, alphaTest: .40, toneMapped: false }),
  };
  function tile(parent: Group, key: keyof PaintedRimMaps, x: number, z: number, w: number, h: number, yy = 0) {
    const mesh = new Mesh(geometry, materials[key]);
    mesh.name = 'painted-rim-' + key;
    mesh.position.set(x, yy, z);
    mesh.scale.set(w, h, 1);
    parent.add(mesh);
    return mesh;
  }
  for (let side = 0; side < 4; side++) {
    const face = new Group();
    face.name = 'painted-rim-face-' + side;
    const takeWidth = side % 2 === 0;
    const span = takeWidth ? width : depth;
    face.position.y = y;
    face.rotation.y = side * Math.PI / 2;
    const radius = (takeWidth ? depth : width) / 2;
    const courses = Math.max(1, Math.round(span / (height * 3.2)));
    for (let i = 0; i < courses; i++) {
      const w = span / courses;
      tile(face, 'stone', -span/2 + w * (i + .5), radius + .006, w + .002, height);
    }
    const cornerWidth = height * .48;
    for (const sign of [-1, 1]) {
      const edge = tile(face, 'corner', sign * (span / 2 - cornerWidth / 2), radius + .009, cornerWidth, height);
      edge.scale.x *= sign === 1 ? 1 : -1;
    }
    tile(face, 'ornament', 0, radius + .012, Math.min(7.7, span * .38), height * .60);
    group.add(face);
  }
  return {
    group,
    dispose() {
      group.removeFromParent();
      geometry.dispose();
      Object.values(materials).forEach(material => material.dispose());
    },
  };
}

/** Four drawings share one texture. The world anchors and existing glows do not move. */
export function framePaintedFlames(atlas: Texture, timeSeconds = 0) {
  atlas.repeat.x = 1 / 4;
  const frame = Math.floor(Math.max(0, timeSeconds) * 7) % 4;
  atlas.offset.x = frame / 4;
}
