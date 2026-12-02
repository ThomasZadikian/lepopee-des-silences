import { Mesh, MeshStandardMaterial, ShaderChunk, type Object3D } from 'three';

const physicalChunk = '#include <lights_physical_pars_fragment>';
const continuousLighting = 'vec3 irradiance = dotNL * directLight.color;';
const bandedLighting = `
  // Quantize the incidence, not the texture or the whole frame. Keep an anti-aliased
  // transition and Three's shadow attenuation in directLight.color.
  float celBand = 0.19 * smoothstep( 0.10, 0.14, dotNL )
                + 0.39 * smoothstep( 0.41, 0.45, dotNL )
                + 0.42 * smoothstep( 0.72, 0.77, dotNL );
  vec3 irradiance = celBand * directLight.color;
`;

export function toonDiffuseChunk(chunk: string) {
  return chunk.replace(continuousLighting, bandedLighting);
}

const styled = new WeakSet<MeshStandardMaterial>();
const bandedChunk = toonDiffuseChunk(ShaderChunk.lights_physical_pars_fragment);

export function applyCelLighting(group: Object3D) {
  group.traverse(object => {
    if (!(object instanceof Mesh)) return;
    const materials = Array.isArray(object.material) ? object.material : [object.material];
    for (const material of materials) {
      if (!(material instanceof MeshStandardMaterial) || styled.has(material)) continue;
      styled.add(material);
      const configure = material.onBeforeCompile;
      material.onBeforeCompile = function (shader, renderer) {
        configure.call(this, shader, renderer);
        shader.fragmentShader = shader.fragmentShader.replace(physicalChunk, bandedChunk);
      };
      material.customProgramCacheKey = () => 'palais-cel-diffuse-v1';
    }
  });
}

/** Ink only a figure/prop silhouette while baking. Ground tiles and interaction symbols stay quiet. */
export function drawInkedSprite(ctx: CanvasRenderingContext2D, view: HTMLCanvasElement, ink: boolean) {
  if (!ink) {
    ctx.drawImage(view, 0, 0);
    return;
  }
  ctx.save();
  ctx.filter = 'drop-shadow(1px 1px 0px #151320) drop-shadow(-1px -1px 0px #151320)';
  try { ctx.drawImage(view, 0, 0); } finally { ctx.restore(); }
}
