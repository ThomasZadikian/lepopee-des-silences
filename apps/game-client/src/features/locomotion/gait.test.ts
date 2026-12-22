import { describe, expect, it, vi } from 'vitest';
import { walkFacing } from '../camp/prologueMotion';
import { hallSector } from '../infinite-way/hallPixelActors';
import { bearingRows, heroIndex } from './actor';
import { createGait } from './gait';
import { drawHero } from './hero';
import { createButler } from './butler';
import { createResident } from './resident';
it('shares all eight bearings between the prologue and the Palace', () => {
  const points = [[0, 1], [1, 1], [1, 0], [1, -1], [0, -1], [-1, -1], [-1, 0], [-1, 1]] as const;
  points.forEach(([x, z], i) => {
    expect(hallSector(Math.atan2(x, z))).toBe(i);
    expect(walkFacing(x, z)).toEqual({ row: bearingRows[i], flip: i > 4 });
  });
  expect(['porteur', 'mina', 'thomas', 'mane', 'mane-canon'].map(heroIndex)).toEqual([0, 1, 2, 3, 3]);
});
describe.each([0, 1, 2, 3, 4])('gait %i', index => {
  it('keeps phase tied to distance and settles after a stop', () => {
    const phases = [30, 60, 120].map(hz => {
      const gait = createGait(index);
      for (let i = 0; i < hz; i++)
        gait.advance(1 / hz, 141 / hz, true);
      const phase = gait.state.pace;
      expect(gait.state.weight).toBe(1);
      for (let i = 0; i < hz * 2; i++)
        gait.advance(1 / hz, 0, true);
      expect(gait.state.weight).toBe(0);
      expect(gait.state.pace).toBe(phase);
      expect(Math.abs(gait.state.item.x)).toBeLessThan(.003);
      return phase;
    });
    expect(phases[0]).toBeCloseTo(phases[1]!, 9);
    expect(phases[1]).toBeCloseTo(phases[2]!, 9);
  });
  it('resets on reduced motion, teleportation and a suspended tab', () => {
    const gait = createGait(index);
    for (const args of [[.016, 1, false], [.03, 80, true], [.7, 1, true]] as const) {
      gait.advance(.2, 35, true);
      expect(gait.state.weight).toBeGreaterThan(0);
      expect(gait.advance(...args)).toEqual(createGait(index).state);
    }
  });
});

// Check geometry invariants with an instrumented context. The browser suite

// exercises decoding, texture upload and the actual DOM and WebGL surfaces.
it('balances canvas transforms and emits finite coordinates for every pose', () => {
  let saves = 0, draws = 0;
  const g = new Proxy({} as CanvasRenderingContext2D, {
    get(_, method) {
      return (...args: unknown[]) => {
        for (const n of args)
          if (typeof n === 'number' && !Number.isFinite(n))
            throw Error(String(method));
        if (method === 'save')
          saves++;
        if (method === 'restore')
          saves--;
        if (method === 'drawImage')
          draws++;
        if (method === 'createRadialGradient')
          return { addColorStop() { } };
      };
    }
  });
  const canvas = { width: 192, height: 192, getContext: () => g } as unknown as HTMLCanvasElement;
  const art = { naturalWidth: 1024, naturalHeight: 1024, src: 'serveuse.webp' } as HTMLImageElement;
  for (const [i, row] of bearingRows.entries()) {
    draws = 0;
    createButler(canvas,art)(.2,20,row,i>4,true);
    for (let n = 0; n < 4; n++)
      drawHero(g, art, n, row, createGait(n).advance(.2, 32, true));
    for (let role = -2; role <= 3; role++) {
      const draw = createResident(canvas, art, art, role, role === -2);
      expect(draw(.2, 20, row, i > 4, true)).toBe(true);
    }
    expect(draws).toBeGreaterThan(10);
    expect(saves).toBe(0);
  }
});

it('uses the painted sceptre and the correct row of Hizumi’s atlas in every direction', () => {
  const img = {} as HTMLImageElement;
  for (const row of bearingRows) {
    const drawImage = vi.fn();
    const ctx = new Proxy({ drawImage }, { get: (target, key) =>
      key === 'drawImage' ? target.drawImage : () => {} }) as unknown as CanvasRenderingContext2D;
    drawHero(ctx, img, 3, row, createGait(3).advance(.1, 8, true));
    expect(drawImage.mock.calls.slice(-3).map((args) => Math.floor(args[2] / 128))).toEqual([row, row, row]);
  }
});
