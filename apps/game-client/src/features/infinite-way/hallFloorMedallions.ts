import {
  BufferGeometry, CircleGeometry, CylinderGeometry, DoubleSide, Float32BufferAttribute, Group,
  Mesh, MeshBasicMaterial, MeshStandardMaterial, RingGeometry, Shape, ShapeGeometry,
} from 'three';
import { HALL_FLOOR_Y, hallFloorLinks, hallTrailTone, type HallFloorPoint, type HallTrailState } from './hallFloorLayout';

export type HallMedallion = { nodeId: string; enemyKey: string; rarity: string };
export type HallMedallionState = HallTrailState & { encounters?: readonly HallMedallion[] };

const brass = '#dab17a';
const colors: Readonly<Record<string, string>> = {
  uncommon: '#a4e7a5', rare: '#91c7fa', epic: '#c4a0ed', legendary: '#f6ad67',
};
const spectrum = ['#ffa2a4', '#ffd991', '#b6fca4', '#8ee5ee', '#b9affc', '#ffc0eb'] as const;

function floorMesh(geometry: BufferGeometry, material: MeshBasicMaterial) {
  const mesh = new Mesh(geometry, material);
  mesh.rotation.x = -Math.PI / 2;
  return mesh;
}

/** A thin strip follows a choice along the real floor rather than crossing furniture in screen space. */
function strip(from: HallFloorPoint, to: HallFloorPoint, width: number) {
  const vertices: number[] = [];
  const samples = 14;
  for (let k = 0; k < samples; k++) {
    const t = k / samples, u = (k + 1) / samples;
    const ease = (n: number) => n * n * (3 - 2 * n);
    const x = from.x + (to.x - from.x) * ease(t);
    const nextX = from.x + (to.x - from.x) * ease(u);
    const z = from.z + (to.z - from.z) * t;
    const nextZ = from.z + (to.z - from.z) * u;
    const dx = nextX - x, dz = nextZ - z, d = Math.hypot(dx, dz) || 1;
    const sideX = dz / d * width, sideZ = -dx / d * width;
    vertices.push(x + sideX, HALL_FLOOR_Y, z + sideZ, x - sideX, HALL_FLOOR_Y, z - sideZ, nextX - sideX, HALL_FLOOR_Y, nextZ - sideZ,
      x + sideX, HALL_FLOOR_Y, z + sideZ, nextX - sideX, HALL_FLOOR_Y, nextZ - sideZ, nextX + sideX, HALL_FLOOR_Y, nextZ + sideZ);
  }
  return new BufferGeometry().setAttribute('position', new Float32BufferAttribute(vertices, 3));
}

/** The backdrop reuses its color/depth target. No new geometry or models are generated per frame. */
export function createHallFloorMedallions(hall: Group, points: readonly HallFloorPoint[], figure: (asset: string) => Group | undefined) {
  const root = new Group();
  root.name = 'Médaillons vivants';
  hall.add(root);
  const ring = new RingGeometry(.255, .305, 32);
  const glow = new CircleGeometry(.367, 32);
  const stone = new CylinderGeometry(.255, .296, .053, 12);
  const mark = new CircleGeometry(.084, 4);
  const fire = new Shape();
  fire.moveTo(-.115, -.025);
  fire.bezierCurveTo(-.16, .025, -.055, .074, -.07, .13);
  fire.quadraticCurveTo(-.015, .099, -.03, .065);
  fire.quadraticCurveTo(.032, .106, .012, .18);
  fire.bezierCurveTo(.124, .106, .16, -.003, .088, -.06);
  fire.quadraticCurveTo(.052, -.012, .025, .02);
  fire.quadraticCurveTo(-.025, -.028, -.025, -.084);
  fire.quadraticCurveTo(-.083, -.074, -.115, -.025);
  const fireMark = new ShapeGeometry(fire);
  const shimmer = spectrum.map((_, slot) => new RingGeometry(.255, .305, 5, 1, slot * Math.PI / 3, Math.PI / 3));
  const materials = new Map<string, MeshBasicMaterial>();
  function paint(color: string, opacity = 1) {
    const key = color + ':' + opacity;
    let material = materials.get(key);
    if (!material) {
      material = new MeshBasicMaterial({ color, opacity, side: DoubleSide, depthWrite: opacity === 1, transparent: opacity !== 1 });
      materials.set(key, material);
    }
    return material;
  }
  const raisedStone = new MeshStandardMaterial({ color: '#38333d', roughness: .86, flatShading: true });
  const bases = points.map(n => {
    const group = new Group();
    group.name = 'Nœud ' + n.id;
    group.position.set(n.x, HALL_FLOOR_Y, n.z);
    const portal = n.exit ? hall.getObjectByName(n.id) : undefined;
    if (portal) group.position.copy(portal.position).setY(portal.position.y + .025);
    if (portal) group.position.z += .11;
    const base = new Mesh(stone, raisedStone);
    base.position.y = .024;
    const halo = floorMesh(glow, paint(brass,.16));
    const band = floorMesh(ring, paint(brass));
    band.position.y = .053;
    const glyph = floorMesh(n.rest ? fireMark : mark, paint(brass));
    glyph.position.y = .057;
    const chromatic = new Group();
    chromatic.position.y = .054;
    shimmer.forEach((geo, slot) => chromatic.add(floorMesh(geo, paint(spectrum[slot]!))));
    group.add(halo, base, band, glyph, chromatic);
    root.add(group);
    return { n, group, base, halo, band, glyph, chromatic, asset: undefined as string | undefined, model: undefined as Group | undefined };
  });
  const links = hallFloorLinks(points).map(({from, to}) => {
    const fine = new Mesh(strip(from,to,.014), paint(brass,.42));
    const bright = new Mesh(strip(from,to,.03), paint('#ffe2a8'));
    root.add(fine, bright);
    return { from, to, fine, bright };
  });
  const templates = new Map<string, Group | undefined>();
  let fingerprint: string | undefined;
  function update(state: HallMedallionState) {
    const key = JSON.stringify([state.current, state.reachable, state.visited, state.hovered, state.preview, state.encounters]);
    if (key === fingerprint) return false;
    fingerprint = key;
    const forecasts = new Map(state.encounters?.map(item => [item.nodeId,item]));
    for (const slot of bases) {
      const { n, group, base, halo, band, glyph, chromatic } = slot;
      const available = state.reachable.includes(n.id);
      const next = state.preview?.includes(n.id) ?? false;
      const current = state.current === n.id;
      const focused = state.hovered === n.id;
      group.visible = available || current || next || (state.visited?.includes(n.id) ?? false);
      if (!group.visible) continue;
      const forecast = forecasts.get(n.id);
      // Locked future nodes only show a small seal. No extra enemy identity is exposed.
      const asset = available ? forecast?.enemyKey : undefined;
      if (slot.asset !== asset) {
        if (slot.model) group.remove(slot.model);
        slot.asset = asset;
        if (asset && !templates.has(asset)) templates.set(asset, figure(asset));
        slot.model = asset ? templates.get(asset)?.clone(true) : undefined;
        if (slot.model) {
          slot.model.name = 'Aperçu ' + asset;
          slot.model.position.y = .052;
          group.add(slot.model);
        }
      }
      const rarity = forecast?.rarity.toLowerCase() ?? '';
      const color = n.rest ? '#f2b871' : available ? colors[rarity] ?? brass : brass;
      const active = focused || next;
      base.visible = available && !n.exit;
      halo.visible = active || current;
      halo.scale.setScalar(n.exit ? 1.65 : focused ? 1.2 : 1);
      halo.material = paint(active ? '#ffda91' : color, active ? .26 : .13);
      chromatic.visible = available && rarity === 'chromatic';
      band.visible = !chromatic.visible;
      band.scale.setScalar(n.exit ? 1.55 : next ? .74 : 1);
      band.material = paint(focused || next ? '#ffe4ae' : color, available || active || current ? .94 : .38);
      glyph.visible = !slot.model && !n.exit;
      glyph.material = paint(color,.8);
      if (slot.model) slot.model.rotation.y = focused ? .27 : .10;
    }
    for (const link of links) {
      const tone = hallTrailTone(link.from.id,link.to.id,state);
      link.bright.visible = tone === 'highlight';
      link.fine.visible = tone === 'reachable' || tone === 'visited';
      link.fine.material = paint(tone === 'visited' ? '#efc588' : brass, tone === 'visited' ? .64 : .43);
    }
    return true;
  }
  return {
    update,
    dispose() {
      root.removeFromParent();
      for (const geo of [ring, glow, stone, mark, fireMark, ...shimmer]) geo.dispose();
      for (const link of links) { link.fine.geometry.dispose(); link.bright.geometry.dispose(); }
      for (const material of materials.values()) material.dispose();
      raisedStone.dispose();
    },
  };
}
