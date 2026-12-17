import {
  AmbientLight, BoxGeometry, CircleGeometry, Color, ConeGeometry, CylinderGeometry, DepthTexture, DirectionalLight, Fog,
  Group, IcosahedronGeometry, Mesh, MeshBasicMaterial, MeshStandardMaterial, OrthographicCamera,
  PerspectiveCamera, PlaneGeometry, Scene, ShaderMaterial, UnsignedIntType, Vector2, WebGLRenderTarget,
  type BufferGeometry, type WebGLRenderer,
} from 'three';
import { FXAAShader } from 'three/addons/shaders/FXAAShader.js';
import { battleFigureFor, battleFigureMetrics } from '../side-battle/battleArtRegistry';
import { makeConstellationArt } from '../side-battle/constellationArt';
import { applyCelLighting } from '../../shared/graphics/celLighting';
import { createHallInterior, frameHallInterior, type HallDoorAnchor } from './hallInterior';
import { makeHallCandlelight, makeHallLightSurface } from './hallCandlelight';
import { createHallFloorMedallions, type HallMedallionState } from './hallFloorMedallions';
import type { HallFloorPoint } from './hallFloorLayout';
import { createHallTreasureArt } from './hallTreasureArt';
import { hallPorteurPosition } from './hallPorteur';
import { porteurHallHeight, characterSpritesEnabled } from '../side-battle/characterSprites';
import { createCharacterSpriteArt, mountSpriteMiniature, refreshSpriteMiniatures } from '../side-battle/characterSpriteArt';
import { createHallCampArt } from './hallCampArt';
import type { HallTreasurePlacement } from './hallTreasures';

export function hallCombatFigure(asset: string) {
  if (asset.startsWith('canon.enemy.')) return battleFigureFor(asset, 'enemy');
  switch (asset) {
    case 'veilleur': return battleFigureFor('canon.enemy.veilleur-tapis', 'enemy');
    case 'sentinelle':
    case 'sentinel': return battleFigureFor('canon.enemy.sentinelle-seuil', 'enemy');
    case 'porteur-plateau': return battleFigureFor('canon.enemy.porteur-plateau', 'enemy');
    case 'vipere':
    case 'viper': return battleFigureFor('canon.enemy.imperatrice-vipere', 'enemy');
    default: return undefined;
  }
}

/**
 * Cache the furnished Hall. Only resizing, candle state or changing the
 * the active medallions or illuminated links requires repainting the geometry.
 */
export function createHallProjectionArt(doors: readonly HallDoorAnchor[] = [], floor: readonly HallFloorPoint[] = [], refresh?: () => void) {
  let combatArt: ReturnType<typeof makeConstellationArt> | undefined;
  const background = new Scene();
  background.background = new Color('#211e28');
  background.fog = new Fog('#38323e', 26, 54);
  const hall = createHallInterior(doors);
  const candlelight = makeHallCandlelight(hall.candlePins, hall.wallCandlePins);
  const ambient = new AmbientLight('#d8def1', .85);
  background.add(hall.group, ambient);
  const key = new DirectionalLight('#ffe0af', 1.64);
  key.position.set(-5, 6, 6);
  const rim = new DirectionalLight('#869ac9', .45);
  rim.position.set(3, 5, -4);
  background.add(key, rim);
  const camera = new PerspectiveCamera(38, 1, .1, 80);
  frameHallInterior(camera, 1, 1);

  const depth = new DepthTexture(1, 1, UnsignedIntType);
  const treasureArt = createHallTreasureArt(depth);
  const campArt = createHallCampArt(hall.group, floor, depth);
  const buffer = new WebGLRenderTarget(1, 1, { stencilBuffer: false, depthTexture: depth });
  const smoothed = new WebGLRenderTarget(1, 1, { depthBuffer: false });
  const canvas = new Scene();
  const clipCamera = new OrthographicCamera(-1, 1, 1, -1, 0, 2);
  clipCamera.position.z = 1;
  const geometry = new PlaneGeometry(2, 2);
  // The antialias option only affects the display framebuffer, not the
  // cached room. Resolve its high-contrast edges once per repaint, before
  // adding the animated candles and before the browser magnifies the canvas.
  const texel = new Vector2(1, 1);
  const smoothEdges = new ShaderMaterial({
    uniforms: { tDiffuse: { value: buffer.texture }, resolution: { value: texel } },
    vertexShader: FXAAShader.vertexShader, fragmentShader: FXAAShader.fragmentShader,
    depthTest: false, depthWrite: false, toneMapped: false,
  });
  const edgePass = new Scene();
  edgePass.add(new Mesh(geometry, smoothEdges));
  const lightSurface = makeHallLightSurface(smoothed.texture, depth, candlelight.spill);
  canvas.add(new Mesh(geometry, lightSurface.material));

  const stand = new BoxGeometry();
  const cone = new ConeGeometry(.5, 1, 6);
  const ball = new IcosahedronGeometry(.5, 0);
  const rod = new CylinderGeometry(.5, .5, 1, 8);
  const cloth = new CylinderGeometry(.36, .44, 1, 6);
  const palette = new Map<string, MeshStandardMaterial>();
  function paint(color: string) {
    if (!palette.has(color)) palette.set(color, new MeshStandardMaterial({
      color, roughness: .83, flatShading: true,
    }));
    return palette.get(color)!;
  }

  function npc(asset: 'majordome' | 'marchand') {
    // The dialogue characters do not have a combat profile. They get distinct
    // models in the same cel-shaded materials, not an enemy with a false name.
    const host = new Group();
    host.name = asset;
    const merchant = asset === 'marchand';
    const jacket = merchant ? '#bd5d54' : '#2c2947';
    const trim = merchant ? '#ffdb91' : '#cbb4ee';
    const shirt = merchant ? '#285d68' : '#eee0c2';
    const add = (shape: BufferGeometry, hue: string, xyz: [number, number, number], scale: [number, number, number], rotation = 0) => {
      const mesh = new Mesh(shape, paint(hue));
      mesh.position.set(...xyz);
      mesh.scale.set(...scale);
      mesh.rotation.z = rotation;
      host.add(mesh);
      return mesh;
    };
    for (const x of [-.135, .135]) {
      add(rod, '#29283c', [x, .24, 0], [.145, .43, .14]);
      add(stand, '#171b2a', [x + .035, .043, .048], [.19, .092, .27]);
    }
    add(cloth, jacket, [.012, .54, -.005], [.73, .55, .50], -.13);
    add(cloth, jacket, [0, .84, -.003], [.86, .48, .63], -.11);
    add(cloth, shirt, [.02, .87, .142], [.41, .47, .11], -.11);
    add(stand, trim, [.067, .957, .166], [.095, .039, .035], .4);
    add(ball, merchant ? '#d9a284' : '#e3b89e', [.046, 1.215, 0], [.325, .38, .32], -.11);
    if (merchant) {
      add(rod, '#3e3a65', [.024, 1.35, .005], [.46, .06, .35], .12);
      add(cone, '#3e3a65', [.02, 1.42, 0], [.35, .24, .33], -.18);
      add(stand, '#73454a', [.245, .53, .10], [.26, .29, .20], -.13).name = 'sac du marchand';
      add(stand, trim, [.29, .55, .211], [.065, .065, .026], -.12);
    } else {
      add(ball, '#cbc2ba', [-.038, 1.32, -.046], [.25, .16, .30], -.22);
      add(rod, '#45415b', [.30, .88, .024], [.13, .38, .13], .94);
      add(ball, '#fff0d6', [.454, .788, .16], [.13, .12, .13]);
      add(rod, trim, [.50, .815, .16], [.43, .037, .28]);
      add(rod, '#fff1cf', [.50, .892, .16], [.13, .12, .13]).name = 'tasse du Majordome';
    }
    add(rod, jacket, [-.244, .879, .012], [.155, .39, .15], -.22);
    applyCelLighting(host);
    host.scale.setScalar(.55);
    return host;
  }

  function figure(asset: string) {
    const id = hallCombatFigure(asset);
    if (!id) return asset === 'majordome' || asset === 'marchand' ? npc(asset) : undefined;
    const silhouette = (combatArt ??= makeConstellationArt()).figure(id);
    const head = battleFigureMetrics(id, 'enemy').head;
    const scale = Math.min(.36, .95 / head);
    silhouette.scale.setScalar(scale);
    silhouette.rotation.y = .10;
    return mountSpriteMiniature(spriteArt, silhouette, id, head * scale, 'SW').root;
  }

  const medallions = floor.length ? createHallFloorMedallions(hall.group, floor, figure) : undefined;
  let trailDirty = false;
  const spriteArt = typeof document !== 'undefined' && floor.length && characterSpritesEnabled() ? createCharacterSpriteArt(() => {
    if (spriteArt) refreshSpriteMiniatures(hall.group, spriteArt);
    hero.visible = !!heroPosition && !!heroSprite?.ready();
    trailDirty = true;
    refresh?.();
  }) : undefined;
  const hero = new Group();
  const heroSprite = spriteArt?.make('porteur', porteurHallHeight, 'SE');
  const contactGeometry = heroSprite ? new CircleGeometry(.48, 24) : undefined;
  const contactMaterial = heroSprite ? new MeshBasicMaterial({ color: '#181322', transparent: true, opacity: .46, depthWrite: false }) : undefined;
  let heroPosition: ReturnType<typeof hallPorteurPosition>;
  if (heroSprite) {
    const shadow = new Mesh(contactGeometry, contactMaterial);
    shadow.rotation.x = -Math.PI / 2;
    shadow.scale.y = .56;
    shadow.position.y = .008;
    hero.add(heroSprite.card, shadow);
    hero.visible = false;
    hall.group.add(hero);
  }

  let surfaceWidth = 0, surfaceHeight = 0, candlesLit = true;
  function paintBackdrop(renderer: WebGLRenderer) {
    if (!surfaceWidth || !surfaceHeight) return;
    renderer.setRenderTarget(buffer);
    try {
      renderer.clear();
      renderer.render(background, camera);
      renderer.setRenderTarget(smoothed);
      renderer.render(edgePass, clipCamera);
    } finally {
      renderer.setRenderTarget(null);
    }
  }

  return {
    figure,
    setTreasures(sites: readonly HallTreasurePlacement[]) { treasureArt.update(sites); },
    setTrail(state: HallMedallionState) {
      campArt.update(state);
      if (heroSprite) {
        const pos = hallPorteurPosition(floor, state.current);
        if (pos?.x !== heroPosition?.x || pos?.z !== heroPosition?.z) {
          heroPosition = pos;
          hero.visible = !!pos && !!heroSprite.ready();
          if (pos) hero.position.set(pos.x, pos.y, pos.z);
          trailDirty = true;
        }
      }
      if (medallions?.update(state)) {
        if (spriteArt) refreshSpriteMiniatures(hall.group, spriteArt);
        trailDirty = true;
      }
    },
    resize(renderer: WebGLRenderer, width: number, height: number, ratio = 1) {
      surfaceWidth = width;
      surfaceHeight = height;
      frameHallInterior(camera, width, height);
      lightSurface.setCamera(camera);
      buffer.setSize(Math.max(1, Math.floor(width * ratio)), Math.max(1, Math.floor(height * ratio)));
      smoothed.setSize(buffer.width, buffer.height);
      texel.set(1 / buffer.width, 1 / buffer.height);
      paintBackdrop(renderer);
      candlelight.update(0, false, candlesLit);
      lightSurface.bake(renderer, width, height);
    },
    render(renderer: WebGLRenderer, time: number, motion: boolean, lit = true) {
      if (lit !== candlesLit || trailDirty) {
        candlesLit = lit;
        ambient.intensity = lit ? .85 : .58;
        hall.setCandlesLit(lit);
        trailDirty = false;
        paintBackdrop(renderer);
      }
      candlelight.update(time, motion, lit);
      lightSurface.update();
      renderer.clear();
      renderer.render(canvas, clipCamera);
      renderer.clearDepth();
      if (lit) renderer.render(candlelight.scene, camera);
      if (campArt.hasCamps) {
        campArt.tick(renderer, time, motion);
        renderer.render(campArt.scene, camera);
      }
      if (treasureArt.hasGlints) {
        treasureArt.tick(renderer, time, motion);
        renderer.render(treasureArt.scene, camera);
      }
      renderer.clearDepth();
    },
    dispose() {
      medallions?.dispose();
      spriteArt?.dispose();
      contactGeometry?.dispose();
      contactMaterial?.dispose();
      treasureArt.dispose();
      campArt.dispose();
      candlelight.dispose();
      hall.dispose();
      combatArt?.dispose();
      buffer.dispose();
      smoothed.dispose();
      smoothEdges.dispose();
      geometry.dispose();
      lightSurface.dispose();
      for (const piece of [stand, cone, ball, rod, cloth]) piece.dispose();
      for (const color of palette.values()) color.dispose();
    },
  };
}
