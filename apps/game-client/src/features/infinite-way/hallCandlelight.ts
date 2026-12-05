import {
  AdditiveBlending, DataTexture, LinearFilter, Object3D, Scene, Sprite, SpriteMaterial, Vector3,
} from 'three';

/** A continuous, low-amplitude breath with a different phase per flame. */
export function candleBreath(time: number, index: number, motion: boolean) {
  if (!motion) return { intensity: 1, drift: 0 };
  const phase = index * 2.32;
  const wave = time * .0028 + phase;
  return { intensity: 1 + .096 * Math.sin(wave) + .043 * Math.sin(wave * 1.73 - .9),
    drift: Math.sin(wave - .7) * .019 };
}

function radialFlameTexture() {
  const size = 40;
  const data = new Uint8Array(size * size * 4);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const i = (y * size + x) * 4;
      const r = Math.hypot((x + .5) / size * 2 - 1, (y + .5) / size * 2 - 1);
      data[i] = data[i + 1] = data[i + 2] = 255;
      data[i + 3] = 255 * Math.max(0, 1 - r * r) ** 2.6;
    }
  }
  const texture = new DataTexture(data, size, size);
  texture.magFilter = texture.minFilter = LinearFilter;
  texture.needsUpdate = true;
  return texture;
}

/** Cheap additive pass, independent from the cached lit architecture. */
export function makeHallCandlelight(pins: readonly Object3D[]) {
  const scene = new Scene();
  const texture = radialFlameTexture();
  const center = new Vector3();
  function sprite(color: number, blend: boolean) {
    const material = new SpriteMaterial({
      color, map: texture, transparent: true, depthTest: false, depthWrite: false,
      ...(blend ? { blending: AdditiveBlending } : {}),
    });
    const sprite = new Sprite(material);
    scene.add(sprite);
    return sprite;
  }
  const flames = pins.map(pin => ({ pin, halo: sprite(0xfc8932, true), body: sprite(0xffdb88, false),
    core: sprite(0xfff1b6, true) }));
  return {
    scene,
    update(time: number, motion: boolean) {
      for (const [index, { pin, halo, body, core }] of flames.entries()) {
        const { intensity, drift } = candleBreath(time, index, motion);
        pin.getWorldPosition(center);
        halo.position.copy(center);
        body.position.copy(center);
        core.position.copy(center);
        halo.position.x += drift * .55;
        body.position.x += drift;
        core.position.x += drift * .48;
        core.position.y -= .028;
        halo.scale.set(.65 * intensity, .51 * intensity, 1);
        body.scale.set(.115, .253 * intensity, 1);
        core.scale.set(.052, .123 * intensity, 1);
        halo.material.opacity = .27 * intensity;
        body.material.opacity = .95;
        core.material.opacity = .67;
      }
    },
    dispose() {
      texture.dispose();
      for (const { halo, body, core } of flames) {
        halo.material.dispose();
        body.material.dispose();
        core.material.dispose();
      }
    },
  };
}
