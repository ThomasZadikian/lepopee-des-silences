import { BufferGeometry, Float32BufferAttribute, Group, Mesh, MeshBasicMaterial } from 'three';
import type { CombatRank } from './ranks';

import { sentinelFloorCrack, sentinelFloorHeight } from './sentinelFloorPaths';

export function pendingSealPulse(timeMs: number, motion: boolean) {
  return motion ? .5 - .5 * Math.cos(timeMs * Math.PI * 2 / 2550) : .46;
}

function crackRibbon(width: number, lift: number) {
  const vertices: number[] = [];
  for (const [index, points] of sentinelFloorCrack.entries()) {
    for (let i = 1; i < points.length; i++) {
      const a = points[i - 1]!, b = points[i]!;
      const dx = b.x - a.x, dz = b.z - a.z;
      const half = width * (index ? .32 : .5) / Math.hypot(dx, dz);
      const ox = -dz * half, oz = dx * half, y = sentinelFloorHeight + lift;
      // Natural hairline tips. The middle stays legible without outlining a broad track.
      const taper = (at: number) => at === 0 ? (index ? .75 : .36) : at === points.length - 1 ? .17 : .82 + (at % 3) * .09;
      const from = taper(i - 1), to = taper(i);
      const l = [a.x + ox * from, y, a.z + oz * from], r = [a.x - ox * from, y, a.z - oz * from];
      const nextL = [b.x + ox * to, y, b.z + oz * to], nextR = [b.x - ox * to, y, b.z - oz * to];
      vertices.push(...l, ...nextL, ...r, ...r, ...nextL, ...nextR);
    }
  }
  return new BufferGeometry().setAttribute('position', new Float32BufferAttribute(vertices, 3));
}

/** Render on the stage before either fighter pass. No pixel-space sprite can cover a unit. */
export function createSentinelFloorCracks(centers: Readonly<Record<CombatRank, number>>) {
  const group = new Group();
  group.name = 'Fissures du sceau sur les dalles';
  group.visible = false;
  const styles = [
    { color: '#c788ff', width: .23, lift: 0 },
    { color: '#2a172e', width: .112, lift: .001 },
    { color: '#ffd6aa', width: .047, lift: .002 },
  ] as const;
  const layers = styles.map(style => ({
    geometry: crackRibbon(style.width, style.lift),
    material: new MeshBasicMaterial({ color: style.color, transparent: true, depthWrite: false }),
  }));
  const marks = Object.entries(centers).map(([rank, x]) => {
    const mark = new Group();
    mark.name = rank;
    mark.position.x = x;
    mark.visible = false;
    for (const [i, layer] of layers.entries()) {
      const mesh = new Mesh(layer.geometry, layer.material);
      mesh.renderOrder = 20 + i;
      mark.add(mesh);
    }
    group.add(mark);
    return mark;
  });
  return {
    group,
    setRanks(ranks: ReadonlySet<CombatRank>) {
      group.visible = ranks.size > 0;
      for (const mark of marks) mark.visible = ranks.has(mark.name as CombatRank);
    },
    pulse(now: number, motion: boolean) {
      const light = pendingSealPulse(now, motion);
      layers[0]!.material.opacity = .10 + .14 * light;
      layers[1]!.material.opacity = .82;
      layers[2]!.material.opacity = .53 + .23 * light;
    },
    dispose() {
      for (const { material, geometry } of layers) { material.dispose(); geometry.dispose(); }
      group.clear();
    },
  };
}
