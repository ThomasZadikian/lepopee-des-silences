import {
  CylinderGeometry, DodecahedronGeometry, Group, Mesh, MeshStandardMaterial, PlaneGeometry, Scene,
  ShaderMaterial, Texture, Vector2, type WebGLRenderer,
} from 'three';
import { HALL_FLOOR_Y, type HallFloorPoint, type HallTrailState } from './hallFloorLayout';

/** Camps live on the same dalles as the encounters. Only flame and warmth need
 * an animated pass: they sample the cached architectural depth like glints. */
export function createHallCampArt(hall: Group, floor: readonly HallFloorPoint[], depth: Texture) {
  const bases = new Group();
  bases.name = 'Foyers de repos';
  hall.add(bases);
  const scene = new Scene();
  const stone = new DodecahedronGeometry(1, 0);
  const log = new CylinderGeometry(.064, .085, .57, 7);
  const rock = new MeshStandardMaterial({ color: '#b28b76', roughness: .88, flatShading: true });
  const wood = new MeshStandardMaterial({ color: '#69412e', roughness: .88, flatShading: true });
  const flare = new PlaneGeometry(1.33, 1.07);
  const surfaceSize = new Vector2(1,1);
  const seconds = { value: 0 };
  const motionEnabled = { value: 0 };

  const camps = floor.filter(point => point.rest && !point.exit).map((point, index) => {
    const base = new Group();
    base.name = 'Pierres du feu · ' + point.id;
    base.position.set(point.x, HALL_FLOOR_Y, point.z);
    bases.add(base);
    for (let i = 0; i < 9; i++) {
      const angle = i * Math.PI * 2 / 9;
      const mesh = new Mesh(stone, rock);
      mesh.position.set(.32 * Math.cos(angle), .048, .32 * Math.sin(angle));
      mesh.rotation.y = i * 1.21;
      mesh.scale.set(.107, .071 + .016 * Math.sin(i * 3), .088);
      base.add(mesh);
    }
    for (const [j, angle] of [.56, 2.16].entries()) {
      const pile = new Group();
      pile.rotation.y = angle;
      const branch = new Mesh(log, wood);
      branch.rotation.z = Math.PI / 2;
      branch.position.y = .071 + .05 * j;
      pile.add(branch);
      base.add(pile);
    }

    const fire = new Mesh(flare, new ShaderMaterial({
      depthTest: false, depthWrite: false, transparent: true, toneMapped: false,
      uniforms: {
        hallDepth: { value: depth }, surfaceSize: { value: surfaceSize }, seconds, motionEnabled,
        intensity: { value: .82 }, phase: { value: index * 2.37 },
      },
      vertexShader: `
        varying vec2 flameUv;
        void main() {
          flameUv = uv;
          gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.);
        }
      `,
      fragmentShader: `
        varying vec2 flameUv;
        uniform sampler2D hallDepth;
        uniform vec2 surfaceSize;
        uniform float seconds, motionEnabled, intensity, phase;
        float tongue(vec2 p, float bend) {
          if (p.y < 0. || p.y > 1.) return 0.;
          float halfWidth = .5 * pow(max(0., sin(3.14159 * pow(p.y, .64))), .73);
          float drift = bend * p.y * p.y - .16 * sin(p.y * 3.14159);
          return 1. - smoothstep(halfWidth - .05, halfWidth + .05, abs(p.x - drift));
        }
        void main() {
          if (gl_FragCoord.z > texture2D(hallDepth, gl_FragCoord.xy/surfaceSize).r + .000003) discard;
          vec2 uv = flameUv;
          float t = seconds * 5.2 + phase;
          float breath = .88 + motionEnabled * (.11 * sin(t) + .065 * sin(t * 1.86));
          float lean = -.22 + .45 * motionEnabled * sin(t*.95);
          vec2 p = vec2((uv.x-.50)*4.0, (uv.y-.18) / (.65 * breath));
          float center = tongue(p, lean);
          float fork = tongue(vec2(p.x*1.36 + .29, p.y*1.42), -.27 - lean);
          float edge = max(center, fork*.88);
          float core = tongue(vec2(1.73*p.x + .09, 1.6*p.y), lean*.7);
          vec3 warm = mix(vec3(1.,.34,.035), vec3(1.,.93,.62), core);
          float haze = (1. - smoothstep(.08,.51,length((uv-vec2(.5,.32))*vec2(1.,.85))));
          float glow = haze * haze * (.17 + .085 * breath);
          gl_FragColor = vec4(mix(vec3(1.,.43,.10), warm, edge), max(edge, glow) * intensity);
          #include <colorspace_fragment>
        }
      `,
    }));
    fire.name = 'Flamme du feu · ' + point.id;
    fire.position.set(point.x, HALL_FLOOR_Y + .405, point.z + .015);
    scene.add(fire);
    return { point, fire };
  });

  return {
    scene,
    get hasCamps() { return camps.length > 0; },
    update(state: HallTrailState) {
      for (const { point, fire } of camps)
        fire.material.uniforms.intensity!.value = state.current === point.id || state.reachable.includes(point.id)
          ? 1 : state.visited?.includes(point.id) ? .56 : .82;
    },
    tick(renderer: WebGLRenderer, time: number, motion: boolean) {
      renderer.getDrawingBufferSize(surfaceSize);
      seconds.value = time / 1000;
      motionEnabled.value = Number(motion);
    },
    dispose() {
      scene.clear();
      bases.removeFromParent();
      for (const { fire } of camps) fire.material.dispose();
      for (const geo of [stone, log, flare]) geo.dispose();
      rock.dispose(); wood.dispose();
    },
  };
}
