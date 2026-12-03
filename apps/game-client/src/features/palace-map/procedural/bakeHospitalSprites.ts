import {
  AmbientLight, DirectionalLight, HemisphereLight, OrthographicCamera, PCFShadowMap,
  Scene, SRGBColorSpace, WebGLRenderer,
} from 'three';
import {
  GROUND_ANCHOR_RATIO, PROP_GROUND_ANCHOR_RATIO, PROP_SPRITE_H, SPRITE_H, SPRITE_W,
} from '../composables/tilecraft';
import { hospitalRecipe, makeHospitalKit, type HospitalRecipe, type HospitalSpriteKey } from './hospitalScene';
import { makeHospitalCharacters } from './hospitalCharacters';
import { makePalaceGround } from './palaceGround';
import { groundRecipe, obstacleRecipe } from './palaceMaterials';
import { propRecipe } from './palaceProps';
import { applyCelLighting, drawInkedSprite } from './celLighting';
import { makePalaceRelief } from './palaceRelief';

function paintGroundContact(ctx: CanvasRenderingContext2D, width: number, anchor: number, radius: number) {
  ctx.save();
  ctx.scale(2, 2 * .46);
  const y = anchor / .46;
  const glow = ctx.createRadialGradient(width / 2, y, 0, width / 2, y, radius);
  glow.addColorStop(0, 'rgba(0,0,0,0.43)');
  glow.addColorStop(1, 'rgba(0,0,0,0)');
  ctx.fillStyle = glow;
  ctx.fillRect(0, y - 47, width, 94);
  ctx.restore();
}

/** Preserve this cache identity for every generated sprite variant across renderers. */
function hospitalSpriteId(recipe: HospitalRecipe): string {
  switch (recipe.kind) {
    case 'actor': return `${recipe.figureId}:${recipe.variant}`;
    case 'prop': return recipe.prop;
    case 'obstacle': return ['obstacle', recipe.variant, recipe.elevation, recipe.lamp].join(':');
    case 'floor':
      return [recipe.quiet ? 'quiet' : recipe.variant, recipe.farLeft, recipe.farRight,
        recipe.window, recipe.battleElevation].join(':');
  }
}

/** Shared WebGL2 baker. Reuse the approved hospital models, native ground and relief assets. */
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
  const ground = makePalaceGround();
  const relief = makePalaceRelief(renderer);
  const camera = new OrthographicCamera(-1, 1, 1, -1, .01, 20);
  // 45-degree yaw, 30-degree elevation: ground projects to the existing 2:1 diamonds.
  camera.position.set(3, Math.sqrt(6), 3);
  camera.lookAt(0, 0, 0);
  scene.add(new AmbientLight(0xc5c8c0, .24));
  scene.add(new HemisphereLight(0xd0d8ef, 0x3c3154, .94));
  const keyLight = new DirectionalLight(0xffd5a5, 2.60);
  keyLight.position.set(-2.2, 4, 2);
  keyLight.castShadow = true;
  keyLight.shadow.mapSize.set(512, 512);
  keyLight.shadow.camera.left = keyLight.shadow.camera.bottom = -1.6;
  keyLight.shadow.camera.right = keyLight.shadow.camera.top = 1.6;
  keyLight.shadow.camera.near = .1;
  keyLight.shadow.camera.far = 12;
  keyLight.shadow.normalBias = .008;
  scene.add(keyLight);
  const fill = new DirectionalLight(0xa1b7ed, .70);
  fill.position.set(1, 1.8, -3);
  scene.add(fill);

  const cache = new Map<string, HTMLCanvasElement>();
  // The compositors own this baker for a room. Bound the total texture footprint even in a
  // room with many elevations and figures; 2x resolution assets remain stable while visible.
  const sceneCache = new Map<string | HTMLCanvasElement, HTMLCanvasElement>();
  let pixels = 0;
  const pixelLimit = 15_000_000;
  function shop(key: string | HTMLCanvasElement, create: () => HTMLCanvasElement | null) {
    const found = sceneCache.get(key);
    if (found) {
      sceneCache.delete(key);
      sceneCache.set(key, found);
      return found;
    }
    const sprite = create();
    if (!sprite) return null;
    const cost = sprite.width * sprite.height;
    while (pixels + cost > pixelLimit && sceneCache.size) {
      const first = sceneCache.entries().next().value!;
      sceneCache.delete(first[0]);
      pixels -= first[1].width * first[1].height;
    }
    if (cost <= pixelLimit) {
      sceneCache.set(key, sprite);
      pixels += cost;
    }
    return sprite;
  }
  function bake(width: number, height: number, draw: (ctx: CanvasRenderingContext2D) => void, ink = false) {
    const w = width * 2, h = height * 2;
    if (view.width !== w || view.height !== h) renderer.setSize(w, h, false);
    const out = document.createElement('canvas');
    out.width = w;
    out.height = h;
    const ctx = out.getContext('2d');
    if (!ctx) return null;
    try {
      draw(ctx);
      drawInkedSprite(ctx, view, ink);
      return out;
    } catch {
      unusable = true;
      return null;
    }
  }
  let unusable = false;
  function onLost() { unusable = true; }
  view.addEventListener('webglcontextlost', onLost);

  function getSprite(key: HospitalSpriteKey): HTMLCanvasElement | null {
    if (unusable) return null;
    const r = hospitalRecipe(key);
    if (!r) return null;
    const id = hospitalSpriteId(r);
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
    applyCelLighting(mesh);
    scene.add(mesh);
    try {
      if (r.kind === 'actor' || r.kind === 'prop') {
        paintGroundContact(ctx, width, anchor, r.kind === 'prop' && r.prop === 'cot' ? 45 : 32);
      }
      renderer.render(scene, camera);
      drawInkedSprite(ctx, view, r.kind === 'actor' || r.kind === 'prop');
      cache.set(id, canvas);
      return canvas;
    } catch {
      unusable = true;
      return null;
    } finally {
      scene.remove(mesh);
    }
  }

  function getGround(key: HospitalSpriteKey): HTMLCanvasElement | null {
    if (unusable) return null;
    const recipe = groundRecipe(key) ?? obstacleRecipe(key) ?? propRecipe(key);
    if (!recipe) return null;
    const tall = 'obstacle' in recipe || 'prop' in recipe;
    const id = JSON.stringify(recipe);
    const height = tall ? PROP_SPRITE_H : SPRITE_H;
    const anchor = (tall ? PROP_GROUND_ANCHOR_RATIO : GROUND_ANCHOR_RATIO) * height;
    return shop(id, () => bake(SPRITE_W, height, (ctx) => {
      if ('prop' in recipe) paintGroundContact(ctx, SPRITE_W, anchor, 35);
      const pixelsPerUnit = SPRITE_W / Math.SQRT2;
      camera.left = -SPRITE_W / (2 * pixelsPerUnit);
      camera.right = -camera.left;
      camera.top = anchor / pixelsPerUnit;
      camera.bottom = -(height - anchor) / pixelsPerUnit;
      camera.updateProjectionMatrix();
      const mesh = ground.build(recipe);
      applyCelLighting(mesh);
      scene.add(mesh);
      try { renderer.render(scene, camera); } finally { scene.remove(mesh); }
    }, 'prop' in recipe));
  }

  function relight(source: HTMLCanvasElement): HTMLCanvasElement | null {
    if (unusable || !source.width || !source.height) return null;
    return shop(source, () => bake(source.width, source.height, () => relief.render(source)));
  }

  return {
    getSprite, getGround, relight,
    dispose() {
      unusable = true;
      view.removeEventListener('webglcontextlost', onLost);
      cache.clear();
      sceneCache.clear();
      ground.dispose();
      relief.dispose();
      keyLight.shadow.dispose();
      kit.dispose();
      characters.dispose();
      renderer.dispose();
      renderer.forceContextLoss();
    },
  };
}
