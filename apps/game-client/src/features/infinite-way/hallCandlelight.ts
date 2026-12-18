import {
  AdditiveBlending, DataTexture, LinearFilter, Object3D, Scene,
  Sprite, SpriteMaterial, Vector3, Vector4,
} from 'three';

/** Layer smooth gusts and tremor; the flame, halo and bounced light share this signal. */
export function candleBreath(time: number, index: number, motion: boolean) {
  if (!motion) return { intensity: 1, drift: 0 };
  const phase = index * 2.32;
  const breath = Math.sin(time * .0031 + phase);
  const gust = Math.sin(time * .0057 + phase * .71 - .9);
  return {
    intensity: 1 + .176 * breath + .082 * gust + .036 * Math.sin(time * .0121 + phase * 1.33),
    drift: .027 * Math.sin(time * .0045 + phase - .7) + .011 * gust,
  };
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
export function makeHallCandlelight(pins: readonly Object3D[], wallPins: readonly Object3D[] = [], depthTest = false) {
  const scene = new Scene();
  const texture = radialFlameTexture();
  const center = new Vector3();
  const spill = wallPins.map(() => new Vector4());
  const wallIndex = new Map(wallPins.map((pin, index) => [pin, index]));
  function sprite(color: number, blend: boolean, name: string) {
    const material = new SpriteMaterial({
      color, map: texture, transparent: true, depthTest, depthWrite: false,
      ...(blend ? { blending: AdditiveBlending } : {}),
    });
    const sprite = new Sprite(material);
    sprite.name = name;
    scene.add(sprite);
    return sprite;
  }
  const flames = pins.map(pin => ({ pin, halo: sprite(0xfc8932, true, 'halo'), body: sprite(0xffbb60, false, 'flamme'),
    core: sprite(0xfff1b6, true, 'cœur') }));
  return {
    scene,
    spill,
    update(time: number, motion: boolean, lit = true) {
      for (const [index, { pin, halo, body, core }] of flames.entries()) {
        halo.visible = body.visible = core.visible = lit;
        const { intensity, drift } = candleBreath(time, index, motion);
        pin.getWorldPosition(center);
        // Keep the flame foot at the wick as the tip reaches and leans.
        halo.position.copy(center);
        body.position.copy(center);
        core.position.copy(center);
        const rise = intensity - 1;
        halo.position.x += drift * .55;
        halo.position.y += rise * .087;
        body.position.x += drift;
        body.position.y += rise * .106;
        core.position.x += drift * .48;
        core.position.y += -.028 + rise * .054;
        halo.scale.set(.73 + .24 * rise, .65 + .32 * rise, 1);
        body.scale.set(.105 + .02 * rise, .285 * intensity, 1);
        core.scale.set(.052, .123 * intensity, 1);
        body.material.rotation = -drift * 5.3;
        core.material.rotation = -drift * 3;
        halo.material.opacity = .34 * intensity;
        body.material.opacity = .82 + rise * .28;
        core.material.opacity = .72 + rise * .22;
        const wall = wallIndex.get(pin);
        if (wall !== undefined) spill[wall]!.set(center.x + drift * .8, center.y + rise * .13, center.z, lit ? intensity : 0);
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
