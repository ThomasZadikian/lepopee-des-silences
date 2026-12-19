import { DoubleSide, Group, Mesh, MeshBasicMaterial, NearestFilter, PlaneGeometry, SRGBColorSpace, TextureLoader, type Texture } from 'three';
import { hallCombatSheet, hallIdle, hallSheet } from '../side-battle/hallPixelMotion';

import idleSheet from './palace/attente.webp'
const waitRows = ['porteur', 'mina', 'thomas', 'mane-canon']
const rows = [0, 1, 2, 4, 3, 4, 2, 1];
const stride = [0, 2, 1, 3];
const gesture = [0,0,0,1,2,2,3,3,1,0,0,0];

// Clockwise from south. Keep the last sector for another 3 degrees at a seam.
export function hallSector(yaw: number, last?: number) {
  const unit = Math.PI / 4;
  if (last !== undefined) {
    const delta = yaw - last * unit;
    if (Math.abs(Math.atan2(Math.sin(delta), Math.cos(delta))) < unit / 2 + .052) return last;
  }
  return ((Math.round(yaw / unit) % 8) + 8) % 8;
}

export function mapPose(sector: number, seconds: number, walking: boolean) {
  const row = rows[sector]!;
  if (walking) {
    const step = Math.floor(seconds * 10) % 4;
    return row === 4 ? 20 + step : row * 4 + stride[step]!;
  }
  const phase = Math.floor(seconds * 4) % gesture.length;
  return row === 4 ? 16 + gesture[phase]! : row * 4 + Number(phase >= 3 && phase <= 7);
}

export function createHallPixelActors(redraw: () => void, fail: () => void) {
  const loader = new TextureLoader();
  const maps = new Map<string, Texture>();
  const planes = new Set<Mesh<PlaneGeometry, MeshBasicMaterial>>();
  let disposed = false;

  function make(figure: string, height: number) {
    const hero = hallSheet('map-' + figure);
    const enemy = hero ? undefined : hallCombatSheet(figure);
    const url = hero ?? enemy?.url;
    if (!url) return;
    let texture = maps.get(url);
    if (!texture) {
      texture = loader.load(url, () => { if (!disposed) redraw(); }, undefined, () => { if (!disposed) fail(); });
      texture.colorSpace = SRGBColorSpace;
      texture.magFilter = texture.minFilter = NearestFilter;
      texture.generateMipmaps = false;
      maps.set(url, texture);
    }
    const card = new Group();
    card.name = 'hall-pixel-' + figure;
    const px = height / (enemy?.height ?? 90);
    const plane = new PlaneGeometry((hero ? 128 : 192) * px, (hero ? 128 : 144) * px);
    plane.translate(0, (hero ? 50 : 60) * px, 0);
    const mesh = new Mesh(plane, new MeshBasicMaterial({ map: texture, side: DoubleSide, alphaTest: .5, toneMapped: false }));
    card.add(mesh);
    planes.add(mesh);
    let last = -1;
    let sector: number | undefined;
    const waitRow = waitRows.indexOf(figure)
    function animate(yaw: number, seconds: number, walking: boolean, motion: boolean, living = false) {
      sector = hallSector(yaw, sector);
      const time = motion ? seconds : 0;
      const frame = hero ? mapPose(sector, time, walking && motion) : hallIdle(figure, time);
      mesh.scale.x = hero ? (sector > 4 ? -1 : 1) : (sector > 0 && sector < 4 ? -1 : 1);
      const floating = figure === 'echo-politesse' || figure === 'page-inachevee' || figure.startsWith('veilleur-') || figure === 'porteur-plateau';
      mesh.position.y = !motion ? 0 : walking ? .046 * Math.sin(time * Math.PI * 5) ** 2
        : floating ? .055 + .05 * Math.sin(time * 3.2) : .007 * Math.sin(time * 3);
      // Only replace the matching three-quarter facing. Other bearings keep their map atlas.
      if (living && motion && hero && waitRow >= 0 && !walking && (sector === 1 || sector === 7)) {
        let atlas = maps.get(idleSheet)
        if (!atlas) {
          atlas = loader.load(idleSheet, () => { if (!disposed) redraw() })
          atlas.colorSpace = SRGBColorSpace
          maps.set(idleSheet, atlas)
        }
        if (atlas.image) {
          const cycle = (time + waitRow * 2.3) % 12
          const pose = cycle < .18 ? 1 : cycle > 4 && cycle < 5 ? 2 : cycle > 9 && cycle < 10 ? 3 : 0
          mesh.material.map = atlas
          mesh.scale.set(sector === 7 ? -.76 : .76, .76, 1)
          mesh.position.y += .10 * height
          if (last === 100 + pose) return
          last = 100 + pose
          const idleUv = plane.getAttribute('uv')
          for (let i = 0; i < 4; i++) idleUv.setXY(i, (pose + i % 2) / 4, 1 - (waitRow + Math.floor(i / 2)) / 4)
          idleUv.needsUpdate = true
          return
        }
      }
      mesh.scale.y = 1
      mesh.material.map = texture!
      if (frame === last) return;
      last = frame;
      const uv = plane.getAttribute('uv');
      const x = frame % 4, y = Math.floor(frame / 4);
      for (let i = 0; i < 4; i++) uv.setXY(i, (x + i % 2) / 4, 1 - (y + Math.floor(i / 2)) / (hero ? 6 : 4));
      uv.needsUpdate = true;
    }
    return { card, ready: () => !!texture.image, animate };
  }

  return { make, dispose() {
    disposed = true;
    for (const mesh of planes) { mesh.geometry.dispose(); mesh.material.dispose(); }
    for (const map of maps.values()) map.dispose();
    planes.clear();
    maps.clear();
  } };
}
