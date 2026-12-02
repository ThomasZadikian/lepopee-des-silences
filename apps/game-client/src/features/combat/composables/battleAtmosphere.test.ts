import { createCanvas } from '@napi-rs/canvas';
import { expect, it, vi } from 'vitest';
import { createObstacleMist, makeBattleAtmosphere, paintBattleDepth } from './battleAtmosphere';

it('anchors stronger cool haze to the far world cells, and keeps the nearest cells clearer', () => {
  const depth = makeBattleAtmosphere(16, 11);
  const rear = depth(0, 0), front = depth(15, 10);
  expect(rear.cool).toBeGreaterThan(front.cool + .18);
  expect(front.warm).toBeGreaterThan(rear.warm);
  expect(depth(-1, -1)).toEqual(rear);
  expect(makeBattleAtmosphere(1, 1)(0, 0)).toEqual({ cool: 0, warm: 0 });
});

it('clips the colour to the ground diamond and restores drawing state', () => {
  const ctx = { save: vi.fn(), restore: vi.fn(), beginPath: vi.fn(), moveTo: vi.fn(),
    lineTo: vi.fn(), clip: vi.fn(), closePath: vi.fn(), fillRect: vi.fn(), fillStyle: '' };
  const ctx2d = ctx as unknown as CanvasRenderingContext2D;
  paintBattleDepth(ctx2d, { cool: .2, warm: .04 }, 100, 50, 80);
  expect(ctx.moveTo).toHaveBeenCalledWith(100, 30);
  expect(ctx.clip).toHaveBeenCalledOnce();
  expect(ctx.fillRect).toHaveBeenCalledTimes(2);
  expect(ctx.restore).toHaveBeenCalledOnce();
  paintBattleDepth(ctx2d, { cool: 0, warm: 0 }, 100, 50, 80);
  expect(ctx.save).toHaveBeenCalledOnce();
});

it('tints obstacle and base together, preserves transparent surroundings and caches nearby shades', () => {
  const original = createCanvas(8, 8);
  const old = original.getContext('2d');
  old.fillStyle = 'rgb(35,25,20)';
  old.fillRect(2, 2, 3, 3);
  const asElement = original as unknown as HTMLCanvasElement;
  const create = vi.fn(() => createCanvas(1, 1));
  vi.stubGlobal('document', { createElement: create });
  try {
    const mist = createObstacleMist();
    expect(mist(asElement, { cool: 0, warm: 0 })).toBe(asElement);
    const near = mist(asElement, { cool: .22, warm: 0 });
    expect(near).not.toBe(asElement);
    expect(mist(asElement, { cool: .215, warm: 0 })).toBe(near);
    expect(create).toHaveBeenCalledOnce();
    const ctx = near.getContext('2d')!;
    expect([...ctx.getImageData(0, 0, 1, 1).data]).toEqual([0, 0, 0, 0]);
    const pixel = ctx.getImageData(3, 3, 1, 1).data;
    expect(pixel[3]).toBe(255);
    expect(pixel[2]).toBeGreaterThan(20);
    create.mockReturnValueOnce({ getContext: () => null } as never);
    expect(mist(asElement, { cool: 0, warm: .08 })).toBe(asElement);
  } finally { vi.unstubAllGlobals(); }
});
