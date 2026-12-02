import { describe, expect, it, vi } from 'vitest';
import { buildHospitalLighting, paintHospitalTile } from './hospitalLighting';

const key = (x: number, y: number) => `${x},${y}`;
const cells = Array.from({ length: 48 }, (_, i) => ({ x: i % 8, y: Math.floor(i / 8) }));
describe('hospital room lighting', () => {
  it('uses the bed lamp and window as independent sources and furniture shades the floor', () => {
    const props = new Map([[key(2, 1), 'nightstandCandle'], [key(3, 1), 'cot']]);
    const occluded = buildHospitalLighting(cells, props, new Set());
    const clear = buildHospitalLighting(cells, new Map([[key(2, 1), 'nightstandCandle']]), new Set());
    expect(occluded.window).toBeTruthy();
    expect(occluded.tiles.get(key(2, 1))!.warm).toBeGreaterThan(occluded.tiles.get(key(7, 4))!.warm);
    expect(occluded.tiles.get(key(4, 1))!.warm).toBeLessThan(clear.tiles.get(key(4, 1))!.warm);
    expect(occluded.tiles.get(key(4, 1))!.shade).toBeGreaterThan(clear.tiles.get(key(4, 1))!.shade);
  });

  it('can shade an irregular floor even without a lamp, and never paints a geometric hole', () => {
    expect(buildHospitalLighting([], new Map(), new Set()).window).toBeNull();
    const l = buildHospitalLighting(cells.filter(({ x, y }) => x !== 2 || y !== 2),
      new Map(), new Set([key(0, 0)]));
    expect(l.tiles.has(key(2, 2))).toBe(false);
    expect([...l.tiles.values()].every(t => t.warm === 0)).toBe(true);
    expect(l.tiles.get(key(0, 0))!.shade).toBeGreaterThan(0);
  });

  it('does not invent a window or cast direct light when no open edge exists', () => {
    const lighting = buildHospitalLighting([{ x: 0, y: 0 }], new Map(), new Set([key(0, 0)]));
    expect(lighting.window).toBeNull();
    expect(lighting.tiles.get(key(0, 0))).toMatchObject({ warm: 0, cool: 0 });
  });

  it('composites the light only inside the diamond and restores drawing state', () => {
    const ctx = { save: vi.fn(), restore: vi.fn(), beginPath: vi.fn(), moveTo: vi.fn(),
      lineTo: vi.fn(), closePath: vi.fn(), clip: vi.fn(), fillRect: vi.fn(), fillStyle: '' };
    paintHospitalTile(ctx as unknown as CanvasRenderingContext2D,
      { warm: .12, cool: .09, shade: .23 }, 24, 38, 36);
    expect(ctx.clip).toHaveBeenCalledOnce();
    expect(ctx.fillRect).toHaveBeenCalledTimes(3);
    expect(ctx.restore).toHaveBeenCalledOnce();
    ctx.fillRect.mockClear();
    paintHospitalTile(ctx as unknown as CanvasRenderingContext2D,
      { warm: 0, cool: 0, shade: .23 }, 24, 38, 36);
    expect(ctx.fillRect).toHaveBeenCalledOnce();
  });
});
