import { targetHaloColors, type TargetHaloSide } from './targetHalo';
import { Vector4, Color, DoubleSide, MeshBasicMaterial, type Texture } from 'three';

/**
 * Native version of the prototype's alpha-cutout drop shadow.
 * The textured part occupies the middle half of the padded quad; the rest
 * gives the filter room around alpha cut-outs without widening the hitbox.
 */
const alphaFilter = `
uniform vec4 illustrationCell;
uniform float illustrationFocus;
uniform float illustrationHaloOnly;
uniform float illustrationMuted;
uniform float illustrationProtected;
uniform float illustrationPixelRatio;
uniform float illustrationTargetStrength;
uniform vec3 illustrationTargetColor;
uniform vec3 illustrationGreen;
#ifdef USE_MAP
vec4 illustrationPixel(vec2 uv) {
  vec2 inside = step(vec2(0.), uv) * step(uv, vec2(1.));
  return texture2D(map, illustrationCell.xy + clamp(uv, 0., 1.) * illustrationCell.zw) * inside.x * inside.y;
}
float illustrationGaussian(int i) {
  int distance = abs(i);
  if (distance == 0) return .320489;
  if (distance == 1) return .232648;
  if (distance == 2) return .089109;
  return .017999;
}
float illustrationShadow(vec2 uv, vec2 dx, vec2 dy) {
  float blur = 0.;
  for (int row = -3; row <= 3; row++) {
    for (int column = -3; column <= 3; column++) {
      blur += illustrationGaussian(row) * illustrationGaussian(column)
        * illustrationPixel(uv + dx * float(column) + dy * float(row)).a;
    }
  }
  return blur;
}
#endif
`;

const mapFragment = `
#ifdef USE_MAP
  // (0,0) and (1,1) of the real image are (1/4,1/4) and (3/4,3/4) on the quad.
  vec2 spriteUv = 2. * vMapUv - .5;
  vec4 pixel = illustrationPixel(spriteUv);
  if (illustrationHaloOnly > .5) pixel = vec4(0.);
  vec2 screenDx = dFdx(spriteUv) * illustrationPixelRatio;
  vec2 screenDy = dFdy(spriteUv) * illustrationPixelRatio;
  if (illustrationMuted > .5) {
    pixel.rgb = vec3(dot(pixel.rgb, vec3(.2126, .7152, .0722))) * .75;
  }
  if (illustrationFocus > .5 || illustrationProtected > .5) {
    bool focused = illustrationFocus > .5;
    float sigma = focused ? 4.0 : 2.3;
    float shadow = illustrationShadow(spriteUv, screenDx * sigma, screenDy * sigma) * (1. - pixel.a);
    shadow *= focused ? illustrationTargetStrength : .85;
    float outAlpha = pixel.a + shadow;
    vec3 glowColor = focused ? illustrationTargetColor : illustrationGreen;
    pixel = vec4((pixel.rgb * pixel.a + glowColor * shadow) / max(outAlpha, .0001), outAlpha);
  }
  diffuseColor *= pixel;
#endif
`;

export function createIllustratedCombatMaterial(texture: Texture, haloOnly = false) {
  const values = {
    illustrationCell: { value: new Vector4(0, 0, 1, 1) },
    illustrationFocus: { value: 0 },
    illustrationHaloOnly: { value: Number(haloOnly) },
    illustrationMuted: { value: 0 },
    illustrationProtected: { value: 0 },
    illustrationPixelRatio: { value: 1 },
    illustrationTargetStrength: { value: 1 },
    illustrationTargetColor: { value: new Color(targetHaloColors.enemy) },
    illustrationGreen: { value: new Color('#80f5ac') },
  };
  const material = new MeshBasicMaterial({
    map: texture, side: DoubleSide, transparent: true, alphaTest: 1 / 255, toneMapped: false, depthWrite: !haloOnly,
  });
  material.onBeforeCompile = shader => {
    Object.assign(shader.uniforms, values);
    shader.fragmentShader = shader.fragmentShader.replace('void main() {', `${alphaFilter}\nvoid main() {`)
      .replace('#include <map_fragment>', mapFragment);
  };
  material.customProgramCacheKey = () => 'illustrated-combat-alpha-v3';
  return { material,
    setFrame(frame: number) {
      values.illustrationCell.value.set((frame % 4) / 4, (3 - Math.floor(frame / 4)) / 4, .25, .25);
    },
    tone(muted: boolean, side?: TargetHaloSide) {
      values.illustrationMuted.value = Number(muted);
      values.illustrationFocus.value = Number(!muted && side !== undefined);
      if (side) values.illustrationTargetColor.value.set(targetHaloColors[side]);
    },
    haloStrength(strength: number) { values.illustrationTargetStrength.value = strength; },
    protect(enabled: boolean) { values.illustrationProtected.value = Number(enabled); },
    setPixelRatio(dpr: number) { values.illustrationPixelRatio.value = dpr; },
  };
}
