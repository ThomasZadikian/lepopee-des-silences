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

  it('creates a single decorated room, with four pillars flanking its central axis', () => {
    const art = createHallInterior();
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
