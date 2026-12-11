import {
  AmbientLight, BoxGeometry, Color, ConeGeometry, CylinderGeometry, DepthTexture, DirectionalLight, DoubleSide, Fog,
  Group, IcosahedronGeometry, Mesh, MeshBasicMaterial, MeshStandardMaterial, OrthographicCamera, RingGeometry, CircleGeometry,
  PerspectiveCamera, PlaneGeometry, Scene, UnsignedIntType, Vector3, WebGLRenderTarget, type BufferGeometry, type WebGLRenderer,
} from 'three';
import { battleFigureFor, battleFigureMetrics } from '../side-battle/battleArtRegistry';
import { makeConstellationArt } from '../side-battle/constellationArt';
import { applyCelLighting } from '../../shared/graphics/celLighting';
import { createHallInterior, frameHallInterior, type HallDoorAnchor } from './hallInterior';
import { makeHallCandlelight, makeHallLightSurface } from './hallCandlelight';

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
 * destination light requires repainting the geometry.
 */
export type HallDestination = { id: string; row: number; x: number; lastRow: number; door?: boolean };

export function createHallProjectionArt(doors: readonly HallDoorAnchor[] = []) {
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
  const buffer = new WebGLRenderTarget(1, 1, { stencilBuffer: false, depthTexture: depth });
  const canvas = new Scene();
  const clipCamera = new OrthographicCamera(-1, 1, 1, -1, 0, 2);
  clipCamera.position.z = 1;
  const geometry = new PlaneGeometry(2, 2);
  const lightSurface = makeHallLightSurface(buffer.texture, depth, candlelight.spill);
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
    silhouette.scale.setScalar(Math.min(.36, .95 / battleFigureMetrics(id, 'enemy').head));
    silhouette.rotation.y = .10;
    return silhouette;
  }

  const beaconGeometry = new RingGeometry(.43, .49, 40);
  const beaconMaterial = new MeshBasicMaterial({ color: '#ffd181', side: DoubleSide });
  const seal = new Mesh(beaconGeometry, beaconMaterial);
  const poolGeometry = new CircleGeometry(.61, 40);
  const poolMaterial = new MeshBasicMaterial({ color: '#ffd078', side: DoubleSide, transparent: true,
    opacity: .20, depthWrite: false });
  const pool = new Mesh(poolGeometry, poolMaterial);
  const beacon = new Group();
  beacon.name = 'Seuil éclairé';
  seal.rotation.x = pool.rotation.x = -Math.PI / 2;
  pool.position.y = -.002;
  beacon.add(seal, pool);
  beacon.visible = false;
  hall.group.add(beacon);
  let destination: HallDestination | undefined;
  let destinationDirty = false;

  function setHighlight(next?: HallDestination) {
    if (destination?.id === next?.id && destination?.x === next?.x) return;
    destination = next;
    destinationDirty = true;
    beacon.visible = !!next;
    if (!next) return;
    const portal = next.door ? hall.group.getObjectByName(next.id) : undefined;
    if (portal) beacon.position.copy(portal.position).add(new Vector3(0, .027, .23));
    else {
      const t = next.row / Math.max(1, next.lastRow);
      beacon.position.set((next.x - 50) * .096, .039, 3.40 - 12 * t);
    }
  }

  let surfaceWidth = 0, surfaceHeight = 0, candlesLit = true;
  function paintBackdrop(renderer: WebGLRenderer) {
    if (!surfaceWidth || !surfaceHeight) return;
    renderer.setRenderTarget(buffer);
    try {
      renderer.clear();
      renderer.render(background, camera);
    } finally {
      renderer.setRenderTarget(null);
    }
  }

  return {
    figure,
    setHighlight,
    resize(renderer: WebGLRenderer, width: number, height: number) {
      surfaceWidth = width;
      surfaceHeight = height;
      frameHallInterior(camera, width, height);
      lightSurface.setCamera(camera);
      buffer.setSize(width, height);
      paintBackdrop(renderer);
      candlelight.update(0, false, candlesLit);
      lightSurface.bake(renderer, width, height);
    },
    render(renderer: WebGLRenderer, time: number, motion: boolean, lit = true) {
      if (lit !== candlesLit || destinationDirty) {
        candlesLit = lit;
        ambient.intensity = lit ? .85 : .58;
        hall.setCandlesLit(lit);
        destinationDirty = false;
        paintBackdrop(renderer);
      }
      candlelight.update(time, motion, lit);
      lightSurface.update();
      renderer.clear();
      renderer.render(canvas, clipCamera);
      renderer.clearDepth();
      if (lit) renderer.render(candlelight.scene, camera);
      renderer.clearDepth();
    },
    dispose() {
      beaconGeometry.dispose();
      beaconMaterial.dispose();
      poolGeometry.dispose();
      poolMaterial.dispose();
      candlelight.dispose();
      hall.dispose();
      combatArt?.dispose();
      buffer.dispose();
      geometry.dispose();
      lightSurface.dispose();
      for (const piece of [stand, cone, ball, rod, cloth]) piece.dispose();
      for (const color of palette.values()) color.dispose();
    },
  };
}
