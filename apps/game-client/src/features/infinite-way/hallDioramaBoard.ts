import type { HallSpatialPose } from './spatial/hallSpatialParty';
import type { HallSpatialPoint } from './spatial/hallSpatialNavigation';
import type { HallBroochPlace } from './spatial/hallSpatialBrooch';
import furnitureAtlas from './palace/mobilier.webp';
import type { HallServantCue } from './hallServant';
import { createHallServantWorld } from './servant/hallServantWorld';
import { dioramaResolution } from './dioramaResolution';
import {
  spatialPalaceReservations, spatialMerchantArtPoint, spatialRestArtPoint, spatialEncounterArtPoint, spatialTrayArtPoint,
} from './palace/spatialReservations';
import { createPalaceLayer } from "./palace/palaceLayer";
import {
  DoubleSide, Group, MathUtils, Mesh, MeshBasicMaterial, NearestFilter, PlaneGeometry, Plane, Raycaster, Scene, ShaderMaterial,
  SRGBColorSpace, TextureLoader, Vector2, Vector3, WebGLRenderer, type Texture,
} from 'three';
import { createHallPixelActors } from './hallPixelActors';
import atlasUrl from '../../assets/hall-diorama/noeuds.png';
import atlasInfo from '../../assets/hall-diorama/noeuds.json';
import { battleFigureFor } from '../side-battle/battleArtRegistry';
import { createCharacterSpriteArt } from '../side-battle/characterSpriteArt';
import { spriteBody, type SpriteView } from '../side-battle/characterSprites';
import type { HallEncounterPreview, RunPartyMemberDto } from '../runs/types/runTypes';
import { createHallDioramaArt } from './hallDioramaArt';
import { palierEnemyVisual } from '../side-battle/palierCombatArt';
import type { PalierDioramaArt } from './palierDioramaArt';
import { palierOpenDoors } from './palierDioramaLayout';
import type { DioramaRoomVisualProfile } from './roomVisualProfile';
import { horizonFrame } from './palaceHorizon';
import { orbitGesture } from './hallDioramaInput';
import { hallFloorLinks, hallTrailTone, type HallFloorPoint } from './hallFloorLayout';
import { placeHallTreasures, type HallTreasurePlacement } from './hallTreasures';
import {
  createHallDioramaCamera, EXPLORATION_ROOM_FOOTPRINT, HALL_DIORAMA, hallOrbitPresets, placeHallDioramaCamera, projectHallDioramaPoint, type HallDioramaCameraOrbit,
} from './hallDioramaLayout';

type NodeFrame = keyof typeof atlasInfo.frames;
type CameraPreset = keyof typeof hallOrbitPresets;
type PixelCard = ReturnType<ReturnType<typeof createCharacterSpriteArt>['make']>;
type AnimatedCard = NonNullable<ReturnType<ReturnType<typeof createHallPixelActors>['make']>>;
type Projection = NonNullable<ReturnType<typeof projectHallDioramaPoint>>;
export type DioramaExitMarker = { id: string; x: number; z: number; height: number; artName?: string };
export type DioramaProjection = { exits: Record<string, Projection>; nodes: Record<string, Projection>; treasures: Record<string, Projection>;
  merchant?: Projection; exitRest?: Projection; spatialInterests?: Partial<Record<HallBroochPlace, Projection>>;
  spatialMerchant?: Projection;
  spatialEncounter?: { id: string; screen: Projection }; spatialRest?: { id: string; screen: Projection }; spatialGate?: Record<string, Projection>; spatialTray?: { id: string; screen: Projection }; spatialCaches?: Record<string, Projection>; spatialEcho?: Record<string, Projection> };
export type HallSpatialPreview = Readonly<{
  frame(dt: number, motion: boolean): readonly HallSpatialPose[];
  onGround(point: HallSpatialPoint): void;
  destination(): HallSpatialPoint | undefined;
  interests?: Readonly<Record<HallBroochPlace, HallSpatialPoint>>;
}>;
export interface DioramaState {
  ambience?: import("./palace/palaceLife").PalaceView | null;
  current: string;
  advancing?: string;
  reachable: readonly string[];
  visited: readonly string[];
  preview: readonly string[];
  exitRouteEdges?: ReadonlySet<string>;
  hovered?: string;
  encounters: readonly HallEncounterPreview[];
  spatialEncounter?: { id: string; enemyKey: string; approach: HallSpatialPoint };
  spatialMerchant?: { id: string; approach: HallSpatialPoint };
  spatialRest?: { id: string; approach: HallSpatialPoint; used: boolean };
  spatialGate?: readonly { id: string; approach: HallSpatialPoint }[];
  spatialTray?: { id: string; approach: HallSpatialPoint; cue: HallServantCue };
  spatialCaches?: readonly { id: string; point: HallSpatialPoint }[];
  spatialLandmarks?: readonly HallSpatialPoint[];
  spatialEcho?: readonly { id: string; point: HallSpatialPoint }[];
  treasures: readonly Pick<HallTreasurePlacement, 'nodeId' | 'canClaim'>[];
  party: readonly RunPartyMemberDto[];
  bossExitId?: string;
  servant?: { id: string; cue: HallServantCue };
  exitRest: boolean;
  merchant: boolean;
  motion: boolean;
  lit: boolean;
}

const orbitByRoom = new Map<string, HallDioramaCameraOrbit>();
const spriteSide: Record<string, number> = {
  porteur: 1.04, mina: .89, 'mane-canon': 1, thomas: 1.08, himlit: 1.22, 'elise-canon': 1.146, marchand: 1,
  'sentinelle-seuil': 1.5, 'porteur-plateau': 1.07,
};
const offsets = [[-.38, .29], [.35, .46], [-.92, .88], [.96, .95]] as const;

/** A pure direction selector keeps east and west correct as the camera crosses the back. */
export function hallDioramaSpriteFace(relativeYaw: number, previous?: SpriteView): SpriteView {
  const a = Math.atan2(Math.sin(relativeYaw), Math.cos(relativeYaw));
  const abs = Math.abs(a);
  if (previous && [.39, 1.17, 2.32].some(boundary => Math.abs(abs - boundary) < .045)) return previous;
  return abs < .39 ? 'S' : abs >= 2.32 ? 'N' : abs < 1.17 ? a > 0 ? 'SE' : 'SW' : a > 0 ? 'E' : 'W';
}

export function createHallDioramaBoard(
  host: HTMLElement, surface: HTMLElement, roomId: string, floor: readonly HallFloorPoint[],
  onProjection: (projection: DioramaProjection) => void, onContextLoss: () => void, nocturne = false,
  palierArt: PalierDioramaArt | undefined, onPresented: () => void, exitMarkers: readonly DioramaExitMarker[],
  profile: DioramaRoomVisualProfile, spatialPreview?: HallSpatialPreview,
) {
  const renderer = new WebGLRenderer({ alpha: true, antialias: true, powerPreference: 'high-performance' });
  renderer.setClearColor(0x100b1b, 0);
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.5));
  const resolution = dioramaResolution(window.devicePixelRatio);
  host.append(renderer.domElement);
  const scene = new Scene();
  const widePreset = profile.wideOrbit;
  const orbitKey = `${nocturne ? 'nocturne' : 'classic'}:${roomId}`;
  const camera = createHallDioramaCamera(1, widePreset);
  const gameplay = new Group();
  let artReady = !!palierArt, nodesReady = false, presented = false;
  const hallArt = palierArt ? undefined
    : createHallDioramaArt(() => { artReady = true; redraw(); }, EXPLORATION_ROOM_FOOTPRINT, queueArtFailure);
  const scenery = palierArt ?? hallArt!;
  scene.add(scenery.group, gameplay);
  const loader = new TextureLoader();
  const settleNodes = () => { nodesReady = true; redraw(); };
  const texture = loader.load(atlasUrl, settleNodes, undefined, queueArtFailure);
  const localTextures = new Map<string, Texture>();
  const interestSpots = palierArt ? undefined : spatialPreview?.interests;
  // Interact from the clear tiles in front of the decorative poses; the
  // shared approach anchors and the server's radii stay unchanged.
  const interestArt = interestSpots && {
    servant: { x: interestSpots.servant.x - .75, z: interestSpots.servant.z - .65 },
    console: { x: interestSpots.console.x, z: interestSpots.console.z - .65 },
  };
  const consoleArt = interestArt && (() => {
    // Existing Palace furniture atlas: top row, fourth cell. Keep the
    // floor approach point just in front of this decorative billboard.
    const texture = loader.load(furnitureAtlas, redraw);
    texture.colorSpace = SRGBColorSpace;
    texture.repeat.set(.246, .246);
    texture.offset.set(.752, .752);
    localTextures.set(furnitureAtlas, texture);
    const geometry = new PlaneGeometry(1.46, 1.46);
    geometry.translate(0, .60, 0);
    const material = new MeshBasicMaterial({ map: texture, side: DoubleSide, alphaTest: .14, toneMapped: false });
    const mesh = new Mesh(geometry, material);
    mesh.name = 'spatial-brooch-console';
    mesh.position.set(interestArt.console.x, HALL_DIORAMA.floorY, interestArt.console.z);
    mesh.visible = false;
    gameplay.add(mesh);
    return mesh;
  })();
  const restAnchor = profile.rest;
  const merchantAnchor = profile.merchant;
  const doorTarget: [number, number] = [0, 0];
  const occlusionTargets: Array<{ x: number; y: number; z: number }> = [];
  texture.colorSpace = SRGBColorSpace;
  texture.magFilter = texture.minFilter = NearestFilter;
  texture.generateMipmaps = false;
  const atlasUniforms = { size: { value: new Vector2(...atlasInfo.size as [number, number]) } };
  const sprites = createCharacterSpriteArt(redraw);
  const pixels = createHallPixelActors(redraw, queueArtFailure);

  const goal: HallDioramaCameraOrbit = { ...(orbitByRoom.get(orbitKey) ?? widePreset) };
  const orbit: HallDioramaCameraOrbit = { ...goal };
  let followBlend = orbit.mode === 'follow' ? 1 : 0;
  const anchors = new Map(floor.map(point => [point.id, point]));
  const life = createPalaceLayer(scene, !!palierArt, HALL_DIORAMA.floorY, redraw);
  const start = anchors.get('start') ?? profile.entry;
  const player = { x: start.x, z: start.z, heading: Math.PI };
  let travel: { from: { x: number; z: number }; to: { x: number; z: number }; time: number } | undefined;
  let state: DioramaState | undefined;
  let frame = 0, prev = 0, time = 0, active = true;
  let width = 0, height = 0, resizeDirty = true, stateDirty = true;
  const projectedCamera = [...camera.matrixWorld.elements];
  const haloGeometry = new PlaneGeometry(2.1, 2.1);
  const halos = new Map<string, Mesh<PlaneGeometry, ShaderMaterial>>();
  function glowAt(id: string, point: { x: number; z: number }, warm: boolean, scale = 1) {
    let halo = halos.get(id);
    if (!halo) {
      halo = new Mesh(haloGeometry, new ShaderMaterial({
        transparent: true, depthWrite: false,
        uniforms: { fire: { value: warm ? 1 : 0 }, strength: { value: 1 } },
        vertexShader: `varying vec2 coord; void main(){coord=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}`,
        fragmentShader: `uniform float fire; uniform float strength; varying vec2 coord;
          void main(){float a=1.-smoothstep(.0,.50,length(coord-.5));
          gl_FragColor=vec4(1.,mix(.69,.43,fire),.13,a*a*.44*strength);}`,
      }));
      halo.rotation.x = -Math.PI / 2;
      gameplay.add(halo);
      halos.set(id, halo);
    }
    halo.position.set(point.x, .038, point.z);
    halo.scale.setScalar(scale);
    halo.visible = true;
  }
  const floorCards = new Map<string, ReturnType<typeof makeTile>>();
  const objects = new Map<string, ReturnType<typeof makeTile>>();
  type IllustratedCard = { card: Mesh<PlaneGeometry, MeshBasicMaterial>; height: number; idle: string; dispose: () => void };
  type Actor = { sprite?: NonNullable<PixelCard> | AnimatedCard; illustrated?: IllustratedCard; shadow: Mesh;
    figure: string; heading: number; last?: SpriteView };
  const actors = new Map<string, Actor>();
  const shadowGeometry = new PlaneGeometry(1, .52);
  const shadowMaterial = new ShaderMaterial({
    transparent: true, depthWrite: false,
    vertexShader: `varying vec2 coord; void main(){coord=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}`,
    fragmentShader: `varying vec2 coord; void main(){float a=1.-smoothstep(.16,.5,length(coord-.5));
      gl_FragColor=vec4(.04,.023,.065,.66*a);}`,
  });
  const edges = hallFloorLinks(floor).map(({ from, to }) => {
    const dx = to.x - from.x, dz = to.z - from.z;
    const strip = new Mesh(new PlaneGeometry(.035, Math.hypot(dx, dz)), new MeshBasicMaterial({
      color: 0xffd686, transparent: true, opacity: .7, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -1,
    }));
    strip.position.set((from.x + to.x) / 2, .032, (from.z + to.z) / 2);
    strip.rotation.order = 'YXZ';
    strip.rotation.set(-Math.PI / 2, Math.atan2(dx, dz), 0);
    gameplay.add(strip);
    return { from, to, strip };
  });

  function makeTile(kind: NodeFrame, size: number, isFloor = false) {
    const shape = new PlaneGeometry(1, 1);
    if (!isFloor) shape.translate(0, .4375, 0);
    const rect = { value: new Vector2() };
    const mat = new MeshBasicMaterial({ map: texture, side: DoubleSide, alphaTest: .14, toneMapped: false,
      polygonOffset: isFloor, polygonOffsetFactor: -2 });
    mat.onBeforeCompile = shader => {
      Object.assign(shader.uniforms, { atlasSize: atlasUniforms.size, tileOrigin: rect });
      shader.fragmentShader = 'uniform vec2 atlasSize; uniform vec2 tileOrigin;\n' + shader.fragmentShader.replace('#include <map_fragment>', `
        vec2 uv = (vMapUv * 128.0 + tileOrigin) / atlasSize;
        vec4 texel = texture2D(map, uv);
        diffuseColor *= texel;
      `);
    };
    const mesh = new Mesh(shape, mat);
    mesh.scale.setScalar(size);
    if (isFloor) mesh.rotation.x = -Math.PI / 2;
    gameplay.add(mesh);
    let shown = kind;
    function setFrame(key: NodeFrame) {
      shown = key;
      const [x, y] = atlasInfo.frames[key].rect;
      rect.value.set(x!, atlasInfo.size[1]! - y! - 128);
    }
    setFrame(kind);
    return { mesh, setFrame, get frame() { return shown; }, dispose() { mesh.removeFromParent(); shape.dispose(); mat.dispose(); } };
  }

  function objectAt(id: string, kind: NodeFrame, point: { x: number; z: number }, size = 1.35) {
    let o = objects.get(id);
    if (!o) { o = makeTile(kind, size * 2); objects.set(id, o); }
    o.mesh.position.set(point.x, HALL_DIORAMA.floorY, point.z);
    o.mesh.visible = true;
    if (o.frame !== kind) o.setFrame(kind);
    return o;
  }

  function illustratedActor(figure: string): IllustratedCard | undefined {
    const visual = palierArt ? palierEnemyVisual(figure) : undefined;
    if (!visual?.mapUrl) return;
    const { mapUrl: url, mapHeight: height } = visual;
    let map = localTextures.get(url);
    if (!map) {
      map = loader.load(url, redraw);
      map.colorSpace = SRGBColorSpace;
      map.anisotropy = 4;
      localTextures.set(url, map);
    }
    const card = new Mesh(new PlaneGeometry(1, height),
      new MeshBasicMaterial({ map, side: DoubleSide, alphaTest: .22, toneMapped: false }));
    card.name = `palier-creature-${figure}`;
    return { card, height, idle: visual.idle ?? 'still', dispose() {
      card.removeFromParent(); card.geometry.dispose(); card.material.dispose();
    } };
  }

  function actorAt(id: string, figure: string, point: { x: number; z: number }, heading: number) {
    let a = actors.get(id);
    if (a && a.figure !== figure) {
      a.sprite?.card.removeFromParent(); a.illustrated?.dispose(); a.shadow.removeFromParent();
      actors.delete(id); a = undefined;
    }
    const size = (spriteSide[figure] ?? 1.16) * profile.spriteScale;
    if (!a) {
      const mapHeight = palierArt ? palierEnemyVisual(figure)?.mapHeight : undefined;
      const pixel = pixels.make(figure, mapHeight ?? size * (palierArt ? 1.08 : 1.35));
      const illustrated = pixel ? undefined : illustratedActor(figure);
      const sprite = illustrated ? undefined : pixel ?? sprites.make(figure, size * spriteBody / 64, 'S');
      if (!illustrated && !sprite) return false;
      const shadow = new Mesh(shadowGeometry, shadowMaterial);
      shadow.rotation.x = -Math.PI / 2;
      shadow.scale.setScalar(size);
      gameplay.add(shadow);
      if (sprite) gameplay.add(sprite.card);
      if (illustrated) gameplay.add(illustrated.card);
      a = { sprite, illustrated, shadow, figure, heading }; actors.set(id, a);
    }
    a.heading = heading;
    a.shadow.position.set(point.x, .021, point.z);
    a.shadow.visible = true;
    if (a.sprite) {
      a.sprite.card.position.set(point.x, HALL_DIORAMA.floorY, point.z);
      a.sprite.card.visible = a.sprite.ready();
    }
    if (a.illustrated) {
      a.illustrated.card.position.set(point.x, HALL_DIORAMA.floorY + a.illustrated.height / 2, point.z);
      a.illustrated.card.visible = !!a.illustrated.card.material.map?.image;
    }
    return true;
  }

  const exitMarkerObjects = exitMarkers.map(marker => ({
    ...marker,
    object: marker.artName ? scenery.group.getObjectByName(marker.artName) : undefined,
  }));

  function frameFloor(next: DioramaState) {
    const available = new Set(next.reachable), visited = new Set(next.visited);
    for (const halo of halos.values()) halo.visible = false;
    for (const point of floor) {
      const encounter = next.encounters.find(e => e.nodeId === point.id);
      const hot = available.has(point.id) || next.hovered === point.id;
      const key: NodeFrame = point.exit && point.id === next.bossExitId ? 'boss'
        : point.id === next.current ? 'selection'
        : visited.has(point.id) ? 'visite'
        : hot && encounter?.rarity.toLowerCase() === 'rare' ? 'rencontre-speciale'
        : hot && encounter ? 'combat'
        : hot ? 'accessible' : 'verrouille';
      let card = floorCards.get(point.id);
      if (!card) { card = makeTile(key, 2.08, true); floorCards.set(point.id, card); }
      if (card.frame !== key) card.setFrame(key);
      card.mesh.position.set(point.x, .04, point.z);
      if (hot) glowAt(`node:${point.id}`, point, false);
      card.mesh.scale.setScalar(hot ? 2.64 : 2.08);
      card.mesh.material.color.set(hot || point.id === next.current ? '#fff1be' : visited.has(point.id) ? '#e5c494' : '#84718a');
    }
    for (const { from, to, strip } of edges) {
      const surveyed = next.exitRouteEdges?.has(`${from.id}:${to.id}`);
      const tone = hallTrailTone(from.id, to.id, next);
      strip.scale.x = surveyed ? 2.8 : 1;
      strip.material.opacity = surveyed ? 1 : next.exitRouteEdges?.size && tone !== 'visited' ? .18
        : tone === 'hidden' ? .19 : tone === 'visited' ? .6 : 1;
      strip.material.color.set(surveyed || tone === 'highlight' ? '#fff0b0' : tone === 'hidden' ? '#b4957c' : '#ffce79');
    }
  }

  function updateObjects(next: DioramaState) {
    for (const o of objects.values()) o.mesh.visible = false;
    for (const a of actors.values()) { if (a.sprite) a.sprite.card.visible = false; if (a.illustrated) a.illustrated.card.visible = false; a.shadow.visible = false; }
    if (spatialPreview && !palierArt && next.spatialEncounter) {
      const offer = next.spatialEncounter;
      actorAt(`spatial-threat:${offer.id}`, battleFigureFor(offer.enemyKey, 'enemy'), spatialEncounterArtPoint(offer.approach), Math.PI / 3);
    }
    if (spatialPreview && !palierArt && next.spatialRest) {
      const camp = next.spatialRest, art = spatialRestArtPoint(camp.approach);
      objectAt(`spatial-rest:${camp.id}`, camp.used ? 'braises' : 'feu-gauche', art);
      if (!camp.used) glowAt(`fire:spatial:${camp.id}`, art, true);
    }
    for (const point of floor) {
      if (point.rest) {
        const used = next.visited.includes(point.id);
        objectAt(`rest:${point.id}`, used ? 'braises' : 'feu-gauche', point);
        if (!used) glowAt(`fire:${point.id}`, point, true);
      }
      const encounter = next.reachable.includes(point.id) && next.encounters.find(e => e.nodeId === point.id);
      if (encounter && encounter.enemyKey !== 'boss.tome-ouvert' && !actorAt(`node:${point.id}`, battleFigureFor(encounter.enemyKey, 'enemy'), point, 0)) objectAt(`fallback:${point.id}`, 'combat', point);
      if (!palierArt && point.exit && point.id === next.bossExitId) {
        actorAt('himlit', 'himlit', point, -1.05);
        actorAt('hall-gate-elise', 'elise-canon', { x: point.x - 1.24, z: point.z + .16 }, 0);
      }
    }
    if (spatialPreview && !palierArt) {
      for (const cache of next.spatialCaches ?? []) {
        const id = `spatial-cache:${cache.id}`;
        objectAt(id, 'eclats-palais', cache.point, 1.65);
        glowAt(id, cache.point, false, .62);
      }
    }
    for (const treasure of placeHallTreasures(floor, next.treasures)) {
      const id = `treasure:${treasure.nodeId}`;
      objectAt(id, 'eclats-palais', treasure, 1.65);
      // The visible part of the atlas tile is small; a soft floor glint makes
      // it discoverable without placing a screen-space sprite over a fighter.
      glowAt(id, treasure, false, .62);
    }
    if (next.exitRest) { objectAt('exit-rest', 'feu-gauche', restAnchor); glowAt('fire:exit', restAnchor, true); }
    if (spatialPreview && !palierArt && next.spatialMerchant) {
      const art = spatialMerchantArtPoint(next.spatialMerchant.approach);
      objectAt('spatial-merchant-cart', 'carriole-face', { x: art.x - .52, z: art.z }, 1.22);
      actorAt('spatial-marchande', 'marchand', { x: art.x + .55, z: art.z + .16 }, .3);
    }
    if (next.merchant) {
      objectAt('cart', 'carriole-face', { x: merchantAnchor.x - .49, z: merchantAnchor.z }, 1.22);
      actorAt('marchand', 'marchand', { x: merchantAnchor.x + .60, z: merchantAnchor.z + .23 }, .3);
    }
  }

  function projection() {
    // Use real interactive IDs. Clamp only DOM hit areas, not any world marker,
    // so doors/available choices can still be clicked at aggressive zoom.
    function project(point: { x: number; z: number }, lift: number) {
      const p = projectHallDioramaPoint(camera, point, lift);
      if (!p) return undefined;
      return { x: MathUtils.clamp(p.x, 5, 95), y: MathUtils.clamp(p.y, 7, 94) };
    }
    const nodes: Record<string, Projection> = {}, treasures: Record<string, Projection> = {};
    for (const point of floor) {
      const p = project(point, 0);
      if (p) nodes[point.id] = p;
    }
    for (const site of placeHallTreasures(floor, state?.treasures ?? [])) {
      const p = project(site, .28);
      if (p) treasures[site.nodeId] = p;
    }
    const exits: Record<string, Projection> = {};
    for (const marker of exitMarkerObjects) {
      let visible = true;
      for (let object = marker.object; object; object = object.parent ?? undefined) {
        if (!object.visible) { visible = false; break; }
      }
      if (!visible) continue;
      const p = projectHallDioramaPoint(camera, marker, marker.height);
      if (p && p.x >= 2 && p.x <= 98 && p.y >= 3 && p.y <= 97) exits[marker.id] = p;
    }
    const spatialInterests: Partial<Record<HallBroochPlace, Projection>> | undefined = interestSpots ? {} : undefined;
    if (interestArt && spatialInterests) {
      for (const id of ['servant', 'console'] as const) {
        const p = projectHallDioramaPoint(camera, interestArt[id], id === 'servant' ? 1.72 : 1.05);
        if (p && p.x >= 4 && p.x <= 96 && p.y >= 5 && p.y <= 96) spatialInterests[id] = p;
      }
    }
    const threat = spatialPreview && !palierArt ? state?.spatialEncounter : undefined;
    const screen = threat && projectHallDioramaPoint(camera, spatialEncounterArtPoint(threat.approach), 1.45);
    const spatialEncounter = threat && screen && screen.x >= 4 && screen.x <= 96 && screen.y >= 5 && screen.y <= 96
      ? { id: threat.id, screen } : undefined;
    const comptoir = spatialPreview && !palierArt ? state?.spatialMerchant : undefined;
    const comptoirScreen = comptoir && projectHallDioramaPoint(camera, spatialMerchantArtPoint(comptoir.approach), 1.28);
    const spatialMerchant = comptoirScreen && comptoirScreen.x >= 4 && comptoirScreen.x <= 96
      && comptoirScreen.y >= 5 && comptoirScreen.y <= 96 ? comptoirScreen : undefined;
    const camp = spatialPreview && !palierArt ? state?.spatialRest : undefined;
    const campScreen = camp && projectHallDioramaPoint(camera, spatialRestArtPoint(camp.approach), .58);
    const spatialRest = camp && campScreen && campScreen.x >= 4 && campScreen.x <= 96 && campScreen.y >= 5 && campScreen.y <= 96
      ? { id: camp.id, screen: campScreen } : undefined;
    const gate = spatialPreview && !palierArt ? state?.spatialGate : undefined;
    const spatialGate: Record<string, Projection> = {};
    for (const site of gate ?? []) {
      const pin = projectHallDioramaPoint(camera, site.approach, site.id === 'threshold' ? 1.18 : .75);
      if (pin && pin.x >= 4 && pin.x <= 96 && pin.y >= 5 && pin.y <= 96) spatialGate[site.id] = pin;
    }
    const tray = spatialPreview && !palierArt ? state?.spatialTray : undefined;
    const trayScreen = tray && projectHallDioramaPoint(camera, spatialTrayArtPoint(tray.approach), 1.72);
    const spatialTray = tray && trayScreen && trayScreen.x >= 4 && trayScreen.x <= 96 && trayScreen.y >= 5 && trayScreen.y <= 96
      ? { id: tray.id, screen: trayScreen } : undefined;
    const spatialCaches: Record<string, Projection> = {};
    if (spatialPreview && !palierArt) {
      for (const cache of state?.spatialCaches ?? []) {
        const pin = projectHallDioramaPoint(camera, cache.point, .28);
        if (pin && pin.x >= 4 && pin.x <= 96 && pin.y >= 5 && pin.y <= 96) spatialCaches[cache.id] = pin;
      }
    }
    const spatialEcho: Record<string, Projection> = {};
    if (spatialPreview) for (const site of state?.spatialEcho ?? []) {
      const pin = projectHallDioramaPoint(camera, site.point, .6);
      if (pin && pin.x >= 4 && pin.x <= 96 && pin.y >= 5 && pin.y <= 96) spatialEcho[site.id] = pin;
    }
    onProjection({ nodes, exits, treasures, merchant: project(merchantAnchor, .25), exitRest: project(restAnchor, .35),
      ...(spatialMerchant ? { spatialMerchant } : {}), ...(spatialTray ? { spatialTray } : {}), ...(gate ? { spatialGate } : {}),
      ...(spatialInterests ? { spatialInterests } : {}), ...(spatialEncounter ? { spatialEncounter } : {}),
      ...(spatialRest ? { spatialRest } : {}), ...(state?.spatialCaches ? { spatialCaches } : {}), ...(state?.spatialEcho ? { spatialEcho } : {}) });
  }

  let servant: ReturnType<typeof createHallServantWorld> | undefined;
  let trayActorPoint: HallSpatialPoint | undefined;
  let panoramic = false;
  let bearing = '';
  function draw(now: number) {
    if (!active || !width || !height || !state) return;
    const ratio = resolution(state.motion && presented && prev ? now - prev : 0);
    if (ratio !== undefined) renderer.setPixelRatio(ratio);
    const dt = prev ? Math.min(.09, (now - prev) / 1000) : .016;
    prev = now;
    if (state.motion) time += dt;
    const spatialPoses = spatialPreview?.frame(dt, state.motion);
    if (spatialPoses?.[0]) {
      Object.assign(player, spatialPoses[0]);
    } else if (travel) {
      const ratio = state.motion ? MathUtils.clamp((now - travel.time) / 550, 0, 1) : 1;
      const blend = ratio * ratio * (3 - 2 * ratio);
      player.x = MathUtils.lerp(travel.from.x, travel.to.x, blend);
      player.z = MathUtils.lerp(travel.from.z, travel.to.z, blend);
      if (ratio === 1) travel = undefined;
    }
    const blend = state.motion ? 1 - Math.exp(-7 * dt) : 1;
    orbit.yaw += Math.atan2(Math.sin(goal.yaw - orbit.yaw), Math.cos(goal.yaw - orbit.yaw)) * blend;
    orbit.pitch = MathUtils.lerp(orbit.pitch, goal.pitch, blend);
    orbit.zoom = MathUtils.lerp(orbit.zoom, goal.zoom, blend);
    followBlend = MathUtils.lerp(followBlend, goal.mode === 'follow' ? 1 : 0, blend);
    placeHallDioramaCamera(camera, orbit, player, followBlend, panoramic);
    life.draw(camera, dt, player, state.motion);
    const horizon = horizonFrame(orbit.yaw, orbit.pitch, orbit.zoom);
    const alpha = horizon.opacity.toFixed(3);
    const x = horizon.left.toFixed(2) + '%';
    const key = alpha === '0.000' ? 'hidden' : x + alpha;
    if (key !== bearing) {
      bearing = key;
      surface.style.setProperty('--echo-x', x);
      surface.style.setProperty('--echo-opacity', alpha);
    }
    if (palierArt) {
      occlusionTargets[0] = { x: player.x, y: 1.15, z: player.z };
      palierArt.update(camera, state.motion ? dt : 0, time, state.lit, doorTarget, occlusionTargets);
    } else {
      (scenery as ReturnType<typeof createHallDioramaArt>).update(camera, state.motion ? dt : 0, time, state.lit);
    }
    for (const [i, p] of state.party.slice(0, offsets.length).entries()) {
      if (p.isDefeated) continue;
      const [x, z] = offsets[i]!;
      const figure = battleFigureFor(p.definitionKey, 'ally');
      const partyX = player.x + x * profile.partySpread * (palierArt ? 1.28 : 1.65);
      const edge = EXPLORATION_ROOM_FOOTPRINT.width / 2 - .32;
      const pose = spatialPoses?.[i];
      const position = pose ?? { x: MathUtils.clamp(partyX, -edge, edge), z: Math.min(profile.partyMaxZ, player.z + z) };
      if (!actorAt(`party:${i}`, figure, position, pose?.heading ?? player.heading))
        objectAt(`party-fallback:${i}`, 'selection', player, .55);
    }
    for (const [id, a] of actors) {
      if (!a.shadow.visible) continue;
      if (a.illustrated) {
        const { card, height: h, idle } = a.illustrated;
        const map = card.material.map?.image as HTMLImageElement | undefined;
        if (!map) continue;
        card.visible = true;
        const { x, z } = a.shadow.position;
        const breath = idle === 'breath';
        const scaleY = breath ? 1 + .014 * Math.sin(time * 2.8) : 1;
        card.scale.set(h * map.width / map.height, scaleY, 1);
        const bob = breath ? 0 : .065 + .056 * Math.sin(time * (idle === 'flutter' ? 3.8 : 2.1));
        const sway = breath ? .012 : .05;
        card.position.set(x + sway * Math.sin(time * 2), HALL_DIORAMA.floorY + h * scaleY / 2 + bob, z);
        card.rotation.y = Math.atan2(camera.position.x - x, camera.position.z - z);
        continue;
      }
      if (!a.sprite) continue;
      const card = a.sprite.card;
      card.visible = a.sprite.ready();
      card.rotation.y = Math.atan2(camera.position.x - card.position.x, camera.position.z - card.position.z);
      if ('animate' in a.sprite) {
        const party = id.startsWith('party:');
        const phase = party ? Number(id.slice(6)) * .37 : a.shadow.position.x * .21 + 5;
        const isWalking = spatialPoses ? spatialPoses[Number(id.slice(6))]?.walking === true : !!travel;
        a.sprite.animate(a.heading - card.rotation.y, time + phase, party && isWalking, state.motion, party && state.ambience?.version === 2);
        continue;
      }
      const view = hallDioramaSpriteFace(a.heading - card.rotation.y, a.last);
      if (view !== a.last) { a.sprite.face(view); a.last = view; }
    }
    for (const [id, o] of objects) {
      if (!o.mesh.visible) continue;
      o.mesh.rotation.y = Math.atan2(camera.position.x - o.mesh.position.x, camera.position.z - o.mesh.position.z);
      if (id.startsWith('rest:') || id === 'exit-rest') {
        if (o.frame === 'braises') continue;
        const key = atlasInfo.fire.sequence[Math.floor(time * 7) % atlasInfo.fire.sequence.length] as NodeFrame;
        if (key !== o.frame) o.setFrame(key);
      } else if (id === 'cart') {
        const d = Math.abs(Math.atan2(Math.sin(o.mesh.rotation.y), Math.cos(o.mesh.rotation.y)));
        o.setFrame(d < .38 ? 'carriole-face' : d < 1.12 ? 'carriole-oblique' : d < 2.1 ? 'carriole-profil' : 'carriole-dos');
      }
    }
    if (interestSpots && consoleArt) {
      const { x, z } = consoleArt.position;
      consoleArt.visible = !!consoleArt.material.map?.image;
      consoleArt.rotation.y = Math.atan2(camera.position.x - x, camera.position.z - z);
      glowAt('spatial-interest:servant', interestSpots.servant, false, .62);
      glowAt('spatial-interest:console', interestSpots.console, false, .54);
    }
    if (spatialPreview) {
      const pin = spatialPreview.destination();
      if (pin) glowAt('spatial-destination', pin, false, .6);
      else {
        const previousPin = halos.get('spatial-destination');
        if (previousPin) previousPin.visible = false;
      }
    }
    for (const [id, halo] of halos) {
      if (id.startsWith('fire:')) halo.material.uniforms.strength!.value = .93 + .07 * Math.sin(time * 8);
    }
    const cameraMoved = camera.matrixWorld.elements.some((value, i) => Math.abs(value - projectedCamera[i]!) > .0001);
    if (cameraMoved || resizeDirty || stateDirty) {
      projection();
      camera.matrixWorld.toArray(projectedCamera);
      resizeDirty = stateDirty = false;
    }
    servant?.draw(camera.position, time);
    renderer.render(scene, camera);
    if (!presented && artReady && nodesReady && [...actors.values()].every(a =>
      !a.shadow.visible || !a.sprite || !('animate' in a.sprite) || a.sprite.ready())) {
      presented = true;
      onPresented?.();
    }
  }

  function tick(now: number) {
    frame = 0;
    try { draw(now); } catch { retireRenderer(); return; }
    if (active && (state?.motion || state?.servant?.cue === 'arrival' || state?.servant?.cue === 'vanish')
      && !document.hidden) frame = requestAnimationFrame(tick);
  }
  function redraw() {
    if (active && !frame && !document.hidden) frame = requestAnimationFrame(tick);
  }
  function resize() {
    width = host.clientWidth; height = host.clientHeight;
    if (!width || !height) return;
    panoramic = nocturne && getComputedStyle(surface).getPropertyValue('--full-map').trim() === '1';
    camera.aspect = width / height; camera.updateProjectionMatrix();
    renderer.setSize(width, height, false);
    resizeDirty = true;
    redraw();
  }
  function remember() {
    orbitByRoom.delete(orbitKey);
    orbitByRoom.set(orbitKey, { ...goal });
    if (orbitByRoom.size > 12) orbitByRoom.delete(orbitByRoom.keys().next().value!);
    redraw();
  }
  function zoomBy(factor: number) {
    goal.zoom = MathUtils.clamp(goal.zoom * factor, .7, 2.55);
    remember();
  }
  const detachInput = orbitGesture(surface, (dx, dy) => {
    goal.yaw -= dx * .009;
    goal.pitch = MathUtils.clamp(goal.pitch + dy * .006, .10, 1.21);
    remember();
  }, zoomBy);
  const groundRay = new Raycaster();
  const floorPlane = new Plane(new Vector3(0, 1, 0), -HALL_DIORAMA.floorY);
  const pointer = new Vector2(), groundPoint = new Vector3();
  function groundClick(event: MouseEvent) {
    // orbitGesture cancels the trailing click after dragging or pinching.
    if (!spatialPreview || !presented || event.defaultPrevented || event.button !== 0
      || event.target !== renderer.domElement) return;
    const rect = renderer.domElement.getBoundingClientRect();
    if (!rect.width || !rect.height) return;
    pointer.set((event.clientX - rect.left) / rect.width * 2 - 1, 1 - (event.clientY - rect.top) / rect.height * 2);
    groundRay.setFromCamera(pointer, camera);
    if (groundRay.ray.intersectPlane(floorPlane, groundPoint)) {
      spatialPreview.onGround({ x: groundPoint.x, z: groundPoint.z });
    }
  }
  if (spatialPreview) surface.addEventListener('click', groundClick);
  const observer = new ResizeObserver(resize);
  observer.observe(host);
  function retireRenderer() {
    if (!active) return;
    active = false;
    cancelAnimationFrame(frame);
    onContextLoss();
  }
  function queueArtFailure() { queueMicrotask(retireRenderer); }
  function lose(event: Event) { event.preventDefault(); retireRenderer(); }
  renderer.domElement.addEventListener('webglcontextlost', lose);
  document.addEventListener('visibilitychange', redraw);
  resize();

  return {
    zoomBy,
    redraw,
    turn(direction: number) { goal.yaw += direction * Math.PI / 8; remember(); },
    preset(name: CameraPreset) { Object.assign(goal, name === 'wide' ? widePreset : hallOrbitPresets.follow); remember(); },
    update(next: DioramaState) {
      life.update(next.ambience, [...floor, ...exitMarkers, merchantAnchor, restAnchor, ...placeHallTreasures(floor, next.treasures),
        ...(spatialPreview ? spatialPalaceReservations(next) : [])]);
      const id = next.advancing ?? next.current;
      if (!spatialPreview && (!state || id !== (state.advancing ?? state.current))) {
        const target = anchors.get(id) ?? start;
        if (!state || !next.motion) { player.x = target.x; player.z = target.z; travel = undefined; }
        else {
          player.heading = Math.atan2(target.x - player.x, target.z - player.z);
          travel = { from: { x: player.x, z: player.z }, to: target, time: performance.now() };
        }
      }
      state = next;
      if (interestArt) {
        servant ??= createHallServantWorld(gameplay, HALL_DIORAMA.floorY, redraw);
        servant.set(interestArt.servant, 'still', time);
      } else if (spatialPreview && next.spatialTray && !palierArt) {
        servant ??= createHallServantWorld(gameplay, HALL_DIORAMA.floorY, redraw);
        const point = spatialTrayArtPoint(next.spatialTray.approach);
        if (!trayActorPoint || point.x !== trayActorPoint.x || point.z !== trayActorPoint.z) trayActorPoint = point;
        servant.set(trayActorPoint, next.spatialTray.cue, time);
      } else if (next.servant && !palierArt) {
        servant ??= createHallServantWorld(gameplay, HALL_DIORAMA.floorY, redraw);
        servant.set(anchors.get(next.servant.id), next.servant.cue, time);
      } else {
        servant?.set(undefined, 'offstage', time);
      }
      hallArt?.setReachableDoors(next.reachable.flatMap(id => {
        const point = anchors.get(id);
        return point?.exit && point.exitLane !== undefined ? [point.exitLane] : [];
      }));
      if (palierArt) {
        const result = palierOpenDoors(floor, [...next.reachable, ...next.visited]);
        doorTarget[0] = result[0]; doorTarget[1] = result[1];
        occlusionTargets.length = 1;
        for (const id of next.reachable) {
          const point = anchors.get(id);
          if (point) occlusionTargets.push({ x: point.x, y: .15, z: point.z });
        }
        if (next.spatialMerchant) {
          const art = spatialMerchantArtPoint(next.spatialMerchant.approach);
          occlusionTargets.push({ x: art.x, y: .55, z: art.z });
        }
        if (next.merchant) occlusionTargets.push({ x: merchantAnchor.x, y: .55, z: merchantAnchor.z });
      }
      frameFloor(next);
      updateObjects(next);
      stateDirty = true;
      redraw();
    },
    dispose() {
      active = false;
      cancelAnimationFrame(frame);
      surface.style.removeProperty('--echo-x');
      surface.style.removeProperty('--echo-opacity');
      detachInput();
      if (spatialPreview) surface.removeEventListener('click', groundClick);
      observer.disconnect();
      document.removeEventListener('visibilitychange', redraw);
      renderer.domElement.removeEventListener('webglcontextlost', lose);
      life.dispose();
      servant?.dispose();
      consoleArt?.geometry.dispose();
      consoleArt?.material.dispose();
      scenery.dispose(); pixels.dispose(); sprites.dispose(); texture.dispose();
      for (const a of actors.values()) a.illustrated?.dispose();
      localTextures.forEach(value => value.dispose());
      shadowGeometry.dispose(); shadowMaterial.dispose(); haloGeometry.dispose();
      for (const halo of halos.values()) halo.material.dispose();
      for (const c of [...floorCards.values(), ...objects.values()]) c.dispose();
      for (const { strip } of edges) { strip.geometry.dispose(); strip.material.dispose(); }
      renderer.dispose();
      renderer.forceContextLoss();
      renderer.domElement.remove();
    },
  };
}
