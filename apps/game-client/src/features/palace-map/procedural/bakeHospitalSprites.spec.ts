// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { createHospitalSprites } from './bakeHospitalSprites';

const renderer = vi.hoisted(() => ({
  render: vi.fn(), dispose: vi.fn(), forceContextLoss: vi.fn(), setSize: vi.fn(),
  setClearColor: vi.fn(), shadowMap: { enabled: false, type: 0 }, fail: false,
}));
vi.mock('three', async (importOriginal) => ({
  ...await importOriginal<typeof import('three')>(),
  WebGLRenderer: class {
    constructor() {
      if (renderer.fail) throw new Error('incompatible context');
      return renderer;
    }
  },
}));

describe('hospital sprite cache', () => {
  const bed = { kind: 'prop', theme: 'room.hopital', prop: 'cot' } as const;
  const tile = { kind: 'floor', theme: 'room.hopital', tint: 'frost', elevation: 0 } as const;
  const drawImage = vi.fn();
  const ctx = { drawImage, save: vi.fn(), scale: vi.fn(), restore: vi.fn(), fillRect: vi.fn(),
    createRadialGradient: () => ({ addColorStop: vi.fn() }) };
  let webglCanvas: HTMLCanvasElement;
  beforeEach(() => {
    vi.clearAllMocks();
    renderer.fail = false;
    renderer.setSize.mockImplementation((width: number, height: number) => {
      webglCanvas.width = width;
      webglCanvas.height = height;
    });
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockImplementation(function (this: HTMLCanvasElement, type) {
      if (type === 'webgl2') {
        webglCanvas = this;
        return {} as WebGL2RenderingContext;
      }
      return ctx as unknown as CanvasRenderingContext2D;
    });
  });
  afterEach(() => vi.restoreAllMocks());

  it('bakes once per recipe, preserves canvas ratios, and frees the context', () => {
    const sprites = createHospitalSprites()!;
    const prop = sprites.getSprite(bed);
    expect(prop).toMatchObject({ width: 256, height: 640 });
    expect(sprites.getSprite(bed)).toBe(prop);
    expect(sprites.getSprite({ ...bed, prop: 'surgicalTray' })).not.toBeNull();
    expect(sprites.getSprite(tile)).toMatchObject({ width: 256, height: 340 });
    expect(sprites.getSprite({ ...tile, elevation: 2 })).not.toBeNull();
    expect(sprites.getSprite({ ...tile, theme: 'room.halldentree' })).toBeNull();
    expect(renderer.setSize).toHaveBeenCalledTimes(2);
    expect(sprites.getSprite({ kind: 'actor', theme: 'room.hopital', figureId: 'porteur', variant: 0, elevation: 0 }))
      .toMatchObject({ width: 256, height: 640 });
    expect(renderer.render).toHaveBeenCalledTimes(4);
    expect(drawImage).toHaveBeenCalledTimes(4);
    sprites.dispose();
    expect(renderer.forceContextLoss).toHaveBeenCalledOnce();
    expect(sprites.getSprite(bed)).toBeNull();
  });

  it('reuses the calmer tile while preserving the window as a separate recipe', () => {
    const sprites = createHospitalSprites()!;
    const quiet = { ...tile, quiet: true, cliffFarLeft: true };
    const corridor = sprites.getSprite({ ...quiet, surfaceSeed: 0 });
    expect(sprites.getSprite({ ...quiet, surfaceSeed: 4 })).toBe(corridor);
    expect(sprites.getSprite({ ...quiet, wardWindow: 'left' })).not.toBe(corridor);
    expect(renderer.render).toHaveBeenCalledTimes(2);
    sprites.dispose();
  });

  it('bakes raised tiles, perimeter walls and blockers with their own anchors and cache keys', () => {
    const sprites = createHospitalSprites()!;
    const baking = { ...tile, battle: true };
    const flat = sprites.getSprite(baking);
    expect(flat).toMatchObject({ width: 256, height: 340 });
    expect(sprites.getSprite({ ...baking, elevation: 2 })).not.toBe(flat);
    expect(sprites.getSprite({ ...baking, cliffFarRight: true })).toMatchObject({ width: 256, height: 640 });
    const blocker = { kind: 'obstacle', theme: 'room.hopital', battle: true, elevation: 2 } as const;
    expect(sprites.getSprite(blocker)).toMatchObject({ width: 256, height: 640 });
    expect(sprites.getSprite({ ...blocker, lamp: true })).not.toBe(sprites.getSprite(blocker));
    expect(renderer.render).toHaveBeenCalledTimes(5);
    sprites.dispose();
  });

  it('serves other rooms with geometry and relit authored artwork without changing anchors', () => {
    const sprites = createHospitalSprites()!;
    const hallTile = { ...tile, theme: 'room.halldentree' };
    const hallWall = { kind: 'obstacle', theme: hallTile.theme, elevation: 1, variant: 2 } as const;
    expect(sprites.getGround(tile)).toBeNull();
    const ground = sprites.getGround(hallTile);
    expect(ground).toMatchObject({ width: 256, height: 340 });
    expect(sprites.getGround(hallTile)).toBe(ground);
    expect(sprites.getGround(hallWall)).toMatchObject({ width: 256, height: 640 });
    expect(sprites.getGround({ kind: 'prop', theme: hallTile.theme, prop: 'bench' }))
      .toMatchObject({ width: 256, height: 640 });
    const ink = document.createElement('canvas');
    ink.width = 128; ink.height = 320;
    const shaded = sprites.relight(ink);
    expect(shaded).toMatchObject({ width: 256, height: 640 });
    expect(sprites.relight(ink)).toBe(shaded);
    expect(renderer.render).toHaveBeenCalledTimes(4);
    ink.width = 0;
    expect(sprites.relight(ink)).toBeNull();
    sprites.dispose();
    expect(sprites.getGround(hallTile)).toBeNull();
  });

  it('evicts inactive assets by texture footprint instead of leaking across camera movement', () => {
    const sprites = createHospitalSprites()!;
    const createInk = () => {
      const ink = document.createElement('canvas');
      ink.width = ink.height = 600;
      return ink;
    };
    const recent = createInk(), old = createInk();
    const olderResult = sprites.relight(old);
    const recentResult = sprites.relight(recent);
    for (let i = 0; i < 10; i++) {
      sprites.relight(createInk());
      expect(sprites.relight(recent)).toBe(recentResult);
    }
    expect(sprites.relight(old)).not.toBe(olderResult);
    const enormous = createInk();
    enormous.width = enormous.height = 2000;
    expect(sprites.relight(enormous)).not.toBe(sprites.relight(enormous));
    sprites.dispose();
  });

  it('returns control to Canvas after context loss or render failure', () => {
    const sprites = createHospitalSprites()!;
    webglCanvas.dispatchEvent(new Event('webglcontextlost'));
    expect(sprites.getSprite(bed)).toBeNull();
    sprites.dispose();
    const failing = createHospitalSprites()!;
    renderer.render.mockImplementationOnce(() => { throw new Error('GPU unavailable'); });
    expect(failing.getSprite(bed)).toBeNull();
    expect(failing.getSprite(tile)).toBeNull();
    failing.dispose();
  });

  it('falls back if the baked texture cannot acquire a 2D context', () => {
    const sprites = createHospitalSprites()!;
    vi.mocked(HTMLCanvasElement.prototype.getContext).mockReturnValueOnce(null);
    expect(sprites.getSprite(tile)).toBeNull();
    expect(renderer.render).not.toHaveBeenCalled();
    sprites.dispose();
  });

  it('declines WebGL when the browser cannot initialise a context', () => {
    renderer.fail = true;
    expect(createHospitalSprites()).toBeNull();
    vi.mocked(HTMLCanvasElement.prototype.getContext).mockReturnValueOnce(null);
    expect(createHospitalSprites()).toBeNull();
  });
});
