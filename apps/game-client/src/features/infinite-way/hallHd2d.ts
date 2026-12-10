import {
  Color, DepthTexture, Mesh, NearestFilter, OrthographicCamera, PlaneGeometry, Scene,
  ShaderMaterial, UnsignedIntType, Vector2, WebGLRenderTarget,
  type PerspectiveCamera, type WebGLRenderer,
} from 'three';
import { HALL_HD2D_FIGURE_SCALE } from './hallRenderLook';

/** Smooth architecture-only grade; the figures use a separate nearest-neighbour layer. */
export const hallHd2dGlsl = `
  float hallViewDistance(sampler2D depths, vec2 uv, vec2 clipDepth) {
    float z = texture2D(depths, uv).r;
    return clipDepth.x * clipDepth.y / (clipDepth.y - z * (clipDepth.y - clipDepth.x));
  }

  vec3 hallHd2dGrade(sampler2D colors, sampler2D depths, vec2 uv, vec2 px,
    vec2 clipDepth, vec2 focus, vec2 key, vec3 base, float warmth) {
    float distance = hallViewDistance(depths, uv, clipDepth);
    float distant = smoothstep(focus.y, focus.y + 13.0, distance);
    float near = 1.0 - smoothstep(focus.x * .50, focus.x, distance);
    float defocus = max(distant, near * .80);
    vec2 tap = px * mix(.65, 5.4, defocus);
    vec3 neighbours = texture2D(colors, uv + vec2(tap.x, 0.0)).rgb
      + texture2D(colors, uv - vec2(tap.x, 0.0)).rgb
      + texture2D(colors, uv + vec2(0.0, tap.y)).rgb
      + texture2D(colors, uv - vec2(0.0, tap.y)).rgb
      + .67 * texture2D(colors, uv + tap * vec2(.71, -.71)).rgb
      + .67 * texture2D(colors, uv - tap * vec2(.71, -.71)).rgb;
    neighbours /= 5.34;
    vec3 detail = mix(base, neighbours, .56 * defocus);
    float luminance = dot(detail, vec3(.2126, .7152, .0722));
    vec2 ray = (uv - key) * vec2(2.0, 1.38);
    float warmPlane = exp(-dot(ray, ray) * 2.4);
    vec3 shade = vec3(.73, .86, 1.04);
    vec3 honey = vec3(1.16, 1.01, .80);
    detail = pow(max(detail, vec3(0.0)), vec3(1.04))
      * mix(shade, honey, smoothstep(.09, .64, luminance));
    vec2 haloTap = px * 11.0;
    vec3 haloSamples = texture2D(colors, uv + haloTap).rgb + texture2D(colors, uv - haloTap).rgb
      + texture2D(colors, uv + haloTap * vec2(-1.0, 1.0)).rgb
      + texture2D(colors, uv + haloTap * vec2(1.0, -1.0)).rgb;
    float halo = max(0.0, dot(haloSamples * .25, vec3(.29, .59, .12)) - .36);
    detail += vec3(.94, .53, .25) * halo * (.19 + warmPlane * .32);
    // Warm shafts stretch away from the practical light, rather than a whole-frame orange wash.
    float beamX = key.x + (uv.y - key.y) * .44;
    float span = .051 + .15 * max(0.0, key.y - uv.y);
    float beam = exp(-pow(abs(uv.x - beamX) / span, 2.0));
    float volume = beam * warmPlane * smoothstep(.13, .52, uv.y) * (1.0 - smoothstep(key.y, 1.0, uv.y));
    detail += vec3(.47, .24, .085) * (.25 * volume + .15 * warmth);
    detail = mix(detail, detail * .79 + vec3(.023, .074, .089), distant * .57);
    vec2 lens = (uv - vec2(.5, .47)) * vec2(1.03, .97);
    detail *= 1.0 - .34 * smoothstep(.25, .71, length(lens));
    return max(vec3(0.0), detail);
  }
`;

const surfaceVertex = `
  varying vec2 vSurfaceUv;
  void main() {
    vSurfaceUv = uv;
    gl_Position = vec4(position.xy, 0.0, 1.0);
  }
`;

function fullSurface(material: ShaderMaterial) {
  const scene = new Scene();
  const camera = new OrthographicCamera();
  const geometry = new PlaneGeometry(2, 2);
  const quad = new Mesh(geometry, material);
  quad.frustumCulled = false;
  scene.add(quad);
  return {
    render(renderer: WebGLRenderer) { renderer.render(scene, camera); },
    dispose() { geometry.dispose(); material.dispose(); },
  };
}

/** Rasterize the existing figures into transparent pixel art without touching the 3D room or DOM. */
export function createHallHd2dFigurePass() {
  const target = new WebGLRenderTarget(1, 1, {
    minFilter: NearestFilter, magFilter: NearestFilter, stencilBuffer: false, generateMipmaps: false,
  });
  const inverseSurface = new Vector2(1, 1);
  const savedClearColor = new Color();
  const material = new ShaderMaterial({
    depthTest: false, depthWrite: false, toneMapped: false,
    transparent: true, premultipliedAlpha: true,
    uniforms: { figures: { value: target.texture }, inverseSurface: { value: inverseSurface } },
    vertexShader: surfaceVertex,
    fragmentShader: `
      uniform sampler2D figures;
      uniform vec2 inverseSurface;
      varying vec2 vSurfaceUv;
      void main() {
        vec4 paint = texture2D(figures, vSurfaceUv);
        if (paint.a < .001) discard;
        vec3 pigment = paint.rgb / paint.a;
        float brightness = dot(pigment, vec3(.21, .71, .08));
        // A light palette quantization on opaque texels retains highlights and equipment accents.
        vec3 tiles = floor(sqrt(max(pigment, vec3(0.0))) * 19.0 + .5) / 19.0;
        pigment = mix(pigment, tiles * tiles, smoothstep(.42, .96, paint.a) * .76);
        pigment *= mix(vec3(.86, .92, 1.08), vec3(1.06, 1.01, .92), smoothstep(.11, .58, brightness));
        // An inward ink edge preserves silhouettes without generating an extra halo outside the figure.
        float coverage = min(min(texture2D(figures, vSurfaceUv + vec2(inverseSurface.x, 0.0)).a,
                                 texture2D(figures, vSurfaceUv - vec2(inverseSurface.x, 0.0)).a),
                             texture2D(figures, vSurfaceUv - vec2(0.0, inverseSurface.y)).a);
        pigment *= mix(.70, 1.0, smoothstep(.02, .92, coverage));
        gl_FragColor = vec4(pigment, paint.a);
        #include <colorspace_fragment>
        #include <premultiplied_alpha_fragment>
      }
    `,
  });
  const surface = fullSurface(material);
  return {
    resize(cssWidth: number, cssHeight: number) {
      // Stay at the same apparent pixel size on standard and high-density displays.
      target.setSize(Math.max(1, Math.round(cssWidth * HALL_HD2D_FIGURE_SCALE)),
        Math.max(1, Math.round(cssHeight * HALL_HD2D_FIGURE_SCALE)));
      inverseSurface.set(1 / target.width, 1 / target.height);
    },
    render(renderer: WebGLRenderer, figures: () => void) {
      const autoClear = renderer.autoClear;
      const previousTarget = renderer.getRenderTarget();
      const alpha = renderer.getClearAlpha();
      renderer.getClearColor(savedClearColor);
      renderer.autoClear = false;
      renderer.setRenderTarget(target);
      try {
        renderer.setClearColor(0, 0);
        renderer.clear();
        figures();
      } finally {
        renderer.setClearColor(savedClearColor, alpha);
        renderer.setRenderTarget(previousTarget);
        renderer.autoClear = autoClear;
      }
      renderer.autoClear = false;
      try { surface.render(renderer); }
      finally { renderer.autoClear = autoClear; }
    },
    dispose() { surface.dispose(); target.dispose(); },
  };
}

export function createHallHd2dCombatPass() {
  const target = new WebGLRenderTarget(1, 1, {
    stencilBuffer: false, depthTexture: new DepthTexture(1, 1, UnsignedIntType), samples: 2,
  });
  const inverseSurface = new Vector2(1, 1);
  const clip = new Vector2(.1, 55);
  const focus = new Vector2(8.7, 18.3);
  const key = new Vector2(.68, .90);
  const material = new ShaderMaterial({
    depthTest: false, depthWrite: false, toneMapped: false,
    uniforms: {
      architectureColor: { value: target.texture }, architectureDepth: { value: target.depthTexture },
      inverseSurface: { value: inverseSurface }, clipDepth: { value: clip },
      focus: { value: focus }, key: { value: key }, candleStrength: { value: 1 },
    },
    vertexShader: surfaceVertex,
    fragmentShader: `
      uniform sampler2D architectureColor, architectureDepth;
      uniform vec2 inverseSurface, clipDepth, focus, key;
      uniform float candleStrength;
      varying vec2 vSurfaceUv;
      ${hallHd2dGlsl}
      void main() {
        vec4 base = texture2D(architectureColor, vSurfaceUv);
        vec3 graded = hallHd2dGrade(architectureColor, architectureDepth, vSurfaceUv,
          inverseSurface, clipDepth, focus, key, base.rgb, .20 * candleStrength);
        gl_FragColor = vec4(graded, base.a);
        #include <colorspace_fragment>
      }
    `,
  });
  const surface = fullSurface(material);
  return {
    resize(renderer: WebGLRenderer, view: PerspectiveCamera) {
      // Architecture remains at the full native drawing buffer resolution.
      renderer.getDrawingBufferSize(inverseSurface);
      target.setSize(Math.max(1, inverseSurface.x), Math.max(1, inverseSurface.y));
      inverseSurface.set(1 / target.width, 1 / target.height);
      clip.set(view.near, view.far);
    },
    render(renderer: WebGLRenderer, backdrop: () => void, candlesLit: boolean) {
      material.uniforms.candleStrength!.value = Number(candlesLit);
      renderer.setRenderTarget(target);
      try { backdrop(); }
      finally { renderer.setRenderTarget(null); }
      surface.render(renderer);
    },
    dispose() { surface.dispose(); target.dispose(); },
  };
}
