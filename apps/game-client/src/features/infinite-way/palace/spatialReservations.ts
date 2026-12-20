import type { Point } from './choreography';

type SpatialPlaces = Readonly<{
  spatialLandmarks?: readonly Point[];
  spatialEncounter?: { approach: Point };
  spatialRest?: { approach: Point };
  spatialGate?: readonly { approach: Point }[];
  spatialTray?: { approach: Point };
  spatialMerchant?: { approach: Point };
  spatialCaches?: readonly { point: Point }[];
}>;

// Offset props away from the party's measured approach cell. Reused for the
// actual art and its reserved positions, without changing collision or targeting.
export const spatialMerchantArtPoint = (point: Point) => ({ x: point.x - .45, z: point.z - 1 });
export const spatialRestArtPoint = (point: Point) => ({ x: point.x - .70, z: point.z - .65 });
export const spatialEncounterArtPoint = (point: Point) => ({ x: point.x + .95, z: point.z - .70 });
export const spatialTrayArtPoint = (point: Point) => ({ x: point.x - .75, z: point.z - .65 });

/** Let decorative workers use the existing protected-lane choreography.
 * Never puts the moving party into the placement geometry: the frame renderer
 * already softens residents near the party without destroying the sprites. */
export function spatialPalaceReservations(places: SpatialPlaces): Point[] {
  const { spatialLandmarks, spatialEncounter, spatialRest, spatialGate, spatialTray, spatialCaches, spatialMerchant } = places;
  const points = [
    ...(spatialLandmarks ?? []),
    ...(spatialEncounter ? [spatialEncounter.approach, spatialEncounterArtPoint(spatialEncounter.approach)] : []),
    ...(spatialMerchant ? [spatialMerchant.approach, spatialMerchantArtPoint(spatialMerchant.approach)] : []),
    ...(spatialRest ? [spatialRest.approach, spatialRestArtPoint(spatialRest.approach)] : []),
    ...(spatialTray ? [spatialTray.approach, spatialTrayArtPoint(spatialTray.approach)] : []),
    ...(spatialGate?.map(site => site.approach) ?? []),
    ...(spatialCaches?.map(site => site.point) ?? []),
  ];
  const byCoordinate = new Map<string, Point>();
  for (const point of points) {
    if (Number.isFinite(point.x) && Number.isFinite(point.z)) byCoordinate.set(`${point.x},${point.z}`, point);
  }
  // Stabilize the render signature if independent endpoint reads complete in a
  // different order (or a spent cache stays protected as an authored landmark).
  return [...byCoordinate.values()].sort((a, b) => a.x - b.x || a.z - b.z);
}
