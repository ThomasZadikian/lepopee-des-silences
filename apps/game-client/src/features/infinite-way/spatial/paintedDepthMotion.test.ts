import { describe, expect, it } from 'vitest';
import { boundedPaintedParallax } from './paintedDepthMotion';

describe('painted atmosphere parallax', () => {
  const subtle = { x: .30, z: .20, maxX: 2, maxZ: 1 };

  it('moves a light plane relative to the clamped camera without uncoupling the floor', () => {
    expect(boundedPaintedParallax({ x: 4, z: -3 }, subtle, 1, true))
      .toEqual({ x: 1.2, z: expect.closeTo(-.6) });
    expect(boundedPaintedParallax({ x: -40, z: 40 }, subtle, .5, true))
      .toEqual({ x: -1, z: .5 });
  });

  it('never drifts in overview or in reduced motion', () => {
    for (const [follow, motion] of [[0, true], [1, false]] as const) {
      expect(boundedPaintedParallax({x:4,z:4}, subtle, follow, motion)).toEqual({x:0,z:0});
    }
  });
});
