import { Mesh, PlaneGeometry, Scene, ShaderMaterial, Texture, Vector2, type WebGLRenderer } from 'three';
import { HALL_FLOOR_Y } from './hallFloorLayout';
import type { HallTreasurePlacement } from './hallTreasures';

/** An animated pass samples the cached Hall depth, so architecture and miniatures
 * can occlude the light without redrawing the entire room for every flicker. */
export function createHallTreasureArt(depth: Texture) {
  const scene = new Scene();
  const geometry = new PlaneGeometry(.57, .41);
  const surfaceSize = new Vector2(1, 1);
  const seconds = { value: 0 };
  const motionEnabled = { value: 0 };
  function material(ready: boolean) {
    return new ShaderMaterial({
      depthTest: false, depthWrite: false, transparent: true, toneMapped: false,
      uniforms: {
        hallDepth: { value: depth }, surfaceSize: { value: surfaceSize }, seconds, motionEnabled,
        claimable: { value: ready ? 1 : 0 },
      },
      vertexShader: `
        varying vec2 glintUv;
        varying float phase;
        void main() {
          glintUv = uv;
          phase = modelMatrix[3].x * 1.8 + modelMatrix[3].z * .65;
          gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.);
        }
      `,
      fragmentShader: `
        uniform sampler2D hallDepth;
        uniform vec2 surfaceSize;
        uniform float seconds;
        uniform float motionEnabled;
        uniform float claimable;
        varying vec2 glintUv;
        varying float phase;

        void main() {
          float wallDepth = texture2D(hallDepth, gl_FragCoord.xy / surfaceSize).r;
          if (gl_FragCoord.z > wallDepth + .000003) discard;

          float breath = .83 + motionEnabled * .17 * sin(seconds * 3.2 + phase);
          vec2 p = (glintUv - vec2(.5, .28)) * vec2(1.0, 1.30);
          float dist = abs(p.x) + abs(p.y) * .8;
          float width = max(.011, fwidth(dist));
          float gem = 1. - smoothstep(.16 - width, .16 + width, dist);
          float face = smoothstep(-.05, .01, p.x) * (1. - smoothstep(.10,.16, p.y - p.x*.38));
          vec3 jewel = mix(vec3(.83,.27,.078),vec3(1.,.79,.30),face);
          float glow = (1. - smoothstep(.08, .5, length(p))) * (.25 + .16 * claimable) * breath;

          vec2 spark = abs(glintUv - vec2(.50, .72));
          float vertical = (1.-smoothstep(.013, .055, spark.x)) * (1.-smoothstep(.025,.19,spark.y));
          float horizontal = (1.-smoothstep(.018, .075, spark.y)) * (1.-smoothstep(.027,.14,spark.x));
          float flare = max(vertical, horizontal) * (.58 + .28 * claimable) * breath;
          vec3 color = mix(vec3(.99,.48,.12), jewel, gem);
          color = mix(color, vec3(1.,.94,.69), flare);
          gl_FragColor = vec4(color, max(max(gem * .96, glow), flare));
          #include <colorspace_fragment>
        }
      `,
    });
  }
  const locked = material(false), ready = material(true);
  const glints = new Map<string, Mesh>();
  return {
    scene,
    update(sites: readonly HallTreasurePlacement[]) {
      const remaining = new Set(sites.map(site => site.nodeId));
      for (const [id, glint] of glints) {
        if (remaining.has(id)) continue;
        scene.remove(glint);
        glints.delete(id);
      }
      for (const site of sites) {
        let glint = glints.get(site.nodeId);
        if (!glint) {
          glint = new Mesh(geometry, locked);
          glints.set(site.nodeId, glint);
          glint.name = 'Éclats · ' + site.nodeId;
          scene.add(glint);
        }
        glint.material = site.canClaim ? ready : locked;
        glint.position.set(site.x, HALL_FLOOR_Y + .15, site.z);
      }
    },
    tick(renderer: WebGLRenderer, time: number, motion: boolean) {
      renderer.getDrawingBufferSize(surfaceSize);
      seconds.value = time / 1000;
      motionEnabled.value = Number(motion);
    },
    get hasGlints() { return glints.size > 0; },
    dispose() {
      scene.clear();
      glints.clear();
      geometry.dispose();
      locked.dispose();
      ready.dispose();
    },
  };
}
