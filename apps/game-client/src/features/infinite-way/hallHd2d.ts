import {
  DepthTexture, Mesh, OrthographicCamera, PlaneGeometry, Scene, ShaderMaterial,
  UnsignedIntType, Vector2, WebGLRenderTarget,
  type PerspectiveCamera, type WebGLRenderer,
} from 'three';

/**
 * Art study: soften out-of-focus scenery, retain high-contrast shapes in the
 * playing plane; preserve pixel edges and leave interactive HTML untouched.
 * Shared by the map's cached architecture and the combat room, never the HUD.
 */
export const hallHd2dGlsl = `
  float hallViewDistance(sampler2D depths, vec2 uv, vec2 clipDepth) {
    float z = texture2D(depths, uv).r;
    return clipDepth.x * clipDepth.y / (clipDepth.y - z * (clipDepth.y - clipDepth.x));
  }

  vec3 hallHd2dGrade(sampler2D colors, sampler2D depths, vec2 uv, vec2 px,
    vec2 clipDepth, vec2 focus, vec2 key, vec3 base, float warmth) {
    float distance = hallViewDistance(depths, uv, clipDepth);
    float distant = smoothstep(focus.y, focus.y + 13.0, distance);
    float near = 1.0 - smoothstep(focus.x * .38, focus.x, distance);
    float defocus = max(distant, near * .72);
    vec2 tap = px * mix(1.0, 4.7, defocus);
    vec3 neighbours = texture2D(colors, uv + vec2(tap.x, 0.0)).rgb
      + texture2D(colors, uv - vec2(tap.x, 0.0)).rgb
      + texture2D(colors, uv + vec2(0.0, tap.y)).rgb
      + texture2D(colors, uv - vec2(0.0, tap.y)).rgb;
    neighbours *= .25;
    vec3 detail = mix(base, neighbours, .68 * defocus);
    float luminance = dot(detail, vec3(.2126, .7152, .0722));
    float warmPlane = exp(-dot((uv - key) * vec2(2.2, 1.5), (uv - key) * vec2(2.2, 1.5)));
    vec3 shade = vec3(.70, .83, 1.02);
    vec3 honey = vec3(1.17, 1.02, .78);
    detail = max(detail, vec3(0.0));
    detail = pow(detail, vec3(1.08)) * mix(shade, honey, smoothstep(.08, .68, luminance));
    detail += vec3(.83, .39, .13) * .17 * max(0.0, dot(neighbours, vec3(.29, .59, .12)) - .37);
    // Warm shafts are subtle on the floor, where the 2.5D figures can catch light.
    float beamX = key.x + (uv.y - key.y) * .31;
    float beam = exp(-pow((uv.x - beamX) / (.095 + .12 * (1.0 - uv.y)), 2.0));
    float volume = beam * warmPlane * smoothstep(.23, .79, uv.y);
    detail += vec3(.36, .20, .068) * (.17 * volume + .045 * warmth);
    detail = mix(detail, detail * .74 + vec3(.023, .074, .089), distant * .46);
    vec2 lens = (uv - vec2(.5, .47)) * vec2(1.08, .88);
    detail *= 1.0 - .29 * smoothstep(.26, .65, length(lens));
    // Four stable screen-space values evoke ordered console dithering, without noise or motion.
    vec2 tile = mod(floor(uv / px), 2.0);
    float dither = (tile.x * 2.0 + tile.y * 3.0 - tile.x * tile.y * 4.0 - 1.5) * .0012;
    return max(vec3(0.0), detail + dither);
  }
`;

export function createHallHd2dCombatPass() {
  const target = new WebGLRenderTarget(1, 1, {
    stencilBuffer: false, depthTexture: new DepthTexture(1, 1, UnsignedIntType),
  });
  const scene = new Scene();
  const camera = new OrthographicCamera();
  const geometry = new PlaneGeometry(2, 2);
  const inverseSurface = new Vector2(1, 1);
  const clip = new Vector2(.1, 55);
  const focus = new Vector2(7.7, 17.4);
  const key = new Vector2(.34, .89);
  const material = new ShaderMaterial({
    depthTest: false, depthWrite: false, toneMapped: false,
    uniforms: {
      architectureColor: { value: target.texture }, architectureDepth: { value: target.depthTexture },
      inverseSurface: { value: inverseSurface }, clipDepth: { value: clip },
      focus: { value: focus }, key: { value: key },
    },
    vertexShader: `
      varying vec2 vSurfaceUv;
      void main() {
        vSurfaceUv = uv;
        gl_Position = vec4(position.xy, 0.0, 1.0);
      }
    `,
    fragmentShader: `
      uniform sampler2D architectureColor, architectureDepth;
      uniform vec2 inverseSurface, clipDepth, focus, key;
      varying vec2 vSurfaceUv;
      ${hallHd2dGlsl}
      void main() {
        vec4 base = texture2D(architectureColor, vSurfaceUv);
        vec3 graded = hallHd2dGrade(architectureColor, architectureDepth, vSurfaceUv,
          inverseSurface, clipDepth, focus, key, base.rgb, .35);
        gl_FragColor = vec4(graded, base.a);
        #include <colorspace_fragment>
      }
    `,
  });
  const quad = new Mesh(geometry, material);
  quad.frustumCulled = false;
  scene.add(quad);
  return {
    resize(renderer: WebGLRenderer, view: PerspectiveCamera) {
      // Render target matches the actual drawing buffer, not CSS dimensions.
      renderer.getDrawingBufferSize(inverseSurface);
      target.setSize(Math.max(1, inverseSurface.x), Math.max(1, inverseSurface.y));
      inverseSurface.set(1 / target.width, 1 / target.height);
      clip.set(view.near, view.far);
    },
    render(renderer: WebGLRenderer, backdrop: () => void) {
      renderer.setRenderTarget(target);
      try { backdrop(); }
      finally { renderer.setRenderTarget(null); }
      renderer.render(scene, camera);
    },
    dispose() {
      geometry.dispose();
      material.dispose();
      target.dispose();
    },
  };
}
