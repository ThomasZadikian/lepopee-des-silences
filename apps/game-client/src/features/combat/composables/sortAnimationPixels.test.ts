import { createCanvas, Path2D } from '@napi-rs/canvas';
import { afterAll, beforeAll, describe, expect, it, vi } from 'vitest';
import { playSort, SORT_IDS } from '../../palace-map/composables/sorts';

beforeAll(() => vi.stubGlobal('Path2D', Path2D));
afterAll(() => vi.unstubAllGlobals());

const positions = [
  { cx: 300, cy: 220, ux: 36, uy: 18, d: 0, center: true, dist: 0 },
  { cx: 336, cy: 238, ux: 36, uy: 18, d: 1, center: false, dist: 1 },
  { cx: 300, cy: 256, ux: 36, uy: 18, d: 2, center: false, dist: 2 },
];

describe('spell animation catalog', () => {
  it.each(SORT_IDS)('%s produces changing real pixels and ends cleanly', (id) => {
    const width = 560, height = 400;
    const canvas = createCanvas(width, height);
    const context = canvas.getContext('2d');
    const render = (phase: number) => {
      context.clearRect(0, 0, width, height);
      playSort(context, id, positions, phase, { x: 202, y: 210 });
      return Buffer.from(context.getImageData(0, 0, width, height).data);
    };
    const blank = render(0);
    const frames = [.18, .4, .61, .83].map(render);
    expect(frames.some((frame) => !frame.equals(blank))).toBe(true);
    expect(frames.some((frame) => !frame.equals(frames[0]!))).toBe(true);
    expect(render(1).equals(blank)).toBe(true);
  });
});
