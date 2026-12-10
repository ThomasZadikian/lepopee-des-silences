import {
  ClampToEdgeWrapping, NearestFilter, NearestMipmapLinearFilter, RepeatWrapping, SRGBColorSpace,
} from 'three';
import { describe, expect, it } from 'vitest';
import { createHallPixelTexture, type HallPixelSurface } from './hallPixelTextures';

const surfaces: HallPixelSurface[] = ['stone', 'carpet', 'wall', 'panel', 'wood', 'brass', 'ivory'];

describe('Hall static pixel art', () => {
  it.each(surfaces)('produces an opaque, deterministic sRGB %s map without a DOM', (surface) => {
    const a = createHallPixelTexture(surface);
    const b = createHallPixelTexture(surface);
    const { data, width, height } = a.image;
    expect(data).not.toBe(b.image.data);
    expect(Buffer.from(data).equals(Buffer.from(b.image.data))).toBe(true);
    expect(data.length).toBe(width * height * 4);
    expect(data.every((alpha: number, i: number) => i % 4 !== 3 || alpha === 255)).toBe(true);
    expect(new Set(data.filter((_value: number, i: number) => i % 4 === 0)).size).toBeGreaterThan(10);
    expect(a.colorSpace).toBe(SRGBColorSpace);
    expect(a.magFilter).toBe(NearestFilter);
    expect(a.minFilter).toBe(NearestMipmapLinearFilter);
    expect(a.generateMipmaps).toBe(true);
    expect(a.version).toBeGreaterThan(0);
    a.dispose();
    b.dispose();
  });

  it('distinguishes authored rug fringe, gold trim and woven points from the burgundy field', () => {
    const rug = createHallPixelTexture('carpet');
    const { data, width, height } = rug.image;
    const at = (x: number, y: number) => [...data.slice((y * width + x) * 4, (y * width + x) * 4 + 3)];
    expect(height / width).toBe(5);
    expect(rug.wrapS).toBe(ClampToEdgeWrapping);
    expect(rug.wrapT).toBe(ClampToEdgeWrapping);
    expect(at(0, 100)[0]!).toBeLessThan(at(4, 100)[0]!);
    expect(at(4, 100)[1]!).toBeGreaterThan(at(25, 100)[1]!);
    expect(at(63, 70)[1]!).toBeGreaterThan(at(25, 70)[1]!);
    rug.dispose();
  });

  it('centers a bronze rosette on petrol without tiling the panel border', () => {
    const panel = createHallPixelTexture('panel');
    const { data, width, height } = panel.image;
    const red = (x: number, y: number) => data[(y * width + x) * 4]!;
    expect(panel.wrapS).toBe(ClampToEdgeWrapping);
    expect(panel.wrapT).toBe(ClampToEdgeWrapping);
    expect(red(width / 2, height / 2)).toBeGreaterThan(red(width / 2, 20) + 60);
    expect(red(10, height / 2)).toBeLessThan(red(4, height / 2) - 40);
    panel.dispose();
  });

  it('gives adjacent stone batches different mineral patterns at the same scale', () => {
    const stone = createHallPixelTexture('stone', 0);
    const other = createHallPixelTexture('stone', 2);
    expect(stone.image.width).toBe(other.image.width);
    expect(stone.wrapS).toBe(RepeatWrapping);
    expect(stone.wrapT).toBe(RepeatWrapping);
    expect(Buffer.from(stone.image.data).equals(Buffer.from(other.image.data))).toBe(false);
    stone.dispose();
    other.dispose();
  });
});
