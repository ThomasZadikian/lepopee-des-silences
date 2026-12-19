import { describe, expect, it } from 'vitest';
import { routeFor } from './choreography';
import { spatialPalaceReservations, spatialEncounterArtPoint, spatialRestArtPoint, spatialTrayArtPoint } from './spatialReservations';

describe('spatial Palace decoration reservations', () => {
  it('protects the server approach points, authored objects, and art offsets without duplicates', () => {
    const register = { x: -7, z: -3 }, post = { x: 0, z: -4 }, threshold = { x: 0, z: -8 };
    const threat = { x: 7, z: 2 }, rest = { x: -7, z: 3 }, tray = { x: -3, z: 6 }, cache = { x: 9, z: 3 };
    const one = [threshold, post, register, threat, rest, tray, cache];
    const protectedPoints = spatialPalaceReservations({
      spatialLandmarks: [register, cache, { x: Infinity, z: 0 }],
      spatialGate: [{ approach: post }, { approach: threshold }],
      spatialEncounter: { approach: threat }, spatialRest: { approach: rest }, spatialTray: { approach: tray },
      spatialCaches: [{ point: cache }],
    });
    expect(protectedPoints).toHaveLength(10);
    expect(protectedPoints).toEqual(expect.arrayContaining([
      ...one, spatialEncounterArtPoint(threat), spatialRestArtPoint(rest), spatialTrayArtPoint(tray),
    ]));
    expect(spatialPalaceReservations({ spatialLandmarks: [...protectedPoints].reverse() })).toEqual(protectedPoints);
  });

  it.each([false, true])('preserves a safe decorative lane with either room layout (Palier=%s)', palier => {
    const points = spatialPalaceReservations({
      spatialLandmarks: [{ x: 0, z: 8 }, { x: 0, z: -6 }, { x: 9, z: 2 }],
      spatialGate: [{ approach: { x: -9, z: -4 } }],
      spatialTray: { approach: { x: -6, z: 2 } }, spatialRest: { approach: { x: 7, z: -4 } },
    });
    const lane = routeFor(points, 1, palier) ?? routeFor(points, -1, palier);
    expect(lane).not.toBeNull();
    if (!lane) return;
    for (let z = lane.start; z <= lane.end; z += .25) {
      expect(points.every(point => Math.hypot(point.x - lane.x, point.z - z) >= 1.94)).toBe(true);
    }
  });
});
