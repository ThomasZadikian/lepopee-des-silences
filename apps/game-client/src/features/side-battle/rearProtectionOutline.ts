import { BackSide, Mesh, MeshBasicMaterial, Vector2, type Object3D } from 'three';

/** A thin silhouette outline, bound to the existing pose meshes. No separate animation, textures, or geometry. */
export function createRearProtectionOutline() {
  const viewport = new Vector2(1, 1);
  const material = new MeshBasicMaterial({ color: '#80f5ac', side: BackSide,
    transparent: true, opacity: .84, depthWrite: false, toneMapped: false });
  material.onBeforeCompile = shader => {
    shader.uniforms.rearProtectionViewport = { value: viewport };
    shader.vertexShader = `uniform vec2 rearProtectionViewport;\n${shader.vertexShader}`.replace('#include <project_vertex>', `
      #include <project_vertex>
      vec2 rearProtectionNormal = (normalMatrix * normal).xy;
      float rearProtectionLength = length(rearProtectionNormal);
      if (rearProtectionLength > 0.0001) {
        gl_Position.xy += rearProtectionNormal / rearProtectionLength
          * (3.4 / rearProtectionViewport) * gl_Position.w;
      }
    `);
  };
  return {
    resize(width: number, height: number) { viewport.set(width, height); },
    register(root: Object3D) {
      let hulls: Mesh[] | undefined;
      return (visible: boolean) => {
        if (visible && !hulls) {
          const sources: Mesh[] = [];
          root.traverse(object => { if (object instanceof Mesh) sources.push(object); });
          hulls = sources.map(source => {
            const hull = new Mesh(source.geometry, material);
            hull.name = 'rear-protection-outline';
            // Negative clipping is already handled by the real mesh and room depth.
            // Expand about the mesh's view normal; keeping it a child makes it follow every joint.
            source.add(hull);
            return hull;
          });
        }
        hulls?.forEach(hull => { hull.visible = visible; });
      };
    },
    dispose() { material.dispose(); },
  };
}
