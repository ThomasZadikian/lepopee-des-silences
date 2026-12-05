import { PerspectiveCamera, Vector3 } from 'three';
import { describe, expect, it } from 'vitest';
import { createHallInterior, frameHallInterior } from './hallInterior';
import { HALL_VANISHING_POINT } from './hallPerspective';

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
      art.placeDoors(camera);
      const doors = art.group.getObjectByName('Portes du fond')!;
      expect(doors.children).toHaveLength(exits.length);
      expect(art.group.getObjectByName('Vitrail')).toBeUndefined();
      for (const exit of exits) {
        const point = screen(doors.getObjectByName(exit.id)!.position.clone(), camera);
        expect(point.x).toBeCloseTo(exit.x);
        expect(point.y).toBeCloseTo(exit.y);
      }
    } finally { art.dispose(); }
  });

  it('does not draw a false exit if the room offers none', () => {
    const art = createHallInterior();
    try {
      expect(art.group.getObjectByName('Portes du fond')?.children).toHaveLength(0);
      expect(art.group.getObjectByName('Escalier du fond')?.visible).toBe(false);
      expect(art.candlePins.length).toBeGreaterThan(0);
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
