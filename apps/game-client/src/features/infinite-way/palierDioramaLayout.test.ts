import { expect, it } from 'vitest';
import { PALIER_DOORS, PALIER_ENTRY, PALIER_TOME, PALIER_FURNITURE } from './palierDioramaLayout';

it('préserve les deux portes du décor et dégage l’arrivée et le Tome', () => {
  expect(PALIER_DOORS).toHaveLength(2);
  expect(PALIER_DOORS[0]?.x).not.toEqual(PALIER_DOORS[1]?.x);
  for (const point of [PALIER_ENTRY, PALIER_TOME, ...PALIER_DOORS]) {
    for (const item of PALIER_FURNITURE) expect(Math.hypot(point.x - item.x, point.z - item.z)).toBeGreaterThan(1);
  }
});
