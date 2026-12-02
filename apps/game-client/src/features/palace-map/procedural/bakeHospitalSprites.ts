import {
  AmbientLight, DirectionalLight, HemisphereLight, OrthographicCamera, PCFShadowMap,
  Scene, SRGBColorSpace, WebGLRenderer,
} from 'three';
import {
  GROUND_ANCHOR_RATIO, PROP_GROUND_ANCHOR_RATIO, PROP_SPRITE_H, SPRITE_H, SPRITE_W,
} from '../composables/tilecraft';
import { hospitalRecipe, makeHospitalKit, type HospitalSpriteKey } from './hospitalScene';
import { makeHospitalCharacters } from './hospitalCharacters';

/** Bake the small, bounded set of recipes once, then let the existing map composite them. */
export function createHospitalSprites() {
  const view = document.createElement('canvas');
  const gl = view.getContext('webgl2', { alpha: true, antialias: true, premultipliedAlpha: true });
  if (!gl) return null;
  let renderer: WebGLRenderer;
  try {
    renderer = new WebGLRenderer({ canvas: view, context: gl, alpha: true, antialias: true });
  } catch {
    return null;
  }
  renderer.setClearColor(0, 0);
  renderer.outputColorSpace = SRGBColorSpace;
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = PCFShadowMap;

  const kit = makeHospitalKit();
  const characters = makeHospitalCharacters();
  const scene = new Scene();
  const camera = new OrthographicCamera(-1, 1, 1, -1, .01, 20);
  // 45-degree yaw, 30-degree elevation: ground projects to the existing 2:1 diamonds.
  camera.position.set(3, Math.sqrt(6), 3);
  camera.lookAt(0, 0, 0);
  scene.add(new AmbientLight(0xc5c8c0, .30));
  scene.add(new HemisphereLight(0xbde0df, 0x4e3b2b, 1.05));
  const keyLight = new DirectionalLight(0xffddb4, 2.45);
  keyLight.position.set(-2.2, 4, 2);
  keyLight.castShadow = true;
  keyLight.shadow.mapSize.set(512, 512);
  keyLight.shadow.camera.left = keyLight.shadow.camera.bottom = -1.6;
  keyLight.shadow.camera.right = keyLight.shadow.camera.top = 1.6;
  keyLight.shadow.camera.near = .1;
  keyLight.shadow.camera.far = 12;
  keyLight.shadow.normalBias = .008;
  scene.add(keyLight);
  const fill = new DirectionalLight(0x9bd3e6, .75);
  fill.position.set(1, 1.8, -3);
  scene.add(fill);

  const cache = new Map<string, HTMLCanvasElement>();
  let unusable = false;
  function onLost() { unusable = true; }
  view.addEventListener('webglcontextlost', onLost);

  function getSprite(key: HospitalSpriteKey): HTMLCanvasElement | null {
    if (unusable) return null;
    const r = hospitalRecipe(key);
    if (!r) return null;
    const id = r.kind === 'actor' ? `${r.figureId}:${r.variant}` : r.kind === 'prop' ? r.prop
      : r.kind === 'obstacle' ? ['obstacle', r.variant, r.elevation, r.lamp].join(':')
        : [r.quiet ? 'quiet' : r.variant, r.farLeft, r.farRight, r.window, r.battleElevation].join(':');
    const cached = cache.get(id);
    if (cached) return cached;

    const tall = r.kind !== 'floor' || (r.battleElevation !== undefined && (r.farLeft || r.farRight));
    const width = SPRITE_W, height = tall ? PROP_SPRITE_H : SPRITE_H;
    const anchor = (tall ? PROP_GROUND_ANCHOR_RATIO : GROUND_ANCHOR_RATIO) * height;
    const pixelsPerUnit = width / Math.SQRT2;
    const scale = 2;
    camera.left = -width / (2 * pixelsPerUnit);
    camera.right = width / (2 * pixelsPerUnit);
    camera.top = anchor / pixelsPerUnit;
    camera.bottom = -(height - anchor) / pixelsPerUnit;
    camera.updateProjectionMatrix();
    if (view.width !== width * scale || view.height !== height * scale) {
      renderer.setSize(width * scale, height * scale, false);
    }

    const canvas = document.createElement('canvas');
    canvas.width = width * scale;
    canvas.height = height * scale;
    const ctx = canvas.getContext('2d');
    if (!ctx) return null;
    const mesh = r.kind === 'actor' ? characters.build(r.figureId, r.variant) : kit.build(r);
    if (!mesh) return null;
    if (r.kind === 'actor') mesh.scale.setScalar(.68);
    scene.add(mesh);
    try {
      if (r.kind === 'actor' || r.kind === 'prop') {
        ctx.save();
        ctx.scale(scale, scale * .46);
        const y = anchor / .46;
        const glow = ctx.createRadialGradient(width / 2, y, 0, width / 2, y, r.kind === 'prop' && r.prop === 'cot' ? 45 : 32);
        glow.addColorStop(0, 'rgba(0,0,0,0.43)');
        glow.addColorStop(1, 'rgba(0,0,0,0)');
        ctx.fillStyle = glow;
        ctx.fillRect(0, y - 47, width, 94);
        ctx.restore();
      }
      renderer.render(scene, camera);
      ctx.drawImage(view, 0, 0);
      cache.set(id, canvas);
      return canvas;
    } catch {
      unusable = true;
      return null;
    } finally {
      scene.remove(mesh);
    }
  }

  return {
    getSprite,
    dispose() {
      unusable = true;
      view.removeEventListener('webglcontextlost', onLost);
      cache.clear();
      keyLight.shadow.dispose();
      kit.dispose();
      characters.dispose();
      renderer.dispose();
      renderer.forceContextLoss();
    },
  };
}
