import {
  CanvasTexture, LinearFilter, Mesh, OrthographicCamera, PlaneGeometry, Scene, ShaderMaterial,
  Vector2, type WebGLRenderer,
} from 'three';

const vertexShader = /* glsl */ `
  varying vec2 uvSurface;
  void main() {
    uvSurface = uv;
    gl_Position = vec4(position.xy, 0.0, 1.0);
  }
`;

const fragmentShader = /* glsl */ `
  varying vec2 uvSurface;
  uniform sampler2D profile;
  uniform vec2 texel;
  float heightOf(vec4 sampleColor) {
    return dot(sampleColor.rgb, vec3(0.25, 0.55, 0.20)) * sampleColor.a;
  }
  void main() {
    vec4 ink = texture2D(profile, uvSurface);
    vec2 dx = vec2(texel.x * 1.5, 0.0);
    vec2 dy = vec2(0.0, texel.y * 1.5);
    float gx = heightOf(texture2D(profile, uvSurface + dx)) - heightOf(texture2D(profile, uvSurface - dx));
    float gy = heightOf(texture2D(profile, uvSurface + dy)) - heightOf(texture2D(profile, uvSurface - dy));
    vec3 n = normalize(vec3(-2.2 * gx, -2.2 * gy, 1.0));
    float edge = smoothstep(0.28, 0.95, ink.a);
    float key = dot(n, normalize(vec3(-0.49, 0.62, 0.68)));
    float bands = -0.13 + 0.16 * smoothstep(0.47, 0.53, key) + 0.09 * smoothstep(0.75, 0.81, key);
    float fold = bands * edge;
    vec3 lit = ink.rgb * (1.0 + fold)
      + max(0.0, fold) * vec3(0.12, 0.08, 0.035);
    gl_FragColor = vec4(clamp(lit, 0.0, 1.0), ink.a);
  }
`;

/** Preserve authored silhouettes and cue colours; add a material relief from procedural ink. */
export function makePalaceRelief(renderer: WebGLRenderer) {
  const scene = new Scene();
  const camera = new OrthographicCamera();
  const geometry = new PlaneGeometry(2, 2);
  const material = new ShaderMaterial({
    vertexShader, fragmentShader, transparent: true, depthTest: false, depthWrite: false,
    uniforms: { profile: { value: null }, texel: { value: new Vector2() } },
  });
  const mesh = new Mesh(geometry, material);
  mesh.frustumCulled = false;
  scene.add(mesh);
  return {
    render(source: HTMLCanvasElement) {
      const texture = new CanvasTexture(source);
      texture.minFilter = texture.magFilter = LinearFilter;
      try {
        material.uniforms.profile!.value = texture;
        material.uniforms.texel!.value.set(1 / source.width, 1 / source.height);
        renderer.render(scene, camera);
      } finally {
        material.uniforms.profile!.value = null;
        texture.dispose();
      }
    },
    dispose() { geometry.dispose(); material.dispose(); },
  };
}
