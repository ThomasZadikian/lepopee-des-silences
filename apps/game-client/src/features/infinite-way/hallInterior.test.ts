import { Box3, PerspectiveCamera, Vector3 } from 'three';
import { describe, expect, it } from 'vitest';
import { createHallInterior, frameHallInterior } from './hallInterior';
import { HALL_VANISHING_POINT } from './hallPerspective';
import { hallArchitectureDoors, projectHallDoorX } from './hallDecor';

function screen(point: Vector3, camera: PerspectiveCamera) {
  const projection = point.project(camera);
  return { x: 50 + 50 * projection.x, y: 50 - 50 * projection.y };
}

describe('Hall intérieur', () => {
  it.each([[1366, 575], [1024, 420]])('aligns the architecture with the paths at %d × %d', (width, height) => {
    const camera = new PerspectiveCamera(38, 1, .1, 80);
    frameHallInterior(camera, width, height);
    const center = screen(new Vector3(0, camera.position.y, -40), camera);
    expect(center.x).toBeCloseTo(HALL_VANISHING_POINT.x);
    expect(center.y).toBeCloseTo(HALL_VANISHING_POINT.y);
    const pathNear = screen(new Vector3(2.22, 0, 4), camera);
    const pathFar = screen(new Vector3(2.22, 0, -8), camera);
    expect(pathFar.x).toBeLessThan(pathNear.x);
    expect(pathFar.y).toBeLessThan(pathNear.y);
  });

  it.each([
    [1366, 575, [50]], [1366, 575, [39.5, 60.5]], [1366, 575, [36, 50, 64]],
    [1024, 420, [50]], [1024, 420, [39.5, 60.5]], [1024, 420, [36, 50, 64]],
  ] as const)('places the physical doors exactly at their %d × %d exit anchors', (width, height, xs) => {
    const camera = new PerspectiveCamera(38, 1, .1, 80);
    frameHallInterior(camera, width, height);
    const exits = xs.map((x, i) => ({ id: `exit-${i}`, x, y: 41 }));
    const art = createHallInterior(exits);
    try {
      const doors = art.group.getObjectByName('Portes de la Galerie')!;
      expect(doors.children).toHaveLength(exits.length);
      expect(art.group.getObjectByName('Vitrail')).toBeUndefined();
      for (const exit of exits) {
        const point = screen(doors.getObjectByName(exit.id)!.position.clone(), camera);
        expect(point.x).toBeCloseTo(projectHallDoorX(exit.x, width / height));
        expect(point.y).toBeCloseTo(exit.y);
      }
    } finally { art.dispose(); }
  });

  it('rotates the gallery doors toward the aisle without moving the stair-side one', () => {
    const anchors = hallArchitectureDoors([]);
    const art = createHallInterior(anchors);
    try {
      const door = (lane: number) => art.group.getObjectByName('hall-architecture-' + lane)!;
      expect(door(1).rotation.y).toBeCloseTo(Math.PI / 2);
      expect(door(9).rotation.y).toBeCloseTo(-Math.PI / 2);
      expect(door(1).position.x).toBeCloseTo(-9.25);
      expect(door(9).position.x).toBeCloseTo(9.25);
      expect(door(7).position.z).toBeCloseTo(door(5).position.z);
      expect(door(1).position.z).toBeGreaterThan(door(7).position.z + 7);
    } finally { art.dispose(); }
  });

  it('does not draw a false exit if the room offers none', () => {
    const art = createHallInterior();
    try {
      expect(art.group.getObjectByName('Portes de la Galerie')?.children).toHaveLength(0);
      expect(art.group.getObjectByName('Escalier du fond')?.visible).toBe(false);
      expect(art.candlePins.length).toBeGreaterThan(0);
    } finally { art.dispose(); }
  });

  it.each([[1366, 575], [1024, 420]])('groups chairs into usable salons at %d × %d', (width, height) => {
    const art = createHallInterior();
    try {
      const room = art.group;
      const salon = room.getObjectByName('Salon de thé')!;
      const carpet = room.getObjectByName('Tapis bordeaux')!;
      const pillars = room.getObjectByName('Quatre piliers')!.children;
      const chairs = salon.children.filter(child => child.name === 'Fauteuil');
      expect(chairs).toHaveLength(4);
      const camera = new PerspectiveCamera(38, 1, .1, 80);
      frameHallInterior(camera, width, height);
      const bounds = (name: string) => new Box3().setFromObject(room.getObjectByName(name)!);
      const clearances = (a: Box3, b: Box3) => Math.max(
        a.min.x - b.max.x, b.min.x - a.max.x, a.min.z - b.max.z, b.min.z - a.max.z,
      );
      for (const [i, chair] of chairs.entries()) {
        const footprint = new Box3().setFromObject(chair);
        expect(footprint.min.y).toBeCloseTo(0); // all legs meet the floor
        expect(clearances(footprint, new Box3().setFromObject(carpet))).toBeGreaterThan(.1);
        for (const pillar of pillars)
          expect(clearances(footprint, new Box3().setFromObject(pillar))).toBeGreaterThan(.1);
        for (const neighbour of chairs.slice(i + 1))
          expect(clearances(footprint, new Box3().setFromObject(neighbour))).toBeGreaterThan(.1);
        for (const table of ['Grande table', 'Guéridon'])
          expect(clearances(footprint, bounds(table))).toBeGreaterThan(.1);
        const facing = new Vector3(0, 0, 1).applyQuaternion(chair.quaternion);
        const table = room.getObjectByName(chair.position.x > 0 ? 'Guéridon' : 'Grande table')!;
        expect(facing.dot(table.position.clone().sub(chair.position).normalize())).toBeCloseTo(1);
      }
      for (const [a, b] of [[chairs[0]!, chairs[1]!], [chairs[2]!, chairs[3]!]]) {
        const near = screen(a.position.clone().add(new Vector3(0, .8, 0)), camera);
        const far = screen(b.position.clone().add(new Vector3(0, .8, 0)), camera);
        expect(Math.abs(near.x - far.x)).toBeGreaterThan(4);
      }
    } finally { art.dispose(); }
  });

  it('keeps the dining surface and seating at human-scale heights on the shared floor', () => {
    const art = createHallInterior();
    try {
      art.group.updateMatrixWorld(true);
      const table = new Box3().setFromObject(art.group.getObjectByName('Plateau de table')!);
      const seat = new Box3().setFromObject(art.group.getObjectByName('Assise')!);
      expect(table.max.y).toBeGreaterThan(.70);
      expect(table.max.y).toBeLessThan(.88);
      expect(seat.max.y).toBeGreaterThan(.42);
      expect(seat.max.y).toBeLessThan(.56);
    } finally { art.dispose(); }
  });

  it('creates a single decorated room, with four pillars flanking its central axis', () => {
    const art = createHallInterior([{ id: 'exit', x: 50, y: 41 }]);
    try {
      const pillars = art.group.getObjectByName('Quatre piliers')!;
      expect(pillars.children).toHaveLength(4);
      expect(pillars.children.filter(pillar => pillar.position.x < 0)).toHaveLength(2);
      expect(art.group.getObjectByName('Escalier du fond')?.children.length).toBeGreaterThan(7);
      expect(art.group.getObjectByName('Salon de thé')?.children.length).toBeGreaterThan(4);
      expect(art.group.getObjectByName('Tapis bordeaux')).toBeDefined();
    } finally { art.dispose(); }
  });
});
