import { describe, expect, it } from 'vitest';
import { HALL_REST_TIMING, hallRestScenes, sampleHallRestFrame } from './hallRestScenes';

describe('cadrage du film commun du feu', () => {
  const cue = HALL_REST_TIMING.dialogueAtSeconds;
  it('part du groupe puis cadre le bon duo ou solo en gardant les bords couverts', () => {
    const [, left, right, , , , , , soloRight] = hallRestScenes;
    expect(sampleHallRestFrame(left, 0, true)).toEqual({ x: 0, y: 0, zoom: 1, black: 0 });
    const l = sampleHallRestFrame(left, cue, true);
    const r = sampleHallRestFrame(right, cue, true);
    expect(l.zoom).toBe(r.zoom);
    expect(l.x).toBeGreaterThan(r.x);
    expect(sampleHallRestFrame(soloRight, cue, true).zoom).toBeGreaterThan(r.zoom);
    expect(sampleHallRestFrame(hallRestScenes[0], cue, true).zoom).toBe(1);
    for (const scene of hallRestScenes) {
      for (let t = 0; t <= HALL_REST_TIMING.durationSeconds; t += .1) {
        const { x, y, zoom } = sampleHallRestFrame(scene, t, true);
        expect(x).toBeLessThanOrEqual(0);
        expect(y).toBeLessThanOrEqual(0);
        expect(x).toBeGreaterThanOrEqual(100 * (1 - zoom));
        expect(y).toBeGreaterThanOrEqual(100 * (1 - zoom));
      }
    }
  });

  it('reprend le plan large avant le zoom final sur le feu, ou reste fixe', () => {
    const scene = hallRestScenes[8];
    expect(sampleHallRestFrame(scene, 7.5, true)).toEqual({ x: 0, y: 0, zoom: 1, black: 0 });
    expect(sampleHallRestFrame(scene, 10.2, true).zoom).toBeGreaterThan(1);
    expect(sampleHallRestFrame(scene, HALL_REST_TIMING.durationSeconds, true).black).toBe(1);
    expect(sampleHallRestFrame(scene, 12.5, false)).toEqual({ x: 0, y: 0, zoom: 1, black: 0 });
  });
});
