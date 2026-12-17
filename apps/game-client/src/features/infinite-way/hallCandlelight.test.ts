import { Group, PerspectiveCamera, Sprite, Texture } from 'three';
import { describe, expect, it } from 'vitest';
import { candleBreath, makeHallCandlelight, makeHallLightSurface } from './hallCandlelight';

describe('Bougies du Hall', () => {
  it('uses a steady glow when animations are disabled', () => {
    expect(candleBreath(0, 0, false)).toEqual({ intensity: 1, drift: 0 });
    expect(candleBreath(1430, 2, false)).toEqual({ intensity: 1, drift: 0 });
  });

  it('keeps the glow continuous, bounded and out of phase across candles', () => {
    expect(candleBreath(180, 0, true)).not.toEqual(candleBreath(180, 1, true));
    for (let t = 0; t < 3000; t += 33) {
      const current = candleBreath(t, 3, true);
      const next = candleBreath(t + 33, 3, true);
      expect(current.intensity).toBeGreaterThan(.70);
      expect(current.intensity).toBeLessThan(1.30);
      expect(Math.abs(next.intensity - current.intensity)).toBeLessThan(.05);
    }
  });

  it('uses the same strength for the flame, its close halo and the actual wall spill', () => {
    const pin = new Group();
    pin.position.set(1, 2, -12);
    const unbound = new Group();
    const light = makeHallCandlelight([pin, unbound], [pin]);
    const texture = new Texture();
    const camera = new PerspectiveCamera(38, 1, .1, 80);
    camera.position.set(0, 5, 14);
    camera.updateMatrixWorld();
    const composite = makeHallLightSurface(texture, texture, light.spill);
    try {
      composite.setCamera(camera);
      expect(composite.bakeMaterial.uniforms.cameraWorld?.value).toEqual(camera.matrixWorld);
      expect(composite.bakeMaterial.uniforms.inverseProjection?.value).toEqual(camera.projectionMatrixInverse);
      expect(composite.bakeMaterial.uniforms.candleSpill?.value[0]).toBe(light.spill[0]);
      expect(light.spill).toHaveLength(1);
      const [halo, flame] = light.scene.children as Sprite[];
      for (const time of [180, 762, 1453]) {
        light.update(time, true);
        const { intensity } = candleBreath(time, 0, true);
        composite.update();
        expect(composite.material.uniforms.candleStrength?.value.x).toBeCloseTo(intensity);
        expect(halo?.material.opacity).toBeCloseTo(.34 * intensity);
        expect(flame?.scale.y).toBeCloseTo(.285 * intensity);
      }
      light.update(2800, false);
      expect(light.spill[0]?.toArray()).toEqual([1, 2, -12, 1]);
      expect(halo?.material.opacity).toBeCloseTo(.34);
    } finally { composite.dispose(); light.dispose(); texture.dispose(); }
  });

  it('keeps the lightweight sprites attached to the real candle position', () => {
    const parent = new Group();
    parent.position.set(1, 2, 3);
    const pin = new Group();
    pin.position.set(.1, .2, .3);
    parent.add(pin);
    const light = makeHallCandlelight([pin]);
    try {
      light.update(500, false);
      expect(light.scene.children).toHaveLength(3);
      expect(light.scene.children[0]?.position.toArray()).toEqual([1.1, 2.2, 3.3]);
    } finally { light.dispose(); }
  });
});
