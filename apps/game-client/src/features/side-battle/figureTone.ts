import { Color, Mesh, MeshStandardMaterial, type Object3D } from 'three';
import { applyCelLighting } from '../palace-map/procedural/celLighting';

function desaturate(color: Color) {
  const luminance = .2126 * color.r + .7152 * color.g + .0722 * color.b;
  color.setRGB(luminance, luminance, luminance);
}

export function createFigureTone() {
  const grey = new Map<MeshStandardMaterial, MeshStandardMaterial>();
  function greyMaterial(source: MeshStandardMaterial) {
    const cached = grey.get(source);
    if (cached) return cached;
    const variant = source.clone();
    desaturate(variant.color);
    desaturate(variant.emissive);
    variant.emissiveIntensity *= .55;
    grey.set(source, variant);
    return variant;
  }
  return {
    register(root: Object3D) {
      const meshes: Array<{ mesh: Mesh; material: MeshStandardMaterial }> = [];
      root.traverse(mesh => {
        if (mesh instanceof Mesh && mesh.material instanceof MeshStandardMaterial)
          meshes.push({ mesh, material: mesh.material });
      });
      return (muted: boolean) => {
        for (const {mesh, material} of meshes) mesh.material = muted ? greyMaterial(material) : material;
        if (muted) applyCelLighting(root);
      };
    },
    dispose() {
      for (const material of grey.values()) material.dispose();
      grey.clear();
    },
  };
}
