import {
  AdditiveBlending, DataTexture, LinearFilter, Matrix4, Mesh, Object3D, OrthographicCamera, PerspectiveCamera, PlaneGeometry, Scene,
  ShaderMaterial, Sprite, SpriteMaterial, Texture, Vector2, Vector3, Vector4, WebGLRenderer, WebGLRenderTarget,
} from 'three';
import { hallHd2dGlsl } from './hallHd2d';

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

/**
 * Cache a soft, surface-aware mask for each wall candle. The moving composite
 * only blends the four channels, instead of unprojecting the room on each frame.
 */
export function makeHallLightSurface(color: Texture, depth: Texture, spill: Vector4[], hd2d = false) {
  const sources = Array.from({ length: 4 }, (_, i) => spill[i] ?? new Vector4(0, 0, 0, 0));
  const strength = new Vector4();
  const inverseSurface = new Vector2(1, 1);
  const clip = new Vector2(.1, 80);
  const inverseProjection = new Matrix4();
  const cameraWorld = new Matrix4();
  const masks = new WebGLRenderTarget(1, 1, { depthBuffer: false, stencilBuffer: false, minFilter: LinearFilter, magFilter: LinearFilter });
  const scene = new Scene();
  const camera = new OrthographicCamera(-1, 1, 1, -1, 0, 2);
  camera.position.z = 1;
  const geometry = new PlaneGeometry(2, 2);
  const vertexShader = `
    varying vec2 vSurfaceUv;
    void main() {
      vSurfaceUv = uv;
      gl_Position = vec4(position.xy, 0.0, 1.0);
    }
  `;
  const bake = new ShaderMaterial({
    depthTest: false, depthWrite: false, toneMapped: false,
    uniforms: {
      architectureDepth: { value: depth },
      inverseProjection: { value: inverseProjection }, cameraWorld: { value: cameraWorld },
      candleSpill: { value: sources },
    },
    vertexShader,
    fragmentShader: `
      uniform sampler2D architectureDepth;
      uniform mat4 inverseProjection;
      uniform mat4 cameraWorld;
      uniform vec4 candleSpill[4];
      varying vec2 vSurfaceUv;

      float maskAt(vec3 surface, vec3 source) {
        vec3 delta = surface - source;
        // Only silhouette-correct rear surfaces, not the nearer columns/graph.
        float onWall = smoothstep(-1.85, -1.02, delta.z) * (1.0 - smoothstep(-.19, .035, delta.z));
        float updraft = smoothstep(-.35, 1.25, delta.y);
        vec2 shape = vec2((delta.x - delta.y * .075) * mix(.91, .69, updraft),
          (delta.y - .16) * mix(.99, .61, updraft));
        float fade = 1.0 - smoothstep(.44, 2.42, length(shape));
        return fade * fade * onWall;
      }
      void main() {
        float z = texture2D(architectureDepth, vSurfaceUv).r;
        vec4 unprojected = inverseProjection * vec4(vSurfaceUv * 2.0 - 1.0, z * 2.0 - 1.0, 1.0);
        vec3 surface = (cameraWorld * vec4(unprojected.xyz / unprojected.w, 1.0)).xyz;
        gl_FragColor = vec4(maskAt(surface, candleSpill[0].xyz), maskAt(surface, candleSpill[1].xyz),
          maskAt(surface, candleSpill[2].xyz), maskAt(surface, candleSpill[3].xyz));
      }
    `,
  });
  scene.add(new Mesh(geometry, bake));
  const material = new ShaderMaterial({
    depthTest: false, depthWrite: false, toneMapped: false,
    uniforms: { architectureColor: { value: color }, lightMasks: { value: masks.texture }, candleStrength: { value: strength },
      ...(hd2d && { architectureDepth: { value: depth }, inverseSurface: { value: inverseSurface }, clipDepth: { value: clip } }), },
    vertexShader,
    fragmentShader: `
      uniform sampler2D architectureColor;
      uniform sampler2D lightMasks;
      uniform vec4 candleStrength;
      varying vec2 vSurfaceUv;
      ${hd2d ? `uniform sampler2D architectureDepth; uniform vec2 inverseSurface, clipDepth; ${hallHd2dGlsl}` : ''}
      void main() {
        vec3 base = texture2D(architectureColor, vSurfaceUv).rgb;
        float warmth = .24 * dot(texture2D(lightMasks, vSurfaceUv), candleStrength);
        vec3 amber = vec3(1.0, .48, .16) * warmth;
        base += amber * (vec3(1.0) - base * .62);
        ${hd2d ? `base = hallHd2dGrade(architectureColor, architectureDepth, vSurfaceUv, inverseSurface,
          clipDepth, vec2(8.0, 19.0), vec2(.50, .79), base, warmth);` : ''}
        gl_FragColor = vec4(base, 1.0);
        #include <colorspace_fragment>
      }
    `,
  });
  return {
    material,
    bakeMaterial: bake,
    setCamera(view: PerspectiveCamera) {
      inverseProjection.copy(view.projectionMatrixInverse);
      clip.set(view.near, view.far);
      cameraWorld.copy(view.matrixWorld);
    },
    bake(renderer: WebGLRenderer, width: number, height: number) {
      masks.setSize(Math.ceil(width / 2), Math.ceil(height / 2));
      inverseSurface.set(1 / width, 1 / height);
      renderer.setRenderTarget(masks);
      try {
        renderer.clear();
        renderer.render(scene, camera);
      } finally { renderer.setRenderTarget(null); }
    },
    update() { strength.set(sources[0]!.w, sources[1]!.w, sources[2]!.w, sources[3]!.w); },
    dispose() {
      masks.dispose();
      geometry.dispose();
      bake.dispose();
      material.dispose();
    },
  };
}
