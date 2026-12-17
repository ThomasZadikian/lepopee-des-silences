import { Color, Mesh, MeshStandardMaterial, type Object3D } from 'three';
import { applyCelLighting } from '../../shared/graphics/celLighting';

function desaturate(color: Color) {
  const luminance = .2126 * color.r + .7152 * color.g + .0722 * color.b;
  color.setRGB(luminance, luminance, luminance);
}

type Highlight = 'ally' | 'enemy';
type Tone = 'grey' | Highlight;
const targetAccent = { ally: new Color('#58d98a'), enemy: new Color('#ff6377') };

export function createFigureTone() {
  const tones: Record<Tone, Map<MeshStandardMaterial, MeshStandardMaterial>> = {
    grey: new Map(), ally: new Map(), enemy: new Map(),
  };
  function materialFor(source: MeshStandardMaterial, tone: Tone) {
    const cache = tones[tone];
    const cached = cache.get(source);
    if (cached) return cached;
    const variant = source.clone();
    if (tone === 'grey') {
      desaturate(variant.color);
      desaturate(variant.emissive);
      variant.emissiveIntensity *= .55;
    } else {
      const original = variant.color.clone();
      desaturate(variant.color);
      variant.color.lerp(original, .65).lerp(targetAccent[tone], .28);
    }
    cache.set(source, variant);
    return variant;
  }
  return {
    register(root: Object3D) {
      const meshes: Array<{ mesh: Mesh; material: MeshStandardMaterial }> = [];
      root.traverse(mesh => {
        if (mesh instanceof Mesh && mesh.material instanceof MeshStandardMaterial)
          meshes.push({ mesh, material: mesh.material });
      });
      return (muted: boolean, highlight?: Highlight) => {
        const tone = muted ? 'grey' : highlight;
        for (const {mesh, material} of meshes) mesh.material = tone ? materialFor(material, tone) : material;
        if (tone) applyCelLighting(root);
      };
    },
    dispose() {
      for (const cache of Object.values(tones)) {
        for (const material of cache.values()) material.dispose();
        cache.clear();
      }
    },
  };
}
