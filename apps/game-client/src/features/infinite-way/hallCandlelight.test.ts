import { Group } from 'three';
import { describe, expect, it } from 'vitest';
import { candleBreath, makeHallCandlelight } from './hallCandlelight';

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
      expect(current.intensity).toBeGreaterThan(.85);
      expect(current.intensity).toBeLessThan(1.15);
      expect(Math.abs(next.intensity - current.intensity)).toBeLessThan(.02);
    }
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
