import { DoubleSide, Group, Mesh, MeshBasicMaterial, NearestFilter, PlaneGeometry, SRGBColorSpace, TextureLoader, Vector2 } from 'three';
import {
  characterAtlas, spriteAtlasHeight, spriteBody, spriteFoot, spriteFrames, type SpriteView,
} from './characterSprites';

type Tone = 'ally' | 'enemy';
type Atlas = ReturnType<typeof loadAtlas>;

function loadAtlas(url: string, onReady: () => void) {
  let ready = false, disposed = false;
  const atlas = new TextureLoader().load(url, () => {
    if (disposed) return;
    ready = true;
    onReady();
  }, undefined, () => { /* Keep the procedural fallback. */ });
  atlas.colorSpace = SRGBColorSpace;
  atlas.magFilter = atlas.minFilter = NearestFilter;
  atlas.generateMipmaps = false;
  const unit = 1 / spriteBody;
  const plane = new PlaneGeometry(64 * unit, 64 * unit);
  plane.translate(0, (spriteFoot - 32) * unit, 0);
  const materials: MeshBasicMaterial[] = [];

  function make(height: number, view: SpriteView) {
    const frame = { value: new Vector2() };
    const mode = { value: 0 };
    const aura = { value: 0 };
    const material = new MeshBasicMaterial({ map: atlas, alphaTest: .5, toneMapped: false, side: DoubleSide });
    material.onBeforeCompile = shader => {
      Object.assign(shader.uniforms, { spriteFrame: frame, spriteMode: mode, spriteAura: aura });
      shader.fragmentShader = 'uniform vec2 spriteFrame; uniform float spriteMode; uniform float spriteAura;\n' +
        shader.fragmentShader.replace('#include <map_fragment>', `
          vec2 uv = (vMapUv * 64.0 + spriteFrame) / vec2(192.0, 128.0);
          vec4 texel = texture2D(map, uv);
          float grey = dot(texel.rgb, vec3(.2126, .7152, .0722));
          if (spriteMode > 2.5) texel.rgb = mix(texel.rgb, vec3(.85, .17, .24), .36);
          else if (spriteMode > 1.5) texel.rgb = mix(texel.rgb, vec3(.19, .72, .30), .36);
          else if (spriteMode > .5) texel.rgb = vec3(grey);
          if (spriteAura > .5 && texel.a < .5) {
            vec2 pixel = 1.0 / vec2(192.0, 128.0);
            float edge = max(max(texture2D(map, uv + vec2(pixel.x, 0.)).a, texture2D(map, uv - vec2(pixel.x, 0.)).a),
              max(texture2D(map, uv + vec2(0., pixel.y)).a, texture2D(map, uv - vec2(0., pixel.y)).a));
            texel = vec4(.25, .71, .39, edge);
          }
          diffuseColor *= texel;
        `);
    };
    materials.push(material);
    const card = new Group();
    card.scale.setScalar(height);
    card.name = 'character-pixel-art';
    card.add(new Mesh(plane, material));
    function face(direction: SpriteView) {
      const [x, y] = spriteFrames[direction];
      frame.value.set(x, spriteAtlasHeight - y - 64);
    }
    face(view);
    return {
      card, face,
      tone(muted: boolean, highlighted?: Tone) { mode.value = muted ? 1 : highlighted === 'enemy' ? 3 : highlighted === 'ally' ? 2 : 0; },
      protect(enabled: boolean) { aura.value = enabled ? 1 : 0; },
    };
  }
  return {
    make,
    get ready() { return ready; },
    dispose() {
      disposed = true;
      for (const material of materials) material.dispose();
      atlas.dispose();
      plane.dispose();
    },
  };
}

/** One shared texture per visual identity per scene. Each figure owns its frame, tone and aura. */
export function createCharacterSpriteArt(onReady: () => void) {
  const atlases = new Map<string, Atlas>();
  function make(figure: string, height: number, view: SpriteView) {
    const url = characterAtlas(figure);
    if (!url) return undefined;
    let atlas = atlases.get(figure);
    if (!atlas) {
      atlas = loadAtlas(url, onReady);
      atlases.set(figure, atlas);
    }
    const sprite = atlas.make(height, view);
    return Object.assign(sprite, { ready: () => atlas.ready });
  }
  return {
    make,
    ready: (figure: string) => !!atlases.get(figure)?.ready,
    dispose() {
      for (const atlas of atlases.values()) atlas.dispose();
      atlases.clear();
    },
  };
}
