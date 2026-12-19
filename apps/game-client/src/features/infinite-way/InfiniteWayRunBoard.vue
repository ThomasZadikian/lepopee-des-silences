<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, useId, watch } from 'vue';
import type { HallEncounterPreview, NodeDto, RoomDto, RunPartyMemberDto } from '../runs/types/runTypes';
import eliseGuest from '../../assets/hall-pixel/elise-guest.webp';
import { battleFigureFor } from '../side-battle/battleArtRegistry';
import CharacterSpriteFrame from '../side-battle/CharacterSpriteFrame.vue';
import { characterAtlas, spriteBody, spriteFoot } from '../side-battle/characterSprites';
import { HALL_SERVANT_PROFILE, hallServantCue, type HallServantReportStage } from './hallServant';
import servantAtlas from './servant/servante-poses.webp';
import butlerAtlas from '../../assets/hall-pixel/majordome.webp';
import { projectHallPorteur } from './hallPorteur';
import { asSvgPath, profileDesigns } from '../side-battle/figureProfiles';
import ItemRarityLabel from '../../shared/components/ItemRarityLabel.vue';
import { itemRarityMeta } from '../../shared/theme/typeColors';
import type { createHallBoard } from './hallBoard';
import type { createHallDioramaBoard, DioramaExitMarker, DioramaProjection } from './hallDioramaBoard';
import { createHallDioramaCamera, projectHallDioramaPoint } from './hallDioramaLayout';
import { palierRouteHints } from './palierDioramaLayout';
import { roomVisualProfile } from './roomVisualProfile';
import { palierEnemyVisual } from '../side-battle/palierCombatArt';
import palierFallback from '../../assets/palier/fallback/ensemble.png';
import palierFallbackTome from '../../assets/palier/fallback/tome.png';
import { HALL_DECOR_ASPECT, HALL_MAIN_DOOR_LANE, mainHallExit, projectHallArchitectureDoor, projectHallDoorX } from './hallDecor';
import { exitRouteSurvey } from './exitRouteSurvey';
import { HALL_ORBIT_DRAG_THRESHOLD } from './hallDioramaInput';
import { hallMoteSeeds } from './hallMotes';
import { HALL_MOTION_STORAGE_KEY } from './motionPreference';
import { projectHallFloor } from './hallFloorLayout';
import { placeHallTreasures } from './hallTreasures';
import EntranceMerchantCart from './EntranceMerchantCart.vue';
import HallExitCamp from './HallExitCamp.vue';
import HallCampMarker from './HallCampMarker.vue';
import IslandScenerySvg from './IslandScenerySvg.vue';
import NocturnePartyRail from './NocturnePartyRail.vue';
import RoomClimateEffects from '../room-climate/RoomClimateEffects.vue';
import { HALL_ADVANCE_MS, HALL_DOOR_THRESHOLD_Y, HALL_VANISHING_POINT, hallCameraFor, hallRoutePath, projectHallStop } from './hallPerspective';

import hallView from '../../assets/horizons/hall.webp';
import unlitView from '../../assets/horizons/hall-eteint.webp';
import palierView from '../../assets/horizons/palier.webp';

const horizons = { hall: hallView, 'hall-eteint': unlitView, palier: palierView };
const props = withDefaults(defineProps<{ ambience?: import("./palace/palaceLife").PalaceView | null; room: RoomDto; previousView?: keyof typeof horizons; busy: boolean; vitality?: number; roomNumber?: number; showMenuControls?: boolean; entranceMerchantOpen?: boolean; encounterPreviews?: HallEncounterPreview[]; party?: RunPartyMemberDto[]; nocturne?: boolean; servantEventOpen?: boolean; servantReportStage?: HallServantReportStage }>(), { showMenuControls: true });
const emit = defineEmits<{ mapPresented: [roomId: string]; enter: [nodeId: string]; exit: [nodeId: string]; laws: []; compareLoot: [itemId: string]; motion: [enabled: boolean]; openMerchant: []; restAtExit: []; claimTreasure: [nodeId: string]; inspectHero: [memberId: string, event: MouseEvent] }>();
const merchantCart = ref<InstanceType<typeof EntranceMerchantCart>>();
const labels: Record<string, [string, string, string]> = {
  Entry: ['Entrée', '◇', 'hall-entree'], Exit: ['Porte', '◇', 'hall-sortie'],
  Combat: ['Combat', '✷', 'veilleur'],
  RoomBoss: ['Gardien', '✷', 'veilleur'], FinalBoss: ['Gardien final', '✷', 'veilleur'],
  Item: ['Objet', '✦', 'salon'], Rest: ['Repos', '♨', 'the'], Npc: ['Rencontre', '◈', 'majordome'],
  Merchant: ['Marchand', '¤', 'majordome'], Curse: ['Malédiction', '✧', 'tapis'], Memory: ['Mémoire', '▤', 'registre'],
};
type Plotted = { id: string; x: number; y: number; miniatureScale?: number; door?: boolean; asset: string; name: string; glyph: string; node?: NodeDto; encounter?: HallEncounterPreview };
const motion = ref(true);
const roomVisual = computed(() => roomVisualProfile(props.room.catalogRoomKey));
const isHall = computed(() => roomVisual.value.kind === 'hall');
const isIsland = computed(() => roomVisual.value.kind === 'island');
const isPalier = computed(() => roomVisual.value.kind === 'palier');
const usesPerspective = computed(() => roomVisual.value.perspective);
const previewId = computed(() => roomVisual.value.routePreviewId);
const dioramaProfile = computed(() => {
  const visual = roomVisual.value.exploration;
  return visual.mode === 'diorama' ? visual : undefined;
});
const hovered = ref<string | null>(null);
const focused = ref<string | null>(null);
const surveyedExit = ref<string | null>(null);
const exitNoticeId = useId();
const intent = ref<'pointer' | 'keyboard'>('pointer');
const advance = ref<{ id: string; roomId: string; committed: boolean } | null>(null);
let advanceTimer: ReturnType<typeof setTimeout> | undefined;
const hallHints: Record<string, string> = {
  Rest: 'Récupère jusqu’à 25 % des PV et du mana maximum des alliés debout. Aucun butin.',
  Npc: 'Une rencontre et un choix à faire.',
  Item: 'Un objet à découvrir.',
  Memory: 'Un fragment du Palais à découvrir.',
  Merchant: 'Des objets à échanger contre des éclats.',
  Combat: 'Une rencontre hostile dans le Hall.',
  RoomBoss: 'Une rencontre avec le gardien de la pièce.',
  Curse: 'Un risque à peser avant de poursuivre.',
  Exit: 'Quitter le Hall par cette porte.',
};
const canvas = ref<HTMLDivElement>();
const graph = ref<HTMLDivElement>();
const quiet = ref(false);
const viewToggle = ref<HTMLButtonElement>();
function restoreInterface(event: KeyboardEvent) {
  if (event.key !== 'Escape' || !quiet.value) return;
  event.preventDefault();
  event.stopPropagation();
  quiet.value = false;
  viewToggle.value?.focus({ preventScroll: true });
}
watch(quiet, hidden => {
  if (hidden) window.addEventListener('keydown', restoreInterface, true);
  else window.removeEventListener('keydown', restoreInterface, true);
});
const floating = computed(() => renderer.value === 'diorama');
const projection = ref<DioramaProjection>();
let diorama: ReturnType<typeof createHallDioramaBoard> | undefined;
const merchantVisible = computed(() => !!(props.room.canOpenEntranceMerchant || props.entranceMerchantOpen) && !advance.value && current.value === 'start');
function positionAt(point: { x: number; y: number } | undefined, fallback?: { x: number; y: number }) {
  const pos = point ?? fallback;
  return pos && { left: `${pos.x}%`, top: `${pos.y}%` };
}
const renderer = ref<'loading' | 'diorama' | 'three' | 'flat'>(dioramaProfile.value ? 'loading' : 'flat');
const canvasAspect = ref(dioramaProfile.value?.viewportAspect ?? HALL_DECOR_ASPECT);
let canvasResize: ResizeObserver | undefined;
const canonicalDoors = computed(() => roomVisual.value.navigationDoors(props.room.nodes));
let preference: MediaQueryList | undefined;
let manual = false;
let scene: ReturnType<typeof createHallBoard> | undefined;
let generation = 0;
// Cold returns load the map module, decode the actor/decor sheets and paint
// the first WebGL frame. A slow load is not itself a renderer failure.
const DIORAMA_LOAD_DEADLINE_MS = 25_000;
let loadingTimer: ReturnType<typeof setTimeout> | undefined;
let presentationFrame = 0;
function notifyPresented(token: number) {
  clearTimeout(loadingTimer);
  cancelAnimationFrame(presentationFrame);
  // Let Vue apply projected anchors and ResizeObserver settle the final viewport.
  void nextTick(() => {
    if (token !== generation) return;
    presentationFrame = requestAnimationFrame(() => {
      presentationFrame = requestAnimationFrame(() => {
        if (token === generation) emit('mapPresented', props.room.id);
      });
    });
  });
}
const flatMotes = hallMoteSeeds(23);
const start: Plotted = { id: 'start', x: 50, y: 90, asset: 'hall-entree', name: 'Entrée', glyph: '◇' };

function display(node: NodeDto) {
  const type = node.type === 'Elite' || node.type === 'Rare' ? 'Combat' : node.type;
  const [name, glyph, asset] = labels[type] ?? ['Événement', '◇', 'registre'];
  if (type === 'Exit') return [node.exitDestinationDisplayName ?? 'Poursuivre', glyph, asset];
  if (isIsland.value) {
    if (type === 'Npc') return [node.row === 0 ? 'La Gardienne du Phare' : name, glyph, 'island-keeper'];
    if (type === 'Merchant') return [name, glyph, 'island-stall'];
    if (type === 'Combat') return [name, glyph, 'training-dummy'];
    if (type === 'RoomBoss') return [name, glyph, 'training-warden'];
  }
  if (isHall.value && node.rewardProfile === HALL_SERVANT_PROFILE) return ['Le plateau fêlé', '◇', 'servant'];
  if (isHall.value && type === 'Merchant') return [name, glyph, 'marchand'];
  if (isHall.value && type === 'RoomBoss') return [name, glyph, 'viper'];
  if (isHall.value && type === 'Combat') return [name, glyph, 'combat-marker'];
  if (type === 'Npc' && node.row === 0 && isHall.value)
    return ['Majordome', glyph, asset];
  return [name, glyph, asset];
}

const encountersByNode = computed(() => new Map(props.encounterPreviews?.map(item => [item.nodeId, item])));
const miniatureFor = (key: string) => profileDesigns[battleFigureFor(key, 'enemy')];

const hallFloor = computed(() => dioramaProfile.value?.flatFloor(props.room.nodes) ?? []);
// Flat illustration fits a fixed authored camera, including its letterboxing.
const flatCamera = computed(() => {
  const profile = dioramaProfile.value;
  return profile?.flatCameraAspect ? {
    aspect: profile.flatCameraAspect, camera: createHallDioramaCamera(profile.flatCameraAspect, profile.wideOrbit),
  } : undefined;
});
function projectFloor(point: { x: number; z: number }, height?: number) {
  const flat = flatCamera.value;
  if (!flat) return projectHallFloor(point, canvasAspect.value, height);
  const position = projectHallDioramaPoint(flat.camera, point, height);
  if (!position) return { x: 50, y: 80 };
  const horizontal = Math.min(1, flat.aspect / canvasAspect.value);
  const vertical = Math.min(1, canvasAspect.value / flat.aspect);
  return { x: 50 + (position.x - 50) * horizontal, y: 50 + (position.y - 50) * vertical };
}
const floorById = computed(() => new Map(hallFloor.value.map(point => [point.id, point])));
const treasureSvgId = useId();
const worldTreasures = computed(() => placeHallTreasures(hallFloor.value, props.room.hallTreasures ?? []));
const lastRow = computed(() => Math.max(...props.room.nodes.map(node => node.row), 0));
const plotted = computed(() => {
  const maximum = lastRow.value;
  const rows = new Map<number, NodeDto[]>();
  for (const node of props.room.nodes) {
    if (!rows.has(node.row)) rows.set(node.row, []);
    rows.get(node.row)?.push(node);
  }
  const groundStart = floorById.value.get(start.id);
  return [groundStart ? { ...start, ...projectFloor(groundStart), ...projection.value?.nodes.start }
    : usesPerspective.value ? { ...start, y: 92, miniatureScale: 1.08 } : start, ...Array.from(rows.entries()).flatMap(([row, nodes]) =>
    nodes.sort((a, b) => a.lane - b.lane).map((node, slot): Plotted => {
      const [name, glyph, asset] = display(node);
      const encounter = ((isHall.value && asset === 'combat-marker') || isPalier.value) ? encountersByNode.value.get(node.id) : undefined;
      const floor = floorById.value.get(node.id);
      const position = floor && (isPalier.value || node.type !== 'Exit')
        ? { ...projectFloor(floor), miniatureScale: 1 - .5 * row / Math.max(1, maximum) }
        : usesPerspective.value ? projectHallStop(slot, nodes.length, row, maximum)
        : { x: (slot + .5) * 100 / nodes.length, y: 72 - row * 60 / Math.max(1, maximum) };
      const door = usesPerspective.value && node.type === 'Exit';
      const hallDoor = isHall.value && door ? canonicalDoors.value.find(anchor => anchor.id === node.id) : undefined;
      return { id: node.id, ...position, ...(door && (isPalier.value ? { door } : { x: hallDoor ? projectHallArchitectureDoor(hallDoor, canvasAspect.value, renderer.value === 'flat') : projectHallDoorX(position.x, canvasAspect.value), y: hallDoor?.y ?? HALL_DOOR_THRESHOLD_Y, door })), ...projection.value?.nodes[node.id],
        name: name ?? '', glyph: glyph ?? '◇', asset: encounter?.enemyKey ?? asset ?? 'registre', node, encounter };
    }))];
});
const treasures = computed(() => {
  const anchors = new Map(worldTreasures.value.map(site => [site.nodeId, site]));
  const nodes = new Map(plotted.value.map(point => [point.id, point]));
  return (props.room.hallTreasures ?? []).flatMap(site => {
    const node = nodes.get(site.nodeId);
    if (!node?.node || node.node.type === 'Exit') return [];
    const anchor = anchors.get(site.nodeId);
    const direction = node.node.row % 2 === 0 ? -1 : 1;
    const position = projection.value?.treasures[site.nodeId] ?? (anchor ? projectFloor(anchor) : {
      x: Math.max(4, Math.min(96, node.x + direction * 4)),
      y: Math.max(4, Math.min(96, node.y - 5)),
    });
    const svgId = `${treasureSvgId}-${site.nodeId}`;
    return [{ ...site, ...position,
      scale: Math.max(.58, 1 - .12 * node.node.row),
      afterCombat: ['Combat', 'Elite', 'Rare', 'RoomBoss', 'FinalBoss'].includes(node.node.type),
      artId: `${svgId}-art`, lightId: `${svgId}-light` }];
  });
});
const doors = computed(() => plotted.value.filter(point => point.door));
const exitMarkers = computed(() => {
  const profile = dioramaProfile.value;
  if (!profile) return [];
  const markers: (DioramaExitMarker & { node?: NodeDto; name: string; flat: { x: number; y: number } })[] =
    profile.doors(props.room.nodes).map(({ architecture, ...marker }) => ({
      ...marker,
      flat: architecture
        ? { x: projectHallArchitectureDoor(architecture, canvasAspect.value, renderer.value === 'flat'), y: architecture.y - 3.5 }
        : projectFloor(marker, marker.height),
    }));
  const projectedIds = new Set(markers.map(marker => marker.id));
  for (const door of doors.value) {
    if (projectedIds.has(door.id)) continue;
    const floor = floorById.value.get(door.id);
    if (floor) markers.push({ id: door.id, node: door.node, name: door.name, x: floor.x, z: floor.z, height: .50, flat: door });
  }
  return markers;
});
const visibleExits = computed(() => exitMarkers.value.flatMap(marker => {
  const screen = floating.value ? projection.value?.exits[marker.id] : marker.flat;
  return screen ? [{ ...marker, ...screen }] : [];
}));
const hallMainDoor = computed(() => {
  const exit = mainHallExit(props.room.nodes);
  return exit ? doors.value.find(door => door.id === exit.id) : undefined;
});
const hallExitGuard = computed(() => isHall.value && props.room.hallExitGuard === 'Waiting' ? hallMainDoor.value : undefined);
const hallExitGuardFigure = computed(() => hallExitGuard.value ? miniatureFor('canon.enemy.himlit') : undefined);
const flatHallDoors = computed(() => canonicalDoors.value.map(anchor => ({
  ...anchor, x: projectHallArchitectureDoor(anchor, canvasAspect.value),
  active: props.room.availableNodes.some(node => node.id === anchor.id),
})));
const flatLanding = `M 45 ${HALL_DOOR_THRESHOLD_Y} H 55 L 58 51 H 42 Z M 44 44 H 56
    M 43.2 47 H 56.8 M 42.3 50 H 57.7`;
const reachable = computed(() => new Set(props.room.availableNodes.map(node => node.id)));
const passed = computed(() => new Set(['start', ...props.room.nodes.filter(node =>
  node.state === 'Resolved' || node.state === 'Selected').map(node => node.id)]));
const current = computed(() => props.room.nodes.filter(node => passed.value.has(node.id))
  .reduce<NodeDto | undefined>((a, n) => !a || n.row > a.row ? n : a, undefined)?.id ?? 'start');
const servantMarker = computed(() => {
  if (!isHall.value) return undefined;
  const node = props.room.nodes.find(candidate => candidate.rewardProfile === HALL_SERVANT_PROFILE);
  if (!node) return undefined;
  const cue = props.servantEventOpen && current.value === node.id ? props.servantReportStage ?? 'dialogue'
    : hallServantCue(node, current.value, reachable.value.has(node.id), props.busy || !!advance.value, motion.value);
  return cue === 'offstage' ? undefined : { id: node.id, cue };
});
const exitSurvey = computed(() => surveyedExit.value && !props.busy && !advance.value
  ? exitRouteSurvey(props.room.nodes, reachable.value, current.value, surveyedExit.value) : undefined);
function previewExit(id: string) {
  if (props.busy || advance.value || props.entranceMerchantOpen) return;
  hovered.value = focused.value = null;
  surveyedExit.value = id === surveyedExit.value ? null : id;
}
let exitSurveyPress: { pointerId: number; x: number; y: number; ignoreClick: boolean } | undefined;
function isMapControl(target: EventTarget | null) {
  return target instanceof Element && !!target.closest('button, a[href], input, select, textarea, [role="button"], .exit-map-note');
}
function beginExitSurveyPress(event: PointerEvent) {
  if (!surveyedExit.value || event.button !== 0) return;
  if (event.isPrimary === false) {
    if (exitSurveyPress) exitSurveyPress.ignoreClick = true;
    return;
  }
  exitSurveyPress = { pointerId: event.pointerId, x: event.clientX, y: event.clientY, ignoreClick: isMapControl(event.target) };
}
function trackExitSurveyPress(event: PointerEvent) {
  const press = exitSurveyPress;
  if (!press || press.pointerId !== event.pointerId) return;
  if (event.type === 'pointercancel' || Math.hypot(event.clientX - press.x, event.clientY - press.y) >= HALL_ORBIT_DRAG_THRESHOLD)
    press.ignoreClick = true;
}
function dismissExitSurveyOnBackground(event: MouseEvent) {
  const press = exitSurveyPress;
  exitSurveyPress = undefined;
  if (event.defaultPrevented || event.button !== 0 || isMapControl(event.target) || (event.detail > 0 && press?.ignoreClick)) return;
  if (surveyedExit.value && !props.busy && !advance.value) surveyedExit.value = null;
}
const encounterSprite = (point: Plotted) => {
  const figure = point.encounter ? battleFigureFor(point.encounter.enemyKey, 'enemy') : point.asset;
  return characterAtlas(figure) ? figure : undefined;
};
const flatPorteur = computed(() => {
  if (isHall.value) return projectHallPorteur(hallFloor.value, current.value, canvasAspect.value);
  const point = floorById.value.get(current.value);
  if (!isPalier.value || !point) return undefined;
  const foot = { x: point.x - .62, z: point.z + .42 };
  const base = projectFloor(foot, .045);
  return { ...base, height: base.y - projectFloor(foot, 1.65).y };
});
function palierEncounterCard(point: Plotted) {
  return isPalier.value && point.encounter ? palierEnemyVisual(battleFigureFor(point.encounter.enemyKey, 'enemy'))?.mapUrl : undefined;
}
const advanceStyle = computed(() => {
  const target = usesPerspective.value ? plotted.value.find(point => point.id === (advance.value?.id ?? current.value)) : undefined;
  const camera = hallCameraFor(target?.node && { row: target.node.row, x: target.x }, lastRow.value);
  return {
    '--vanishing-x': `${HALL_VANISHING_POINT.x}%`,
    '--vanishing-y': `${HALL_VANISHING_POINT.y}%`,
    '--advance-duration': `${HALL_ADVANCE_MS}ms`,
    '--camera-drift': `${camera.drift}%`,
    '--camera-scale': camera.scale,
  };
});
const ancestry = computed(() => {
  const index = new Map(plotted.value.map(point => [point.id, point]));
  return plotted.value.flatMap(to => {
    if (!to.node) return [];
    return (to.node.parentNodeIds.length ? to.node.parentNodeIds : ['start']).flatMap(id => {
      const from = index.get(id);
      return from ? [{ from, to, key: `${id}:${to.id}` }] : [];
    });
  });
});

const previewPoint = computed(() => {
  const id = advance.value?.id ?? (intent.value === 'keyboard' ? focused.value : hovered.value);
  return (usesPerspective.value || props.nocturne) && (!props.busy || advance.value) && id && reachable.value.has(id)
    ? plotted.value.find(point => point.id === id) : undefined;
});
function routeLine(from: Plotted, to: Plotted) {
  if (usesPerspective.value) return hallRoutePath(from, to);
  const mid = (from.y + to.y) / 2;
  return `M ${from.x} ${from.y} C ${from.x} ${mid}, ${to.x} ${mid}, ${to.x} ${to.y}`;
}
const palierHints = computed(() => isPalier.value ? palierRouteHints(props.room.nodes) : new Map<number, string>());
const palierRouteHint = (point: Plotted) => point.node && point.node.type !== 'Exit' ? palierHints.value.get(point.node.lane) : undefined;
const routeOptions = computed(() => plotted.value.filter(point => point.node && reachable.value.has(point.id)));
const currentRouteName = computed(() => plotted.value.find(point => point.id === current.value)?.name ?? 'Entrée');
function cancelRoute(event?: KeyboardEvent) {
  if (advance.value || (!hovered.value && !focused.value && !surveyedExit.value)) return;
  resetPreview();
  event?.stopPropagation();
  event?.preventDefault();
}
const previewSteps = computed(() => ancestry.value.filter(edge => edge.from.id === previewPoint.value?.id)
  .map(edge => edge.to));
const previewIds = computed(() => new Set(previewSteps.value.map(step => step.id)));
function inspect(id: string, method: 'pointer' | 'keyboard') {
  intent.value = method;
  if (method === 'pointer') hovered.value = id;
  else focused.value = id;
}
function resetPreview() {
  hovered.value = focused.value = surveyedExit.value = null;
}
function pathClass(from: Plotted, to: Plotted) {
  const chosen = previewPoint.value?.id;
  return {
    'exit-survey-line': exitSurvey.value?.edges.has(`${from.id}:${to.id}`),
    walked: passed.value.has(from.id) && passed.value.has(to.id),
    lit: from.id === current.value && reachable.value.has(to.id),
    previewed: (from.id === current.value && to.id === chosen) || from.id === chosen,
    spark: motion.value && to.id === current.value,
  };
}

function updateScene() {
  diorama?.update({
    ambience: props.ambience, servant: servantMarker.value,
    current: current.value, advancing: advance.value?.id,
    reachable: [...reachable.value], exitRouteEdges: exitSurvey.value?.edges, preview: [...previewIds.value], hovered: previewPoint.value?.id,
    visited: [...passed.value], encounters: props.encounterPreviews ?? [], treasures: props.room.hallTreasures ?? [],
    party: props.party ?? [], bossExitId: hallExitGuard.value?.id, exitRest: props.room.canUseHallExitRest === true,
    merchant: merchantVisible.value, motion: motion.value && !props.busy, lit: !props.room.hallSconcesExtinguished,
  });
  scene?.update({ current: current.value, reachable: [...reachable.value], motion: motion.value && !props.busy,
    ...(usesPerspective.value && { preview: [...previewIds.value], hovered: previewPoint.value?.id ?? null,
      suspend: !!advance.value && !advance.value.committed }),
  });
}
async function replaceScene() {
  const token = ++generation;
  clearTimeout(loadingTimer);
  const profile = dioramaProfile.value;
  if (profile) {
    loadingTimer = setTimeout(() => {
      if (token !== generation || renderer.value !== 'loading') return;
      ++generation;
      diorama?.dispose();
      diorama = undefined;
      projection.value = undefined;
      renderer.value = 'flat';
      notifyPresented(generation);
    }, DIORAMA_LOAD_DEADLINE_MS);
  }
  scene?.dispose(); scene = undefined;
  diorama?.dispose(); diorama = undefined;
  projection.value = undefined;
  renderer.value = profile ? 'loading' : 'flat';
  await nextTick();
  if (token !== generation) return;
  let contextLost = false;
  const onProjection = (value: DioramaProjection) => {
    if (token === generation && !contextLost) projection.value = value;
  };
  const onContextLoss = () => {
    if (token !== generation || contextLost) return;
    contextLost = true;
    diorama?.dispose(); diorama = undefined;
    projection.value = undefined;
    renderer.value = 'flat';
    notifyPresented(token);
  };
  const onPresented = () => {
    if (token !== generation || contextLost) return;
    renderer.value = 'diorama';
    notifyPresented(token);
  };
  if (profile) {
    try {
      const [board, artwork] = await Promise.allSettled([import('./hallDioramaBoard'), profile.loadArt?.()]);
      if (token !== generation || !canvas.value || !graph.value) {
        if (artwork.status === 'fulfilled') artwork.value?.dispose();
        return;
      }
      if (artwork.status === 'rejected') throw artwork.reason;
      const art = artwork.value;
      if (board.status === 'rejected') { art?.dispose(); throw board.reason; }
      const { createHallDioramaBoard } = board.value;
      try {
        diorama = createHallDioramaBoard(canvas.value, graph.value, props.room.id, profile.worldFloor(hallFloor.value),
          onProjection, onContextLoss, props.nocturne, art, onPresented, exitMarkers.value, profile);
      } catch (error) {
        art?.dispose();
        throw error;
      }
      updateScene();
    } catch (error) {
      onContextLoss();
      if (import.meta.env.DEV) console.debug('Diorama indisponible', error);
    }
    return;
  }

  try {
    const { createHallBoard: build } = await import('./hallBoard');
    if (!canvas.value || token !== generation) return;
    scene = build(canvas.value, plotted.value, () => {
      if (token !== generation) return;
      scene?.dispose(); scene = undefined;
      renderer.value = 'flat';
      notifyPresented(token);
    }, props.room.theme, { island: isIsland.value, doors: canonicalDoors.value });
    renderer.value = 'three';
    updateScene();
    notifyPresented(token);
  } catch (error) {
    if (token !== generation) return;
    renderer.value = 'flat';
    notifyPresented(token);
    if (import.meta.env.DEV) console.debug('Projection Infinite Way indisponible', error);
  }
}
function osMotion() {
  if (!manual) motion.value = !(preference?.matches ?? false);
}
defineExpose({ focusMerchant: () => merchantCart.value?.focus(), toggleMotion, cancelRoute });

function toggleMotion() {
  motion.value = !motion.value;
  manual = true;
  try { localStorage.setItem(HALL_MOTION_STORAGE_KEY, motion.value ? 'on' : 'off'); } catch { /* current page only */ }
}
function clearAdvance() {
  clearTimeout(advanceTimer);
  advance.value = null;
}
function enterNode(node: NodeDto) {
  resetPreview();
  if (node.type === 'Exit') emit('exit', node.id);
  else emit('enter', node.id);
}
function commitAdvance() {
  const selected = advance.value;
  if (!selected || selected.committed) return;
  const node = props.room.availableNodes.find(candidate => candidate.id === selected.id);
  if (!node || selected.roomId !== props.room.id || props.busy || props.entranceMerchantOpen) { clearAdvance(); return; }
  clearTimeout(advanceTimer);
  advance.value = { ...selected, committed: true };
  enterNode(node);
  // Hold the final frame while the actual request resolves. The confirmed
  // position is derived from the same node so the transform does not reset.
  void nextTick(() => {
    if (advance.value?.committed && !props.busy) clearAdvance();
  });
}
function transitionEnded(event: TransitionEvent) {
  if (event.propertyName === 'transform') commitAdvance();
}
function choose(node?: NodeDto) {
  if (!node || renderer.value === 'loading' || !reachable.value.has(node.id) || props.busy || props.entranceMerchantOpen || advance.value) return;
  advance.value = { id: node.id, roomId: props.room.id, committed: false };
  // Lock the choice synchronously even in reduced-motion mode so the second
  // activation of a double click cannot race the request's busy prop.
  if (!usesPerspective.value || !motion.value) { commitAdvance(); return; }
  // Fallback for hidden tabs or environments that don't deliver transitionend.
  advanceTimer = setTimeout(commitAdvance, HALL_ADVANCE_MS + 80);
}
watch([() => props.ambience, servantMarker, current, reachable, motion, exitSurvey, () => previewPoint.value?.id, advance, () => props.busy, () => props.room.hallSconcesExtinguished, () => props.encounterPreviews, () => props.party, () => props.room.canUseHallExitRest, merchantVisible, worldTreasures, () => hallExitGuard.value?.id], updateScene);
watch([() => props.room.id, floating, () => props.busy, current, advance], () => { quiet.value = false; });
watch(motion, value => {
  emit('motion', value);
  if (!value && advance.value) commitAdvance();
});
watch(() => props.room.id, () => {
  clearAdvance();
  resetPreview();
  void replaceScene();
});
watch(current, () => { surveyedExit.value = null; });
watch([current, () => props.busy], ([now, busy], [, wasBusy]) => {
  const selected = advance.value;
  if (selected?.committed && (now === selected.id || (wasBusy && !busy))) clearAdvance();
});
onMounted(() => {
  // Native orbit already captures drags; track them here too for the SVG/classic maps.
  window.addEventListener('pointermove', trackExitSurveyPress, { passive: true });
  window.addEventListener('pointercancel', trackExitSurveyPress);
  preference = window.matchMedia('(prefers-reduced-motion: reduce)');
  try {
    const stored = localStorage.getItem(HALL_MOTION_STORAGE_KEY);
    if (stored === 'on' || stored === 'off') { manual = true; motion.value = stored === 'on'; }
  } catch { /* honour fallback below */ }
  osMotion();
  emit('motion', motion.value);
  preference.addEventListener('change', osMotion);
  if (canvas.value && typeof ResizeObserver !== 'undefined') {
    canvasResize = new ResizeObserver(([entry]) => {
      const size = entry?.contentRect;
      if (size?.width && size.height) canvasAspect.value = size.width / size.height;
    });
    canvasResize.observe(canvas.value);
  }
  void replaceScene();
});
onBeforeUnmount(() => {
  window.removeEventListener('pointermove', trackExitSurveyPress);
  window.removeEventListener('pointercancel', trackExitSurveyPress);
  window.removeEventListener('keydown', restoreInterface, true);
  clearAdvance();
  generation++;
  clearTimeout(loadingTimer);
  cancelAnimationFrame(presentationFrame);
  canvasResize?.disconnect();
  diorama?.dispose();
  scene?.dispose();
  preference?.removeEventListener('change', osMotion);
});
</script>

<template>
  <section class="run-way" :class="{ still: !motion, 'depth-way': usesPerspective, 'hall-way': isHall, 'palier-way': isPalier, 'island-way': isIsland, 'sconces-out': room.hallSconcesExtinguished, 'nocturne-way': nocturne, 'palace-sky': floating || renderer === 'loading', 'map-only': quiet }"
    aria-label="Carte Infinite Way" @keydown.esc="cancelRoute($event)">
    <div v-if="floating || renderer === 'loading'" class="sky-painting" aria-hidden="true"></div>
    <button v-if="nocturne && floating" ref="viewToggle" type="button" class="hud-toggle" :aria-pressed="quiet"
      :title="quiet ? 'Afficher l’interface (Échap)' : 'Masquer l’interface'"
      :aria-label="quiet ? 'Afficher l’interface' : 'Masquer l’interface'" @click="quiet = !quiet">
      <svg viewBox="0 0 24 24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.5">
        <path d="M2 12Q12 -2 22 12Q12 26 2 12Z"/><circle cx="12" cy="12" r="3.1"/>
        <path v-if="quiet" d="M3 3L21 21"/>
      </svg>
    </button>
    <header>
      <div class="room-title">
        <p>Infinite Way · Pièce {{ roomNumber ?? room.depth + 1 }}</p>
        <h1>{{ room.catalogName ?? room.theme }}</h1>
        <slot name="room-ambience" />
        <span v-if="!room.catalogName && room.catalogNarrative" class="system-notice" role="status">
          {{ room.catalogNarrative }}
        </span>
      </div>
      <div class="tools">
        <span v-if="vitality !== undefined && !nocturne">{{ vitality }} PV</span>
        <button v-if="showMenuControls !== false" type="button" @click="emit('laws')">Lois</button>
        <slot name="room-modifiers" :panoramic="nocturne && (floating || renderer === 'loading')" />
        <button v-for="item in room.groundItems" :key="item.id" type="button" :disabled="busy"
          @click="emit('compareLoot', item.id)">Comparer : {{ item.displayName }}</button>
        <button v-if="showMenuControls !== false" type="button" :aria-pressed="motion" @click="toggleMotion">Animations : {{ motion ? 'oui' : 'non' }}</button>
        <slot name="session-controls" :panoramic="nocturne && (floating || renderer === 'loading')" />
      </div>
    </header>
    <NocturnePartyRail v-if="nocturne" :members="party ?? []" :disabled="busy || !!advance" @inspect="(id, event) => emit('inspectHero', id, event)" />
    <div class="board-layout" :style="advanceStyle">
    <div ref="graph" class="graph" :data-renderer="renderer" :class="{ surveying: previewPoint, advancing: advance }" :style="advanceStyle"
      @pointerdown.capture="beginExitSurveyPress" @click="dismissExitSurveyOnBackground" @keydown.esc="cancelRoute($event)">
      <div v-if="renderer === 'loading'" class="map-render-wait" role="status" aria-label="Chargement de la carte" />
      <img v-if="floating && previousView" :key="previousView" class="previous-room"
        :src="horizons[previousView]" alt="" aria-hidden="true" draggable="false" @error="($event.target as HTMLImageElement).hidden = true" />
      <div class="advance-scene" :inert="renderer === 'loading' || undefined" @transitionend.self="transitionEnded">
        <div ref="canvas" class="view" aria-hidden="true"></div>
        <template v-if="isPalier && renderer === 'flat'">
          <img class="palier-fallback" :src="palierFallback" alt="" aria-hidden="true" />
          <img class="palier-fallback" :src="palierFallbackTome" alt="" aria-hidden="true" />
        </template>
        <svg v-if="isHall && renderer === 'flat'" class="depth-fallback" viewBox="0 0 100 100"
          preserveAspectRatio="none" aria-hidden="true">
          <path class="flat-wall" d="M 28 15 H 72 V 46 H 28 Z M 0 0 L 28 15 V 46 L 0 81 Z
            M 100 0 L 72 15 V 46 L 100 81 Z" />
          <path class="flat-columns" d="M 8 15 H 13 V 75 H 8 Z M 87 15 H 92 V 75 H 87 Z
            M 24 24 H 27 V 56 H 24 Z M 73 24 H 76 V 56 H 73 Z" vector-effect="non-scaling-stroke" />
          <path class="flat-stairs" :d="flatLanding"
            vector-effect="non-scaling-stroke" />
          <g v-for="door in flatHallDoors" :key="door.id" :transform="`translate(${door.x}, ${door.y})${door.sideWall ? ` skewY(${door.sideWall * 32})` : ''}`" class="flat-door"
            :data-hall-door-slot="door.lane" :data-hall-door-active="door.active"
            :class="{ 'flat-door--active': door.active, 'flat-door--secondary': door.lane !== HALL_MAIN_DOOR_LANE }">
            <path d="M -3.4 0 V -5.3 A 3.4 3.4 0 0 1 3.4 -5.3 V 0 Z" vector-effect="non-scaling-stroke" />
            <path v-if="door.lane !== HALL_MAIN_DOOR_LANE" d="M -2.7 -.35 V -5.3 A 2.7 2.7 0 0 1 2.7 -5.3 V -.35 Z M -2.3 -.95 H 2.3 M -2.2 -1.6 H 2.2 M -1 -4.6 L 0 -6 L 1 -4.6 L 0 -3.2 Z"
              vector-effect="non-scaling-stroke" />
            <path v-if="door.leaves === 2" d="M 0 -7.5 V 0" vector-effect="non-scaling-stroke" />
            <path v-else d="M 1.75 -3.7 V -2.6" vector-effect="non-scaling-stroke" />
          </g>
          <g v-if="!room.hallSconcesExtinguished" fill="#ffce87" filter="none">
            <circle v-for="x in [32, 45, 55, 68]" :key="x" :cx="x" cy="33" r=".7" />
          </g>
          <path class="aisle" d="M 39 51 H 61 L 80 100 H 20 Z" vector-effect="non-scaling-stroke" />
          <path class="floor-guides" d="M 28 46 L 0 84 M 72 46 L 100 84 M 38 51 L 9 100 M 62 51 L 91 100
            M 30 55 H 70 M 23 62 H 77 M 15 73 H 85 M 0 95 H 100" vector-effect="non-scaling-stroke" />
        </svg>
        <CharacterSpriteFrame v-if="renderer === 'flat' && flatPorteur" class="hall-porteur-fallback" direction="SE" figure="porteur"
          :style="{ left: `${flatPorteur.x}%`, top: `${flatPorteur.y}%`, height: `${flatPorteur.height * 64 / spriteBody}%`,
            transform: `translate(-50%, -${100 * spriteFoot / 64}%)` }" />
        <IslandScenerySvg v-if="isIsland && renderer === 'flat'" :doors="doors" />
        <svg v-if="isIsland && renderer === 'flat' && motion && !busy" class="comfort-motes"
          viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
          <circle v-for="(mote, index) in flatMotes" :key="index" :cx="mote.x" :cy="mote.y"
            :r="mote.radius * .23" :fill="mote.color" :style="{ animationDelay: `-${mote.delay}s`,
              animationDuration: `${mote.period}s` }" />
        </svg>
        <div v-if="!floating" class="shade" aria-hidden="true"></div>
        <RoomClimateEffects :climate="room.activeClimate ?? room.climate" :motion="motion" />
        <EntranceMerchantCart v-if="merchantVisible"
          ref="merchantCart" class="entrance-caravan"
          :style="floating ? positionAt(projection?.merchant) : isPalier && dioramaProfile ? positionAt(projectFloor(dioramaProfile.merchant)) : { top: `${isHall ? 91 : plotted[0]?.y ?? 90}%` }"
          :busy="busy" @open="emit('openMerchant')" />
        <div v-if="hallExitGuard" class="hall-exit-guard" data-hall-exit-guard
          :style="{ left: `${hallExitGuard.x}%`, top: `${hallExitGuard.y + (floating ? 1 : 13)}%` }">
          <img v-if="!floating" class="hall-exit-guard__guest" data-hall-elise :src="eliseGuest" alt="Élise" draggable="false" />
          <span v-else class="hall-exit-guard__sr">Élise se tient près de Him’Lit.</span>
          <button v-if="reachable.has(hallExitGuard.id)" type="button" :disabled="busy || !!advance"
            @pointerenter="inspect(hallExitGuard.id, 'pointer')" @pointerleave="hovered = null"
            @focus="inspect(hallExitGuard.id, 'keyboard')" @blur="focused = null"
            @click="previewExit(hallExitGuard.id)" aria-label="Voir les trajets vers Him’Lit">
            <CharacterSpriteFrame v-if="!floating && characterAtlas('himlit')" figure="himlit" direction="S" />
            <svg v-else-if="!floating && hallExitGuardFigure" :viewBox="hallExitGuardFigure.viewBox.join(' ')" aria-hidden="true">
              <path v-for="layer in hallExitGuardFigure.layers" :key="layer.name"
                :d="asSvgPath(layer)"  :style="{ fill: layer.color, stroke: 'none', opacity: 1 }" />
            </svg>
            <span>Him’Lit</span>
          </button>
          <div v-else class="hall-exit-guard__waiting" aria-label="Him’Lit garde la sortie" role="img">
            <CharacterSpriteFrame v-if="!floating && characterAtlas('himlit')" figure="himlit" direction="S" />
            <svg v-else-if="!floating && hallExitGuardFigure" :viewBox="hallExitGuardFigure.viewBox.join(' ')" aria-hidden="true">
              <path v-for="layer in hallExitGuardFigure.layers" :key="layer.name"
                :d="asSvgPath(layer)"  :style="{ fill: layer.color, stroke: 'none', opacity: 1 }" />
            </svg>
          </div>
        </div>
        <HallExitCamp v-if="isHall && room.canUseHallExitRest && hallMainDoor && !advance"
          class="hall-exit-camp" :style="floating ? positionAt(projection?.exitRest) : { left: `${hallMainDoor.x + 12}%`, top: `${hallMainDoor.y + 13}%` }"
          :motion="motion" :busy="busy" @rest="emit('restAtExit')" />
      </div>
      <div v-if="floating" class="orbit-controls" data-orbit-controls :aria-label="dioramaProfile?.cameraLabel">
        <button type="button" @click="diorama?.preset('wide')">Îlot</button>
        <button type="button" @click="diorama?.preset('follow')">Suivi</button>
        <button type="button" aria-label="Tourner à gauche" @click="diorama?.turn(-1)">↶</button>
        <button type="button" aria-label="Tourner à droite" @click="diorama?.turn(1)">↷</button>
        <button v-if="nocturne" type="button" aria-label="Dézoomer" @click="diorama?.zoomBy(.88)">−</button>
        <button v-if="nocturne" type="button" aria-label="Zoomer" @click="diorama?.zoomBy(1.14)">+</button>
      </div>
    <aside v-show="renderer !== 'loading'" class="route-layer route-overlay" :class="{ 'hall-floor-routes': isHall || isPalier, surveying: previewPoint }"
      :aria-label="isHall ? 'Passages du Hall' : 'Chemins de la pièce'" :data-renderer="renderer">
      <div class="route-chart">
        <svg v-if="(!isHall && !isPalier) || renderer === 'flat' || (renderer === 'three' && exitSurvey?.edges.size)"
          class="paths" :class="{ 'survey-only': renderer === 'three' && (isHall || isPalier), 'exit-survey-open': exitSurvey?.edges.size }" viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
          <template v-for="{ key, from, to } in ancestry" :key="key">
            <path :class="pathClass(from, to)" :data-route="key"
              :d="routeLine(from, to)"
              pathLength="1" vector-effect="non-scaling-stroke" />
          </template>
        </svg>
        <div v-for="treasure in treasures" :key="treasure.nodeId" class="hall-treasure" :data-hall-treasure="treasure.nodeId"
          :class="{ 'hall-treasure--ready': treasure.canClaim, 'hall-treasure--motion': motion }"
          :style="{ left: `${treasure.x}%`, top: `${treasure.y}%`, '--treasure-scale': treasure.scale }">
          <button v-if="treasure.canClaim" type="button" :disabled="busy || !!advance"
            aria-label="Ramasser le trésor" title="Ramasser le trésor" @click="emit('claimTreasure', treasure.nodeId)" />
          <span v-else class="treasure-label" role="img" :aria-label="treasure.afterCombat ? 'Trésor à ramasser après le combat' : 'Trésor à ramasser après l’étape'"></span>
          <svg v-if="renderer === 'flat' || (!isHall && !isPalier)" class="treasure-art" viewBox="0 0 42 38" aria-hidden="true">
            <use :href="`#${treasure.artId}`" />
          </svg>
          <svg v-if="renderer === 'flat' || (!isHall && !isPalier)" class="treasure-defs" width="0" height="0" aria-hidden="true">
            <defs>
              <radialGradient :id="treasure.lightId">
                <stop stop-color="#ffda85" stop-opacity=".85" />
                <stop offset="1" stop-color="#f8a144" stop-opacity="0" />
              </radialGradient>
              <g :id="treasure.artId">
                <ellipse cx="21" cy="31" rx="18" ry="5" fill="#17101d" opacity=".7" />
                <ellipse class="treasure-halo" cx="21" cy="23" rx="21" ry="15" :fill="`url(#${treasure.lightId})`" />
                <path d="M12 25 21 13 30 25 21 33Z" style="fill:#d78a45;stroke:#ffe0a2;stroke-width:1;opacity:1" />
                <path d="M12 25 21 22 30 25 21 33Z" style="fill:#a65a3c;stroke:none;opacity:1" />
                <path d="M21 13 21 22 30 25Z" style="fill:#fff1ba;stroke:none;opacity:1" />
                <path class="treasure-spark" d="M21 2v10m-5-5h10M32 13v5m-2.5-2.5h5" style="stroke:#fff1bd;stroke-width:1.25;stroke-linecap:round;opacity:1" />
              </g>
            </defs>
          </svg>
        </div>
        <div v-for="marker in visibleExits" :key="marker.id" class="exit-map-marker" :style="positionAt(marker)">
          <button type="button" class="exit-map-inspect" :data-map-exit-preview="marker.id"
            :disabled="busy || !!advance || entranceMerchantOpen"
            :aria-label="`Voir les trajets vers ${marker.name}`" :aria-pressed="surveyedExit === marker.id"
            :aria-describedby="surveyedExit === marker.id && exitSurvey ? exitNoticeId : undefined"
            @click="previewExit(marker.id)" />
          <div v-if="surveyedExit === marker.id && exitSurvey" class="exit-map-note"
            :class="{ 'exit-map-note--left': marker.x < 23, 'exit-map-note--right': marker.x > 77 }">
            <span v-if="!exitSurvey.reachable" :id="exitNoticeId" role="tooltip">Aucun trajet disponible</span>
            <span v-else :id="exitNoticeId">{{ marker.name }}</span>
            <button v-if="exitSurvey.reachable && marker.node && reachable.has(marker.id)"
              type="button" class="exit-map-travel" :data-map-node="marker.id" @click="choose(marker.node)">
              {{ hallExitGuard?.id === marker.id ? 'Affronter Him’Lit' : 'Franchir la porte' }}
            </button>
          </div>
        </div>
        <span class="exit-map-live" aria-live="polite">{{ exitSurvey ? (exitSurvey.reachable ? 'Trajets mis en évidence sur la carte' : 'Aucun trajet disponible') : '' }}</span>
        <div v-for="point in plotted" :key="point.id" class="point"
          :class="{ active: point.id === current, reachable: reachable.has(point.id), visited: passed.has(point.id),
            foreshadowed: previewIds.has(point.id), inspected: previewPoint?.id === point.id, 'door-point': point.door,
            'hall-rest-point': isHall && point.node?.type === 'Rest' }"
          :data-hall-rest="isHall && point.node?.type === 'Rest' ? point.id : undefined"
          :data-encounter-enemy="(!(isHall || isPalier) || reachable.has(point.id)) ? point.encounter?.enemyKey : undefined"
          :data-encounter-rarity="(!(isHall || isPalier) || reachable.has(point.id)) ? point.encounter?.rarity : undefined"
          :style="{ left: `${point.x}%`, top: `${point.y}%`,
            '--seal-color': point.node?.type === 'Rest' ? '#f2b871' : reachable.has(point.id) && point.encounter ? itemRarityMeta(point.encounter.rarity).color : undefined }">
          <span v-if="servantMarker?.id === point.id" class="hall-servant-marker"
            :data-hall-servant="servantMarker.cue"
            :class="{ 'hall-servant-marker--flat': renderer === 'flat' }" aria-hidden="true"
            :style="{ '--servant-sheet': `url(${servantAtlas})`, '--servant-scale': point.miniatureScale ?? 1 }">
            <i/><b v-if="renderer === 'flat' && servantMarker.cue === 'loop'"/>
            <span v-if="renderer === 'flat' && ['arrival','exchange','vanish','done'].includes(servantMarker.cue)"
              class="hall-servant-butler" :style="{ '--butler-sheet': `url(${butlerAtlas})` }"/>
            <span v-if="renderer === 'flat' && servantMarker.cue === 'vanish'" class="hall-servant-ash"/>
          </span>
          <HallCampMarker v-if="(isHall || isPalier) && point.node?.type === 'Rest' && renderer === 'flat'"
            :motion="motion && !busy" :style="{ '--camp-scale': point.miniatureScale ?? 1 }" />
          <span v-if="(isHall || isPalier) && point.node?.type === 'Rest' && !reachable.has(point.id)"
            class="camp-map-label" role="img" :aria-label="passed.has(point.id) ? 'Feu de camp utilisé' : 'Feu de camp à venir'" />
          <span v-if="(isHall || isPalier) && renderer === 'flat' && (reachable.has(point.id) || passed.has(point.id) || previewIds.has(point.id))"
            class="floor-seal" aria-hidden="true" />
          <img v-if="renderer === 'flat' && reachable.has(point.id) && palierEncounterCard(point)"
            :src="palierEncounterCard(point)" class="encounter-miniature palier-card" alt="" aria-hidden="true"
            :style="{ '--miniature-scale': point.miniatureScale ?? 1 }" />
          <CharacterSpriteFrame v-else-if="renderer === 'flat' && reachable.has(point.id) && encounterSprite(point)"
            :figure="encounterSprite(point)!" direction="SW" class="encounter-miniature"
            :style="{ '--miniature-scale': point.miniatureScale ?? 1 }" />
          <svg v-else-if="renderer === 'flat' && point.encounter && (!(isHall || isPalier) || reachable.has(point.id))" class="encounter-miniature"
            :viewBox="miniatureFor(point.encounter.enemyKey)?.viewBox.join(' ')"
            :style="{ '--miniature-scale': point.miniatureScale ?? 1 }" aria-hidden="true">
            <path v-for="layer in miniatureFor(point.encounter.enemyKey)?.layers" :key="layer.name"
              :d="asSvgPath(layer)" :fill="layer.color" />
          </svg>
          <button v-if="reachable.has(point.id) && !((isHall || isPalier) && point.door)" type="button" :disabled="busy || entranceMerchantOpen"
            :data-map-node="point.id"
            :aria-label="point.encounter ? `${point.name} : ${point.encounter.displayName}` : point.name"
            :aria-disabled="advance ? true : undefined"
            :aria-describedby="usesPerspective && previewPoint?.id === point.id ? previewId : undefined"
            @pointerenter="inspect(point.id, 'pointer')" @pointerleave="hovered = null"
            @focus="inspect(point.id, 'keyboard')" @blur="focused = null"
            @click="choose(point.node)">
            <span aria-hidden="true">{{ point.glyph }}</span><span class="point-label">{{ point.name }}</span>
          </button>
          <span v-else-if="!usesPerspective || passed.has(point.id) || previewIds.has(point.id)" class="locked"
            :aria-current="point.id === current ? 'step' : undefined">
            <span aria-hidden="true">{{ point.glyph }}</span> <span class="point-label">{{ point.name }}</span>
          </span>
          <span v-else class="waypoint" aria-hidden="true"></span>
        </div>
      </div>
    </aside>
    </div>
    </div>
    <div v-if="usesPerspective || nocturne" :id="previewId" class="route-preview" :class="{ 'route-preview--servant': servantEventOpen }">
      <template v-if="nocturne">
        <small>Itinéraire · {{ reachable.size }} {{ reachable.size === 1 ? 'voie' : 'voies' }}</small>
        <h2>Prochaine étape</h2>
        <div class="nocturne-routes" role="group" aria-label="Destinations accessibles">
          <button v-for="(point,index) in routeOptions" :key="point.id" type="button" :data-route-option="point.id"
            :aria-label="`${palierRouteHint(point) ?? `Voie ${index + 1}`} : ${hallExitGuard?.id === point.id ? 'Him’Lit' : point.encounter?.displayName ?? point.name}`"
            :disabled="renderer === 'loading' || busy || entranceMerchantOpen || !!advance"
            @pointerenter="inspect(point.id, 'pointer')" @pointerleave="hovered = null"
            @focus="inspect(point.id, 'keyboard')" @blur="focused = null"
            @click="choose(point.node)">
            <span class="route-symbol" aria-hidden="true"
              :style="point.encounter && { '--route-rarity': itemRarityMeta(point.encounter.rarity).color }">
              <img v-if="palierEncounterCard(point)" :src="palierEncounterCard(point)" class="palier-route-card" alt="" />
              <CharacterSpriteFrame v-else-if="point.encounter && encounterSprite(point)" :figure="encounterSprite(point)!" direction="SW" />
              <template v-else>{{ point.node?.type === 'Rest' ? '▲' : point.glyph }}</template>
            </span>
            <span><strong>{{ hallExitGuard?.id === point.id ? 'Him’Lit' : point.encounter?.displayName ?? point.name }}</strong>
              <small v-if="point.asset === 'servant'">Rencontre · Aucun combat</small>
              <small v-else-if="point.encounter || !palierRouteHint(point)"><template v-if="point.encounter">{{ point.name }} · <ItemRarityLabel :rarity="point.encounter.rarity" /></template>
                <template v-else-if="!palierRouteHint(point)">{{ point.name }}</template></small>
              <small v-if="palierRouteHint(point)">{{ palierRouteHint(point) }}</small></span>
          </button>
        </div>
      </template>
      <div class="route-announcement" :class="{ idle: !previewPoint }" aria-live="polite">
      <template v-if="previewPoint">
        <div class="route-caption">
          <strong>{{ previewPoint.encounter ? previewPoint.encounter.displayName : previewPoint.name }}</strong>
          <span v-if="palierRouteHint(previewPoint)">{{ palierRouteHint(previewPoint) }}</span>
          <span v-if="treasures.some(site => site.nodeId === previewPoint?.id)">Un trésor brille à côté. Il sera accessible après {{ treasures.find(site => site.nodeId === previewPoint?.id)?.afterCombat ? 'la victoire' : 'l’étape' }}.</span>
          <span v-if="previewPoint.encounter && itemRarityMeta(previewPoint.encounter.rarity).code">Rareté : {{ itemRarityMeta(previewPoint.encounter.rarity).label }}</span>
          <span>{{ hallExitGuard?.id === previewPoint.id ? 'Him’Lit garde encore la porte.' : isIsland && previewPoint.node?.type === 'Combat' ? 'Un combat d’essai, sans enjeu pour ta traversée du Palais.'
            : isIsland && previewPoint.node?.type === 'Exit' ? 'Franchir le passage du belvédère.'
            : previewPoint.asset === 'servant' ? 'Une domestique ramasse les morceaux de son plateau. Aucun combat.'
            : isPalier && previewPoint.node?.type === 'Combat' ? 'Une rencontre hostile dans les archives.'
            : isPalier && previewPoint.node?.type === 'Exit' ? 'Franchir ce passage.'
            : hallHints[previewPoint.node?.type ?? ''] ?? 'Un événement à découvrir.' }}</span>
        </div>
        <div v-if="previewSteps.length" class="route-next">
          <span>Ensuite</span>
          <span v-for="step in previewSteps" :key="step.id" class="route-chip">{{ step.glyph }} {{ step.name }}</span>
        </div>
      </template>
      <template v-else>
        <div class="route-caption"><strong>{{ isIsland ? 'Terrasse des essais' : isPalier ? 'Itinéraires du Palier' : 'Itinéraires du Hall' }}</strong>
          <span v-if="nocturne">{{ currentRouteName }} · Survole une étape pour l’examiner. Clique sur une porte pour voir ses trajets.</span>
          <span v-else>Survole un nœud éclairé ou sélectionne-le au clavier pour voir où il mène.</span>
        </div>
        <div class="route-next"><span>{{ reachable.size }} {{ reachable.size === 1 ? 'choix accessible' : 'choix accessibles' }}</span></div>
      </template>
      </div>
    </div>
    <p v-else class="reading">Choisis un nœud éclairé. Les branches se rejoignent, mais tes choix et leurs conséquences restent.</p>
  </section>
</template>

<style scoped>
.run-way{--gold:#ffda99;--aqua:#c6ffeb;height:100%;min-height:0;box-sizing:border-box;display:grid;grid-template-rows:auto minmax(0,1fr) auto;gap:7px;padding:8px clamp(14px,3vw,42px) 57px;color:#f5eef9;background:radial-gradient(ellipse at 38% 30%,#3f2a4d,#15101d 81%);font:14px/1.35 system-ui}
header{display:flex;align-items:end;justify-content:space-between;gap:10px;padding-bottom:7px;border-bottom:1px solid #6e537b}header p{font-size:10px;color:var(--gold);letter-spacing:.18em;text-transform:uppercase;margin:0;font-weight:650}h1{font:clamp(22px,3.8vw,42px)/1.07 Georgia,serif;margin:3px 0 0}
.system-notice{display:block;color:#ecd1b9;font-size:12px;margin-top:3px}
.tools{display:flex;align-items:center;gap:8px;flex-wrap:wrap;justify-content:end;color:#faddaa}.tools button{background:#33243d;color:#fff4f5;border:1px solid #896a91;border-radius:6px;padding:5px 8px;cursor:pointer}
.graph{position:relative;overflow:hidden;isolation:isolate;border:1px solid #71567d;border-radius:13px;background:radial-gradient(ellipse at 50% 43%,#654a68,#2a1d36 64%,#171123 100%)}
.advance-scene{position:absolute;inset:0}
.run-way:has(.graph[data-renderer="loading"]) { visibility:hidden; }
.graph[data-renderer="loading"] .advance-scene{visibility:hidden}
.map-render-wait{position:absolute;inset:0;background:radial-gradient(ellipse at 53% 56%,#25202b,#0d0e16 71%,#08090e)}

.depth-way .advance-scene{
  transform-origin:var(--vanishing-x,50%) var(--vanishing-y,23%);
  transform:translateX(var(--camera-drift,0%)) scale(var(--camera-scale,1));
}
.depth-way:not(.still) .advance-scene{will-change:transform;transition:transform var(--advance-duration,620ms) cubic-bezier(.35,.03,.22,1)}
.view,.shade,svg,.island-scenery{pointer-events:none;position:absolute;inset:0;width:100%;height:100%}.view :deep(canvas){display:block;width:100%;height:100%}.graph[data-renderer="flat"] .view{visibility:hidden}.shade{background:radial-gradient(ellipse at 50% 55%,transparent 23%,#110f1c99 90%)}
path{fill:none;stroke:#c0a9d2;opacity:.34;stroke-width:1.55}.lit{stroke:var(--aqua);opacity:.97;stroke-width:2.5}.walked{stroke:var(--gold);opacity:1;stroke-width:2.6}.spark{stroke-dasharray:1;animation:draw .42s ease-out both}@keyframes draw{from{stroke-dashoffset:1;opacity:.4}to{stroke-dashoffset:0;opacity:1}}
.hall-treasure{position:absolute;width:0;height:0}
.hall-treasure .treasure-art{inset:auto;left:0;bottom:-3px;width:calc(clamp(20px,3vw,34px) * var(--treasure-scale,1));height:auto;
  transform:translateX(-50%);overflow:visible}
.hall-treasure .treasure-defs,.treasure-label{position:absolute;width:0;height:0}
.hall-treasure button{pointer-events:auto;position:absolute;z-index:4;left:0;bottom:-9px;min-width:30px;min-height:32px;
  transform:translateX(-50%);background:none;border:0;border-radius:12px;padding:0;cursor:pointer}
.hall-treasure button:disabled{pointer-events:none}
.hall-treasure button:hover:not(:disabled),.hall-treasure button:focus-visible{background:#ffdf9628}
.hall-treasure button:focus-visible{outline:2px solid #ffe4a8;outline-offset:1px}
.hall-treasure button:hover ~ .treasure-art,.hall-treasure button:focus-visible ~ .treasure-art{filter:drop-shadow(0 0 5px #ffe4a8)}
.hall-treasure--motion .treasure-halo,.hall-treasure--motion .treasure-spark{animation:treasure-shimmer 1.8s ease-in-out infinite alternate}
@keyframes treasure-shimmer{from{opacity:.55}to{opacity:1}}
@media(prefers-reduced-motion:reduce){.hall-treasure .treasure-halo,.hall-treasure .treasure-spark{animation:none}}
.hall-exit-guard{position:absolute;z-index:3;transform:translate(-50%,-95%)}
.hall-exit-guard svg{display:block;position:static;width:auto;height:clamp(54px,9vh,84px);margin:auto;
  filter:drop-shadow(0 3px 4px #100e20) drop-shadow(0 0 6px #b9a2ff80)}
.hall-exit-guard__sr{position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%);white-space:nowrap}
.hall-exit-guard__guest{position:absolute;right:calc(50% + clamp(14px,2.1vw,30px));bottom:0;
  height:clamp(43px,6.65vh,65px);width:auto;pointer-events:none}
.hall-exit-guard:has(button) .hall-exit-guard__guest{bottom:1.13rem}
.hall-exit-guard svg[data-character-sprite]{height:clamp(48px,7.2vh,70px)}
.hall-exit-guard button{display:grid;justify-items:center;gap:2px;cursor:pointer;background:none;border:0;color:#f6e5ff}
.hall-exit-guard button:disabled{cursor:wait}
.hall-exit-guard button span{font:650 .7rem system-ui;padding:.19rem .48rem;border-radius:.35rem;background:#251937e8;border:1px solid #aa91ce}
.hall-exit-guard button:focus-visible{outline:2px solid #efcfff;outline-offset:3px}
.hall-exit-guard button:hover:not(:disabled) svg,.hall-exit-guard button:focus-visible svg{filter:drop-shadow(0 0 8px #cbbbff)}
.hall-exit-camp{position:absolute;z-index:3;transform:translate(-50%,-68%)}
.entrance-caravan{position:absolute;left:34%;z-index:2;transform:translate(-50%,-60%)}
.point{position:absolute;transform:translate(-50%,-50%);white-space:nowrap;z-index:1}.point button,.locked{font:inherit;background:#21152ddd;border:1px solid #644f73;color:#e5d8ed;padding:4px 7px;border-radius:7px;display:block;text-align:center}.point button{cursor:pointer;color:var(--aqua);border-color:#9bd9c5;min-width:76px}.point button:hover:not(:disabled){background:#40354f}.point button:disabled{opacity:.62;cursor:wait}.point span span,.point button span{margin-right:4px}.point small{display:block;color:#ecd1b9;font-size:9px}.point.reachable,.point.active{z-index:2}.point.active .locked{color:var(--gold);border-color:var(--gold)}.point.visited .locked{color:#f3d9ae}.route-overlay[data-renderer="three"] .point.reachable,.route-overlay[data-renderer="three"] .point.active{margin-top:11px}
.point button:focus-visible,.tools button:focus-visible{outline:2px solid #fff3cc;outline-offset:3px}.reading{margin:0;color:#d4c3df;font-size:11px}.still *{animation:none!important}
@media(max-width:850px){.point button,.locked{font-size:10px;min-width:45px;padding:3px 4px}.point small{display:none}.tools button{font-size:11px}}

/* The Hall's native hit areas follow their world-space medallions. The only
   screen-space trails in the Hall belong to the no-WebGL fallback. */
.board-layout{position:relative;display:grid;grid-template-columns:minmax(0,1fr);min-height:0}
.route-overlay{position:absolute;inset:0;pointer-events:none;overflow:hidden;border-radius:12px}
.route-chart{position:relative;height:100%;min-height:0}
.route-overlay .point button{pointer-events:auto}
.depth-way .route-overlay .route-chart{transform-origin:var(--vanishing-x) var(--vanishing-y);
  transform:translateX(var(--camera-drift)) scale(var(--camera-scale))}
.depth-way:not(.still) .route-overlay .route-chart{transition:transform var(--advance-duration) cubic-bezier(.35,.03,.22,1)}
.hall-way .entrance-caravan{left:10%;transform:translate(-50%,-52%)}
.hall-porteur-fallback{position:absolute;width:auto;aspect-ratio:1;pointer-events:none}
.hall-floor-routes .point{inset-inline-end:auto;margin:0!important;transform:none;width:0;height:0;overflow:visible}
:is(.hall-way,.palier-way) .hall-floor-routes .point button{position:absolute;left:0;bottom:-13px;transform:translateX(-50%);
  min-width:0;width:clamp(35px,4.2vw,64px);height:clamp(44px,6.1vw,90px);padding:0;
  border:0;border-radius:18px;box-shadow:none;background:transparent;color:inherit}
:is(.hall-way,.palier-way) .hall-floor-routes .point button:focus-visible{outline:2px dashed #ffe4a3;outline-offset:0;background:#ffe5a40d}
:is(.hall-way,.palier-way) .hall-floor-routes .door-point button{height:clamp(31px,5vw,62px);bottom:-7px}
.hall-floor-routes .point button span,.hall-floor-routes .locked,.hall-floor-routes .waypoint{
  position:absolute;clip-path:inset(50%);width:1px;height:1px;min-width:0;padding:0;overflow:hidden;white-space:nowrap;margin:0}
.hall-floor-routes .encounter-miniature{bottom:0;inset-block-start:auto;opacity:1;
  width:calc(40px * var(--miniature-scale));height:calc(63px * var(--miniature-scale));filter:drop-shadow(0 0 3px #1a131f)}
.hall-rest-point .hall-camp-marker{position:absolute;inset:auto;left:0;bottom:-5px;
  width:calc(clamp(53px,6.6vw,92px) * var(--camp-scale,1));height:auto;
  transform:translateX(-50%);filter:drop-shadow(0 1px 5px #f4a54d40);opacity:.84}
.hall-rest-point.reachable .hall-camp-marker{opacity:1}
.hall-rest-point.visited:not(.reachable) .hall-camp-marker{opacity:.63}
.route-preview--servant{visibility:hidden}
.hall-servant-marker{position:absolute;width:0;height:0;pointer-events:none}
.hall-servant-marker--flat i{display:block;position:absolute;left:0;bottom:calc(-7px * var(--servant-scale));transform:translateX(-50%);
  width:calc(65px * var(--servant-scale));aspect-ratio:1;background:var(--servant-sheet) 0 0/200% 200%;image-rendering:pixelated}
.hall-servant-marker--flat:is([data-hall-servant="dialogue"],[data-hall-servant="arrival"],[data-hall-servant="exchange"],[data-hall-servant="vanish"]) i{background-position:100% 100%}
.hall-servant-marker--flat[data-hall-servant="loop"] i{animation:servant-pose 4.8s steps(1,end) infinite}
.hall-servant-marker--flat b{position:absolute;left:calc(12px * var(--servant-scale));bottom:0;width:calc(7px * var(--servant-scale));
  height:calc(3px * var(--servant-scale));border:1px solid #e8ddc5;border-radius:50%;background:#aab1bf;
  animation:servant-plate 4.8s linear infinite}
.hall-servant-marker--flat[data-hall-servant="vanish"] i{animation:servant-dissolve .9s ease forwards}
.hall-servant-marker--flat[data-hall-servant="done"] i{display:none}
.hall-servant-butler{position:absolute;left:9px;bottom:-6px;width:62px;height:47px;background:var(--butler-sheet) 0 0/400% 400%;image-rendering:pixelated}
.hall-servant-marker[data-hall-servant="arrival"] .hall-servant-butler{animation:servant-approach 1.45s ease both}
.hall-servant-ash{position:absolute;bottom:2px;left:-18px;width:36px;height:48px;
  background:radial-gradient(circle at 23% 69%,#08070d 0 2px,transparent 3px),radial-gradient(circle at 65% 80%,#140d1b 0 2px,transparent 3px),
  radial-gradient(circle at 42% 52%,#0a080e 0 2px,transparent 4px),radial-gradient(circle at 71% 28%,#100c17 0 2px,transparent 3px),
  radial-gradient(circle at 30% 25%,#110e18 0 2px,transparent 3px),radial-gradient(circle at 16% 42%,#0a080f 0 2px,transparent 3px);
  animation:servant-ash .9s ease-out both}
@keyframes servant-approach{from{transform:translate(55px,-42px) scale(.8);opacity:0}to{transform:none;opacity:1}}
@keyframes servant-dissolve{to{opacity:0}}
@keyframes servant-ash{0%{opacity:0;transform:scale(.6)}32%{opacity:1}100%{opacity:0;transform:translateY(-21px) scale(1.5)}}
@keyframes servant-pose{0%,100%{background-position:0 0}24%{background-position:100% 0}
  51%{background-position:0 100%}71%{background-position:0 0}}
@keyframes servant-plate{0%,14%,52%,100%{opacity:0;transform:translateY(-21px)}
  15%{opacity:1;transform:translateY(-21px) rotate(38deg)}
  24%,50%{opacity:1;transform:translateY(0)}}
@media (prefers-reduced-motion:reduce){.hall-servant-marker--flat i{animation:none!important}.hall-servant-marker--flat b{display:none}}
.camp-map-label{position:absolute;width:0;height:0}
.palier-way .hall-floor-routes .point.inspected .encounter-miniature{filter:drop-shadow(0 0 5px #ffe192)}
.hall-floor-routes .floor-seal{position:absolute;left:0;top:0;width:20px;height:10px;border:1.5px solid var(--seal-color,#dbb880);
  transform:translate(-50%,-50%);border-radius:50%;background:#272131a0;box-shadow:0 0 5px #edc58331}
.hall-floor-routes :is(.inspected,.foreshadowed) .floor-seal{border-color:#ffe8b1;box-shadow:0 0 8px #f4bc777f}
.hall-floor-routes .paths path{visibility:hidden}
.hall-floor-routes .paths :is(.lit,.walked,.previewed,.exit-survey-line){visibility:visible}
.hall-floor-routes .paths.survey-only path:not(.exit-survey-line){visibility:hidden}
.depth-way .paths.exit-survey-open path:not(.exit-survey-line){opacity:.22}
.depth-way .paths .exit-survey-line{stroke:#ffe8a6;opacity:1;stroke-width:3.3;stroke-linecap:round;filter:drop-shadow(0 0 3px #ffd074)}
.exit-map-marker{position:absolute;width:0;height:0;z-index:5}
.exit-map-inspect{pointer-events:auto;position:absolute;left:0;top:0;width:clamp(34px,4.2vw,64px);height:clamp(30px,5vw,58px);
  transform:translate(-50%,-50%);border:1px solid transparent;border-radius:12px;background:transparent;cursor:pointer}
.exit-map-inspect:disabled{pointer-events:none}
.exit-map-inspect:hover,.exit-map-inspect:focus-visible,.exit-map-inspect[aria-pressed="true"]{
  border-color:#ffe4a3;outline:none;background:#ffe5a41a;box-shadow:0 0 12px #ecaf4559}
.exit-map-note{pointer-events:auto;position:absolute;left:0;top:clamp(19px,3vw,34px);display:grid;justify-items:center;gap:4px;
  transform:translateX(-50%);white-space:nowrap;z-index:1}
.exit-map-note--left{transform:translateX(-10%)}
.exit-map-note--right{transform:translateX(-90%)}
.exit-map-note>span,.exit-map-travel{border:1px solid #bd975d90;border-radius:8px;
  background:#211a2be8;color:#ffe8b7;padding:4px 8px;font-size:12px}
.exit-map-travel{pointer-events:auto;cursor:pointer;background:#37294a}
.exit-map-travel:hover,.exit-map-travel:focus-visible{outline:2px solid #ffe4a3}
.exit-map-live{position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%);white-space:nowrap}
.hall-way{--gold:#ffdf91;--aqua:#9cf3df;color:#fff4db;gap:8px;
  background:radial-gradient(ellipse at 31% 1%,#3b3c44 0,#242834 46%,#171723 100%)}
.hall-way header{border-color:#bea27566}.hall-way header p{color:#f2d69f}
.hall-way .tools button{background:#0b283ae8;border-color:#76b9b1;color:#e3faf4}
.hall-way .tools button:hover{background:#19465b}
.hall-way .graph{border-color:#ac8b65;background:#282938;box-shadow:0 12px 28px #0e0e197d}
.depth-fallback .flat-wall{fill:#4c4047;stroke:none;opacity:.52}
.depth-fallback .flat-columns{fill:#bda78f;stroke:#eac484;opacity:.5}
.depth-fallback .flat-door path{fill:#643948;stroke:#d9af6c;opacity:.9}.depth-fallback .flat-door path+path{fill:none;stroke:#c19358}
.depth-fallback .flat-door--secondary path{stroke:#9b785e}.depth-fallback .flat-door--active path{stroke:#ffdb8d}
.sconces-out [data-renderer='flat'] .depth-fallback{filter:brightness(.72) saturate(.8)}
.depth-fallback .flat-stairs{fill:#355c6c;stroke:#d9bd8f;opacity:.62}
.depth-fallback .aisle{fill:#a9617480;stroke:#edb47a85;opacity:1}.depth-fallback .floor-guides{stroke:#aa8e7c;opacity:.29}
.hall-way .shade{background:linear-gradient(180deg,#21111e26,transparent 35%,#2419271a 72%,#15142165)}
.depth-way .paths path{stroke:#83b8ad;opacity:.15;stroke-width:1.15}
.depth-way .paths .lit{stroke:#b6ffea;opacity:.83;stroke-width:2}
.depth-way .paths .walked{stroke:#ffd78b;opacity:.94;stroke-width:2.6}
.depth-way .paths .previewed{stroke:#ffe8a6;opacity:1;stroke-width:3.1;filter:drop-shadow(0 0 3px #ffd074)}
.depth-way .surveying .paths .lit:not(.previewed){opacity:.42}
.depth-way .point button,.depth-way .locked{max-width:clamp(115px,14vw,188px);
  background:linear-gradient(155deg,#14394cf5,#09263cf5);border:1px solid #79c3b9;color:#e0fff3;
  box-shadow:0 4px 11px #06182592;padding:5px 9px;border-radius:4px 9px 5px 5px;font-weight:650;font-size:12px}
/* Diorama and illustrated fallbacks use floor markers, not filled hitboxes. */
.depth-way .route-overlay:not(.hall-floor-routes) :is(.point button:hover,.inspected button){
  color:#ffe8a3;background:#16394a;border-color:#ffe8a3}
.depth-way .door-point button,.depth-way .door-point.foreshadowed .locked{
  background:linear-gradient(155deg,#253d45,#102937);color:#fae3aa;border-color:#c49b62}
.depth-way [data-renderer="three"] .point.door-point{margin-top:0}
.depth-way .point button small{color:#ffcca4}.depth-way .point.visited .locked{border-color:#caa364;color:#ffdf9a}
.depth-way .foreshadowed{z-index:2}.depth-way .foreshadowed .locked{background:#182f3c;border-color:#e7c57f;color:#ffe9b0}
.depth-way .route-overlay[data-renderer="three"] .point.foreshadowed{margin-top:11px}
.depth-way .point.inspected{z-index:3}
.comfort-motes circle{opacity:.55;animation:hallMote 8s ease-in-out infinite alternate}
@keyframes hallMote{from{transform:translate(-.65px,1.4px);opacity:.12}to{transform:translate(.65px,-1.4px);opacity:.62}}
.depth-way [data-renderer="flat"] .point:not(.door-point).reachable button>span{
  display:inline-block;animation:hallGlyph 3.8s ease-in-out infinite}
.depth-way [data-renderer="flat"] .point:nth-child(odd) button>span{animation-delay:-1.6s}
@keyframes hallGlyph{50%{transform:translateY(-1px) rotate(5deg);color:#fff3bf}}
.encounter-miniature{position:absolute;left:50%;bottom:calc(50% + 6px);width:calc(38px * var(--miniature-scale));
  height:calc(64px * var(--miniature-scale));transform:translateX(-50%);pointer-events:none;opacity:.40;
  filter:drop-shadow(0 1px 5px #88c1b375)}
:is(.point.reachable,.point.visited,.point.foreshadowed) .encounter-miniature{opacity:1}
.waypoint{display:block;width:6px;height:6px;rotate:45deg;border:1px solid #a2dac982;background:#0a2b3a}
.route-preview{display:flex;align-items:center;justify-content:space-between;gap:6px 16px;flex-wrap:wrap;
  padding:6px 12px;min-height:44px;background:#08263be0;border:1px solid #64aaac80;border-left:3px solid #ebb96c;
  border-radius:4px 8px 5px 5px;box-sizing:border-box;font-size:12px}
.route-caption,.route-next{display:flex;align-items:center;gap:4px 9px;flex-wrap:wrap}
.route-caption strong{color:#ffe4a8}.route-caption span,.route-next>span:first-child{color:#b6d7dc}
.route-next .route-chip{padding:2px 6px;border:1px solid #d5ac617c;border-radius:4px;color:#ffe1a3;background:#443a3068}

.island-way{--gold:#ffdf92;--aqua:#c4f4e3;color:#f5f2dc;gap:8px;
  background:radial-gradient(ellipse at 48% -15%,#286b79 0,#163a46 48%,#112735 100%)}
.island-way header{border-color:#9bbbac75}.island-way header p{color:#f4d7a1}
.island-way .tools button{background:#173340;border-color:#94ada0;color:#e3faf4}
.island-way .tools button:hover{background:#305559}
.island-way .graph{border-color:#afc4a590;background:#5c8183;box-shadow:0 12px 28px #102e37a0}
.island-way .shade{background:linear-gradient(180deg,#0f344424,transparent 28%,#15323822 58%,#102d3a80 100%)}
.island-way .paths path{stroke:#264a52;opacity:.29}
.island-way .paths .lit{stroke:#d9ffec;opacity:.98}
.island-way .paths .walked,.island-way .paths .previewed{stroke:#ffe09a;opacity:1}
.island-way .paths .previewed{filter:drop-shadow(0 1px 3px #294a44)}
/* Only the native diorama has world-projected overlays and direct orbit gestures. */
:is(.hall-way,.palier-way) .graph[data-renderer="diorama"] { touch-action:none;
  background:radial-gradient(ellipse at 63% 63%,#634161 0%,#302746 34%,#14162e 64%,#080a16 95%); }
.graph[data-renderer="diorama"] .advance-scene,
.graph[data-renderer="diorama"] .route-chart { transform:none; transition:none; }
.graph[data-renderer="diorama"] .entrance-caravan,
.graph[data-renderer="diorama"] .hall-exit-camp { transform:translate(-50%,0); z-index:5; }
.graph[data-renderer="diorama"] .entrance-caravan :deep(svg),
.graph[data-renderer="diorama"] .hall-exit-camp :deep(svg) { display:none; }
.orbit-controls { position:absolute; z-index:8; top:12px; left:12px; display:flex; gap:5px; }
.orbit-controls button { border:1px solid #887356; color:#f8e9c3; background:#1b1426e6; border-radius:8px; padding:5px 9px; cursor:pointer; }
.orbit-controls button:focus-visible { outline:2px solid #ffe3a0; }

/* Nocturne sits around the native map; the canvas and reachable nodes keep their original events. */
.nocturne-way {
  --gold:#d8b67e; --aqua:#e3c28b; --nocturne-line:#cdb2863f; position:relative;
  grid-template:'head head head' auto 'heroes map next' minmax(0,1fr) / clamp(118px,12vw,198px) minmax(0,1fr) clamp(171px,17vw,265px);
  column-gap:clamp(.35rem,1.1vw,1.3rem); row-gap:0; padding:clamp(.75rem,2.2vh,1.9rem) clamp(.75rem,2.2vw,2.3rem) 76px;
  color:#e8e1d7; background:radial-gradient(ellipse at 50% 54%,#28202e,#0b0c14 54%,#040508 84%); }
.run-way:not(.nocturne-way) .route-announcement { display:contents; }
.nocturne-way > header { grid-area:head; border:0; align-items:center; padding-bottom:.4rem; z-index:9; }
.nocturne-way > header h1 { font:400 clamp(22px,2.15vw,37px)/1.1 Georgia,serif; letter-spacing:.015em; }
.nocturne-way > .nocturne-party { grid-area:heroes; }
.nocturne-way > .board-layout { grid-area:map; }
.nocturne-way .graph { border:0; border-radius:0; background:#111019; box-shadow:none; }
.nocturne-way .graph[data-renderer='diorama'] { background:radial-gradient(ellipse at 53% 56%,#25202b,#0d0e16 71%,#08090e 100%); }
.nocturne-way .graph[data-renderer='diorama'] .view :deep(canvas) { filter:brightness(.91) saturate(.83); }
.nocturne-way .graph .shade {
  background:linear-gradient(90deg,#090a10b8,transparent 7% 93%,#090a10b8),linear-gradient(#090a1054,transparent 10% 90%,#090a1080);
}
.nocturne-way .tools { color:#e1d7c6; gap:clamp(.35rem,1vw,.85rem); }
.nocturne-way .tools button,.nocturne-way .orbit-controls button { border:0; border-bottom:1px solid transparent; background:#08090eb3;
  color:#d5c9b5; border-radius:0; padding:.45rem .65rem; }
.nocturne-way .tools button:hover,.nocturne-way .orbit-controls button:hover {
  color:#ffe2ae; border-bottom-color:#b8955c; background:#14121a; }
.nocturne-way .tools :deep(button),.nocturne-way .tools :deep(.es-btn) { border:0; border-bottom:1px solid transparent; background:#08090eb3;
  color:#d5c9b5; border-radius:0; padding:.45rem .65rem; }
.nocturne-way .tools :deep(button:hover),.nocturne-way .tools :deep(.es-btn:hover) { color:#ffe2ae; border-bottom-color:#b8955c; background:#14121a; }
.nocturne-way .orbit-controls { top:auto; bottom:10px; left:9px; gap:2px; }
.nocturne-way > .route-preview { grid-area:next; align-self:center; display:block; min-height:0; max-height:97%; overflow:auto;
  padding:.65rem .3rem .9rem clamp(.35rem,1.25vw,1.35rem); border:0; border-radius:0;
  background:linear-gradient(90deg,transparent,#08090dc4); color:#ece4d7; font:13px/1.35 system-ui; }
.nocturne-way .route-preview > small { color:#d8b67e; font:700 .65rem/1.2 system-ui; letter-spacing:.19em; text-transform:uppercase; }
.nocturne-way .route-preview h2 { margin:.45rem 0 .85rem; font:400 clamp(18px,1.9vw,29px)/1.1 Georgia,serif; }
.nocturne-routes { display:grid; }
.nocturne-routes button { display:grid; grid-template-columns:1.55rem minmax(0,1fr); gap:.55rem; align-items:center;
  min-height:41px; border:0; border-bottom:1px solid #cdb28636; color:inherit; background:none;
  padding:.35rem .22rem; cursor:pointer; text-align:left; }
.nocturne-routes button:not(:disabled):hover,.nocturne-routes button:focus-visible {
  color:#f9d99d; border-bottom-color:#cda567; background:linear-gradient(90deg,#d9af6819,transparent); }
.nocturne-routes button:focus-visible { outline:1px solid #ffe1a3; outline-offset:2px; }
.nocturne-routes button small { display:block; margin-top:.12em; color:#bdb2ae; font:400 .66rem/1.1 system-ui; }
.nocturne-routes button strong { font:400 .91rem/1.14 Georgia,serif; }
.route-symbol { color:var(--route-rarity,#d3ac74); filter:drop-shadow(0 0 4px color-mix(in srgb,var(--route-rarity,#d3ac74) 40%,transparent)); text-align:center; font-size:1.2rem; }
.nocturne-routes .route-symbol :deep(svg) { width:1.6rem; height:1.6rem; position:static; display:block; }
.nocturne-way .route-announcement { color:#bdb8c1; margin:.58rem 0; block-size:8.2rem; overflow:auto; }
.nocturne-way .route-caption { display:grid; gap:.25rem; }
.nocturne-way .route-caption strong { color:#ece4d7; font-weight:550; }
.nocturne-way .route-caption span,.nocturne-way .route-next>span:first-child { color:#c0b9bd; }
.nocturne-way .route-next { margin-top:.35rem; gap:.2rem; }
.nocturne-way .route-next .route-chip { background:#1b1721; border:1px solid #cdb2863f; color:#e6d2ac; }
.nocturne-routes button:disabled { opacity:.5; cursor:default; }
@media(max-width:1050px),(max-height:620px) {
  .nocturne-way { grid-template-columns:3.05rem minmax(0,1fr) clamp(152px,22vw,205px); padding-inline:10px; column-gap:.5rem; }
  .nocturne-way .route-preview { padding-inline:.3rem; }
  .nocturne-routes button { min-height:34px; }
}
@media(max-width:720px) and (orientation:portrait) {
  .nocturne-way { grid-template:'head' auto 'heroes' auto 'map' minmax(130px,1fr) 'next' auto / minmax(0,1fr);
    row-gap:.25rem; padding:6px 8px 68px; }
  .nocturne-way > header { align-items:flex-start; }
  .nocturne-way > header h1 { font-size:1.3rem; }
  .nocturne-way .tools { gap:3px; }
  .nocturne-way > .route-preview { padding:.28rem .3rem .4rem; max-height:31dvh; }
  .nocturne-way .route-preview h2 { margin:.15rem 0 .25rem; }
  .nocturne-routes { grid-template-columns:repeat(2,minmax(0,1fr)); gap:0 .4rem; }
  .nocturne-way .route-announcement { block-size:4.15rem; margin:.3rem 0; }
}

.palier-way .graph[data-renderer='diorama'] { background:#17101f; }
.palier-way .graph[data-renderer='diorama'] .view :deep(canvas) { filter:none; }
.palier-fallback { position:absolute; inset:0; width:100%; height:100%; object-fit:contain; pointer-events:none; }
.palier-card { object-fit:contain; object-position:bottom; }
.palier-route-card { width:100%; height:100%; object-fit:contain; }
/* One sky behind all the columns, including the space behind the party. */
.run-way.palace-sky { isolation:isolate; position:relative; background:#141a36; }
.palace-sky .graph[data-renderer="diorama"] { background:transparent; box-shadow:none; }
@media (min-width:901px) {
  .palace-sky.nocturne-way > .route-preview { background:transparent; text-shadow:0 1px 5px #02040e; }
}
.sky-painting {
  position:absolute; inset:0; z-index:-1; overflow:hidden; pointer-events:none;
  background:radial-gradient(ellipse at 50% 35%,#475579,#12152b);
}
.sky-painting::before,.sky-painting::after { content:""; position:absolute; inset:0; }
.sky-painting::before {
  inset:-2%; background:center / cover no-repeat url('../../assets/horizons/ciel.webp');
}
.palier-way .sky-painting::before { filter:hue-rotate(11deg) saturate(.92); }
.sky-painting::after {
  background:linear-gradient(180deg,#07091960,transparent 24% 76%,#060819ac),
    radial-gradient(ellipse 30% 46% at 3% 50%,#06081ae5,transparent),
    radial-gradient(ellipse 34% 48% at 96% 50%,#060819f5,#080b20bc 45%,transparent);
}
.previous-room {
  position:absolute; pointer-events:none; user-select:none;
  top:0; width:27%; height:24%; object-fit:contain; object-position:50% 65%;
  left:var(--echo-x,50%); transform:translateX(-50%); opacity:var(--echo-opacity,0);
  filter:contrast(.83) saturate(.9) brightness(1.09) blur(.55px);
  mask-image:linear-gradient(to bottom,transparent 0%,black 9% 44%,transparent 89%);
}
@media (prefers-reduced-motion:no-preference) {
  .palace-sky:not(.still) .sky-painting::before { animation:sky-breath 46s ease-in-out infinite alternate; }
}
@keyframes sky-breath { from { transform:translate(-1%,.45%); } to { transform:translate(1%,-.45%); } }
/* One render surface. Only the controls occupy the old grid tracks. */
.hud-toggle {
  position:absolute; z-index:11; top:clamp(.75rem,2.2vh,1.9rem); right:1.55vw; width:38px; height:38px;
  padding:0; border:1px solid #e8c99666; border-radius:50%; background:#090c1b66; color:#f8dfaf; cursor:pointer;
}
.hud-toggle svg { position:static; width:21px; height:21px; vertical-align:middle; }
.hud-toggle svg path { stroke:currentColor; stroke-width:1.5; opacity:1; }
.hud-toggle:hover,.hud-toggle:focus-visible { background:#151426; outline:1px solid #eccb88; }
.palace-sky.nocturne-way > header { padding-inline-end:54px; }
.map-only > header,.map-only > .nocturne-party,.map-only > .route-preview,.map-only .orbit-controls { visibility:hidden; }
.map-only .hud-toggle:not(:hover):not(:focus-visible) { opacity:.18; }
.palace-sky .tools :deep(.hall-more) { position:relative; }
.palace-sky .tools :deep(.hall-more summary) {
  cursor:pointer; padding:9px 10px; white-space:nowrap; list-style:none; color:#f4e8d2; font:500 13px/1.3 system-ui;
}
.palace-sky .tools :deep(.hall-more summary::after) { content:'⌄'; margin-left:7px; color:#e7bf83; }
.palace-sky .tools :deep(.hall-more summary b) { color:#f2d594; font-weight:600; }
.palace-sky .tools :deep(.hall-popover) {
  position:absolute; top:calc(100% + .4rem); right:0; z-index:15; padding:8px;
  background:#0b0d1afa; border:1px solid #b7996559; box-shadow:0 12px 30px #0405158c;
  display:grid; gap:4px; min-width:190px;
}
.palace-sky .tools :deep(.hall-popover > *) { justify-self:stretch; }
.palace-sky .tools :deep(.hall-popover .room-modifiers) { min-width:230px; }
.palace-sky .tools :deep(.hall-popover .session-menu__panel) { right:0; }
@media (max-width:960px),(max-height:519px) {
  .palace-sky.nocturne-way .graph :deep(.rce-root) {
    mask-image:radial-gradient(ellipse 50% 50% at center,black 60%,transparent);
  }
  .palace-sky .tools :deep(.hall-more:first-child .hall-popover) { right:auto; left:0; }
}
@media (min-width:961px) and (min-height:520px) {
  .nocturne-way.palace-sky {
    padding:clamp(16px,2.2vh,28px) 2.1vw 74px;
    grid-template-columns:clamp(170px,14vw,218px) minmax(0,1fr) clamp(186px,15vw,272px);
  }
  .nocturne-way.palace-sky > .board-layout { position:absolute; inset:0; grid-area:auto; z-index:0; }
  /* The Hall renderer reads this on its first resize, while the map is still loading. */
  .nocturne-way.palace-sky.hall-way .graph,
  .nocturne-way.palace-sky .graph[data-renderer="diorama"] { --full-map:1; }
  .nocturne-way.palace-sky .graph :deep(.rce-root--grey) { opacity:.32; }
  .nocturne-way.palace-sky .graph .view :deep(canvas) { filter:none; }
  .nocturne-way.palace-sky .sky-painting::after {
    background:linear-gradient(#050818c9,transparent 19% 73%,#040513eb),
      radial-gradient(ellipse 32% 49% at 0% 50%,#06091ae8 22%,transparent),
      radial-gradient(ellipse 33% 48% at 100% 50%,#070917f5 26%,transparent);
  }
  .palace-sky.nocturne-way > header { align-items:start; pointer-events:none; text-shadow:0 2px 6px #060718; }
  .nocturne-way.palace-sky header h1 { font-size:clamp(26px,2.2vw,40px); }
  .nocturne-way.palace-sky header p { letter-spacing:.23em; }
  .palace-sky .tools { pointer-events:auto; gap:clamp(5px,.8vw,16px); }
  .palace-sky .tools :deep([data-map-pause]),.palace-sky .tools :deep(.nocturne-weather) {
    background:none; padding:8px; font-size:13px; font-weight:500; color:#faf0dd;
  }
  .palace-sky .tools :deep(.nocturne-shards) { color:#f5d698; font-size:15px; }
  .palace-sky .tools :deep([data-map-pause]) { order:3; font:500 18px/1 Georgia, serif; }
  .palace-sky .tools :deep(summary:hover),.palace-sky .tools :deep(button:hover) { color:#ffda90; }
  .palace-sky .nocturne-party,.nocturne-way.palace-sky > .route-preview {
    z-index:3; position:relative; align-self:center; text-shadow:0 1px 5px #010416; background:none;
  }
  .palace-sky .nocturne-party { pointer-events:none; }
  .palace-sky .nocturne-party :deep(button) { pointer-events:auto; }
  .palace-sky .nocturne-party :deep(.nocturne-face) { box-shadow:0 0 0 2px #100f21,0 0 0 3px #d6bd8544,0 6px 15px #01041480; }
  .palace-sky .nocturne-party :deep(.nocturne-hero-line span) { font-size:11px; }
  .nocturne-way.palace-sky > .route-preview {
    padding:0 3px; margin:0; align-self:center; overflow:visible; max-height:none;
  }
  .palace-sky .route-preview > small {
    display:flex; align-items:center; gap:10px; color:#efd3a1; font-size:10px; letter-spacing:.2em;
  }
  .palace-sky .route-preview > small::after {
    content:''; flex:1; height:1px; background:linear-gradient(90deg,#c59e64a1,transparent);
  }
  .palace-sky .route-preview h2 { font-size:clamp(20px,1.6vw,29px); margin:.5rem 0 .65rem; }
  .palace-sky .nocturne-routes { max-height:40vh; overflow:auto; scrollbar-width:thin; }
  .palace-sky .nocturne-routes button { min-height:clamp(49px,7vh,69px); grid-template-columns:2.25rem 1fr auto; padding:6px; }
  .palace-sky .nocturne-routes button::after { content:'›'; color:#ebcd93; font:20px/1 Georgia, serif; }
  .palace-sky .nocturne-routes button strong { font-size:clamp(14px,1vw,18px); }
  .palace-sky .nocturne-routes button small { font-size:12px; color:#c8c8d6; margin-top:4px; }
  .palace-sky .nocturne-routes button:focus-visible { outline-offset:-2px; }
  .palace-sky .nocturne-routes .route-symbol :deep(svg) { height:2.2rem; width:2.2rem; }
  .palace-sky .route-announcement { position:absolute; width:100%; overflow:auto; max-height:16vh; scrollbar-width:thin; }
  .palace-sky .route-announcement.idle { clip-path:inset(50%); width:1px; height:1px; pointer-events:none; }
  .palace-sky .orbit-controls { bottom:clamp(.55rem,2.4vh,1.35rem); left:2vw; align-items:center; gap:2px; }
  .palace-sky .orbit-controls button { background:transparent; min-width:30px; min-height:40px; font:15px Georgia, serif; }
  .palace-sky .orbit-controls button:nth-child(2) { border-right:1px solid #d5b37555; padding-right:14px; margin-right:4px; }
  .palace-sky .orbit-controls button:hover { color:#ffe7b0; background:#0a0c1c80; }
  .palace-sky .previous-room { top:3%; height:21%; width:23%; }
}
@media (min-width:961px) and (max-width:1220px) {
  .palace-sky .orbit-controls button { min-width:26px; padding:4px; font-size:13px; }
  .palace-sky .tools :deep(.hall-more:first-child .hall-popover) { right:auto; left:0; }
}


/* Nocturne HUD: graphite over smoked ink, with no full-canvas filter. */
.nocturne-way { --hud-etching:url('./nocturneEtching.svg'); }
.nocturne-way > header > .room-title,
.nocturne-way > header > .tools,
.nocturne-way.palace-sky > .route-preview,
.nocturne-way .orbit-controls {
  background-size:144px 96px, 100% 100%;
  background-repeat:repeat, no-repeat;
  box-shadow:inset 1px 0 #c6aa7440;
}
.nocturne-way > header > .room-title {
  min-width:0; max-width:100%; pointer-events:none; padding:.32rem .75rem .45rem .45rem;
  background-image:var(--hud-etching),linear-gradient(90deg,#050507f2 0%,#08080de5 70%,#09090e32 100%);
}
.nocturne-way .room-title :deep(.echo-trigger) { pointer-events:auto; }
.nocturne-way > header > .tools {
  background-image:var(--hud-etching),linear-gradient(270deg,#050507ed 0%,#08080ee0 86%,#08080e16 100%);
  border-radius:4px;
}
.nocturne-way.palace-sky > .route-preview {
  background-image:var(--hud-etching),linear-gradient(270deg,#050508f5 0%,#09090eee 72%,#0b0b1366 100%);
  padding-inline:.55rem .4rem; border-radius:3px;
}
.nocturne-way.palace-sky .route-announcement:not(.idle) {
  background:linear-gradient(180deg,#0b0a10fa,#0a0a11e8);
  padding:.42rem .5rem; box-sizing:border-box;
}
.nocturne-way .orbit-controls {
  background-image:var(--hud-etching),linear-gradient(90deg,#050508f5,#08080ee7 78%,#08080e8c);
  border-radius:4px; padding-inline:4px;
}
.nocturne-way .hud-toggle { background:linear-gradient(140deg,#08080aeb,#0c0b14b8); }

</style>
