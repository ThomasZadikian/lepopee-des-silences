import type { Matrix4, MeshStandardMaterial } from 'three';

export type HallSurface = 'stone' | 'cloth' | 'architecture';

/** Room-space finish, shared by exploration and the rotated combat view. No image assets. */
export function finishHallHd2dMaterial(material: MeshStandardMaterial, kind: HallSurface, roomFromWorld: Matrix4) {
  const prior = material.onBeforeCompile;
  const priorKey = material.customProgramCacheKey();
  material.customProgramCacheKey = () => `${priorKey}:hall-hd2d-${kind}`;
  material.onBeforeCompile = function (shader, renderer) {
    prior.call(this, shader, renderer);
    shader.uniforms.hd2dRoomFromWorld = { value: roomFromWorld };
    shader.vertexShader = shader.vertexShader.replace('#include <common>', `
      #include <common>
      uniform mat4 hd2dRoomFromWorld;
      varying vec3 vHd2dWorld;
    `).replace('#include <project_vertex>', `
      #include <project_vertex>
      vec4 positionInRoom = vec4(transformed, 1.0);
      #ifdef USE_INSTANCING
        positionInRoom = instanceMatrix * positionInRoom;
      #endif
      vHd2dWorld = (hd2dRoomFromWorld * modelMatrix * positionInRoom).xyz;
    `);
    shader.fragmentShader = shader.fragmentShader.replace('#include <common>', `
      #include <common>
      varying vec3 vHd2dWorld;
      float hallHash(vec2 p) {
        vec3 a = fract(vec3(p.xyx) * .1031);
        a += dot(a, a.yzx + 33.33);
        return fract((a.x + a.y) * a.z);
      }
      float hallNoise(vec2 p) {
        vec2 i = floor(p);
        vec2 f = fract(p);
        f = f * f * (3.0 - 2.0 * f);
        return mix(mix(hallHash(i), hallHash(i + vec2(1.0, 0.0)), f.x),
                   mix(hallHash(i + vec2(0.0, 1.0)), hallHash(i + vec2(1.0, 1.0)), f.x), f.y);
      }
    `).replace('#include <color_fragment>', `
      #include <color_fragment>
      vec2 grainUv = vHd2dWorld.xz;
      ${kind === 'stone' ? `
        float turbulence = hallNoise(grainUv * 1.8) + .38 * hallNoise(grainUv * 6.7);
        float veinPhase = dot(grainUv, vec2(3.1, 4.9)) + 7.3 * turbulence;
        float seam = pow(.5 + .5 * sin(veinPhase), 12.0);
        float vein = seam * smoothstep(.40, .80, turbulence);
        float patina = hallNoise(grainUv * 2.3) - .5;
        float flecks = max(0.0, hallNoise(grainUv * 17.0) - .45);
        diffuseColor.rgb *= (.81 + .29 * turbulence + .18 * patina);
        diffuseColor.rgb += vec3(.105, .136, .111) * (vein * .71 + flecks * .55);
      ` : kind === 'cloth' ? `
        vec2 w = grainUv * vec2(56.0, 46.0);
        vec2 fibre = sin(w) * (1.0 - smoothstep(vec2(.20), vec2(2.4), fwidth(w)));
        float pile = .85 + .28 * hallNoise(grainUv * 6.0) + .10 * fibre.x * fibre.y;
        diffuseColor.rgb *= pile;
        diffuseColor.rgb += .047 * vec3(1.0, .39, .28) * floor(hallNoise(grainUv * 14.0) + .28);
      ` : `
        vec2 plaster = vec2(grainUv.x + grainUv.y * .83, vHd2dWorld.y);
        float stains = hallNoise(plaster * 3.4) * .69 + hallNoise(plaster * 11.0) * .31;
        diffuseColor.rgb *= .79 + .38 * stains;
      `}
    `);
  };
}
