<script setup lang="ts">
import { companionName } from '../shared/config/palaceHeroNames';
import SessionMenu from "../features/account/components/SessionMenu.vue";
import { computed, defineAsyncComponent, nextTick, onMounted, onUnmounted, ref, watch } from 'vue';
import { paintedLandmark } from '../features/infinite-way/spatial/paintedRoom';
import { createHallDioramaBoard, type DioramaProjection } from '../features/infinite-way/hallDioramaBoard';
import { spatialGeometryFor, type SpatialRoomKey } from '../features/infinite-way/spatial/spatialRoomProfile';
import {
  spatialEncounterArtPoint, spatialRestArtPoint, spatialTrayArtPoint,
} from '../features/infinite-way/palace/spatialReservations';
import { HALL_ROOM_KEY } from '../features/infinite-way/hallDecor';
import { PALIER_ROOM_KEY } from '../features/infinite-way/palierRoomKey';
import { roomVisualProfile } from '../features/infinite-way/roomVisualProfile';
import { keyboardStep, createFormation } from '../features/infinite-way/spatial/explorationControls';
import { createHallSpatialParty } from '../features/infinite-way/spatial/hallSpatialParty';
import {
  findHallSpatialPath, HALL_SPATIAL_DESTINATIONS, HALL_SPATIAL_ENTRY, type HallSpatialPoint,
} from '../features/infinite-way/spatial/hallSpatialNavigation';
import type { TacticalCombatEventDto } from '../features/combat/types/combatContracts';
import type { GroundItemDto, RunDto, RunPartyMemberDto } from '../features/runs/types/runTypes';
import {
  createHallSpatialPreviewApi, hallSpatialPlayback, pointForHallSpatialCell, targetHallSpatialCell,
  type HallSpatialGateView, type HallSpatialIntent, type HallSpatialPreviewView, type HallSpatialRestSite, type HallSpatialRunInfo, type HallSpatialEncounterPreview,
} from '../features/infinite-way/spatial/hallSpatialPreviewApi';
import { createHallSpatialBattleTransport } from '../features/infinite-way/spatial/hallSpatialBattleTransport';
import type { HallSpatialBattleView } from '../features/infinite-way/spatial/hallSpatialPreviewApi';
import type { RewardOfferDto } from '../features/rewards/types/rewardTypes';
import RewardOfferPanel from '../features/rewards/components/RewardOfferPanel.vue';
import { HttpError } from '../shared/api/httpClient';
import hallProfile from '../assets/hall-diorama/hall.spatial.1.json';
import NvHud from '../ui/nocturne/NvHud.vue';
import SpatialCarnet from '../ui/nocturne/SpatialCarnet.vue';
import { heroPortraitForDefinition } from '../features/side-battle/heroPortraits';
import type { PalaceRelationshipFact } from '../features/party/types/playerTypes';
import HallSpatialBroochPanel from '../features/infinite-way/spatial/HallSpatialBroochPanel.vue';
import { allowsPalaceCinematic } from '../features/infinite-way/motionPreference';
import { providePalaceDialogueHistory } from '../features/dialogue/dialogueHistory';
import RoomPassage from '../features/runs/components/RoomPassage.vue';
import HallSpatialRestPanel from '../features/infinite-way/spatial/HallSpatialRestPanel.vue';
import HallServantEvent from '../features/infinite-way/servant/HallServantEvent.vue';
import type { HallServantCue, HallServantReportStage } from '../features/infinite-way/hallServant';
import HallSpatialTrayPanel from '../features/infinite-way/spatial/HallSpatialTrayPanel.vue';
import { isHallSpatialTrayChoice, trayOutcome, trayReceipts, type HallSpatialTrayView } from '../features/infinite-way/spatial/hallSpatialTray';
import HallSpatialGroundLootPanel from '../features/infinite-way/spatial/HallSpatialGroundLootPanel.vue';
import type { HallSpatialGroundLootView } from '../features/infinite-way/spatial/hallSpatialGroundLoot';
import GroundPickupDialog from '../features/runs/components/GroundPickupDialog.vue';
import HallSpatialMerchantSite from '../features/infinite-way/spatial/HallSpatialMerchantSite.vue';
import MerchantPanel from '../features/events/components/MerchantPanel.vue';
import NodeOverlay from '../shared/components/NodeOverlay.vue';
import {
  merchantPresentation, spatialMerchantBuyChoice,
  type HallSpatialMerchantOrder, type HallSpatialMerchantResult, type HallSpatialMerchantView,
} from '../features/infinite-way/spatial/hallSpatialMerchant';
import HallSpatialCachePanel from '../features/infinite-way/spatial/HallSpatialCachePanel.vue';
import { hallCacheCreditPending, type HallSpatialCache, type HallSpatialCachesView } from '../features/infinite-way/spatial/hallSpatialCaches';
import PalaceEcho from '../features/infinite-way/palace/PalaceEcho.vue';
import { type SpatialPalaceLandmark, type SpatialPalaceView } from '../features/infinite-way/spatial/spatialPalaceEcho';
import HallSpatialGatePanel from '../features/infinite-way/spatial/HallSpatialGatePanel.vue';
import HallSpatialEncounterPanel from '../features/infinite-way/spatial/HallSpatialEncounterPanel.vue';
import {
  HALL_BROOCH_TAKE_RADIUS, HALL_BROOCH_TALK_RADIUS, hallBroochNext,
  type HallBroochAction, type HallBroochPlace, type HallBroochStage,
} from '../features/infinite-way/spatial/hallSpatialBrooch';

const HallSideBattle = defineAsyncComponent(() => import('../features/side-battle/HallSideBattle.vue').then(component => component.default));
const props = defineProps<{ shards?: number; facts?: PalaceRelationshipFact[]; runInstanceId?: string; roomCatalogKey?: SpatialRoomKey }>();
const emit = defineEmits<{ activeRoom: [run: RunDto]; profileChanged: [] }>();
const roomKey = props.roomCatalogKey ?? HALL_ROOM_KEY;
const onPalier = roomKey === PALIER_ROOM_KEY;
const geometry = spatialGeometryFor(roomKey);
const entry = geometry
  ? pointForHallSpatialCell({ column: geometry.entry[0]!, row: geometry.entry[1]! }, geometry)
  : HALL_SPATIAL_ENTRY;
const surface = ref<HTMLElement>();
const host = ref<HTMLElement>();
const ready = ref(false);
const unavailable = ref(false);
const walking = ref(false);
const position = ref<HallSpatialPoint>(entry);
const message = ref('Le Hall se charge.');
const activeLabel = ref('');
const query = new URLSearchParams(typeof location === 'undefined' ? '' : location.search);
// Only the authenticated game route passes a Run ID. The detached
// laboratory demo cannot access a traversal via a query parameter.
const runId = props.runInstanceId;
const realRun = runId !== undefined;
const connected = realRun || query.get('serveur') === '1';
const server = connected ? createHallSpatialPreviewApi(runId) : undefined;
const projection = ref<HallSpatialPreviewView>();
const actualRun = ref<HallSpatialRunInfo>();
providePalaceDialogueHistory(computed(() => actualRun.value?.id ?? null), computed(() => actualRun.value?.party[0]?.displayName));
const rest = ref<HallSpatialRestSite>();
const restProjection = ref<DioramaProjection['spatialRest']>();
const restSelected = ref(false);
const restFilm = ref(false);
const restReadFailed = ref(false);
const restError = ref<string>();
const restPoint = computed(() => rest.value ? pointForHallSpatialCell(rest.value.approachCell) : undefined);
const restInRange = computed(() => {
  const snapshot = projection.value;
  const target = restPoint.value;
  const site = rest.value;
  if (walking.value || !snapshot?.hasArrived || !target || !site) return false;
  const at = pointForHallSpatialCell(snapshot.lastReachedCell);
  return Math.hypot(at.x - target.x, at.z - target.z) <= site.range;
});
const scopedBattle = realRun && server ? createHallSpatialBattleTransport(server, () => !closed, view => enterBattle(view, undefined, true)) : undefined;
const combatView = computed(() => scopedBattle?.snapshot.value);
const combatVisible = ref(false);
const rewardVisible = ref(false);
const reward = ref<RewardOfferDto>();
const rewardError = ref<string>();
const runEnded = ref(false);
type GateSite = 'threshold';
type DuelPhase = 'intro' | 'outro' | 'departing' | 'retry' | 'crossing';
const duelPhase = ref<DuelPhase>();
const duelDestination = ref<RunDto>();
const duelDepartureId = ref<string>();
const gate = ref<HallSpatialGateView>();
const gateSelected = ref<GateSite>();
const gateError = ref<string>();
const gateProjection = ref<DioramaProjection['spatialGate']>();
const gateSites = [{ id: 'threshold', name: 'Porte du Palier' }] as const;
const gatePoints = computed(() => gate.value ? gateSites.map(site => {
  const view = gate.value!.threshold;
  return { ...site, range: view.range, approach: pointForHallSpatialCell(view.approachCell) };
}) : []);
const gateTarget = computed(() => gatePoints.value.find(site => site.id === gateSelected.value));
const gateInRange = computed(() => {
  const snapshot = projection.value, target = gateTarget.value;
  if (walking.value || !snapshot?.hasArrived || !target) return false;
  const at = pointForHallSpatialCell(snapshot.lastReachedCell);
  return Math.hypot(at.x - target.approach.x, at.z - target.approach.z) <= target.range;
});
const gateObjective = 'Rejoindre la porte du Palier';
const showingHall = computed(() => !combatVisible.value && !rewardVisible.value && !runEnded.value && !duelPhase.value);
const encounter = ref<HallSpatialEncounterPreview>();
const encounterProjection = ref<DioramaProjection['spatialEncounter']>();
const encounterSelected = ref(false);
const encounterUnavailable = ref(false);
const encounterPoint = computed(() => encounter.value ? pointForHallSpatialCell(encounter.value.approachCell) : undefined);
const encounterInRange = computed(() => {
  const snapshot = projection.value;
  const target = encounterPoint.value;
  const interest = encounter.value;
  if (walking.value || !snapshot?.hasArrived || !target || !interest) return false;
  const at = pointForHallSpatialCell(snapshot.lastReachedCell);
  return Math.hypot(at.x - target.x, at.z - target.z) <= interest.range;
});
const palierScenicSpots = [
  ['tome', 'Près du Tome'], ['west-door', 'Près de la porte ouest'], ['east-door', 'Près de la porte est'],
] as const;
const movementSpots = computed(() => onPalier ? palierScenicSpots.flatMap(([id, label]) => {
  const cell = geometry?.anchors[id];
  return cell ? [{ id, label, point: pointForHallSpatialCell({ column: cell[0]!, row: cell[1]! }, geometry) }] : [];
}) : realRun ? HALL_SPATIAL_DESTINATIONS.filter(spot => spot.id !== 'merchant' && (spot.id !== 'threshold' || !gate.value))
  : HALL_SPATIAL_DESTINATIONS);
const pending = ref(false);
const mustReload = ref(false);
const tray = ref<HallSpatialTrayView>();
const trayProjection = ref<DioramaProjection['spatialTray']>();
const traySelected = ref(false);
const ground = ref<HallSpatialGroundLootView>();
const groundSelected = ref(false);
const groundSwap = ref<GroundItemDto>();
const groundError = ref<string>();
const groundPoint = computed(() => ground.value ? pointForHallSpatialCell(ground.value.approachCell) : undefined);
const groundInRange = computed(() => {
  const snapshot = projection.value, place = groundPoint.value;
  if (!snapshot?.hasArrived || walking.value || !ground.value || !place) return false;
  const at = pointForHallSpatialCell(snapshot.lastReachedCell);
  return Math.hypot(at.x - place.x, at.z - place.z) <= ground.value.range;
});
const dropCandidates = computed(() => {
  const run = actualRun.value?.run;
  const equipped = new Set(run?.party?.members.flatMap(member =>
    member.equipmentLoadout?.map(slot => slot.itemId) ?? []) ?? []);
  return run?.inventoryItems?.filter(item => item.quantity > 0 && !equipped.has(item.id)) ?? [];
});
const trayDialog = ref(false);
const trayError = ref<string>();
const trayReportScene = ref(false);
const trayReportStage = ref<HallServantReportStage>();
const trayPoint = computed(() => tray.value ? pointForHallSpatialCell(tray.value.approachCell) : undefined);
const trayInRange = computed(() => {
  const snapshot = projection.value, target = trayPoint.value, site = tray.value;
  if (walking.value || !snapshot?.hasArrived || !target || !site) return false;
  const at = pointForHallSpatialCell(snapshot.lastReachedCell);
  return Math.hypot(at.x - target.x, at.z - target.z) <= site.range;
});
const trayCue = computed<HallServantCue>(() => {
  const site = tray.value, target = trayPoint.value;
  if (!site || !target) return 'offstage';
  if (trayReportStage.value) return trayReportStage.value;
  if (trayDialog.value && site.state === 'Available') return 'dialogue';
  if (site.state === 'Resolved') return 'offstage';
  return !motionQuery?.matches && site.state === 'Available'
    && Math.hypot(position.value.x - target.x, position.value.z - target.z) <= 3.5 ? 'loop' : 'still';
});
const trayDialogOutcome = computed(() => tray.value ? trayOutcome(tray.value) : null);
const trayEffectReceipts = computed(() => trayReceipts(tray.value));
const counterOpen = computed(() => !onPalier && actualRun.value?.run.spatialMerchantEnabled === true);
const merchant = ref<HallSpatialMerchantView>();
const merchantProjection = ref<DioramaProjection['spatialMerchant']>();
const merchantButton = ref<HTMLButtonElement>();
const merchantSelected = ref(false);
const merchantOpen = ref(false);
const merchantError = ref<string>();
// Keep the full immutable command for an explicit retry. Never create a new
// debit request because a response was delayed or lost.
const merchantAttempt = ref<HallSpatialMerchantOrder>();
const merchantPoint = computed(() => merchant.value ? pointForHallSpatialCell(merchant.value.approachCell) : undefined);
const merchantPanelOffer = computed(() => merchant.value ? merchantPresentation(merchant.value) : undefined);
const merchantLocked = computed(() => merchant.value?.state === 'pending');
function isAtMerchant(site?: HallSpatialMerchantView) {
  const snapshot = projection.value;
  if (walking.value || !snapshot?.hasArrived || !site) return false;
  const at = pointForHallSpatialCell(snapshot.lastReachedCell), point = pointForHallSpatialCell(site.approachCell);
  return Math.hypot(at.x - point.x, at.z - point.z) <= site.range;
}
const merchantAtSite = computed(() => realRun && !onPalier && isAtMerchant(merchant.value));
const merchantReceipt = computed(() => {
  const trade = merchant.value?.lastTrade;
  return trade ? `${trade.action === 'buy' ? 'Achat' : 'Vente'} confirmé${trade.action === 'sell' ? 'e' : ''} · ${trade.price} éclats du Palais. L’échange de cette salle a été effectué.` : undefined;
});
const caches = ref<HallSpatialCachesView>();
const cacheProjection = ref<DioramaProjection['spatialCaches']>();
const cacheSelected = ref<string>();
const cacheError = ref<string>();
const cacheFilm = ref(false);
const cache = computed(() => caches.value?.caches.find(site => site.anchorId === cacheSelected.value));
const cachePoint = computed(() => cache.value ? pointForHallSpatialCell(cache.value.cell) : undefined);
const availableCaches = computed(() => caches.value?.caches.filter(site => site.state === 'Available') ?? []);
const palace = ref<SpatialPalaceView>();
const palaceEcho = ref<InstanceType<typeof PalaceEcho>>();
const palaceOpened = ref(false);
const palaceProjection = ref<DioramaProjection['spatialEcho']>();
const heard = ref<SpatialPalaceLandmark>();
const palaceError = ref<string>();
const palaceSites = computed(() => geometry ? palace.value?.sites.map(site => ({
  id: site.landmark, site, point: pointForHallSpatialCell(site.cell, geometry),
})) ?? [] : []);
const palaceBlocked = computed(() => !showingHall.value || !ready.value
  || !projection.value?.hasArrived || walking.value || restFilm.value || trayDialog.value || !!groundSwap.value || cacheFilm.value || merchantOpen.value || merchantLocked.value);
const drawnAuthoredLandmarks = [
  ['watcher', spatialEncounterArtPoint], ['campfire', spatialRestArtPoint], ['servant', spatialTrayArtPoint],
] as const;
const authoredLandmarks = geometry ? [entry, ...Object.values(geometry.anchors).map(([column, row]) =>
  pointForHallSpatialCell({ column: column!, row: row! }, geometry)),
  ...drawnAuthoredLandmarks.flatMap(([id, offset]) => {
    const cell = geometry.anchors[id];
    return cell ? [offset(pointForHallSpatialCell({ column: cell[0]!, row: cell[1]! }, geometry))] : [];
  }),
] : [];
const spatialLandmarks = computed(() => [
  ...authoredLandmarks, ...palaceSites.value.map(site => site.point),
  ...(groundPoint.value ? [groundPoint.value] : []),
  // Keep the décor's lanes stable when a verified cache is collected.
  ...(caches.value?.caches.map(site => pointForHallSpatialCell(site.cell)) ?? []),
]);
const hasCollectedCaches = computed(() => caches.value?.caches.some(site => site.state === 'Collected') ?? false);
function isCacheInRange(site: HallSpatialCache | undefined) {
  const snapshot = projection.value;
  if (walking.value || !snapshot?.hasArrived || !site) return false;
  const at = pointForHallSpatialCell(snapshot.lastReachedCell), point = pointForHallSpatialCell(site.cell);
  return Math.hypot(at.x - point.x, at.z - point.z) <= site.range;
}
const cacheInRange = computed(() => isCacheInRange(cache.value));
const intercepting = ref(false);
const canOrder = computed(() => !intercepting.value && showingHall.value && ready.value && !restFilm.value && !trayDialog.value && !groundSwap.value && !cacheFilm.value && !palaceOpened.value && !merchantOpen.value && !merchantLocked.value
  && (!connected || (!!projection.value && !pending.value && !mustReload.value)));
const localBrooch = ref<HallBroochStage>('unoffered');
const broochPlace = ref<HallBroochPlace>();
const broochOpened = ref(false);
const markerProjection = ref<DioramaProjection['spatialInterests']>();
const interestNames = { servant: 'La servante', console: 'La console' } as const;
const interestIds = ['servant', 'console'] as const;
const interests = {
  servant: pointForHallSpatialCell({ column: hallProfile.anchors.servant[0]!, row: hallProfile.anchors.servant[1]! }),
  console: pointForHallSpatialCell({ column: hallProfile.anchors.console[0]!, row: hallProfile.anchors.console[1]! }),
};
const broochStage = computed(() => realRun ? undefined : connected ? projection.value?.broochStage : localBrooch.value);
const broochDistance = computed(() => {
  const place = broochPlace.value;
  if (!place || walking.value || (connected && !projection.value?.hasArrived)) return Infinity;
  const at = connected ? pointForHallSpatialCell(projection.value!.lastReachedCell) : position.value;
  return Math.hypot(at.x - interests[place].x, at.z - interests[place].z);
});
const canReadBrooch = computed(() => broochDistance.value <= HALL_BROOCH_TALK_RADIUS);
const canCollectBrooch = computed(() => broochDistance.value <= HALL_BROOCH_TAKE_RADIUS);
let closed = false;
let arrivalCheck: ReturnType<typeof setTimeout> | undefined;
const motionQuery = typeof matchMedia === 'function' ? matchMedia('(prefers-reduced-motion: reduce)') : undefined;
let destination: HallSpatialPoint | undefined;
let board: ReturnType<typeof createHallDioramaBoard> | undefined;
const previewParty = createHallSpatialParty(entry, () => {
  walking.value = false;
  position.value = previewParty.position();
  destination = undefined;
  if (connected) {
    // The animation ending is not an authoritative arrival: read the server.
    clearTimeout(arrivalCheck);
    queueMicrotask(() => { if (!pending.value && !mustReload.value && !closed) void refreshPilot(); });
    return;
  }
  message.value = activeLabel.value ? `Arrivée : ${activeLabel.value}.` : 'Arrivée au point choisi.';
}, realRun ? 1.65 : .84);
const demoParty: readonly RunPartyMemberDto[] = ([
  ['character.player.self', 'Le Porteur'], ['character.mina', 'Mina Rastre'],
  ['character.thomas', 'Satyr Rastre'], ['character.mane', 'Hizumi Mastore'],
] as const).map(([definitionKey, displayName]) => ({
  id: definitionKey, definitionKey, displayName,
  maxVitality: 1, currentVitality: 1, guard: 0, mana: 0, charge: 0,
  isActive: true, isDefeated: false, skills: [],
}));

function explainRequest(error: unknown) {
  if (error instanceof HttpError) {
    if (error.status === 401 || error.status === 403) return 'Connecte-toi au jeu pour reprendre le Hall connecté.';
    if (error.status === 404) return realRun ? 'Cette traversée spatiale est introuvable ou inaccessible.'
      : 'Le pilote connecté n’est pas activé sur ce moteur de jeu.';
  }
  if (error instanceof Error && !(error instanceof TypeError) && !(error instanceof HttpError)) return error.message;
  return 'Le serveur du Hall ne répond pas. Aucun basculement local.';
}

function scheduleArrivalCheck() {
  clearTimeout(arrivalCheck);
  if (!connected || closed || mustReload.value || projection.value?.hasArrived !== false) return;
  const { path, elapsedSeconds } = hallSpatialPlayback(projection.value, geometry);
  const length = path.slice(1).reduce((sum, point, index) => {
    const previous = path[index]!;
    return sum + Math.hypot(point.x - previous.x, point.z - previous.z);
  }, 0);
  arrivalCheck = setTimeout(() => { void refreshPilot(); }, Math.max(150, (length / (projection.value.walk?.speed || 3) - elapsedSeconds) * 1000 + 100));
}

async function intercept(view: HallSpatialPreviewView) {
  if (!server || closed) return;
  intercepting.value = true;
  try {
    await nextTick();
    for (const modal of document.querySelectorAll<HTMLDialogElement>('.hall-preview dialog[open]')) modal.close();
    if (!motionQuery?.matches) await new Promise(resolve => setTimeout(resolve, 980));
    if (closed) return;
    const run = await server.readRun();
    if (closed || run.roomId !== view.roomInstanceId) return;
    if (run.run.activeCombatId || run.run.pendingRewardOfferId) {
      const resumed = await readResumableBattle(run);
      if (resumed && !closed) await enterBattle(resumed, undefined, true);
    } else {
      const fight = await server.startBattle(view, crypto.randomUUID());
      if (!closed) await enterBattle(fight.view, fight.events);
    }
  } catch (error) {
    if (!closed) { mustReload.value = true; message.value = explainRequest(error); }
  } finally { intercepting.value = false; }
}

function acceptProjection(view: HallSpatialPreviewView, label = '', stopped = false) {
  if (view.revision < (projection.value?.revision ?? 0)
    || (view.interactionRevision ?? 0) < (projection.value?.interactionRevision ?? 0)) {
    throw new Error('Cet état du Hall a été dépassé.');
  }
  const playback = hallSpatialPlayback(view, geometry);
  if (stopped && projection.value?.walk) {
    // An acknowledged stop materializes a cell on the previous path. Use the
    // known prefix for the three followers instead of cutting through scenery.
    const last = projection.value.walk.path.findIndex(cell =>
      cell.column === view.lastReachedCell.column && cell.row === view.lastReachedCell.row);
    if (last >= 0) previewParty.restore(hallSpatialPlayback(projection.value, geometry).path.slice(0, last + 1), Infinity);
    else previewParty.restore(playback.path, playback.elapsedSeconds, view.walk?.speed);
  } else {
    previewParty.restore(playback.path, playback.elapsedSeconds, view.walk?.speed);
  }
  projection.value = view;
  if (realRun && view.ambush && !intercepting.value) void intercept(view);
  mustReload.value = false;
  position.value = previewParty.position();
  activeLabel.value = label;
  walking.value = !view.hasArrived;
  destination = walking.value ? playback.path.at(-1) : undefined;
  message.value = stopped ? realRun ? 'Le groupe s’arrête.' : 'Arrêt confirmé par le serveur.'
    : walking.value ? label ? `En route : ${label}…` : realRun ? '' : 'Trajet du serveur en cours…'
      : label ? `Arrivée : ${label}.` : realRun ? '' : 'Position confirmée par le serveur.';
  scheduleArrivalCheck();
  board?.redraw();
}

async function readEncounter(roomId: string) {
  if (!realRun || !server || onPalier) return;
  try {
    const offer = await server.readEncounter(roomId);
    if (!closed && projection.value?.roomInstanceId === roomId) {
      encounter.value = offer?.encounterState &&
        ['Won', 'Defeated', 'Fled'].includes(offer.encounterState) ? undefined : offer;
      encounterUnavailable.value = false;
      applyMotion();
    }
  } catch {
    // Movement remains available; failures never produce a fixture threat.
    if (!closed && projection.value?.roomInstanceId === roomId) encounterUnavailable.value = true;
  }
}
async function readRest(roomId: string) {
  if (!realRun || !server || onPalier) return;
  try {
    const site = await server.readRest(roomId);
    if (!closed && projection.value?.roomInstanceId === roomId
      && (site?.runRevision ?? Infinity) >= (rest.value?.runRevision ?? 0)) {
      rest.value = site;
      restReadFailed.value = false;
      applyMotion();
    }
  } catch {
    // An unavailable camp read must never prevent walking or fake a heal.
    if (!closed) restReadFailed.value = true;
  }
}

async function readGate(roomId: string) {
  if (!realRun || !server || onPalier) return;
  try {
    const view = await server.readGate(roomId);
    if (!closed && projection.value?.roomInstanceId === roomId
      && (view?.runRevision ?? Infinity) >= (gate.value?.runRevision ?? 0)) {
      gate.value = view;
      applyMotion();
    }
  } catch {
    // Movement and optional content are still available if the gate read fails.
  }
}

async function readTray(roomId: string) {
  if (!realRun || !server || onPalier) return;
  try {
    const view = await server.readTray(roomId);
    if (!closed && projection.value?.roomInstanceId === roomId
      && (view?.runRevision ?? Infinity) >= (tray.value?.runRevision ?? 0)) {
      tray.value = view;
      applyMotion();
    }
  } catch {
    // The optional servant can be absent while the real Hall still runs.
  }
}

function selectTray() {
  merchantSelected.value = false;
  cacheSelected.value = undefined;
  groundSelected.value = false;
  encounterSelected.value = restSelected.value = false;
  gateSelected.value = undefined;
  traySelected.value = true;
  trayError.value = undefined;
}

function openTray() {
  if (!traySelected.value || !trayInRange.value || !tray.value || tray.value.state === 'Busy' || !canOrder.value) return;
  trayReportScene.value = false;
  trayDialog.value = true;
}

function closeTray() {
  if (pending.value) return;
  trayDialog.value = traySelected.value = trayReportScene.value = false;
  trayReportStage.value = undefined;
  void nextTick(() => surface.value?.focus({ preventScroll: true }));
}

async function commitTray(id: string) {
  const view = tray.value, movement = projection.value;
  if (!server || !view || !movement || !trayDialog.value || !trayInRange.value || !isHallSpatialTrayChoice(id)
    || pending.value || mustReload.value || closed || view.state !== 'Available' || !view.encounter.requiresPlayerChoice
    || !view.encounter.choices.some(choice => choice.choiceId === id)) return;
  pending.value = true;
  trayError.value = undefined;
  try {
    const result = await server.chooseTray(movement, view, id, crypto.randomUUID());
    if (closed) return;
    trayReportScene.value = result.status === 'Applied';
    tray.value = result.view;
    adoptRun();
    message.value = 'Le plateau fêlé est résolu.';
    if (gate.value) void readGate(movement.roomInstanceId);
    if (rest.value) void readRest(movement.roomInstanceId);
  } catch (error) {
    if (closed) return;
    try {
      // Read back once after a lost response. The persisted result comes first
      // and the Majordome's arrival is not replayed for an ambiguous choice.
      const current = await server.readRun();
      if (closed) return;
      if (current.roomId !== movement.roomInstanceId) {
        trayDialog.value = false;
        emit('activeRoom', current.run);
        return;
      }
      adoptRun();
      if (current.run.activeCombatId || current.run.pendingRewardOfferId || current.run.status !== 'Active') {
        trayDialog.value = false;
        await restoreRunView();
        return;
      }
      const refreshed = await server.project(current.roomId);
      const persisted = await server.readTray(current.roomId);
      if (closed) return;
      acceptProjection(refreshed);
      trayReportScene.value = false;
      tray.value = persisted;
      if (!persisted || !trayInRange.value || persisted.state === 'Busy') {
        trayDialog.value = false;
        message.value = 'La rencontre n’est plus disponible ici.';
      } else if (persisted.state !== 'Resolved') {
        trayError.value = 'Le choix n’a pas été confirmé. Tu peux le soumettre à nouveau.';
      } else message.value = 'Le choix du plateau fêlé est enregistré.';
    } catch {
      if (!closed) {
        mustReload.value = true;
        trayError.value = explainRequest(error);
      }
    }
  } finally { pending.value = false; }
}

async function readGroundLoot(roomId: string) {
  if (!realRun || !server) return;
  try {
    const view = await server.readGroundLoot(roomId);
    if (!closed && projection.value?.roomInstanceId === roomId
      && (view?.runRevision ?? Infinity) >= (ground.value?.runRevision ?? 0)) ground.value = view;
  } catch { /* Optional overflow is unavailable; walking and combat remain usable. */ }
}

function selectGroundLoot() {
  merchantSelected.value = false;
  cacheSelected.value = undefined;
  encounterSelected.value = restSelected.value = traySelected.value = false;
  gateSelected.value = undefined;
  groundSelected.value = true;
  groundError.value = undefined;
  if (projection.value) void readGroundLoot(projection.value.roomInstanceId);
}

async function collectGroundLoot(itemId: string, heldId?: string) {
  const snapshot = projection.value, pile = ground.value;
  if (!server || !snapshot || !pile || !groundSelected.value || !groundInRange.value
    || pending.value || mustReload.value || closed || (heldId ? groundSwap.value?.id !== itemId : !canOrder.value)) return;
  pending.value = true;
  groundError.value = undefined;
  try {
    const refreshed = await server.readGroundLoot(snapshot.roomInstanceId);
    if (closed) return;
    if (refreshed) ground.value = refreshed;
    if (!refreshed?.items.some(item => item.id === itemId) || !refreshed.canInteract) {
      groundSwap.value = undefined;
      groundError.value = 'Le butin a changé ou n’est plus à portée.';
      return;
    }
    const next = await server.collectGroundLoot(snapshot, refreshed, itemId, crypto.randomUUID(), heldId);
    if (closed) return;
    ground.value = next;
    groundSwap.value = undefined;
    adoptRun();
    message.value = heldId ? 'Objet échangé. L’autre reste récupérable ici.' : 'Objet rangé dans la besace.';
  } catch (error) {
    if (closed) return;
    const code = error instanceof HttpError ? (error.body as { code?: string } | null)?.code : undefined;
    // A conflicting or ambiguous write never causes an automatic retry.
    try {
      const info = await server.readRun();
      if (closed) return;
      if (info.roomKey !== roomKey) { emit('activeRoom', info.run); return; }
      adoptRun();
      await readGroundLoot(snapshot.roomInstanceId);
      if (closed) return;
    } catch { if (!closed) mustReload.value = true; }
    const item = ground.value?.items.find(entry => entry.id === itemId);
    groundSwap.value = code === 'BagFull' && !heldId && !mustReload.value ? item : undefined;
    if (!groundSwap.value) groundError.value = item ? 'Ramassage non confirmé. Aucune action n’a été renvoyée.'
      : 'Le butin au sol a été actualisé.';
  } finally { pending.value = false; }
}

function applyMerchant(view: HallSpatialMerchantView | undefined, roomId: string) {
  if (closed || (projection.value?.roomInstanceId ?? actualRun.value?.roomId) !== roomId) return;
  if (view && view.runRevision < (merchant.value?.runRevision ?? 0)) return;
  merchant.value = view;
  if (view?.state === 'pending' || view?.state === 'traded') merchantAttempt.value = undefined;
  if (!view) merchantOpen.value = merchantSelected.value = false;
  applyMotion();
}

async function readMerchant(roomId: string) {
  if (!realRun || !server || !counterOpen.value) return;
  try { applyMerchant(await server.readMerchant(roomId), roomId); }
  catch { /* Optional merchant reads never invent a shop or block movement. */ }
}

function selectMerchant() {
  cacheSelected.value = gateSelected.value = undefined;
  groundSelected.value = encounterSelected.value = traySelected.value = restSelected.value = false;
  merchantSelected.value = true;
  merchantError.value = undefined;
}
function approachMerchant() {
  if (merchantPoint.value && !merchantAtSite.value) go(merchantPoint.value, 'Le Comptoir');
}
async function openMerchant() {
  const movement = projection.value;
  if (!server || pending.value || mustReload.value || closed) return;
  if (!movement && merchant.value?.state === 'pending') {
    merchantOpen.value = true;
    return;
  }
  if (!movement || !merchantAtSite.value) return;
  pending.value = true;
  merchantError.value = undefined;
  try {
    const view = await server.readMerchant(movement.roomInstanceId);
    if (closed) return;
    applyMerchant(view, movement.roomInstanceId);
    if (!view || (!view.canInteract && view.state !== 'pending') || !isAtMerchant(view)) {
      merchantError.value = 'Le Comptoir n’est pas accessible à cette position.';
      return;
    }
    merchantOpen.value = true;
  } catch (error) {
    if (!closed) merchantError.value = explainRequest(error);
  } finally { pending.value = false; }
}

async function closeMerchant() {
  if (pending.value) return;
  merchantOpen.value = false;
  if (!counterOpen.value) {
    merchantSelected.value = false;
    surface.value?.focus({ preventScroll: true });
    return;
  }
  await nextTick();
  merchantButton.value?.focus({ preventScroll: true });
}

function merchantOutcome(result: HallSpatialMerchantResult, roomId: string) {
  applyMerchant(result.view, roomId);
  adoptRun();
  merchantAttempt.value = undefined;
  if (result.status === 'InsufficientFunds') merchantError.value = 'Solde insuffisant. Aucun échange n’a été effectué.';
  if (result.view.state === 'traded') {
    if (merchantReceipt.value) message.value = merchantReceipt.value;
    void readHallInterests(roomId);
    void readPalace(roomId);
  }
}

async function reconcileMerchant(roomId: string, error: unknown) {
  const ambiguous = !(error instanceof HttpError) || error.status >= 500 || error.status === 408;
  if (!ambiguous) merchantAttempt.value = undefined;
  let found: HallSpatialMerchantView | undefined;
  try {
    found = await server!.readMerchant(roomId);
    if (closed) return;
    applyMerchant(found, roomId);
    if (found?.state === 'traded') {
      // Only a durable server receipt can establish that a trade took place.
      message.value = merchantReceipt.value ?? 'Le Comptoir a enregistré un échange.';
      const run = await server!.readRun();
      if (!closed && run.roomId === roomId) {
        adoptRun();
        if (!projection.value && !run.run.pendingRewardOfferId) await synchronizeMerchantHall(roomId);
      }
      if (!closed && run.roomId !== roomId) emit('activeRoom', run.run);
    } else if (ambiguous && found?.state === 'available' && merchantAttempt.value &&
      found.runRevision !== merchantAttempt.value.expectedRunRevision) {
      // This exact buy/sell can no longer be sent with an old quote or revision.
      merchantAttempt.value = undefined;
    }
  } catch { /* Keep the same request available under an uncertain response. */ }
  if (closed || found?.state === 'traded' || found?.state === 'pending') return;
  merchantError.value = ambiguous
    ? 'Le serveur n’a pas confirmé l’échange. Il n’a pas été renvoyé automatiquement.'
    : error instanceof HttpError && error.status === 409
      ? 'Le Comptoir a changé. Vérifie les conditions avant de confirmer.' : explainRequest(error);
}

async function sendMerchant(order: HallSpatialMerchantOrder) {
  const movement = projection.value;
  if (!server || !movement || !merchantOpen.value || pending.value || closed) return;
  pending.value = true;
  merchantError.value = undefined;
  merchantAttempt.value = order;
  try {
    const outcome = await server.sendMerchantOrder(movement.roomInstanceId, order);
    if (!closed) merchantOutcome(outcome, movement.roomInstanceId);
  } catch (error) {
    if (!closed) await reconcileMerchant(movement.roomInstanceId, error);
  } finally { pending.value = false; }
}

async function chooseMerchant(choiceId: string) {
  const movement = projection.value, shown = merchant.value;
  if (!server || !movement || !shown?.canInteract || shown.state !== 'available' || !merchantAtSite.value
    || !merchantOpen.value || merchantAttempt.value || closed || pending.value) return;
  const buy = choiceId === spatialMerchantBuyChoice;
  const listed = buy ? shown.purchase : shown.sales.find(quote => quote.itemId === choiceId);
  if (!listed) return;
  pending.value = true;
  merchantError.value = undefined;
  let confirmed: HallSpatialMerchantView | undefined;
  try {
    confirmed = await server.readMerchant(movement.roomInstanceId);
    if (closed) return;
    applyMerchant(confirmed, movement.roomInstanceId);
    const quote = buy ? confirmed?.purchase : confirmed?.sales.find(sale => sale.itemId === choiceId);
    if (!confirmed?.canInteract || confirmed.state !== 'available' || confirmed.runRevision !== shown.runRevision
      || quote?.price !== listed.price || quote?.displayName !== listed.displayName
      || (buy && confirmed.purchase?.definitionKey !== shown.purchase?.definitionKey)) {
      merchantError.value = 'Le Comptoir a changé. Vérifie les conditions avant de confirmer.';
      return;
    }
  } catch (error) {
    if (!closed) merchantError.value = explainRequest(error);
    return;
  } finally { pending.value = false; }
  if (!closed && confirmed) await sendMerchant({
    requestId: crypto.randomUUID(), expectedRunRevision: confirmed.runRevision, expectedMovementRevision: movement.revision,
    expectedGeometryRevision: movement.geometryRevision, action: buy ? 'buy' : 'sell',
    ...(buy ? {} : { itemId: choiceId }),
  });
}

function retryMerchant() {
  if (merchantAttempt.value && merchant.value?.state === 'available') void sendMerchant(merchantAttempt.value);
}

async function synchronizeMerchantHall(roomId: string) {
  const view = await server!.openRunSession(roomId);
  if (closed) return;
  acceptProjection(view);
  if (merchantReceipt.value) message.value = merchantReceipt.value;
  applyMotion();
  void readHallInterests(roomId);
  void readPalace(roomId);
}

async function recoverMerchant() {
  const roomId = actualRun.value?.roomId, view = merchant.value;
  if (!server || !roomId || view?.state !== 'pending' || !merchantOpen.value || pending.value || closed) return;
  pending.value = true;
  merchantError.value = undefined;
  try {
    const outcome = await server.recoverMerchant(roomId, view);
    if (!closed) {
      merchantOutcome(outcome, roomId);
      if (outcome.view.state !== 'pending' && !projection.value) await synchronizeMerchantHall(roomId);
    }
  } catch (error) {
    if (!closed) {
      if (merchant.value?.state === 'pending' && !counterOpen.value) {
        // Recovery is idempotent. Keep the attempt ID even if the shop now returns 404.
        merchantError.value = 'Confirmation indisponible. Vérifie à nouveau cet échange.';
      } else if (merchant.value?.state === 'pending') await reconcileMerchant(roomId, error);
      else {
        mustReload.value = true;
        merchantError.value = 'L’état du Comptoir a été retrouvé, mais le Hall doit être resynchronisé.';
      }
    }
  } finally { pending.value = false; }
}

async function readCaches(roomId: string) {
  if (!realRun || !server || onPalier) return;
  try {
    const view = await server.readCaches(roomId);
    if (!closed && projection.value?.roomInstanceId === roomId
      && (view?.runRevision ?? Infinity) >= (caches.value?.runRevision ?? 0)) {
      caches.value = view;
      applyMotion();
    }
  } catch {
    // The optional field treasures must not block exploration.
  }
}

function selectCache(anchorId: string) {
  merchantSelected.value = false;
  encounterSelected.value = restSelected.value = traySelected.value = groundSelected.value = false;
  gateSelected.value = undefined;
  cacheSelected.value = anchorId;
  cacheError.value = undefined;
}

function approachCache() {
  const point = cachePoint.value;
  if (point && cache.value?.state === 'Available' && !cacheInRange.value) go(point, 'Éclats du Palais');
}

function refreshAfterCache(roomId: string) {
  if (gate.value) void readGate(roomId);
  if (rest.value) void readRest(roomId);
  if (tray.value) void readTray(roomId);
  if (ground.value) void readGroundLoot(roomId);
}

async function collectCache() {
  const movement = projection.value, selected = cache.value;
  if (!server || !movement || !selected || selected.state !== 'Available' || !cacheInRange.value || !canOrder.value || closed) return;
  pending.value = true;
  cacheError.value = undefined;
  try {
    // An optional action elsewhere can change the Run revision without moving
    // the group. Re-read the same cache and authoritative radius before sending.
    const live = await server.readCaches(movement.roomInstanceId);
    if (closed) return;
    if (live) { caches.value = live; applyMotion(); }
    const current = live?.caches.find(site => site.anchorId === selected.anchorId);
    if (current?.state === 'Collected') { message.value = hallCacheCreditPending; return; }
    if (!live || !current || !isCacheInRange(current)) {
      cacheError.value = 'La cache n’est plus disponible à cet emplacement.';
      return;
    }
    const receipt = await server.collectCache(movement, live, current.anchorId, crypto.randomUUID());
    if (closed) return;
    caches.value = receipt.view;
    adoptRun();
    message.value = hallCacheCreditPending;
    applyMotion();
    refreshAfterCache(movement.roomInstanceId);
    if (receipt.status === 'Applied' && allowsPalaceCinematic()) cacheFilm.value = true;
  } catch (error) {
    if (closed) return;
    try {
      // If the connection dropped after applying the command, only re-read.
      // Keep credit explicitly unconfirmed, and do not replay Mina’s scene.
      const current = await server.readRun();
      if (closed) return;
      if (current.roomId !== movement.roomInstanceId) { emit('activeRoom', current.run); return; }
      if (current.run.activeCombatId || current.run.pendingRewardOfferId || current.run.status !== 'Active') {
        await restoreRunView();
        return;
      }
      adoptRun();
      const position = await server.project(current.roomId);
      const persisted = await server.readCaches(current.roomId);
      if (closed) return;
      acceptProjection(position);
      caches.value = persisted;
      applyMotion();
      if (persisted?.caches.find(site => site.anchorId === selected.anchorId)?.state === 'Collected') {
        message.value = hallCacheCreditPending;
        refreshAfterCache(current.roomId);
      } else cacheError.value = 'Le ramassage n’a pas été confirmé. L’action n’a pas été renvoyée.';
    } catch {
      if (!closed) { mustReload.value = true; cacheError.value = explainRequest(error); }
    }
  } finally { pending.value = false; }
}

function showPalace(view: SpatialPalaceView | undefined, roomId: string) {
  if (closed || projection.value?.roomInstanceId !== roomId
    || (view && view.runRevision < (palace.value?.runRevision ?? 0))) return;
  palace.value = view;
  if (!view) palaceOpened.value = false;
  if (view) adoptRun();
  applyMotion();
}

async function readPalace(roomId: string) {
  if (!realRun || !server) return;
  try {
    showPalace(await server.readPalace(roomId), roomId);
  } catch {
    // Unavailable content never falls back to the legacy offer list.
    showPalace(undefined, roomId);
  }
}

async function reconcilePalace(movement: HallSpatialPreviewView) {
  const current = await server!.readRun();
  if (closed) return false;
  if (current.roomId !== movement.roomInstanceId) {
    emit('activeRoom', current.run);
    return false;
  }
  if (current.run.activeCombatId || current.run.pendingRewardOfferId || current.run.status !== 'Active') {
    await restoreRunView();
    return false;
  }
  adoptRun();
  const actual = await server!.project(current.roomId);
  const journal = await server!.readPalace(current.roomId);
  if (closed) return false;
  acceptProjection(actual);
  showPalace(journal, current.roomId);
  return true;
}

// Only the authoritative completed path may unlock a discovery. Never open a modal
// or pick a narrative choice on the player's behalf.
const attempted = new Set<string>();
async function listen() {
  const view = palace.value, movement = projection.value;
  if (!view || !server || !movement?.hasArrived || movement.ambush || !canOrder.value ||
      palaceBlocked.value || palaceOpened.value || closed || !geometry) return;
  const path = movement.walk?.path ?? [movement.lastReachedCell];
  for (const site of view.sites) {
    const key = [movement.roomInstanceId,movement.revision,site.landmark].join('/');
    if (site.discovered || attempted.has(key) || !path.some(cell =>
        Math.hypot(cell.column-site.cell.column,cell.row-site.cell.row)*geometry!.cellSize <= site.range)) continue;
    attempted.add(key);
    pending.value = true;
    try {
      const confirmed = await server.discoverPalace(movement,view,site.landmark,crypto.randomUUID());
      showPalace(confirmed,movement.roomInstanceId);
      if (!closed && showingHall.value && confirmed.sites.some(s => s.landmark === site.landmark && s.discovered)) speak(site.landmark);
      if (gate.value) void readGate(movement.roomInstanceId);
    } catch {
      if (!closed) await readPalace(movement.roomInstanceId);
    } finally { pending.value = false; }
    break;
  }
}
watch([canOrder, palace, projection, palaceBlocked, palaceOpened], listen, {flush:'post'});

const whispers: Record<string, [string,string]> = {
  deuil: ['Laisse les lys ici. Il reviendra les chercher.', 'Alors pourquoi as-tu fermé les volets ?'],
  fete: ['Encore un couvert ? La table est pleine.', 'On ne refuse personne ce soir.'],
  hostile: ['Baisse la voix. Ils nous ont vus.', 'Préviens la garde. Je reste ici.'],
  curieux: ['Tu as vu ce livre dans leurs mains ?', 'Il tournait ses pages tout seul.'],
  bienveillant: ['Garde-leur un peu de pain.', 'Et une place près du feu.'],
  assoupi: ['Doucement… Le Palais vient de s’endormir.', 'Même les horloges se taisent.'],
  oublie: ['À qui appartient cette clé ?', 'Je ne sais même plus ce que j’ouvrais.'],
  melancolique: ['Elle jouait cet air tous les soirs.', 'Je me souviens encore des paroles.'],
  ordinaire: ['Tu as fini ton service ?', 'Il me reste les bougies du grand escalier.'],
};
const nearby = computed(()=>palaceSites.value.find(({point,site}) =>
  !site.discovered && Math.hypot(point.x-position.value.x,point.z-position.value.z) <= site.range));
const spoken = new Set<string>();
let silence: ReturnType<typeof setTimeout>;
watch([nearby,showingHall], ([spot,visible])=>{
  if (!visible) { heard.value=undefined; return; }
  if (spot) speak(spot.id);
});
function speak(id: SpatialPalaceLandmark) {
  if (spoken.has(id)) return;
  spoken.add(id);
  heard.value = id;
  clearTimeout(silence);
  silence = setTimeout(()=>{heard.value=undefined;},4700);
}
const whisper = computed(()=>{
  if (!heard.value || !palace.value) return;
  const pin = palaceProjection.value?.[heard.value];
  const lines = whispers[palace.value.ambience.theme] ?? whispers.ordinaire!;
  return {pin, text: lines[heard.value==='First'?0:1]};
});

async function choosePalace(offerId: string, choiceId: string, requestId: string) {
  const movement = projection.value, displayed = palace.value;
  if (!server || !movement || !displayed || palaceBlocked.value || pending.value || mustReload.value || closed
    || !displayed.ambience.offers.some(offer => offer.id === offerId && offer.choices.some(choice => choice.id === choiceId))) return;
  pending.value = true;
  palaceError.value = undefined;
  try {
    const fresh = await server.readPalace(movement.roomInstanceId);
    if (closed) return;
    showPalace(fresh, movement.roomInstanceId);
    if (!fresh) return;
    // The modal's stable request ID belongs to the revision shown when the
    // player chose. Don't turn a consent for old content into a new mutation.
    if (fresh.runRevision !== displayed.runRevision || !fresh.ambience.offers.some(offer =>
      offer.id === offerId && offer.choices.some(choice => choice.id === choiceId))) {
      palaceError.value = 'L’Écho a changé. Vérifie le nouvel état avant de choisir.';
      return;
    }
    const result = await server.choosePalace(movement, fresh, offerId, choiceId, requestId);
    if (!closed) showPalace(result, movement.roomInstanceId);
  } catch (error) {
    if (closed) return;
    try {
      if (!await reconcilePalace(movement)) return;
      if (palace.value?.runRevision === displayed.runRevision) {
        palaceError.value = 'Le choix n’a pas été confirmé. Aucune action n’a été renvoyée.';
      }
    } catch {
      if (!closed) { mustReload.value = true; palaceError.value = explainRequest(error); }
    }
  } finally { pending.value = false; }
}

async function readHallInterests(roomId: string) {
  await Promise.all([readEncounter(roomId), readRest(roomId), readGate(roomId), readTray(roomId), readGroundLoot(roomId), readCaches(roomId), readMerchant(roomId)]);
}

function selectGate(site: GateSite) {
  merchantSelected.value = false;
  cacheSelected.value = undefined;
  groundSelected.value = false;
  traySelected.value = false;
  encounterSelected.value = restSelected.value = false;
  gateSelected.value = site;
  gateError.value = undefined;
}

function approachGate() {
  const target = gateTarget.value;
  if (target && !gateInRange.value) go(target.approach, target.name);
}

async function readResumableBattle(info: HallSpatialRunInfo) {
  const id = info.run.activeCombatId ?? undefined;
  const watcher = await server!.readBattle(info.roomId, id, 'veilleur-tapis', true);
  if (watcher || !id) return watcher;
  return server!.readBattle(info.roomId, id, 'himlit');
}

async function commitGate() {
  const movement = projection.value, current = gate.value, site = gateSelected.value;
  if (!server || !movement || !current || !site || !gateInRange.value || !canOrder.value || closed) return;
  pending.value = true;
  gateError.value = undefined;
  try {
    const fresh = await server.readGate(movement.roomInstanceId);
    if (!fresh || closed) return;
    gate.value = fresh;
    const started = await server.startBattle(movement, crypto.randomUUID(), 'himlit', fresh.runRevision);
    if (!closed && board && allowsPalaceCinematic() && !motionQuery?.matches) {
      await board.openThreshold();
    }
    if (!closed) await enterBattle(started.view, started.events);
  } catch (error) {
    if (closed) return;
    board?.closeThreshold();
    if (error instanceof HttpError && (error.body as { code?: string } | null)?.code === 'PalierUnavailable') {
      gateError.value = 'Le Palier n’est pas disponible. Aucun duel n’a été engagé.';
      return;
    }
    try {
      // Reconcile via reads only after an uncertain command. A confirmed duel never
      // starts a second time and gets no fresh intro when recovered here.
      const currentRun = await server.readRun();
      if (closed) return;
      if (currentRun.roomKey !== roomKey) { emit('activeRoom', currentRun.run); return; }
      if (currentRun.run.activeCombatId || currentRun.run.pendingRewardOfferId) {
        const battle = await readResumableBattle(currentRun);
        if (!battle) throw new Error('Combat spatial introuvable.');
        if (!closed) await enterBattle(battle, undefined, true);
      } else {
        const refreshed = await server.project(currentRun.roomId);
        if (closed) return;
        adoptRun();
        acceptProjection(refreshed);
        await readGate(currentRun.roomId);
        if (!closed) gateError.value = 'État du seuil vérifié. Aucune action n’a été renvoyée.';
      }
    } catch {
      if (!closed) { mustReload.value = true; gateError.value = explainRequest(error); }
    }
  } finally { pending.value = false; }
}

function finishDuelIntro() {
  if (duelPhase.value !== 'intro') return;
  duelPhase.value = undefined;
  combatVisible.value = true;
}

function playDuelOutro() {
  if (duelPhase.value || combatView.value?.site !== 'himlit' || combatView.value.combat?.status !== 'ScriptedDefeat') return;
  combatVisible.value = false;
  duelPhase.value = 'outro';
}

function finishDuelCrossing() {
  const target = duelDestination.value;
  if (target && !closed) emit('activeRoom', target);
}

async function completeDuelDeparture() {
  const view = combatView.value;
  const retry = duelPhase.value === 'retry';
  if (!server || !view || view.site !== 'himlit' || !['outro', 'retry'].includes(duelPhase.value ?? '') || pending.value) return;
  pending.value = true;
  duelPhase.value = 'departing';
  gateError.value = undefined;
  const confirmDestination = (info: HallSpatialRunInfo, destinationRoomId?: string) => {
    if (info.id !== view.run.id || info.roomKey !== PALIER_ROOM_KEY || info.roomId === view.run.currentRoom.id
      || (destinationRoomId && info.roomId !== destinationRoomId)) return false;
    duelDestination.value = info.run;
    if (allowsPalaceCinematic()) duelPhase.value = 'crossing';
    else finishDuelCrossing();
    return true;
  };
  try {
    if (retry) {
      const existing = await server.readRun();
      if (closed || confirmDestination(existing)) return;
    }
    // A user-triggered retry may reuse this receipt ID. Never send another
    // mutation by itself after a network error or after a reload.
    duelDepartureId.value ??= crypto.randomUUID();
    const receipt = await server.departHimlit(view, duelDepartureId.value);
    const info = await server.readRun();
    if (closed || confirmDestination(info, receipt.destinationRoomId)) return;
    throw new Error('La destination confirmée par le Palais ne correspond pas à la traversée.');
  } catch (error) {
    if (closed) return;
    try {
      const info = await server.readRun();
      if (closed || confirmDestination(info)) return;
    } catch { /* keep the original message */ }
    if (!closed) { gateError.value = explainRequest(error); duelPhase.value = 'retry'; }
  } finally { pending.value = false; }
}

function selectRest() {
  merchantSelected.value = false;
  cacheSelected.value = undefined;
  groundSelected.value = false;
  traySelected.value = false;
  gateSelected.value = undefined;
  encounterSelected.value = false;
  restSelected.value = true;
}

function selectEncounter() {
  merchantSelected.value = false;
  cacheSelected.value = undefined;
  groundSelected.value = false;
  traySelected.value = false;
  gateSelected.value = undefined;
  restSelected.value = false;
  encounterSelected.value = true;
}

function approachRest() {
  if (restPoint.value && restSelected.value && !restInRange.value) go(restPoint.value, 'Feu de camp');
}

async function confirmRest() {
  const movement = projection.value;
  const site = rest.value;
  if (!server || !movement || !site || site.used || !restSelected.value || !restInRange.value || !canOrder.value || closed) return;
  pending.value = true;
  restError.value = undefined;
  try {
    const result = await server.rest(movement, site, crypto.randomUUID());
    if (closed) return;
    rest.value = result.site;
    adoptRun();
    restReadFailed.value = false;
    message.value = 'Repos enregistré. Le feu laisse place aux braises.';
    applyMotion();
    if (gate.value) void readGate(movement.roomInstanceId);
    if (tray.value) void readTray(movement.roomInstanceId);
    if (result.status === 'Rested' && allowsPalaceCinematic()) restFilm.value = true;
    // Un repos confirmé peut faire avancer une histoire de l’Écho sans nouvelle inspection.
    await readPalace(movement.roomInstanceId);
  } catch (error) {
    if (closed) return;
    // Refus et réponse perdue se traitent par une lecture, jamais par un
    // deuxième POST automatique. Si le repos a été accepté, montrer les braises
    // et les PV persistés sans relancer la scène.
    try {
      const info = await server.readRun();
      if (closed) return;
      if (info.roomId !== movement.roomInstanceId) throw new Error('La pièce active a changé.');
      if (info.run.activeCombatId || info.run.pendingRewardOfferId || info.run.status !== 'Active') {
        await restoreRunView();
        return;
      }
      adoptRun();
      const current = await server.project(info.roomId);
      if (closed) return;
      acceptProjection(current);
      await readRest(info.roomId);
      if (restReadFailed.value) throw new Error('Le feu n’a pas pu être vérifié.');
      if (rest.value?.used) {
        message.value = 'Repos déjà enregistré. Le feu laisse place aux braises.';
        await readPalace(info.roomId);
      } else restError.value = 'Le repos n’a pas été confirmé. Tu peux réessayer.';
    } catch {
      if (!closed) {
        restError.value = explainRequest(error);
        mustReload.value = true;
      }
    }
  } finally { pending.value = false; }
}

function approachEncounter() {
  const target = encounterPoint.value;
  if (!target || !encounter.value || !encounterSelected.value || encounterInRange.value) return;
  go(target, encounter.value.displayName);
}

function adoptRun() {
  const run = server?.runInfo();
  if (!run) throw new Error('Le moteur n’a pas confirmé le groupe de cette traversée.');
  if (actualRun.value && actualRun.value.run.revision !== run.run.revision) emit('profileChanged');
  actualRun.value = run;
}

async function displayReward(view: HallSpatialBattleView) {
  rewardVisible.value = true;
  reward.value = undefined;
  rewardError.value = undefined;
  try {
    const offer = await server!.readReward(view);
    if (!closed) reward.value = offer;
  } catch (error) {
    if (!closed) rewardError.value = explainRequest(error);
  }
}

async function enterBattle(view: HallSpatialBattleView, opening?: TacticalCombatEventDto[], skipVerdict = false): Promise<void> {
  merchantSelected.value = merchantOpen.value = false;
  scopedBattle?.open(view, opening);
  adoptRun();
  clearTimeout(arrivalCheck);
  encounterSelected.value = restSelected.value = false;
  gateSelected.value = undefined;
  traySelected.value = trayDialog.value = false;
  groundSelected.value = false;
  groundSwap.value = undefined;
  palaceOpened.value = false;
  cacheSelected.value = undefined;
  mustReload.value = false;
  if (view.site === 'himlit') {
    duelDepartureId.value = undefined;
    if (view.combat?.status === 'ScriptedDefeat') playDuelOutro();
    else if (view.combat && opening && !skipVerdict) duelPhase.value = 'intro';
    else if (view.combat) combatVisible.value = true;
    else throw new Error('Le moteur n’a pas fourni l’état du duel.');
    return;
  }
  if (view.pendingRewardOfferId && (!view.combat || (skipVerdict && view.combat.status !== 'Active'))) {
    combatVisible.value = false;
    await displayReward(view);
  } else if (view.combat) combatVisible.value = true;
  else if (view.encounterState === 'Fled' || view.encounterState === 'Defeated' || view.encounterState === 'Won') await returnToHall();
  else throw new Error('Le moteur n’a pas fourni l’état du combat.');

}

async function restoreRunView() {
  const info = await server!.readRun();
  if (closed) return;
  if (info.roomKey !== roomKey) {
    mustReload.value = true;
    message.value = 'La traversée reprend dans sa salle active…';
    emit('activeRoom', info.run);
    return;
  }
  adoptRun();
  if (!onPalier && !info.run.activeCombatId && info.run.spatialMerchantAttemptId) {
    // Restore the durable intent before synchronizing the movement projection.
    // Generic combat/reward recovery must never handle a Comptoir payment.
    const counter = await server!.readMerchant(info.roomId);
    if (closed) return;
    if (counter?.state === 'pending') {
      if (counter.pendingAttemptId !== info.run.spatialMerchantAttemptId)
        throw new Error('La référence de l’échange a changé. Réessaie de synchroniser.');
      applyMerchant(counter, info.roomId);
      merchantSelected.value = merchantOpen.value = true;
      mustReload.value = false;
      message.value = 'Un échange du Comptoir est en attente de confirmation.';
      return;
    }
    // A companion tab may have completed the transaction between the two reads.
    const current = await server!.readRun();
    if (closed) return;
    if (current.roomId !== info.roomId) { emit('activeRoom', current.run); return; }
    if (current.run.spatialMerchantAttemptId || current.run.pendingRewardOfferId || current.run.activeCombatId)
      throw new Error('La traversée a changé. Réessaie de synchroniser.');
    adoptRun();
  }
  if (info.run.activeCombatId || info.run.pendingRewardOfferId) {

    const battle = await readResumableBattle(info);
    if (!battle) throw new Error('Le moteur n’a pas retrouvé le combat de cette traversée.');
    if (!closed) await enterBattle(battle, undefined, true);
    return;
  }
  if (info.run.status !== 'Active') {
    runEnded.value = true;
    message.value = 'Cette traversée est terminée.';
    return;
  }
  const view = await server!.openRunSession(info.roomId);
  if (!closed) {
    acceptProjection(view);
    if (!view.hasArrived) message.value = 'Trajet repris depuis le serveur…';
    if (onPalier && !board) await mountDiorama();
    applyMotion();
    void readPalace(view.roomInstanceId);
    if (!onPalier) void readHallInterests(view.roomInstanceId);
    else if (info.run.currentRoom?.groundItems?.length) void readGroundLoot(info.roomId);
  }
}

async function refreshPilot() {
  if (!server || pending.value || closed || !showingHall.value) return;
  pending.value = true;
  try {
    const current = projection.value;
    if (realRun && (!current || mustReload.value)) return await restoreRunView();
    const view = await (current ? server.project(current.roomInstanceId) : server.open());
    if (!closed) {
      acceptProjection(view, current ? activeLabel.value : '');
      if (realRun && encounterUnavailable.value) void readEncounter(view.roomInstanceId);
      if (realRun && restReadFailed.value) void readRest(view.roomInstanceId);
      if (!current && !view.hasArrived) message.value = 'Trajet repris depuis le serveur…';
    }
  } catch (error) {
    if (!closed) {
      mustReload.value = true;
      message.value = explainRequest(error);
    }
  } finally { pending.value = false; }
}

async function fightEncounter() {
  const view = projection.value;
  if (!server || !view || !encounter.value?.enabled || !encounterSelected.value || !canOrder.value || !encounterInRange.value) return;
  pending.value = true;
  try {
    const started = await server.startBattle(view, crypto.randomUUID());
    if (!closed) await enterBattle(started.view, started.events);
  } catch (error) {
    if (closed) return;
    try {
      // Only a read after ambiguous starts; never send a second start automatically.
      const current = await server.readRun();
      if (closed) return;
      if (current.run.activeCombatId || current.run.pendingRewardOfferId) {
        const battle = await readResumableBattle(current);
        if (!battle) throw new Error('Combat spatial introuvable.');
        if (!closed) await enterBattle(battle, undefined, true);
      } else {
        adoptRun();
        const currentPosition = await server.project(view.roomInstanceId);
        if (closed) return;
        acceptProjection(currentPosition);
        message.value = 'Le combat n’a pas été engagé. Position resynchronisée.';
      }
    } catch {
      if (!closed) { mustReload.value = true; message.value = explainRequest(error); }
    }
  } finally { pending.value = false; }
}

async function returnToHall() {
  const info = await server!.readRun();
  if (closed) return;
  adoptRun();
  if (info.run.status !== 'Active') {
    combatVisible.value = rewardVisible.value = false;
    runEnded.value = true;
    message.value = 'Cette traversée est terminée.';
    return;
  }
  if (info.run.activeCombatId || info.run.pendingRewardOfferId) throw new Error('Ce combat doit encore être résolu.');
  const view = await server!.project(info.roomId);
  if (closed) return;
  encounterSelected.value = false;
  encounter.value = undefined;
  activeLabel.value = '';
  combatVisible.value = rewardVisible.value = false;
  reward.value = undefined;
  acceptProjection(view);
  message.value = onPalier ? 'Retour au Palier à la position du combat.' : 'Retour au Hall à la position du combat.';
  await nextTick();
  applyMotion();
  void readPalace(info.roomId);
  if (!onPalier) void readHallInterests(info.roomId);
  else {
    void readGroundLoot(info.roomId);
    if (!board) await mountDiorama();
  }
}

async function finishCombat() {
  const view = combatView.value;
  if (!server || !view || view.combat?.status === 'Active' || pending.value) return;
  pending.value = true;
  rewardError.value = undefined;
  try {
    if (view.pendingRewardOfferId) {
      combatVisible.value = false;
      await displayReward(view);
    } else await returnToHall();
  } catch (error) {
    if (!closed) rewardError.value = explainRequest(error);
  } finally { pending.value = false; }
}

async function reloadReward() {
  if (!server || pending.value || !combatView.value) return;
  pending.value = true;
  try {
    const info = await server.readRun();
    if (closed) return;
    if (!info.run.pendingRewardOfferId) { await returnToHall(); return; }
    const current = await server.readBattle(info.roomId, info.run.activeCombatId ?? undefined);
    if (current && !closed) {
      scopedBattle?.open(current);
      await displayReward(current);
    }
  } catch (error) {
    if (!closed) rewardError.value = explainRequest(error);
  } finally { pending.value = false; }
}

async function selectReward(choiceId: string) {
  const view = combatView.value;
  if (!server || !view || !reward.value || !view.pendingRewardOfferId || pending.value || rewardError.value || closed) return;
  pending.value = true;
  try {
    await server.selectReward(view, choiceId, crypto.randomUUID());
    if (!closed) await returnToHall();
  } catch (error) {
    if (!closed) rewardError.value = explainRequest(error);
  } finally { pending.value = false; }
}

async function sendPilotOrder(intent: HallSpatialIntent, label = '') {
  const prior = projection.value;
  if (!server || !prior || !canOrder.value || closed) return;
  pending.value = true;
  try {
    const view = await server.command(prior, crypto.randomUUID(), intent);
    if (closed) return;
    acceptProjection(view, label, !!intent.stopMovementId);
    if (!realRun && walking.value && !motionQuery?.matches) board?.follow?.();
  } catch (error) {
    if (closed) return;
    if (error instanceof HttpError && error.status === 422) {
      message.value = 'Le serveur refuse ce point. Essaie un endroit dégagé.';
      return;
    }
    mustReload.value = true;
    const lostResponse = !(error instanceof HttpError) || error.status === 409 || error.status >= 500;
    if (lostResponse) {
      try {
        const view = await server.project(prior.roomInstanceId);
        if (!closed) {
          acceptProjection(view);
          message.value = 'Position resynchronisée. Aucun ordre n’a été relancé.';
        }
        return;
      } catch (readError) {
        if (!closed) message.value = explainRequest(readError);
        return;
      }
    }
    message.value = explainRequest(error);
  } finally {
    pending.value = false;
    const target = queuedSprint;
    queuedSprint = undefined;
    if(target && !closed && walking.value && canOrder.value) go(target,'',true);
  }
}

function selectInterest(place: HallBroochPlace) {
  broochPlace.value = place;
  broochOpened.value = false;
}
function approachInterest() {
  const place = broochPlace.value;
  if (!place) return;
  broochOpened.value = false;
  go(interests[place], interestNames[place]);
}
async function actOnBrooch(action: HallBroochAction) {
  const stage = broochStage.value;
  const place = broochPlace.value;
  if (!stage || !place || !broochOpened.value || !canReadBrooch.value || !canOrder.value || closed
    || (action === 'take' && !canCollectBrooch.value)) return;
  const next = hallBroochNext(stage, place, action);
  if (!next) return;
  const prior = projection.value;
  if (!connected) {
    localBrooch.value = next;
    return;
  }
  if (!server || !prior || prior.interactionRevision === undefined) return;
  pending.value = true;
  try {
    const view = await server.interact(prior, crypto.randomUUID(), action);
    if (!closed) acceptProjection(view);
  } catch (error) {
    if (closed) return;
    if (error instanceof HttpError && error.status === 422) {
      message.value = 'L’action n’est pas disponible à cet emplacement.';
      return;
    }
    mustReload.value = true;
    if (!(error instanceof HttpError) || error.status === 409 || error.status >= 500) {
      try {
        const view = await server.project(prior.roomInstanceId);
        if (!closed) {
          acceptProjection(view);
          message.value = 'Interaction resynchronisée. Aucun choix n’a été rejoué.';
        }
        return;
      } catch (readError) {
        if (!closed) message.value = explainRequest(readError);
        return;
      }
    }
    message.value = explainRequest(error);
  } finally { pending.value = false; }
}

const arrange = createFormation(1.48);
function frame(dt: number, motion: boolean) {
  // For reduced motion the connected view holds still until a new
  // authoritative projection, rather than jumping ahead of the server.
  const poses = previewParty.frame(connected && !motion ? 0 : dt, connected || motion);
  if (connected && motion && walking.value && poses[0]) {
    const { x, z } = poses[0];
    if (Math.hypot(position.value.x - x, position.value.z - z) >= .25) position.value = { x, z };
  }
  if (realRun && geometry && (motion || !walking.value)) return arrange(poses, motion ? dt : 1, p => !!targetHallSpatialCell(p, geometry));
  return connected && !motion ? poses.map(pose => ({ ...pose, walking: false })) : poses;
}

function restoreVisibility() {
  if (connected && !document.hidden) void refreshPilot();
}

function applyMotion() {
  const offer = encounter.value;
  const approach = encounterPoint.value;
  const camp = rest.value, campApproach = restPoint.value;
  board?.update({
    ...(realRun && actualRun.value ? { ambience: palace.value?.ambience ?? actualRun.value.run.ambience,
      spatialLandmarks: spatialLandmarks.value, spatialEcho: palaceSites.value } : {}),
    ...(realRun && offer && approach ? { spatialEncounter: { id: offer.id, enemyKey: offer.enemyKey, approach } } : {}),
    ...(counterOpen.value && merchant.value && merchantPoint.value ? { spatialMerchant: { id: merchant.value.siteId, approach: merchantPoint.value } } : {}),
    ...(caches.value ? { spatialCaches: availableCaches.value.map(site => ({ id: site.anchorId, point: pointForHallSpatialCell(site.cell) })) } : {}),
    ...(tray.value && trayPoint.value ? { spatialTray: { id: tray.value.siteId, approach: trayPoint.value, cue: trayCue.value } } : {}),
    ...(gate.value ? { spatialGate: gatePoints.value } : {}),
    ...(realRun && camp && campApproach ? { spatialRest: { id: camp.siteId, approach: campApproach, used: camp.used } } : {}),
    party: realRun ? actualRun.value?.party ?? [] : demoParty,
    merchant: !realRun, motion: !motionQuery?.matches, lit: actualRun.value?.lit ?? true,
  });
  scheduleArrivalCheck();
}
watch([trayCue, spatialLandmarks], applyMotion);
function go(point: HallSpatialPoint, label = '', sprint = false) {
  if (!canOrder.value) return;
  if (connected) {
    const target = geometry && targetHallSpatialCell(point, geometry);
    if (target) void sendPilotOrder({ target, ...(sprint ? { sprint } : {}) }, label);
    else message.value = 'Ce point est hors du sol praticable. Essaie un endroit dégagé.';
    return;
  }
  const path = findHallSpatialPath(previewParty.position(), point);
  const target = path?.at(-1);
  if (!path || !target) {
    message.value = 'Ce point est hors du sol praticable. Essaie un endroit dégagé.';
    return;
  }
  activeLabel.value = label;
  walking.value = true;
  destination = target;
  previewParty.move(path);
  if (!realRun && !motionQuery?.matches) board?.preset('follow');
  if (motionQuery?.matches || path.length === 1) previewParty.frame(0, false);
  if (path.length === 1) {
    walking.value = false;
    position.value = previewParty.position();
    destination = undefined;
  }
  if (walking.value) message.value = label ? `En route : ${label}…` : 'Le groupe avance…';
  else if (path.length === 1) message.value = 'Le groupe est déjà là.';
  board?.redraw();
}
function stop() {
  if (!walking.value || !canOrder.value) return;
  if (connected) {
    const movementId = projection.value?.walk?.movementId;
    if (movementId) void sendPilotOrder({ stopMovementId: movementId });
    return;
  }
  previewParty.stop();
  walking.value = false;
  position.value = previewParty.position();
  destination = undefined;
  message.value = 'Le groupe s’arrête.';
  board?.redraw();
}
const observing = ref(false);
let lastStep = -Infinity;
let queuedSprint: HallSpatialPoint | undefined;
function clickFloor(point:HallSpatialPoint,sprint=false) {
  if (realRun) {
    const landmark = paintedLandmark(onPalier,point);
    if (landmark) {
      if (landmark === 'threshold' && gate.value) return approachSite(landmark);
      const spot = movementSpots.value.find(place=>place.id === landmark);
      if (spot) return go(spot.point,spot.label,sprint);
    }
  }
  if (pending.value && sprint && walking.value === false && !focusedSite.value && hudVisible.value) {
    queuedSprint = point;
    return;
  }
  go(point,'',sprint);
}
const overview = ref(true);
function changeView(wide = !overview.value) {
  overview.value = wide;
  board?.preset(wide ? 'wide' : 'follow');
}
function release(event: KeyboardEvent) { if (event.key === 'Tab') observing.value = false; }
function key(event: KeyboardEvent) {
  if (event.defaultPrevented || event.altKey || event.metaKey || event.ctrlKey || !hudVisible.value
    || document.querySelector('dialog[open]') || (event.target instanceof HTMLElement &&
    event.target.closest('input,textarea,select,[contenteditable=true]'))) return;
  if (realRun && event.key.toLowerCase() === 'v' && !event.repeat) { changeView(); event.preventDefault(); return; }
  if (event.key === 'Tab') { observing.value = true; return; }
  if (event.key === 'Escape' || event.code === 'Space') {
    if (event.code === 'Space' && event.target instanceof HTMLButtonElement) return;
    if (walking.value) { stop(); event.preventDefault(); }
    return;
  }
  if (event.key.toLowerCase()==='e' && contextual.value && !event.repeat) {
    event.preventDefault();
    inspectHud(contextual.value.id);
    return;
  }
  const step = keyboardStep(event.key,board?.yaw?.() ?? 0);
  if (!step) return;
  // A focused HUD control owns arrow keys; they must not move the party behind it.
  if (event.target instanceof HTMLElement
    && event.target.closest('[data-orbit-controls] :is(button,a,[role=button])')) return;
  event.preventDefault();
  if (!canOrder.value || event.repeat && performance.now()-lastStep < 175) return;
  lastStep = performance.now();
  const from = previewParty.position();
  const stride = event.repeat ? 1.35 : .75;
  go({ x: from.x + step.x*stride, z: from.z + step.z*stride }, '', event.shiftKey);
}

function showUnavailable() {
  unavailable.value = true;
  ready.value = realRun;
  if (realRun) scheduleArrivalCheck();
  else walking.value = false;
  message.value = 'La scène 3D est indisponible sur cet appareil.';
}

async function mountDiorama() {
  const profile = roomVisualProfile(roomKey).exploration;
  const canvas = host.value, input = surface.value;
  if (board || !canvas || !input || profile.mode !== 'diorama' || closed) return;
  let palierArt: Awaited<ReturnType<NonNullable<typeof profile.loadArt>>> | undefined;
  try {
    if (onPalier && !realRun) {
      palierArt = await profile.loadArt?.();
      if (closed) { palierArt?.dispose(); return; }
      if (!palierArt) throw new Error('Décor du Palier indisponible.');
    }
    board = createHallDioramaBoard(
      canvas, input, realRun ? `architecture-c-${roomKey}` : 'architecture-c-preview',
      result => {
        markerProjection.value = result.spatialInterests;
        encounterProjection.value = result.spatialEncounter;
        restProjection.value = result.spatialRest;
        gateProjection.value = result.spatialGate;
        trayProjection.value = result.spatialTray;
        cacheProjection.value = result.spatialCaches;
        merchantProjection.value = result.spatialMerchant;
        palaceProjection.value = result.spatialEcho;
      }, showUnavailable, true, palierArt,
      () => { ready.value = true; if (!connected) message.value = 'Clique sur le sol ou choisis un repère.'; },
      profile, { painted: realRun, frame, onGround: clickFloor, destination: () => destination, interests: realRun ? undefined : interests },
    );
    applyMotion();
  } catch {
    palierArt?.dispose();
    if (!closed) showUnavailable();
  }
}

onMounted(() => {
  window.addEventListener('keydown', key);
  window.addEventListener('keyup', release);
  if (!onPalier) void mountDiorama();
  motionQuery?.addEventListener('change', applyMotion);
  if (connected) {
    message.value = realRun ? 'Ouverture de la traversée…' : 'Connexion au moteur du Hall…';
    document.addEventListener('visibilitychange', restoreVisibility);
    void refreshPilot();
  }
});
onUnmounted(() => {
  window.removeEventListener('keydown', key);
  window.removeEventListener('keyup', release);
  clearTimeout(guideTimer);
  clearTimeout(silence);
  closed = true;
  clearTimeout(arrivalCheck);
  document.removeEventListener('visibilitychange', restoreVisibility);
  motionQuery?.removeEventListener('change', applyMotion);
  board?.dispose();
});
const carnet = ref<InstanceType<typeof SpatialCarnet>>();
const mood = computed(() => palace.value?.ambience ?? actualRun.value?.run.ambience);
const objective = computed(() => mood.value?.nextStep || (gate.value ? gateObjective : onPalier ? 'Explorer les galeries' : 'Explorer le Hall'));
const heroes = computed(() => (actualRun.value?.party ?? []).map(member => ({
  level: member.combatLevel, id: member.id, name: companionName(member.definitionKey, member.displayName), face: heroPortraitForDefinition(member.definitionKey)?.face ?? '',
  hp: member.currentVitality, maxHp: member.maxVitality, mp: member.mana, maxMp: member.maxMana ?? 0,
})));
type HudPlace = { group:string; approach?:()=>void; id: string; label: string; near: boolean; show: () => void };
const publicPlaces = computed(() => {
  const places: HudPlace[] = [];
  function add(id:string, label:string, near:boolean, show:()=>void, approach?:()=>void, group='Trajets') {
    places.push({id,label,near,show,approach,group:near?'À proximité':group});
  }
  if (counterOpen.value && merchant.value) add('shop','Le Comptoir',merchantAtSite.value,selectMerchant,approachMerchant,'Services');
  if (tray.value) add('tray',tray.value.encounter.title,trayInRange.value,selectTray,()=>trayPoint.value && go(trayPoint.value,'Le plateau fêlé'),'Rencontres');
  if (ground.value?.items.length) add('loot','Butin au sol',groundInRange.value,selectGroundLoot,undefined,'Découvertes');
  if (encounter.value) add('watcher',encounter.value.displayName,encounterInRange.value,selectEncounter,approachEncounter,'Dangers');
  if (rest.value) add('camp',rest.value.used?'Braises':'Feu de camp',restInRange.value,selectRest,approachRest,'Services');
  for(const [index,site] of availableCaches.value.entries())
    if (knownCache(site.cell)) add(site.anchorId,'Cache d’éclats '+(index+1),isCacheInRange(site),()=>selectCache(site.anchorId),approachCache,'Découvertes');
  for(const site of gatePoints.value){
    const at = projection.value?.hasArrived ? pointForHallSpatialCell(projection.value.lastReachedCell) : undefined;
    add(site.id,site.name,!!at && Math.hypot(at.x-site.approach.x, at.z-site.approach.z)<=site.range,()=>selectGate(site.id),approachGate,'Passage');
  }
  for(const spot of movementSpots.value) add(spot.id,spot.label,false,()=>go(spot.point,spot.label));
  add('entry','Revenir à l’entrée',false,()=>go(entry,'Entrée'));
  return places;
});
const hudVisible = computed(()=>!intercepting.value && showingHall.value && !restFilm.value && !trayDialog.value && !groundSwap.value
  && !cacheFilm.value && !merchantOpen.value && !palaceOpened.value);
const focusedSite = computed(()=>merchantSelected.value || traySelected.value || groundSelected.value || encounterSelected.value
  || restSelected.value || gateSelected.value || cacheSelected.value);
const contextual = computed(()=>{
  if(merchantLocked.value && !counterOpen.value) return {id:'recover-trade',label:'Vérifier l’échange'};
  if(mustReload.value) return { id:'sync', label:'Resynchroniser' };
  if(walking.value) return { id:'stop', label:'Arrêter' };
  if(focusedSite.value) return;
  const site = publicPlaces.value.find(p=>p.near);
  return site ? {id:site.id,label:site.label} : undefined;
});
function knownCache(cell:{column:number;row:number}) {
  const point = pointForHallSpatialCell(cell);
  return Math.hypot(position.value.x-point.x,position.value.z-point.z) <= 4;
}
function approachSite(id:string) {
  const place = publicPlaces.value.find(p=>p.id===id);
  if (!place || !canOrder.value) return;
  place.show();
  if (!place.near) place.approach?.();
}
function inspectHud(id:string){
  if (id==='recover-trade' && merchantLocked.value) { merchantOpen.value = true; return; }
  if (id==='sync') { void refreshPilot(); return; }
  if (id==='stop') { stop(); return; }
  publicPlaces.value.find(site=>site.id===id)?.show();
}
function reloadAfterLoadout(){
  mustReload.value = true;
  void refreshPilot();
}
let guideTimer: ReturnType<typeof setTimeout>;
const guided = ref('');
function openHud(key:string){
  if (key==='locate' && gate.value && !mood.value?.nextStep && !unavailable.value) {
    guided.value = 'threshold';
    changeView(true);
    clearTimeout(guideTimer);
    guideTimer = setTimeout(()=>{ guided.value=''; }, 3200);
    return;
  }
  if(key==='locate') key='atlas';
  if(key==='echo' && palace.value && !palaceBlocked.value) palaceEcho.value?.open();
  else carnet.value?.open(key==='echo'?'atlas':key);
}
</script>

<template>
  <main class="hall-preview" :class="{ 'nocturne-ui': realRun, 'hall-painted-reference': realRun && roomKey === HALL_ROOM_KEY }" :data-exploration-mode="realRun ? 'spatial-run' : connected ? 'connected-preview' : 'local-preview'"
    :data-spatial-run-id="actualRun?.id" :data-spatial-room="realRun ? roomKey : undefined">
    <div v-if="intercepting" class="patrol-curtain" role="alert">
      <span>{{ onPalier ? 'Des pages frémissent…' : 'Des pas résonnent…' }}</span>
      <strong>Une patrouille approche</strong>
    </div>
    <template v-if="actualRun && realRun">
      <NvHud v-show="hudVisible" :heroes="heroes" :room="onPalier ? 'Le Palier' : 'Le Hall'"
        :echo-disabled="palaceBlocked || (!!mood && !palace)" :mood="mood ? mood.name + ' · ' + mood.intensity : 'Le Palais'" :shards="shards"
        :quest="onPalier ? 'Le Palier' : 'Le grand escalier'" :goal="objective"
        :quiet="projection?.patrolsRemaining === 0" :places="publicPlaces" :action="contextual" :busy="pending" @inspect="inspectHud" @act="inspectHud"
        @open="openHud" @hero="id => carnet?.open('party',id)" />
      <SpatialCarnet v-if="hudVisible" ref="carnet" @changed="reloadAfterLoadout" :info="actualRun" :facts="facts" :mood="mood" :objective="objective"/>
    </template>
    <header v-if="!realRun || !actualRun" :inert="merchantOpen">
      <RouterLink v-if="realRun" class="spatial-seuil" :to="{ name: 'threshold' }">Retour à l’accueil</RouterLink>
      <p>{{ realRun ? onPalier ? 'Infinite Way · Traversée réelle · Palier spatial' : 'Infinite Way · Traversée réelle · Hall spatial' : 'Infinite Way · Architecture C' }}</p>
      <h1>{{ realRun ? actualRun?.roomName || (onPalier ? 'Le Palier' : 'Le Hall du Palais') : 'Le Hall en marche libre' }}</h1>
      <p v-if="realRun && showingHall">Clique sur le sol pour déplacer le groupe. Tes déplacements sont sauvegardés.</p>
      <p v-if="realRun && showingHall && !gate" class="spatial-exit-note">La sortie vers la salle suivante n’est pas encore accessible.</p>
      <p v-if="!realRun && connected">Pilote connecté. La position et le trajet sont conservés par le serveur, à part des traversées. Pas de combat ni de transaction.</p>
      <p v-else-if="!realRun">Prototype de déplacement. Pas de combat, de transaction ni de sauvegarde sur cet écran.</p>
    </header>
    <section v-show="showingHall" :inert="restFilm || trayDialog || !!groundSwap || cacheFilm || merchantOpen" ref="surface" class="spatial-surface" :data-renderer="unavailable ? 'accessible' : ready ? 'diorama' : 'loading'" :class="{ 'nv-focused': realRun && focusedSite }" tabindex="0" :aria-label="`Carte ${onPalier ? 'du Palier' : 'du Hall'}. Utiliser les flèches pour avancer.`"
      :data-map-view="realRun ? (overview ? 'wide' : 'follow') : undefined" :data-observe="observing" @contextmenu.prevent="stop">
      <div ref="host" class="spatial-canvas" aria-hidden="true" />
      <div v-if="realRun && roomKey === HALL_ROOM_KEY && ready && !unavailable" v-show="hudVisible" class="hall-tableau-edge" aria-hidden="true" />
      <p v-if="!ready" class="spatial-cover">{{ unavailable ? 'Rendu 3D indisponible' : 'La salle se dessine…' }}</p>
      <p v-if="realRun && unavailable" class="spatial-cover">Scène 3D indisponible. Utilisez Observer pour choisir un repère ou les flèches pour marcher.</p>
      <template v-if="ready && broochStage">
        <template v-for="spot in interestIds" :key="spot">
          <button v-if="markerProjection?.[spot]" type="button" class="spatial-interest-marker" data-orbit-controls
            :data-map-interest="spot" :aria-label="`Voir : ${interestNames[spot]}`" :aria-pressed="broochPlace === spot"
            :style="{ left: `${markerProjection[spot]!.x}%`, top: `${markerProjection[spot]!.y}%` }"
            @click.stop="selectInterest(spot)">{{ interestNames[spot] }}</button>
        </template>
        <HallSpatialBroochPanel v-if="broochPlace"
          :place="broochPlace" :stage="broochStage" :opened="broochOpened"
          :can-read="canReadBrooch" :can-collect="canCollectBrooch" :disabled="!canOrder"
          @close="broochPlace = undefined" @approach="approachInterest"
          @read="broochOpened = true" @act="actOnBrooch" />
      </template>
      <template v-if="ready && encounter">
        <button v-if="encounterProjection?.id === encounter.id" type="button" class="spatial-interest-marker spatial-threat-marker" data-orbit-controls
          :data-map-encounter="encounter.id" :aria-label="`Observer : ${encounter.displayName}`" :aria-pressed="encounterSelected"
          :style="{ left: `${encounterProjection.screen.x}%`, top: `${encounterProjection.screen.y}%` }"
          @click.stop="approachSite('watcher')"><span>{{ encounter.displayName }}</span></button>
        <HallSpatialEncounterPanel v-if="encounterSelected" :encounter="encounter" :in-range="encounterInRange" :can-approach="canOrder"
          :can-fight="encounter.enabled && canOrder && encounterInRange"
          @close="encounterSelected = false" @approach="approachEncounter" @fight="fightEncounter" />
      </template>
      <template v-if="ready && rest">
        <button v-if="restProjection?.id === rest.siteId" type="button" class="spatial-interest-marker spatial-camp-marker" data-orbit-controls
          :data-map-rest="rest.siteId" :data-used="rest.used" :aria-pressed="restSelected"
          :style="{ left: `${restProjection.screen.x}%`, top: `${restProjection.screen.y}%` }"
          @click.stop="approachSite('camp')"><span>{{ rest.used ? 'Braises' : 'Feu de camp' }}</span></button>
        <HallSpatialRestPanel v-if="restSelected" :site="rest" :in-range="restInRange" :can-act="canOrder" :error="restError"
          @close="restSelected = false" @approach="approachRest" @rest="confirmRest" />
      </template>
      <template v-if="ready && gate">
        <template v-for="site in gateSites" :key="site.id">
          <button v-if="gateProjection?.[site.id]" type="button" class="spatial-interest-marker" data-orbit-controls
            :data-map-gate-site="site.id" :data-guided="guided===site.id" :aria-pressed="gateSelected === site.id"
            :style="{ left: `${gateProjection[site.id]!.x}%`, top: `${gateProjection[site.id]!.y}%` }"
            @click.stop="approachSite(site.id)"><span>{{ site.name }}</span></button>
        </template>
        <HallSpatialGatePanel v-if="gateSelected" :site="gateSelected" :gate="gate" :in-range="gateInRange"
          :can-act="canOrder" :error="gateError" @close="gateSelected = undefined" @approach="approachGate" @commit="commitGate" />
      </template>
      <template v-if="ready && tray">
        <button v-if="tray.state !== 'Resolved' && trayProjection?.id === tray.siteId" type="button" class="spatial-interest-marker"
          data-orbit-controls :data-map-tray="tray.siteId" :aria-pressed="traySelected"
          :style="{ left: `${trayProjection.screen.x}%`, top: `${trayProjection.screen.y}%` }"
          @click.stop="approachSite('tray')"><span>{{ tray.encounter.title }}</span></button>
        <HallSpatialTrayPanel v-if="traySelected" :view="tray" :in-range="trayInRange" :can-act="canOrder"
          @close="traySelected = false" @approach="trayPoint && go(trayPoint, 'Le plateau fêlé')" @open="openTray" />
      </template>
      <HallSpatialGroundLootPanel v-if="ready && groundSelected && ground" :items="ground.items"
        :can-approach="canOrder" :can-collect="groundInRange && canOrder" :busy="pending" :error="groundError"
        @approach="groundPoint && go(groundPoint, 'Butin au sol')" @collect="collectGroundLoot"
        @close="groundSelected = false" />
      <template v-if="ready && counterOpen && merchant">
        <button v-if="merchantProjection" type="button" class="spatial-interest-marker" data-orbit-controls
          data-map-merchant="comptoir-du-hall" :aria-pressed="merchantSelected"
          :style="{ left: `${merchantProjection.x}%`, top: `${merchantProjection.y}%` }" @click.stop="approachSite('shop')"><span>Le Comptoir</span></button>
        <HallSpatialMerchantSite v-if="merchantSelected" :view="merchant" :in-range="merchantAtSite || (!projection && merchantLocked)"
          :can-approach="canOrder" :busy="pending || mustReload" :error="merchantError"
          @close="merchantSelected = false" @open="openMerchant" @approach="approachMerchant" />
      </template>
      <template v-if="ready && caches">
        <template v-for="(site, index) in availableCaches" :key="site.anchorId">
          <button v-if="knownCache(site.cell) && cacheProjection?.[site.anchorId]" type="button" class="spatial-interest-marker" data-orbit-controls
            :data-map-cache="site.anchorId" :aria-pressed="cacheSelected === site.anchorId" :aria-label="`Cache d’éclats ${index + 1}`"
            :style="{ left: `${cacheProjection[site.anchorId]!.x}%`, top: `${cacheProjection[site.anchorId]!.y}%` }"
            @click.stop="approachSite(site.anchorId)"><span>◇ Éclats au sol</span></button>
        </template>
        <HallSpatialCachePanel v-if="cache" :cache="cache" :in-range="cacheInRange" :can-act="canOrder" :error="cacheError"
          @close="cacheSelected = undefined" @approach="approachCache" @collect="collectCache" />
      </template>
      <div v-if="whisper && hudVisible" class="resident-speech" role="status"
        :style="{left:(whisper.pin?.x ?? 50)+'%',top:(whisper.pin?.y ?? 75)+'%'}">{{ whisper.text }}</div>
      <button v-if="realRun && ready && !unavailable" type="button" class="painted-view" v-show="hudVisible && !focusedSite" :aria-pressed="overview"
        data-orbit-controls title="Changer de vue (V)" @click="changeView()">{{ overview ? 'Suivre le Porteur' : 'Vue d’ensemble' }} · V</button>
      <div v-if="!realRun && !unavailable" class="spatial-orbit" data-orbit-controls aria-label="Caméra">
        <button type="button" aria-label="Tourner à gauche" :disabled="!ready" @click="board?.turn(-1)">↶</button>
        <button type="button" aria-label="Recentrer la caméra" :disabled="!ready" @click="board?.preset('follow')">◎</button>
        <button type="button" aria-label="Tourner à droite" :disabled="!ready" @click="board?.turn(1)">↷</button>
      </div>
    </section>
    <footer v-show="showingHall" :class="{ 'nv-support': realRun && actualRun }" :inert="restFilm || trayDialog || !!groundSwap || cacheFilm || merchantOpen">
      <div class="spatial-actions" aria-label="Trajets accessibles">
        <button type="button" :disabled="!canOrder" @click="go(entry, 'Entrée')">Revenir à l’entrée</button>
        <button v-for="spot in movementSpots" :key="spot.id" type="button" :disabled="!canOrder"
          :data-spatial-anchor="spot.id" @click="go(spot.point, spot.label)">{{ spot.label }}</button>
        <button type="button" :disabled="!walking || !canOrder" @click="stop">Arrêter</button>
        <button v-if="connected && mustReload" type="button" :disabled="pending" @click="refreshPilot">Resynchroniser</button>
      </div>
      <div v-if="ready && broochStage" class="spatial-actions spatial-interests" aria-label="Points d’intérêt">
        <button v-for="spot in interestIds" :key="spot" type="button" :data-spatial-interest="spot"
          :aria-pressed="broochPlace === spot" @click="selectInterest(spot)">{{ interestNames[spot] }}</button>
        <p v-if="broochStage === 'looking' || broochStage === 'found'" class="brooch-objective" aria-live="polite">
          <strong>La broche égarée</strong> · {{ broochStage === 'looking' ? 'Examiner la console' : 'Rapporter la broche à la servante' }}
        </p>
      </div>
      <div v-if="ready && encounter" class="spatial-actions spatial-interests" aria-label="Rencontres visibles">
        <button type="button" :data-spatial-encounter="encounter.id" :aria-pressed="encounterSelected"
          @click="selectEncounter"><span aria-hidden="true">◇ </span>{{ encounter.displayName }}</button>
      </div>
      <p v-else-if="ready && encounterUnavailable" class="threat-unavailable">L’aperçu des rencontres est indisponible. Le groupe peut encore se déplacer.</p>
      <div v-if="ready && counterOpen && merchant" class="spatial-actions spatial-interests" aria-label="Commerce du Hall">
        <button ref="merchantButton" type="button" data-spatial-merchant="comptoir-du-hall" :data-state="merchant.state"
          :aria-pressed="merchantSelected" @click="selectMerchant">Le Comptoir</button>
        <p v-if="merchantLocked" class="brooch-objective" role="status">Un échange est en attente. Consulter le Comptoir pour le vérifier.</p>
      </div>
      <div v-if="ready && rest" class="spatial-actions spatial-interests" aria-label="Haltes du Hall">
        <button type="button" :data-spatial-rest="rest.siteId" :data-used="rest.used" :aria-pressed="restSelected"
          @click="selectRest"><span aria-hidden="true">◇ </span>{{ rest.used ? 'Feu de camp · Braises' : 'Feu de camp' }}</button>
      </div>
      <div v-if="ready && gate" class="spatial-actions spatial-interests" aria-label="Passage vers le Palier" :data-spatial-gate-stage="gate.stage">
        <button v-for="site in gateSites" :key="site.id" type="button" :data-spatial-gate-site="site.id" :aria-pressed="gateSelected === site.id"
          @click="selectGate(site.id)">{{ site.name }}</button>

      </div>
      <div v-if="ready && tray" class="spatial-actions spatial-interests" aria-label="Rencontres du Hall">
        <button type="button" :data-spatial-tray="tray.siteId" :data-state="tray.state" :aria-pressed="traySelected"
          @click="selectTray">{{ tray.encounter.title }}<template v-if="tray.state === 'Resolved'"> · Résolu</template></button>
      </div>
      <div v-if="ready && ground?.items.length" class="spatial-actions spatial-interests" aria-label="Butin au sol">
        <button type="button" :data-spatial-ground="ground.siteId" :aria-pressed="groundSelected"
          @click="selectGroundLoot">Butin au sol · {{ ground.items.length }}</button>
      </div>
      <div v-if="ready && (availableCaches.length || hasCollectedCaches)" class="spatial-actions spatial-interests" aria-label="Éclats au sol">
        <button v-for="(site, index) in availableCaches" :key="site.anchorId" type="button"
          :data-spatial-cache="site.anchorId" :aria-pressed="cacheSelected === site.anchorId" @click="selectCache(site.anchorId)">
          Cache d’éclats {{ index + 1 }} · {{ site.amount }}
        </button>
        <p v-if="hasCollectedCaches" class="brooch-objective" data-spatial-cache-credit="pending">{{ hallCacheCreditPending }}</p>
      </div>
      <div v-if="ready && palace && actualRun" class="spatial-actions spatial-interests" aria-label="Écho du Palais">
        <PalaceEcho ref="palaceEcho" spatial :view="palace.ambience" :members="actualRun.party" :instance="actualRun.roomId"
          :traversal="actualRun.id" :revision="palace.runRevision" :motion="allowsPalaceCinematic()"
          :loading="pending || mustReload" :blocked="palaceBlocked" :error-message="palaceError"
          @visibility="palaceOpened = $event" @decide="choosePalace" />
      </div>
      <p class="spatial-status" aria-live="polite" :data-walking="walking" :data-x="position.x" :data-z="position.z"
        :data-server-room="projection?.roomInstanceId" :data-server-revision="projection?.revision"
        :data-interaction-revision="projection?.interactionRevision" :data-brooch-status="broochStage">
        {{ message }}
      </p>
    </footer>
    <HallServantEvent v-if="trayDialog && tray" data-spatial-tray-dialog spatial :outcome="trayDialogOutcome" :result="tray.result ?? null"
      :busy="pending" :blocked="mustReload" :motion="allowsPalaceCinematic()" :error="trayError" :show-report-scene="trayReportScene"
      :confirmed-receipts="trayEffectReceipts" @close="closeTray" @continue="closeTray" @select="commitTray" @report-stage="trayReportStage = $event" />
    <GroundPickupDialog v-if="groundSwap" class="nocturne-ui" :item="groundSwap" :candidates="dropCandidates" :busy="pending"
      @swap="collectGroundLoot(groundSwap.id, $event)" @leave="groundSwap = undefined" />
    <Teleport to="body">
      <NodeOverlay v-if="merchantOpen && merchant && merchantPanelOffer" nocturne size="merchant"
        :motion="allowsPalaceCinematic()">
        <MerchantPanel spatial :offer="merchantPanelOffer" :motion="allowsPalaceCinematic()" :busy="pending" :error="merchantError"
          :balance="null" :read-only="!counterOpen || merchant.state !== 'available' || !merchant.canInteract || !!merchantAttempt"
          :room-name="actualRun?.roomName ?? undefined" @close="closeMerchant" @select="chooseMerchant">
          <template #receipt>
            <p v-if="merchantReceipt" data-spatial-merchant-receipt role="status">{{ merchantReceipt }}</p>
            <div v-else-if="merchantLocked" aria-live="polite">
              <p>Le paiement est en attente de confirmation. Aucun achat n’est encore affiché comme réussi.</p>
              <button type="button" data-spatial-merchant-recover :disabled="pending" @click="recoverMerchant">Vérifier l’échange</button>
            </div>
            <button v-else-if="merchantAttempt" type="button" data-spatial-merchant-retry :disabled="pending"
              @click="retryMerchant">Réessayer le même échange</button>
          </template>
        </MerchantPanel>
      </NodeOverlay>
    </Teleport>
    <Teleport to="body">
      <RoomPassage v-if="restFilm" class="nocturne-ui" variant="rest" data-spatial-rest-film
        :room-number="actualRun?.run.currentRoomNumber" @finish="restFilm = false" />
      <RoomPassage v-if="cacheFilm" class="nocturne-ui" variant="treasure" data-spatial-cache-film
        :room-number="actualRun?.run.currentRoomNumber" @finish="cacheFilm = false" />
      <RoomPassage v-if="duelPhase === 'intro'" key="spatial-intro" class="nocturne-ui" variant="hall-himlit" data-spatial-duel-intro
        :motion="allowsPalaceCinematic()" :room-number="actualRun?.run.currentRoomNumber" @finish="finishDuelIntro" />
      <RoomPassage v-else-if="duelPhase === 'outro'" key="spatial-outro" class="nocturne-ui" variant="hall-himlit-outro" data-spatial-duel-outro
        :motion="allowsPalaceCinematic()" :room-number="actualRun?.run.currentRoomNumber" @finish="completeDuelDeparture" />
      <div v-else-if="duelPhase === 'departing'" class="spatial-duel-cover" aria-label="Ouverture du passage" role="status" />
      <section v-else-if="duelPhase === 'retry'" class="spatial-duel-cover nocturne-ui" data-spatial-duel-retry aria-label="Reprendre le passage">
        <div class="spatial-interlude">
          <h2>Le passage n’a pas pu être confirmé</h2>
          <p v-if="gateError" role="alert">{{ gateError }}</p>
          <button type="button" autofocus @click="completeDuelDeparture">Réessayer le passage</button>
        </div>
      </section>
      <RoomPassage v-else-if="duelPhase === 'crossing'" key="spatial-crossing" class="nocturne-ui" variant="passage-silent" data-spatial-duel-crossing
        :room-number="duelDestination?.currentRoomNumber" @finish="finishDuelCrossing" />
    </Teleport>
    <HallSideBattle v-if="combatVisible && combatView && scopedBattle" :key="combatView.combatId"
      :transport="scopedBattle.transport" :run-id="combatView.run.id" :room="combatView.run.currentRoom"
      :room-name="combatView.run.currentRoom.catalogName ?? undefined"
      :palace-theme="combatView.run.ambience?.theme" :motion="!motionQuery?.matches" @finished="finishCombat" @scripted-defeat="playDuelOutro">
      <template #session><SessionMenu inline /></template>
      <template v-if="rewardError" #verdict-extra><p role="alert">{{ rewardError }}</p></template>
    </HallSideBattle>
    <section v-if="rewardVisible" class="spatial-interlude" data-spatial-reward aria-label="Butin au sol">
      <RewardOfferPanel v-if="reward" :offer="reward" :is-loading="pending || !!rewardError"
        :error-message="rewardError" @select-reward="selectReward" />
      <p v-else-if="!rewardError" role="status">Le Palais rassemble le butin…</p>
      <p v-if="!reward && rewardError" role="alert">{{ rewardError }}</p>
      <button v-if="rewardError" type="button" :disabled="pending" @click="reloadReward">Vérifier le butin</button>
    </section>
    <section v-if="runEnded" class="spatial-interlude" data-spatial-run-ended>
      <h2>Traversée terminée</h2>
      <p>Cette partie ne peut plus avancer dans le Hall.</p>
    </section>
  </main>
</template>

<style src="../features/infinite-way/spatial/paintedRoom.css"></style>
<style scoped>
.spatial-duel-cover { position:fixed; inset:0; z-index:8999; display:grid; place-items:center; background:#000; }
.spatial-exit-note { font-size: .85rem; opacity: .8; }
.spatial-seuil { color: #e4be8b; display: inline-block; font-size: .85rem; margin-bottom: .35rem; }
.spatial-interlude { max-width:76rem; margin:1.75rem auto; padding:1rem; }
.hall-preview { min-height:100dvh; display:grid; grid-template-rows:auto minmax(350px,1fr) auto; gap:.65rem; padding:clamp(.65rem,2vw,1.5rem); background:#100b1b; color:#f8e9d8; }
header h1 { margin:.12em 0; font:500 clamp(1.7rem,4vw,2.7rem)/1.15 Georgia,serif; }
header p { margin:0; color:#d5c6e1; }
header p:first-child { color:#e4be8b; letter-spacing:.12em; font-size:.78rem; }
.spatial-party { display:flex; flex-wrap:wrap; gap:.3rem .6rem; list-style:none; margin:.42rem 0 0; padding:0; }
.spatial-party li { display:flex; align-items:baseline; gap:.4rem; border-inline-start:1px solid #97774e; padding:.13rem .5rem; background:#221831; }
.spatial-party strong { color:#f8e9d8; font:500 .9rem Georgia,serif; }
.spatial-party small { color:#d5c6e1; font-size:.73rem; white-space:nowrap; }
.spatial-surface { position:relative; isolation:isolate; display:grid; min-width:0; min-height:0; overflow:hidden; border:1px solid #695776; border-radius:.9rem; background:radial-gradient(ellipse at 50% 45%,#30223c,#0c0914 85%); touch-action:none; }
.spatial-surface:focus-visible { outline:2px solid #e4be8b; outline-offset:3px; }
.spatial-canvas { position:absolute; inset:0; }
.spatial-canvas :deep(canvas) { width:100%; height:100%; display:block; cursor:crosshair; }
.spatial-cover { place-self:center; color:#e4be8b; }
.spatial-interest-marker { position:absolute; transform:translate(-50%,-100%); z-index:1; white-space:nowrap; font-size:.8rem; }
.spatial-threat-marker { background:#21192cde; border-color:#97774e; color:#f1d4a9; }
.threat-unavailable { color:#c6b7cd; margin:.4rem 0 0; font-size:.8rem; }
.spatial-interests { margin-top:.4rem; align-items:center; }
.spatial-interests button[aria-pressed=true],.spatial-interest-marker[aria-pressed=true] { border-color:#e4be8b; }
.brooch-objective { color:#e4be8b; margin:0 .2rem; }
.spatial-orbit { position:absolute; right:.7rem; bottom:.7rem; display:flex; gap:.4rem; }
.spatial-actions { display:flex; flex-wrap:wrap; gap:.5rem; }
button { min-height:44px; min-width:44px; border:1px solid #705d83; border-radius:.6rem; padding:.45rem .65rem; background:#221831; color:#f8e9d8; font:inherit; }
button:hover:not(:disabled),button:focus-visible { border-color:#e4be8b; }
button:disabled { opacity:.58; }
.spatial-status { min-height:1.55em; margin:.4rem 0 0; color:#e4be8b; }
@media (max-width:560px) { .hall-preview { grid-template-rows:auto minmax(310px,1fr) auto; } }
</style>
