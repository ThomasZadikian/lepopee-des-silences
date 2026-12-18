import type { MeshBasicMaterial } from 'three';

// Quantize in local UVs, not screen space. A moving door or turning leaf
// keeps its pattern. Preserve the authored alpha, tints and occlusion fades.
export function palierPixelFinish(material: MeshBasicMaterial, columns: number, rows: number) {
  material.customProgramCacheKey = () => 'palier-ink-v1';
  material.onBeforeCompile = shader => {
    shader.uniforms.palierGrid = { value: [Math.max(1, Math.round(columns)), Math.max(1, Math.round(rows))] };
    shader.fragmentShader = 'uniform vec2 palierGrid;\n' + shader.fragmentShader.replace('#include <map_fragment>', `
      vec2 uvCell = (floor(vMapUv * palierGrid) + .5) / palierGrid;
      vec4 ink = textureGrad(map, uvCell, dFdx(vMapUv), dFdy(vMapUv));
      vec3 colorInk = ink.rgb * vec3(1.05, .91, 1.17) + vec3(.003,.002,.013);
      vec3 tones = floor(sqrt(colorInk) * 32. + .5) / 32.;
      diffuseColor *= vec4(tones * tones, ink.a);
    `);
  };
}
