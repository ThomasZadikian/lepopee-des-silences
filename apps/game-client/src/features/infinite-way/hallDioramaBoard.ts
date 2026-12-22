import { paintedActorScale, paintedActorRanges } from './spatial/paintedActorPerspective';
import { hallPaintedPartyMagnification, paintedCamera, paintedLayout, paintedScene } from './spatial/paintedRoom';
import { explorationScale } from './spatial/spatialRoomProfile';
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
import type { RunPartyMemberDto } from '../runs/types/runTypes';
import { createHallDioramaArt } from './hallDioramaArt';
import { palierEnemyVisual } from '../side-battle/palierCombatArt';
import type { PalierDioramaArt } from './palierDioramaArt';
import type { DioramaRoomVisualProfile } from './roomVisualProfile';
import { horizonFrame } from './palaceHorizon';
import { orbitGesture } from './hallDioramaInput';
import {
  createHallDioramaCamera, EXPLORATION_ROOM_FOOTPRINT, HALL_DIORAMA, hallOrbitPresets, placeHallDioramaCamera, projectHallDioramaPoint, type HallDioramaCameraOrbit,
} from './hallDioramaLayout';

type AtlasFrame = keyof typeof atlasInfo.frames;
type CameraPreset = keyof typeof hallOrbitPresets;
type PixelCard = ReturnType<ReturnType<typeof createCharacterSpriteArt>['make']>;
type AnimatedCard = NonNullable<ReturnType<ReturnType<typeof createHallPixelActors>['make']>>;
type Projection = NonNullable<ReturnType<typeof projectHallDioramaPoint>>;
export type DioramaProjection = {
  spatialInterests?: Partial<Record<HallBroochPlace, Projection>>;
  spatialMerchant?: Projection;
  spatialEncounter?: { id: string; screen: Projection }; spatialRest?: { id: string; screen: Projection }; spatialGate?: Record<string, Projection>; spatialTray?: { id: string; screen: Projection }; spatialCaches?: Record<string, Projection>; spatialEcho?: Record<string, Projection> };
export type HallSpatialPreview = Readonly<{
  painted?: boolean;
  frame(dt: number, motion: boolean): readonly HallSpatialPose[];
  onGround(point: HallSpatialPoint, sprint?: boolean): void;
  destination(): HallSpatialPoint | undefined;
  interests?: Readonly<Record<HallBroochPlace, HallSpatialPoint>>;
}>;
export interface DioramaState {
  ambience?: import("./palace/palaceLife").PalaceView | null;
  spatialEncounter?: { id: string; enemyKey: string; approach: HallSpatialPoint };
  spatialMerchant?: { id: string; approach: HallSpatialPoint };
  spatialRest?: { id: string; approach: HallSpatialPoint; used: boolean };
  spatialGate?: readonly { id: string; approach: HallSpatialPoint }[];
  spatialTray?: { id: string; approach: HallSpatialPoint; cue: HallServantCue };
  spatialCaches?: readonly { id: string; point: HallSpatialPoint }[];
  spatialLandmarks?: readonly HallSpatialPoint[];
  spatialEcho?: readonly { id: string; point: HallSpatialPoint }[];
  party: readonly RunPartyMemberDto[];
  partyPresentation?: "leader" | "group";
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
  host: HTMLElement, surface: HTMLElement, roomId: string,
  onProjection: (projection: DioramaProjection) => void, onContextLoss: () => void, nocturne = false,
  palierArt: PalierDioramaArt | undefined, onPresented: () => void,
  profile: DioramaRoomVisualProfile, spatialPreview: HallSpatialPreview,
) {
  const renderer = new WebGLRenderer({ alpha: true, antialias: true, powerPreference: 'high-performance' });
  renderer.setClearColor(0x100b1b, 0);
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.5));
  const resolution = dioramaResolution(window.devicePixelRatio);
  host.append(renderer.domElement);
  const scene = new Scene();
  const widePreset = profile.wideOrbit;
  const orbitKey = `${nocturne ? 'nocturne' : 'classic'}:${roomId}`;
  const landing = profile.art === 'palier';
  const painting = spatialPreview.painted ? paintedCamera(landing) : undefined;
  const perspective = createHallDioramaCamera(1, widePreset);
  const camera = painting?.camera ?? perspective;
  const gameplay = new Group();

  let artReady = !!palierArt, atlasReady = false, presented = false;
  const scale = explorationScale(landing);
  const plate = painting && paintedScene(landing, () => { artReady = true; redraw(); }, queueArtFailure, redraw);
  const paintedCameraOriginZ = painting ? paintedLayout(landing).center + 80 * Math.cos(painting.pitch) : 0;
  const hallArt = plate || palierArt ? undefined
    : createHallDioramaArt(() => { artReady = true; redraw(); }, EXPLORATION_ROOM_FOOTPRINT, queueArtFailure, scale);
  const scenery = palierArt ?? hallArt;
  const fromArt = ({x,z}: HallSpatialPoint) => ({x:x*scale, z:z*scale});
  if (scenery) {
    scenery.group.scale.setScalar(scale);
    scene.add(scenery.group);
  }
  if (plate) scene.add(...plate.meshes);
  scene.add(gameplay);
  const loader = new TextureLoader();
  const settleAtlas = () => { atlasReady = true; redraw(); };
  const texture = loader.load(atlasUrl, settleAtlas, undefined, queueArtFailure);
  const localTextures = new Map<string, Texture>();
  const interestSpots = palierArt ? undefined : spatialPreview.interests;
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
  const restAnchor = fromArt(profile.rest);
  const merchantAnchor = fromArt(profile.merchant);
  const doorTarget: [number, number] = [0, 0];
  const occlusionTargets: Array<{ x: number; y: number; z: number }> = [];
  texture.colorSpace = SRGBColorSpace;
  texture.magFilter = texture.minFilter = NearestFilter;
  texture.generateMipmaps = false;
  const atlasUniforms = { size: { value: new Vector2(...atlasInfo.size as [number, number]) } };
  const sprites = createCharacterSpriteArt(redraw);
  const pixels = createHallPixelActors(redraw, queueArtFailure);

  const goal: HallDioramaCameraOrbit = { ...(orbitByRoom.get(orbitKey) ?? (nocturne
    ? {...widePreset, mode: 'follow', pitch:.59, zoom: palierArt ? 1.08 : 1.22}
    : widePreset)) };
  if (painting) Object.assign(goal, { ...widePreset, mode: 'wide', yaw: 0 });
  const orbit: HallDioramaCameraOrbit = { ...goal };
  let manualCamera = false;
  let followBlend = orbit.mode === 'follow' ? 1 : 0;
  const figurePerspective = (z:number) => painting ? paintedActorScale(z/scale,paintedActorRanges.palace,followBlend) : 1;
  const life = createPalaceLayer(scene, landing, HALL_DIORAMA.floorY, redraw, scale, !!painting);
  const start = fromArt(profile.entry);
  const focus = { x: start.x, z: start.z };
  const player = { x: start.x, z: start.z, heading: Math.PI };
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
        uniforms: { npc:{value:id.startsWith('npc:') || (painting && id === 'spatial-destination') ? 1 : 0}, fire: { value: warm ? 1 : 0 }, strength: { value: 1 } },
        vertexShader: `varying vec2 coord; void main(){coord=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}`,
        fragmentShader: `uniform float npc; uniform float fire; uniform float strength; varying vec2 coord;
          void main(){float a=1.-smoothstep(.0,.50,length(coord-.5));
          float r=length(coord-.5);
          float rim=1.-smoothstep(.0,.034,abs(r-.305));
          float gold=.55*(1.-smoothstep(.18,.5,r))+.33*rim;
          gl_FragColor=vec4(1.,mix(mix(.69,.43,fire),.84,npc),.29,mix(a*a*.44,gold,npc)*strength);}`,
      }));
      halo.rotation.x = -Math.PI / 2;
      gameplay.add(halo);
      halos.set(id, halo);
    }
    halo.position.set(point.x, .038, point.z);
    halo.scale.set(scale * (painting && id.startsWith("npc:") ? 1.45 : 1),scale,1);
    halo.visible = true;
  }
  const objects = new Map<string, ReturnType<typeof makeTile>>();
  type IllustratedCard = { card: Mesh<PlaneGeometry, MeshBasicMaterial>; height: number; idle: string; dispose: () => void };
  type Actor = { sprite?: NonNullable<PixelCard> | AnimatedCard; illustrated?: IllustratedCard; shadow: Mesh;
    figure: string; heading: number; last?: SpriteView; baseSpriteScale: number; baseShadowScale: number };
  const actors = new Map<string, Actor>();
  const shadowGeometry = new PlaneGeometry(1, .52);
  const shadowMaterial = new ShaderMaterial({
    transparent: true, depthWrite: false,
    vertexShader: `varying vec2 coord; void main(){coord=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}`,
    fragmentShader: `varying vec2 coord; void main(){float a=1.-smoothstep(.16,.5,length(coord-.5));
      gl_FragColor=vec4(.04,.023,.065,.66*a);}`,
  });
  function makeTile(kind: AtlasFrame, size: number) {
    const shape = new PlaneGeometry(1, 1);
    shape.translate(0, .4375, 0);
    const rect = { value: new Vector2() };
    const mat = new MeshBasicMaterial({ map: texture, side: DoubleSide, alphaTest: .14, toneMapped: false });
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
    gameplay.add(mesh);
    let shown = kind;
    function setFrame(key: AtlasFrame) {
      shown = key;
      const [x, y] = atlasInfo.frames[key].rect;
      rect.value.set(x!, atlasInfo.size[1]! - y! - 128);
    }
    setFrame(kind);
    return { mesh, setFrame, get frame() { return shown; }, dispose() { mesh.removeFromParent(); shape.dispose(); mat.dispose(); } };
  }

  function objectAt(id: string, kind: AtlasFrame, point: { x: number; z: number }, size = 1.35) {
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
    const size = (spriteSide[figure] ?? 1.16) * (painting ? (landing ? scale : 1.5) * 1.12 : profile.spriteScale);
    if (!a) {
      const mapHeight = palierArt ? palierEnemyVisual(figure)?.mapHeight : undefined;
      const pixel = pixels.make(figure, mapHeight ?? size * (palierArt ? 1.08 : 1.35), !!painting);
      const illustrated = pixel ? undefined : illustratedActor(figure);
      const sprite = illustrated ? undefined : pixel ?? sprites.make(figure, size * spriteBody / 64, 'S');
      if (!illustrated && !sprite) return false;
      const shadow = new Mesh(shadowGeometry, shadowMaterial);
      shadow.rotation.x = -Math.PI / 2;
      shadow.scale.setScalar(size);
      gameplay.add(shadow);
      if (sprite) gameplay.add(sprite.card);
      if (illustrated) gameplay.add(illustrated.card);
      a = { sprite, illustrated, shadow, figure, heading, baseSpriteScale: sprite?.card.scale.x ?? 1, baseShadowScale: size };
      actors.set(id, a);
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

  function updateObjects(next: DioramaState) {
    for (const halo of halos.values()) halo.visible = false;
    for (const o of objects.values()) o.mesh.visible = false;
    for (const a of actors.values()) { if (a.sprite) a.sprite.card.visible = false; if (a.illustrated) a.illustrated.card.visible = false; a.shadow.visible = false; }
    if (!landing && next.spatialEncounter) {
      const offer = next.spatialEncounter;
      glowAt('npc:watcher', spatialEncounterArtPoint(offer.approach), false, 1.12);
      actorAt(`spatial-threat:${offer.id}`, battleFigureFor(offer.enemyKey, 'enemy'), spatialEncounterArtPoint(offer.approach), Math.PI / 3);
    }
    if (!landing && next.spatialRest) {
      const camp = next.spatialRest, art = spatialRestArtPoint(camp.approach);
      objectAt(`spatial-rest:${camp.id}`, camp.used ? 'braises' : 'feu-gauche', art);
      if (!camp.used) glowAt(`fire:spatial:${camp.id}`, art, true);
    }
    if (!landing) {
      for (const cache of next.spatialCaches ?? []) {
        const id = `spatial-cache:${cache.id}`;
        objectAt(id, 'eclats-palais', cache.point, 1.65);
        glowAt(id, cache.point, false, .62);
      }
    }
    if (!landing && next.spatialMerchant) {
      const art = spatialMerchantArtPoint(next.spatialMerchant.approach);
      objectAt('spatial-merchant-cart', 'carriole-face', { x: art.x - .52, z: art.z }, 1.22);
      glowAt('npc:merchant', {x:art.x+.55,z:art.z+.16}, false, 1);
      actorAt('spatial-marchande', 'marchand', { x: art.x + .55, z: art.z + .16 }, .3);
    }
    if (!landing && next.spatialTray && !['offstage','vanish'].includes(next.spatialTray.cue))
      glowAt('npc:servant', spatialTrayArtPoint(next.spatialTray.approach), false, 1);
    if (next.merchant) {
      objectAt('cart', 'carriole-face', { x: merchantAnchor.x - .49, z: merchantAnchor.z }, 1.22);
      actorAt('marchand', 'marchand', { x: merchantAnchor.x + .60, z: merchantAnchor.z + .23 }, .3);
    }
  }

  function projection() {
    const spatialInterests: Partial<Record<HallBroochPlace, Projection>> | undefined = interestSpots ? {} : undefined;
    if (interestArt && spatialInterests) {
      for (const id of ['servant', 'console'] as const) {
        const p = projectHallDioramaPoint(camera, interestArt[id], id === 'servant' ? 1.72 : 1.05);
        if (p && p.x >= 4 && p.x <= 96 && p.y >= 5 && p.y <= 96) spatialInterests[id] = p;
      }
    }
    const threat = !landing ? state?.spatialEncounter : undefined;
    const screen = threat && projectHallDioramaPoint(camera, spatialEncounterArtPoint(threat.approach), 1.45);
    const spatialEncounter = threat && screen && screen.x >= 4 && screen.x <= 96 && screen.y >= 5 && screen.y <= 96
      ? { id: threat.id, screen } : undefined;
    const comptoir = !landing ? state?.spatialMerchant : undefined;
    const comptoirScreen = comptoir && projectHallDioramaPoint(camera, spatialMerchantArtPoint(comptoir.approach), 1.28);
    const spatialMerchant = comptoirScreen && comptoirScreen.x >= 4 && comptoirScreen.x <= 96
      && comptoirScreen.y >= 5 && comptoirScreen.y <= 96 ? comptoirScreen : undefined;
    const camp = !landing ? state?.spatialRest : undefined;
    const campScreen = camp && projectHallDioramaPoint(camera, spatialRestArtPoint(camp.approach), .58);
    const spatialRest = camp && campScreen && campScreen.x >= 4 && campScreen.x <= 96 && campScreen.y >= 5 && campScreen.y <= 96
      ? { id: camp.id, screen: campScreen } : undefined;
    const gate = !landing ? state?.spatialGate : undefined;
    const spatialGate: Record<string, Projection> = {};
    for (const site of gate ?? []) {
      const pin = projectHallDioramaPoint(camera, site.approach, site.id === 'threshold' ? 1.18 : .75);
      if (pin && pin.x >= 4 && pin.x <= 96 && pin.y >= 5 && pin.y <= 96) spatialGate[site.id] = pin;
    }
    const tray = !landing ? state?.spatialTray : undefined;
    const trayScreen = tray && projectHallDioramaPoint(camera, spatialTrayArtPoint(tray.approach), 1.72);
    const spatialTray = tray && trayScreen && trayScreen.x >= 4 && trayScreen.x <= 96 && trayScreen.y >= 5 && trayScreen.y <= 96
      ? { id: tray.id, screen: trayScreen } : undefined;
    const spatialCaches: Record<string, Projection> = {};
    if (!landing) {
      for (const cache of state?.spatialCaches ?? []) {
        const pin = projectHallDioramaPoint(camera, cache.point, .28);
        if (pin && pin.x >= 4 && pin.x <= 96 && pin.y >= 5 && pin.y <= 96) spatialCaches[cache.id] = pin;
      }
    }
    const spatialEcho: Record<string, Projection> = {};
    for (const site of state?.spatialEcho ?? []) {
      const pin = projectHallDioramaPoint(camera, {x:site.point.x,z:site.point.z-.48}, 1.85);
      if (pin && pin.x >= 4 && pin.x <= 96 && pin.y >= 5 && pin.y <= 96) spatialEcho[site.id] = pin;
    }
    onProjection({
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
    // The party follows server time even when software rendering misses frames.
    // Only decorative animation and camera smoothing use a capped timestep.
    const elapsed = prev ? Math.max(0, (now - prev) / 1000) : .016;
    const dt = Math.min(.09, elapsed);
    prev = now;
    if (state.motion) time += dt;
    const spatialPoses = spatialPreview.frame(elapsed, state.motion);
    if (spatialPoses?.[0]) {
      Object.assign(player, spatialPoses[0]);
    }
    const blend = state.motion ? 1 - Math.exp(-7 * dt) : 1;
    orbit.yaw += Math.atan2(Math.sin(goal.yaw - orbit.yaw), Math.cos(goal.yaw - orbit.yaw)) * blend;
    orbit.pitch = MathUtils.lerp(orbit.pitch, goal.pitch, blend);
    orbit.zoom = MathUtils.lerp(orbit.zoom, goal.zoom, blend);
    const followTarget = goal.mode === 'follow' ? 1 : 0;
    followBlend = MathUtils.lerp(followBlend, followTarget, blend);
    if (Math.abs(followBlend-followTarget)<.0001) followBlend = followTarget;
    for (const axis of ['x','z'] as const) {
      const delta = player[axis]-focus[axis];
      focus[axis] += (delta - MathUtils.clamp(delta,-.42,.42))*blend;
    }
    if (painting) {
      if (!presented || !state.motion) Object.assign(focus, {x:player.x,z:player.z});
      plate?.doors?.update(player,elapsed,state.motion);
      painting.place(width,height,focus,followBlend);
      plate?.depthLayers?.update({
        x: camera.position.x,
        z: camera.position.z - paintedCameraOriginZ,
      }, followBlend, state.motion);
    } else placeHallDioramaCamera(perspective, orbit, focus, followBlend, panoramic, scale);
    life.draw(camera, dt, player, state.motion, figurePerspective);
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
      palierArt.update(perspective, state.motion ? dt : 0, time, state.lit, doorTarget, occlusionTargets);
    } else if (hallArt) {
      hallArt.update(perspective, state.motion ? dt : 0, time, state.lit);
    }
    const showGroup = state.partyPresentation === 'group' || state.spatialTray?.cue === 'dialogue';
    if (!showGroup && state.party.length) {
      // The exploration avatar is the Porteur regardless of party order or combat K.O.
      if (!actorAt('party:0', 'porteur', player, player.heading))
        objectAt('party-fallback:0', 'selection', player, .55);
    }
    for (const [i, p] of (showGroup ? state.party.slice(0, offsets.length) : []).entries()) {
      if (p.isDefeated) continue;
      const [x, z] = offsets[i]!;
      const figure = battleFigureFor(p.definitionKey, 'ally');
      const partyX = player.x + x * profile.partySpread * (palierArt ? 1.28 : 1.65);
      const edge = EXPLORATION_ROOM_FOOTPRINT.width * scale / 2 - .32;
      const pose = spatialPoses?.[i];
      const position = pose ?? { x: MathUtils.clamp(partyX, -edge, edge), z: Math.min(profile.partyMaxZ * scale, player.z + z) };
      if (!actorAt(`party:${i}`, figure, position, pose?.heading ?? player.heading))
        objectAt(`party-fallback:${i}`, 'selection', player, .55);
    }
    for (const [id, a] of actors) {
      if (!a.shadow.visible) continue;
      const depth = figurePerspective(a.shadow.position.z);
      const magnification = painting && !landing && id.startsWith('party:')
        ? hallPaintedPartyMagnification(followBlend) : 1;
      const visualScale = depth * magnification;
      if (painting) a.shadow.scale.setScalar(a.baseShadowScale * visualScale);
      if (a.illustrated) {
        const { card, height: h, idle } = a.illustrated;
        const map = card.material.map?.image as HTMLImageElement | undefined;
        if (!map) continue;
        card.visible = true;
        const { x, z } = a.shadow.position;
        const breath = idle === 'breath';
        const scaleY = depth * (breath ? 1 + .014 * Math.sin(time * 2.8) : 1);
        card.scale.set(depth * h * map.width / map.height, scaleY, 1);
        const bob = breath ? 0 : .065 + .056 * Math.sin(time * (idle === 'flutter' ? 3.8 : 2.1));
        const sway = breath ? .012 : .05;
        card.position.set(x + sway * Math.sin(time * 2), HALL_DIORAMA.floorY + h * scaleY / 2 + bob, z);
        card.rotation.y = painting ? 0 : Math.atan2(camera.position.x - x, camera.position.z - z);
        continue;
      }
      if (!a.sprite) continue;
      const card = a.sprite.card;
      if (painting) card.scale.setScalar(a.baseSpriteScale * visualScale);
      card.visible = a.sprite.ready();
      if (painting) card.rotation.x = -painting.pitch;
      card.rotation.y = painting ? 0 : Math.atan2(camera.position.x - card.position.x, camera.position.z - card.position.z);
      if ('animate' in a.sprite) {
        const party = id.startsWith('party:');
        const phase = party ? Number(id.slice(6)) * .37 : a.shadow.position.x * .21 + 5;
        const isWalking = spatialPoses[Number(id.slice(6))]?.walking === true;
        a.sprite.animate(a.heading - card.rotation.y, time + phase, party && isWalking, state.motion, party && state.ambience?.version === 2);
        continue;
      }
      const view = hallDioramaSpriteFace(a.heading - card.rotation.y, a.last);
      if (view !== a.last) { a.sprite.face(view); a.last = view; }
    }
    for (const [id, o] of objects) {
      if (!o.mesh.visible) continue;
      o.mesh.rotation.y = painting ? 0 : Math.atan2(camera.position.x - o.mesh.position.x, camera.position.z - o.mesh.position.z);
      if (id.startsWith('spatial-rest:') || id.startsWith('rest:') || id === 'exit-rest') {
        if (o.frame === 'braises') continue;
        const key = atlasInfo.fire.sequence[Math.floor(time * 7) % atlasInfo.fire.sequence.length] as AtlasFrame;
        if (key !== o.frame) o.setFrame(key);
      } else if (id === 'cart') {
        const d = Math.abs(Math.atan2(Math.sin(o.mesh.rotation.y), Math.cos(o.mesh.rotation.y)));
        o.setFrame(d < .38 ? 'carriole-face' : d < 1.12 ? 'carriole-oblique' : d < 2.1 ? 'carriole-profil' : 'carriole-dos');
      }
    }
    if (interestSpots && consoleArt) {
      const { x, z } = consoleArt.position;
      consoleArt.visible = !!consoleArt.material.map?.image;
      consoleArt.rotation.y = painting ? 0 : Math.atan2(camera.position.x - x, camera.position.z - z);
      glowAt('spatial-interest:servant', interestSpots.servant, false, .62);
      glowAt('spatial-interest:console', interestSpots.console, false, .54);
    }
    {
      const pin = spatialPreview.destination();
      if (pin) glowAt('spatial-destination', pin, false, painting ? .9 : .6);
      else {
        const previousPin = halos.get('spatial-destination');
        if (previousPin) previousPin.visible = false;
      }
    }
    for (const [id, halo] of halos) {
      if (id.startsWith('npc:')) halo.material.uniforms.strength!.value = .93 + .07*Math.sin(time*2.7);
      if (id.startsWith('fire:')) halo.material.uniforms.strength!.value = .93 + .07 * Math.sin(time * 8);
    }
    const cameraMoved = camera.matrixWorld.elements.some((value, i) => Math.abs(value - projectedCamera[i]!) > .0001);
    if (cameraMoved || resizeDirty || stateDirty || (painting && Math.abs(followBlend - (goal.mode === "follow" ? 1 : 0)) > .0001)) {
      projection();
      camera.matrixWorld.toArray(projectedCamera);
      resizeDirty = stateDirty = false;
    }
    servant?.draw(painting ? { x: 0, z: 10000 } : camera.position, time, state.motion, figurePerspective);
    renderer.render(scene, camera);
    if (!presented && artReady && atlasReady && [...actors.values()].every(a =>
      !a.shadow.visible || !a.sprite || !('animate' in a.sprite) || a.sprite.ready())) {
      presented = true;
      onPresented?.();
    }
  }

  function tick(now: number) {
    frame = 0;
    try { draw(now); } catch { retireRenderer(); return; }
    if (active && (state?.motion || state?.spatialTray?.cue === 'arrival' || state?.spatialTray?.cue === 'vanish')
      && !document.hidden) frame = requestAnimationFrame(tick);
  }
  function redraw() {
    if (active && !frame && !document.hidden) frame = requestAnimationFrame(tick);
  }
  function resize() {
    width = host.clientWidth; height = host.clientHeight;
    if (!width || !height) return;
    panoramic = nocturne && getComputedStyle(surface).getPropertyValue('--full-map').trim() === '1';
    perspective.aspect = width / height; perspective.updateProjectionMatrix();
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
  const detachInput = painting ? () => {} : orbitGesture(surface, (dx, dy) => {
    manualCamera = true;
    goal.yaw -= dx * .009;
    goal.pitch = MathUtils.clamp(goal.pitch + dy * .006, .10, 1.21);
    remember();
  }, zoomBy);
  const groundRay = new Raycaster();
  const floorPlane = new Plane(new Vector3(0, 1, 0), -HALL_DIORAMA.floorY);
  const pointer = new Vector2(), groundPoint = new Vector3();
  let held: ReturnType<typeof setInterval> | undefined;
  let down: PointerEvent | undefined;
  let lastHold = -Infinity;
  function releaseFloor() {
    clearInterval(held);
    down = undefined;
  }
  function holdFloor(event: PointerEvent) {
    releaseFloor();
    lastHold = -Infinity;
    if (!event.isPrimary || event.button !== 0 || event.target !== renderer.domElement) return;
    down = event;
    held = setInterval(()=>{
      if (!down || document.hidden || !active || document.querySelector('dialog[open]')) return releaseFloor();
      lastHold = performance.now();
      groundClick(event);
    },350);
  }
  function cancelDrag(event: PointerEvent) {
    if (down && Math.hypot(event.clientX-down.clientX,event.clientY-down.clientY)>=6) releaseFloor();
  }
  surface.addEventListener('pointerdown',holdFloor);
  window.addEventListener('pointermove',cancelDrag);
  window.addEventListener('pointerup',releaseFloor);
  window.addEventListener('pointercancel',releaseFloor);
  window.addEventListener('blur',releaseFloor);
  function groundClick(event: MouseEvent) {
    if (event.type==='click' && performance.now()-lastHold < 400) return;
    // orbitGesture cancels the trailing click after dragging or pinching.
    if (!presented || event.defaultPrevented || event.button !== 0
      || event.target !== renderer.domElement) return;
    const rect = renderer.domElement.getBoundingClientRect();
    if (!rect.width || !rect.height) return;
    pointer.set((event.clientX - rect.left) / rect.width * 2 - 1, 1 - (event.clientY - rect.top) / rect.height * 2);
    groundRay.setFromCamera(pointer, camera);
    if (groundRay.ray.intersectPlane(floorPlane, groundPoint)) {
      const point = { x: groundPoint.x, z: groundPoint.z };
      if (event.detail > 1 || event.shiftKey) spatialPreview.onGround(point, true);
      else spatialPreview.onGround(point);
    }
  }
  surface.addEventListener('click', groundClick);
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
    async openThreshold() {
      if (!plate?.doors) return;
      plate.doors.setThreshold(true);
      redraw();
      await new Promise(resolve => setTimeout(resolve, 950));
    },
    closeThreshold() { plate?.doors?.setThreshold(false); redraw(); },
    zoomBy,
    redraw,
    yaw: () => orbit.yaw,
    follow() { if (!manualCamera) { goal.mode = 'follow'; remember(); } },
    turn(direction: number) { manualCamera = true; goal.yaw += direction * Math.PI / 8; remember(); },
    preset(name: CameraPreset) { manualCamera = false; Object.assign(goal, name === 'wide' ? widePreset :
        {...hallOrbitPresets.follow, pitch:.59,zoom:palierArt ? 1.08 : 1.22}); remember(); },
    update(next: DioramaState) {

      life.update(next.ambience, [merchantAnchor, restAnchor, ...spatialPalaceReservations(next)], next.spatialEcho);
      state = next;
      if (interestArt) {
        servant ??= createHallServantWorld(gameplay, HALL_DIORAMA.floorY, redraw);
        servant.set(interestArt.servant, 'still', time);
      } else if (next.spatialTray && !palierArt) {
        servant ??= createHallServantWorld(gameplay, HALL_DIORAMA.floorY, redraw);
        const point = spatialTrayArtPoint(next.spatialTray.approach);
        if (!trayActorPoint || point.x !== trayActorPoint.x || point.z !== trayActorPoint.z) trayActorPoint = point;
        servant.set(trayActorPoint, next.spatialTray.cue, time);
      } else {
        servant?.set(undefined, 'offstage', time);
      }
      if (palierArt) {
        occlusionTargets.length = 1;
        if (next.spatialMerchant) {
          const art = spatialMerchantArtPoint(next.spatialMerchant.approach);
          occlusionTargets.push({ x: art.x, y: .55, z: art.z });
        }
        if (next.merchant) occlusionTargets.push({ x: merchantAnchor.x, y: .55, z: merchantAnchor.z });
      }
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
      releaseFloor();
      surface.removeEventListener('pointerdown',holdFloor);
      window.removeEventListener('pointermove',cancelDrag);
      window.removeEventListener('pointerup',releaseFloor);
      window.removeEventListener('pointercancel',releaseFloor);
      window.removeEventListener('blur',releaseFloor);
      surface.removeEventListener('click', groundClick);
      observer.disconnect();
      document.removeEventListener('visibilitychange', redraw);
      renderer.domElement.removeEventListener('webglcontextlost', lose);
      life.dispose();

      servant?.dispose();
      consoleArt?.geometry.dispose();
      consoleArt?.material.dispose();
      plate?.dispose(); scenery?.dispose(); pixels.dispose(); sprites.dispose(); texture.dispose();
      for (const a of actors.values()) a.illustrated?.dispose();
      localTextures.forEach(value => value.dispose());
      shadowGeometry.dispose(); shadowMaterial.dispose(); haloGeometry.dispose();
      for (const halo of halos.values()) halo.material.dispose();
      for (const c of objects.values()) c.dispose();
      renderer.dispose();
      renderer.forceContextLoss();
      renderer.domElement.remove();
    },
  };
}
