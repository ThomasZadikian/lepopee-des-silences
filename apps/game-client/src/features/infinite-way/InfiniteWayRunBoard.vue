<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import type { NodeDto, RoomDto, ThresholdLanternDto } from '../runs/types/runTypes';
import type { createHallBoard } from './hallBoard';
import { HALL_DECOR_ASPECT, HALL_ROOM_KEY, hallDoorAnchors, projectHallDoorX } from './hallDecor';
import { hallMoteSeeds } from './hallMotes';
import { isDeveloperIslandRoom } from './islandDecor';
import IslandScenerySvg from './IslandScenerySvg.vue';
import { HALL_ADVANCE_MS, HALL_DOOR_THRESHOLD_Y, HALL_VANISHING_POINT, hallCameraFor, hallRoutePath, projectHallStop } from './hallPerspective';

const props = withDefaults(defineProps<{ room: RoomDto; busy: boolean; vitality?: number; roomNumber?: number; showMenuControls?: boolean; thresholdLantern?: ThresholdLanternDto | null; lanternError?: string | null }>(), { showMenuControls: true });
const emit = defineEmits<{ enter: [nodeId: string]; exit: [nodeId: string]; laws: []; compareLoot: [itemId: string]; motion: [enabled: boolean]; illuminate: [nodeId: string] }>();
const labels: Record<string, [string, string, string]> = {
  Entry: ['Entrée', '◇', 'hall-entree'], Exit: ['Porte', '◇', 'hall-sortie'],
  Combat: ['Combat', '✷', 'veilleur'], Elite: ['Élite', '✷', 'veilleur'], Rare: ['Rencontre rare', '✹', 'veilleur'],
  RoomBoss: ['Gardien', '✷', 'veilleur'], FinalBoss: ['Gardien final', '✷', 'veilleur'],
  Item: ['Objet', '✦', 'salon'], Rest: ['Repos', '◔', 'the'], Npc: ['Rencontre', '◈', 'majordome'],
  Merchant: ['Marchand', '¤', 'majordome'], Curse: ['Malédiction', '✧', 'tapis'], Memory: ['Mémoire', '▤', 'registre'],
};
type Plotted = { id: string; x: number; y: number; miniatureScale?: number; door?: boolean; asset: string; name: string; glyph: string; node?: NodeDto };
const motionKey = 'leds.infinite-way.hall.motion';
const motion = ref(true);
const isHall = computed(() => props.room.catalogRoomKey === HALL_ROOM_KEY);
const isIsland = computed(() => isDeveloperIslandRoom(props.room.catalogRoomKey));
const usesPerspective = computed(() => isHall.value || isIsland.value);
const previewId = computed(() => isIsland.value ? 'island-route-preview' : 'hall-route-preview');
const hovered = ref<string | null>(null);
const lanternAiming = ref(false);
const lanternAttempted = ref(false);
const lanternEligible = computed(() => new Set(props.thresholdLantern?.eligibleBranchNodeIds ?? []));
const lanternRevealedIds = computed(() => new Set(props.thresholdLantern?.revealedNodeIds ?? []));
const hasLanternResult = computed(() => (props.thresholdLantern?.revealedNodeIds.length ?? 0) > 0);
const combatTiers: Record<string, string> = {
  Calme: 'Calme', Tendu: 'Tendu', Dangereux: 'Dangereux', Perilleux: 'Périlleux', Fatal: 'Fatal',
};
function riskLabel(node: NodeDto) {
  return node.combatRiskTier ? `Risque : ${combatTiers[node.combatRiskTier] ?? 'non classé'}` : 'Pas de risque de combat classé';
}
const focused = ref<string | null>(null);
const intent = ref<'pointer' | 'keyboard'>('pointer');
const advance = ref<{ id: string; roomId: string; committed: boolean } | null>(null);
let advanceTimer: ReturnType<typeof setTimeout> | undefined;
const hallHints: Record<string, string> = {
  Rest: 'Une halte pour reprendre des forces.',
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
const renderer = ref('flat');
const canvasAspect = ref(HALL_DECOR_ASPECT);
let canvasResize: ResizeObserver | undefined;
const canonicalDoors = computed(() => hallDoorAnchors(props.room.nodes));
let preference: MediaQueryList | undefined;
let manual = false;
let scene: ReturnType<typeof createHallBoard> | undefined;
let generation = 0;
const flatMotes = hallMoteSeeds(23);
const start: Plotted = { id: 'start', x: 50, y: 90, asset: 'hall-entree', name: 'Entrée', glyph: '◇' };

function display(node: NodeDto) {
  const [name, glyph, asset] = labels[node.type] ?? ['Événement', '◇', 'registre'];
  if (node.type === 'Exit') return [node.exitDestinationDisplayName ?? 'Poursuivre', glyph, asset];
  if (isIsland.value) {
    if (node.type === 'Npc') return [node.row === 0 ? 'La Gardienne du Phare' : name, glyph, 'island-keeper'];
    if (node.type === 'Merchant') return [name, glyph, 'island-stall'];
    if (node.type === 'Combat') return [name, glyph, 'training-dummy'];
    if (node.type === 'Elite' || node.type === 'RoomBoss') return [name, glyph, 'training-warden'];
    if (node.type === 'Rare') return [name, glyph, 'training-dummy'];
  }
  if (isHall.value && node.type === 'Merchant') return [name, glyph, 'marchand'];
  if (isHall.value && node.type === 'RoomBoss') return [name, glyph, 'viper'];
  if (isHall.value && node.type === 'Combat' && node.row === 0) return [name, glyph, 'sentinelle'];
  if (node.type === 'Npc' && node.row === 0 && isHall.value)
    return ['Majordome', glyph, asset];
  return [name, glyph, asset];
}

const lastRow = computed(() => Math.max(...props.room.nodes.map(node => node.row), 0));
const plotted = computed(() => {
  const maximum = lastRow.value;
  const rows = new Map<number, NodeDto[]>();
  for (const node of props.room.nodes) {
    if (!rows.has(node.row)) rows.set(node.row, []);
    rows.get(node.row)?.push(node);
  }
  return [usesPerspective.value ? { ...start, y: 92, miniatureScale: 1.08 } : start, ...Array.from(rows.entries()).flatMap(([row, nodes]) =>
    nodes.sort((a, b) => a.lane - b.lane).map((node, slot): Plotted => {
      const [name, glyph, asset] = display(node);
      const position = usesPerspective.value
        ? projectHallStop(slot, nodes.length, row, maximum)
        : { x: (slot + .5) * 100 / nodes.length, y: 72 - row * 60 / Math.max(1, maximum) };
      const door = usesPerspective.value && node.type === 'Exit';
      return { id: node.id, ...position, ...(door && { x: projectHallDoorX(position.x, canvasAspect.value), y: HALL_DOOR_THRESHOLD_Y, door }),
        name: name ?? '', glyph: glyph ?? '◇', asset: asset ?? 'registre', node };
    }))];
});
const doors = computed(() => plotted.value.filter(point => point.door));
const lanternBranch = computed(() => plotted.value.find(point => point.id === props.thresholdLantern?.revealedBranchNodeId));
const lanternForecast = computed(() => plotted.value.flatMap(point =>
  point.node && lanternRevealedIds.value.has(point.id) ? [{ point, risk: riskLabel(point.node) }] : []));
const flatLanding = computed(() => {
  const anchors = doors.value.map(door => door.x);
  const a = Math.min(50, ...anchors) - 5, b = Math.max(50, ...anchors) + 5;
  const y = HALL_DOOR_THRESHOLD_Y;
  return `M ${a} ${y} H ${b} L ${b + 3} 51 H ${a - 3} Z M ${a - 1} 44 H ${b + 1}
    M ${a - 1.8} 47 H ${b + 1.8} M ${a - 2.7} 50 H ${b + 2.7}`;
});
const reachable = computed(() => new Set(props.room.availableNodes.map(node => node.id)));
const passed = computed(() => new Set(['start', ...props.room.nodes.filter(node =>
  node.state === 'Resolved' || node.state === 'Selected').map(node => node.id)]));
const current = computed(() => props.room.nodes.filter(node => passed.value.has(node.id))
  .reduce<NodeDto | undefined>((a, n) => !a || n.row > a.row ? n : a, undefined)?.id ?? 'start');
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
  return usesPerspective.value && (!props.busy || advance.value) && id && reachable.value.has(id)
    ? plotted.value.find(point => point.id === id) : undefined;
});
const previewSteps = computed(() => ancestry.value.filter(edge => edge.from.id === previewPoint.value?.id)
  .map(edge => edge.to));
const previewIds = computed(() => new Set(previewSteps.value.map(step => step.id)));
function inspect(id: string, method: 'pointer' | 'keyboard') {
  intent.value = method;
  if (method === 'pointer') hovered.value = id;
  else focused.value = id;
}
function resetPreview() {
  hovered.value = focused.value = null;
}
function pathClass(from: Plotted, to: Plotted) {
  const chosen = previewPoint.value?.id;
  return {
    walked: passed.value.has(from.id) && passed.value.has(to.id),
    lit: from.id === current.value && reachable.value.has(to.id),
    previewed: (from.id === current.value && to.id === chosen) || from.id === chosen,
    spark: motion.value && to.id === current.value,
    'lantern-lit': from.id === props.thresholdLantern?.revealedBranchNodeId && lanternRevealedIds.value.has(to.id),
  };
}

function updateScene() {
  scene?.update({ sconcesExtinguished: props.room.hallSconcesExtinguished, current: current.value, reachable: [...reachable.value], motion: motion.value && !props.busy,
    ...(usesPerspective.value && { preview: [...previewIds.value], hovered: previewPoint.value?.id ?? null,
      suspend: !!advance.value && !advance.value.committed }) });
}
async function replaceScene() {
  const token = ++generation;
  scene?.dispose(); scene = undefined; renderer.value = 'flat';
  await nextTick();
  try {
    const { createHallBoard: build } = await import('./hallBoard');
    if (!canvas.value || token !== generation) return;
    scene = build(canvas.value, plotted.value, () => { renderer.value = 'flat'; }, props.room.theme, { hall: isHall.value, island: isIsland.value, doors: canonicalDoors.value });
    renderer.value = 'three';
    updateScene();
  } catch (error) { if (import.meta.env.DEV) console.debug('Projection Infinite Way indisponible', error); }
}
function osMotion() {
  if (!manual) motion.value = !(preference?.matches ?? false);
}
defineExpose({ toggleMotion });

function toggleMotion() {
  motion.value = !motion.value;
  manual = true;
  try { localStorage.setItem(motionKey, motion.value ? 'on' : 'off'); } catch { /* current page only */ }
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
  if (!node || selected.roomId !== props.room.id || props.busy) { clearAdvance(); return; }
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
  if (!node || !reachable.value.has(node.id) || props.busy || advance.value) return;
  if (lanternAiming.value) {
    if (lanternEligible.value.has(node.id)) {
      lanternAiming.value = false;
      lanternAttempted.value = true;
      emit('illuminate', node.id);
    }
    return;
  }
  lanternAttempted.value = false;
  if (!usesPerspective.value || !motion.value) { enterNode(node); return; }
  advance.value = { id: node.id, roomId: props.room.id, committed: false };
  // Fallback for hidden tabs or environments that don't deliver transitionend.
  advanceTimer = setTimeout(commitAdvance, HALL_ADVANCE_MS + 80);
}
watch([current, reachable, motion, previewPoint, advance, () => props.busy, () => props.room.hallSconcesExtinguished], updateScene);
watch(motion, value => {
  emit('motion', value);
  if (!value && advance.value) commitAdvance();
});
watch(() => props.room.id, () => {
  lanternAiming.value = false;
  lanternAttempted.value = false;
  clearAdvance();
  resetPreview();
  void replaceScene();
});
watch(() => props.busy, busy => { if (busy) lanternAiming.value = false; });
watch([current, () => props.busy], ([now, busy], [, wasBusy]) => {
  const selected = advance.value;
  if (selected?.committed && (now === selected.id || (wasBusy && !busy))) clearAdvance();
});
onMounted(() => {
  preference = window.matchMedia('(prefers-reduced-motion: reduce)');
  try {
    const stored = localStorage.getItem(motionKey);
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
  clearAdvance();
  generation++;
  canvasResize?.disconnect();
  scene?.dispose();
  preference?.removeEventListener('change', osMotion);
});
</script>

<template>
  <section class="run-way" :class="{ still: !motion, 'depth-way': usesPerspective, 'hall-way': isHall, 'island-way': isIsland, 'sconces-out': room.hallSconcesExtinguished }" aria-label="Carte Infinite Way" @keydown.esc="lanternAiming = false">
    <header>
      <div>
        <p>Infinite Way · Pièce {{ roomNumber ?? room.depth + 1 }}</p>
        <h1>{{ room.catalogName ?? room.theme }}</h1>
        <span v-if="!room.catalogName && room.catalogNarrative" class="system-notice" role="status">
          {{ room.catalogNarrative }}
        </span>
      </div>
      <div class="tools">
        <span v-if="vitality !== undefined">{{ vitality }} PV</span>
        <button v-if="showMenuControls !== false" type="button" @click="emit('laws')">Lois</button>
        <slot name="room-decor" />
        <button v-if="thresholdLantern?.chargesRemaining" type="button" class="lantern-button"
          :aria-pressed="lanternAiming" :disabled="busy || !!advance || lanternEligible.size === 0"
          @click="lanternAiming = !lanternAiming; lanternAttempted = false">
          {{ lanternAiming ? 'Annuler la Lanterne' : '✧ Lanterne du seuil · 1 charge' }}
        </button>
        <span v-else-if="thresholdLantern" class="lantern-spent">Lanterne utilisée</span>
        <button v-for="item in room.groundItems" :key="item.id" type="button" :disabled="busy"
          @click="emit('compareLoot', item.id)">Comparer : {{ item.displayName }}</button>
        <button v-if="showMenuControls !== false" type="button" :aria-pressed="motion" @click="toggleMotion">Animations : {{ motion ? 'oui' : 'non' }}</button>
        <slot name="session-controls" />
      </div>
    </header>
    <div class="graph" :data-renderer="renderer" :class="{ surveying: previewPoint, advancing: advance }" :style="advanceStyle">
      <div class="advance-scene" @transitionend.self="transitionEnded">
        <div ref="canvas" class="view" aria-hidden="true"></div>
        <svg v-if="isHall && renderer === 'flat'" class="depth-fallback" viewBox="0 0 100 100"
          preserveAspectRatio="none" aria-hidden="true">
          <path class="flat-wall" d="M 28 15 H 72 V 46 H 28 Z M 0 0 L 28 15 V 46 L 0 81 Z
            M 100 0 L 72 15 V 46 L 100 81 Z" />
          <path class="flat-columns" d="M 8 15 H 13 V 75 H 8 Z M 87 15 H 92 V 75 H 87 Z
            M 24 24 H 27 V 56 H 24 Z M 73 24 H 76 V 56 H 73 Z" vector-effect="non-scaling-stroke" />
          <path class="flat-stairs" :d="flatLanding"
            vector-effect="non-scaling-stroke" />
          <g v-for="door in doors" :key="door.id" :transform="`translate(${door.x}, ${door.y})`" class="flat-door">
            <path d="M -3.4 0 V -5.3 A 3.4 3.4 0 0 1 3.4 -5.3 V 0 Z" vector-effect="non-scaling-stroke" />
            <path d="M 0 -7.5 V 0" vector-effect="non-scaling-stroke" />
          </g>
          <g v-if="!room.hallSconcesExtinguished" fill="#ffce87" filter="none">
            <circle v-for="x in [32, 45, 55, 68]" :key="x" :cx="x" cy="33" r=".7" />
          </g>
          <path class="aisle" d="M 39 51 H 61 L 80 100 H 20 Z" vector-effect="non-scaling-stroke" />
          <path class="floor-guides" d="M 28 46 L 0 84 M 72 46 L 100 84 M 38 51 L 9 100 M 62 51 L 91 100
            M 30 55 H 70 M 23 62 H 77 M 15 73 H 85 M 0 95 H 100" vector-effect="non-scaling-stroke" />
        </svg>
        <IslandScenerySvg v-if="isIsland && renderer === 'flat'" :doors="doors" />
        <svg v-if="usesPerspective && renderer === 'flat' && motion && !busy" class="comfort-motes"
          viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
          <circle v-for="(mote, index) in flatMotes" :key="index" :cx="mote.x" :cy="mote.y"
            :r="mote.radius * .23" :fill="mote.color" :style="{ animationDelay: `-${mote.delay}s`,
              animationDuration: `${mote.period}s` }" />
        </svg>
        <div class="shade" aria-hidden="true"></div>
        <svg class="paths" viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
          <template v-for="{ key, from, to } in ancestry" :key="key">
            <path :class="pathClass(from, to)" :data-route="key"
              :d="usesPerspective ? hallRoutePath(from, to) : `M ${from.x} ${from.y} C ${from.x} ${(from.y + to.y)/2}, ${to.x} ${(from.y + to.y)/2}, ${to.x} ${to.y}`"
              pathLength="1" vector-effect="non-scaling-stroke" />
          </template>
        </svg>
        <div v-for="point in plotted" :key="point.id" class="point"
          :class="{ active: point.id === current, reachable: reachable.has(point.id), visited: passed.has(point.id),
            foreshadowed: previewIds.has(point.id), inspected: previewPoint?.id === point.id, 'door-point': point.door,
            'lantern-target': lanternAiming && lanternEligible.has(point.id) }"
          :style="{ left: `${point.x}%`, top: `${point.y}%` }">
          <button v-if="reachable.has(point.id)" type="button" :disabled="busy"
            :aria-disabled="advance || (lanternAiming && !lanternEligible.has(point.id)) ? true : undefined"
            :aria-label="lanternAiming ? `Éclairer : ${point.name}` : undefined"
            :aria-describedby="usesPerspective && previewPoint?.id === point.id ? previewId : undefined"
            @pointerenter="inspect(point.id, 'pointer')" @pointerleave="hovered = null"
            @focus="inspect(point.id, 'keyboard')" @blur="focused = null"
            @click="choose(point.node)">
            <span aria-hidden="true">{{ point.glyph }}</span>{{ point.name }}<small v-if="point.node?.combatRiskTier">{{ point.node.combatRiskTier }}</small>
          </button>
          <span v-else-if="!usesPerspective || passed.has(point.id) || previewIds.has(point.id)" class="locked">
            <span aria-hidden="true">{{ point.glyph }}</span> {{ point.name }}
          </span>
          <span v-else class="waypoint" aria-hidden="true"></span>
        </div>
      </div>
    </div>
    <p v-if="lanternAiming" class="lantern-note" role="status">Choisis un embranchement à éclairer. L’action n’y fait pas avancer.</p>
    <p v-else-if="lanternAttempted && lanternError" class="lantern-note" role="alert">{{ lanternError }}</p>
    <div v-if="hasLanternResult" class="lantern-note lantern-result" role="status">
      <strong>Éclairé : {{ lanternBranch?.name ?? 'embranchement' }}</strong>
      <span v-for="{ point, risk } in lanternForecast" :key="point.id">{{ point.name }} · {{ risk }}</span>
    </div>
    <div v-if="usesPerspective" :id="previewId" class="route-preview" aria-live="polite">
      <template v-if="previewPoint">
        <div class="route-caption"><strong>{{ previewPoint.name }}</strong>
          <span>{{ isIsland && previewPoint.node?.type === 'Combat' ? 'Un combat d’essai, sans enjeu pour ta traversée du Palais.'
            : isIsland && previewPoint.node?.type === 'Exit' ? 'Franchir le passage du belvédère.'
            : hallHints[previewPoint.node?.type ?? ''] ?? 'Un événement à découvrir.' }}</span>
        </div>
        <div v-if="previewSteps.length" class="route-next">
          <span>Ensuite</span>
          <span v-for="step in previewSteps" :key="step.id" class="route-chip">{{ step.glyph }} {{ step.name }}</span>
        </div>
      </template>
      <template v-else>
        <div class="route-caption"><strong>{{ isIsland ? 'Terrasse des essais' : 'Projection du Hall' }}</strong>
          <span>Survole un nœud éclairé ou sélectionne-le au clavier pour voir où il mène.</span>
        </div>
        <div class="route-next"><span>{{ reachable.size }} {{ reachable.size === 1 ? 'choix accessible' : 'choix accessibles' }}</span></div>
      </template>
    </div>
    <p v-else class="reading">Choisis un nœud éclairé. Les branches se rejoignent, mais tes choix et leurs conséquences restent.</p>
  </section>
</template>

<style scoped>
.lantern-button[aria-pressed="true"], .lantern-target button { outline: 2px solid #f2d394; outline-offset: 2px; }
.paths path.lantern-lit { stroke: #f2d394; stroke-width: 2.25; opacity: 1; }
.lantern-spent { color: #e8c984; font-size: .79rem; }
.lantern-note {
  margin: 0;
  padding: .32rem .55rem;
  color: #fcdda0;
  border: 1px solid #bca47370;
  border-radius: .35rem;
  background: #172a21;
  font-size: .8rem;
}
.lantern-result { display: flex; align-items: center; flex-wrap: wrap; column-gap: .85rem; row-gap: .15rem; }

.run-way{--gold:#ffda99;--aqua:#c6ffeb;height:100%;min-height:0;box-sizing:border-box;display:grid;grid-template-rows:auto minmax(0,1fr) auto;gap:7px;padding:8px clamp(14px,3vw,42px) 57px;color:#f5eef9;background:radial-gradient(ellipse at 38% 30%,#3f2a4d,#15101d 81%);font:14px/1.35 system-ui}
header{display:flex;align-items:end;justify-content:space-between;gap:10px;padding-bottom:7px;border-bottom:1px solid #6e537b}header p{font-size:10px;color:var(--gold);letter-spacing:.18em;text-transform:uppercase;margin:0;font-weight:650}h1{font:clamp(22px,3.8vw,42px)/1.07 Georgia,serif;margin:3px 0 0}
.system-notice{display:block;color:#ecd1b9;font-size:12px;margin-top:3px}
.tools{display:flex;align-items:center;gap:8px;flex-wrap:wrap;justify-content:end;color:#faddaa}.tools button{background:#33243d;color:#fff4f5;border:1px solid #896a91;border-radius:6px;padding:5px 8px;cursor:pointer}
.graph{position:relative;overflow:hidden;isolation:isolate;border:1px solid #71567d;border-radius:13px;background:radial-gradient(ellipse at 50% 43%,#654a68,#2a1d36 64%,#171123 100%)}
.advance-scene{position:absolute;inset:0}
.depth-way .advance-scene{
  transform-origin:var(--vanishing-x,50%) var(--vanishing-y,23%);
  transform:translateX(var(--camera-drift,0%)) scale(var(--camera-scale,1));
}
.depth-way:not(.still) .advance-scene{will-change:transform;transition:transform var(--advance-duration,620ms) cubic-bezier(.35,.03,.22,1)}
.view,.shade,svg,.island-scenery{pointer-events:none;position:absolute;inset:0;width:100%;height:100%}.view :deep(canvas){display:block;width:100%;height:100%}.graph[data-renderer="flat"] .view{visibility:hidden}.shade{background:radial-gradient(ellipse at 50% 55%,transparent 23%,#110f1c99 90%)}
path{fill:none;stroke:#c0a9d2;opacity:.34;stroke-width:1.55}.lit{stroke:var(--aqua);opacity:.97;stroke-width:2.5}.walked{stroke:var(--gold);opacity:1;stroke-width:2.6}.spark{stroke-dasharray:1;animation:draw .42s ease-out both}@keyframes draw{from{stroke-dashoffset:1;opacity:.4}to{stroke-dashoffset:0;opacity:1}}
.point{position:absolute;transform:translate(-50%,-50%);white-space:nowrap;z-index:1}.point button,.locked{font:inherit;background:#21152ddd;border:1px solid #644f73;color:#e5d8ed;padding:4px 7px;border-radius:7px;display:block;text-align:center}.point button{cursor:pointer;color:var(--aqua);border-color:#9bd9c5;min-width:76px}.point button:hover:not(:disabled){background:#40354f}.point button:disabled{opacity:.62;cursor:wait}.point span span,.point button span{margin-right:4px}.point small{display:block;color:#ecd1b9;font-size:9px}.point.reachable,.point.active{z-index:2}.point.active .locked{color:var(--gold);border-color:var(--gold)}.point.visited .locked{color:#f3d9ae}.graph[data-renderer="three"] .point.reachable,.graph[data-renderer="three"] .point.active{margin-top:11px}
.point button:focus-visible,.tools button:focus-visible{outline:2px solid #fff3cc;outline-offset:3px}.reading{margin:0;color:#d4c3df;font-size:11px}.still *{animation:none!important}
@media(max-width:850px){.point button,.locked{font-size:10px;min-width:45px;padding:3px 4px}.point small{display:none}.tools button{font-size:11px}}

/* The Hall shares the combat stage’s teal stone, gold and coral palette. */
.hall-way{--gold:#ffdf91;--aqua:#9cf3df;color:#fff4db;gap:8px;
  background:radial-gradient(ellipse at 50% 5%,#1d6172 0,#102d43 48%,#071828 100%)}
.hall-way header{border-color:#6ebeaf65}.hall-way header p{color:#f2d69f}
.hall-way .tools button{background:#0b283ae8;border-color:#76b9b1;color:#e3faf4}
.hall-way .tools button:hover{background:#19465b}
.hall-way .graph{border-color:#71bdb88c;background:radial-gradient(ellipse at 54% 17%,#63baa6 0,#207c88 38%,#123b53 83%);box-shadow:0 12px 28px #0615217d}
.depth-fallback .flat-wall{fill:#104057;stroke:none;opacity:.52}
.depth-fallback .flat-columns{fill:#467a7b;stroke:#eac484;opacity:.5}
.depth-fallback .flat-door path{fill:#643948;stroke:#d9af6c;opacity:.9}.depth-fallback .flat-door path+path{fill:none;stroke:#c19358}
.sconces-out [data-renderer='flat'] .depth-fallback{filter:brightness(.72) saturate(.8)}
.depth-fallback .flat-stairs{fill:#355c6c;stroke:#d9bd8f;opacity:.62}
.depth-fallback .aisle{fill:#a9617480;stroke:#edb47a85;opacity:1}.depth-fallback .floor-guides{stroke:#90c7bb;opacity:.29}
.hall-way .shade{background:linear-gradient(180deg,#061f2e21,#08283805 26%,#08233933 62%,#061827b0),radial-gradient(ellipse at 50% 45%,transparent 34%,#0821388f 95%)}
.depth-way .paths path{stroke:#83b8ad;opacity:.15;stroke-width:1.15}
.depth-way .paths .lit{stroke:#b6ffea;opacity:.83;stroke-width:2}
.depth-way .paths .walked{stroke:#ffd78b;opacity:.94;stroke-width:2.6}
.depth-way .paths .previewed{stroke:#ffe8a6;opacity:1;stroke-width:3.1;filter:drop-shadow(0 0 3px #ffd074)}
.depth-way .surveying .paths .lit:not(.previewed){opacity:.42}
.depth-way .point button,.depth-way .locked{max-width:clamp(115px,14vw,188px);
  background:linear-gradient(155deg,#14394cf5,#09263cf5);border:1px solid #79c3b9;color:#e0fff3;
  box-shadow:0 4px 11px #06182592;padding:5px 9px;border-radius:4px 9px 5px 5px;font-weight:650;font-size:12px}
.depth-way .point button:hover,.depth-way .inspected button{color:#ffe8a3;background:#16394a;border-color:#ffe8a3}
.depth-way .door-point button,.depth-way .door-point.foreshadowed .locked{
  background:linear-gradient(155deg,#253d45,#102937);color:#fae3aa;border-color:#c49b62}
.depth-way [data-renderer="three"] .point.door-point{margin-top:0}
.depth-way .point button small{color:#ffcca4}.depth-way .point.visited .locked{border-color:#caa364;color:#ffdf9a}
.depth-way .foreshadowed{z-index:2}.depth-way .foreshadowed .locked{background:#182f3c;border-color:#e7c57f;color:#ffe9b0}
.depth-way [data-renderer="three"] .point.foreshadowed{margin-top:11px}
.depth-way .point.inspected{z-index:3}
.comfort-motes circle{opacity:.55;animation:hallMote 8s ease-in-out infinite alternate}
@keyframes hallMote{from{transform:translate(-.65px,1.4px);opacity:.12}to{transform:translate(.65px,-1.4px);opacity:.62}}
.depth-way [data-renderer="flat"] .point:not(.door-point).reachable button>span{
  display:inline-block;animation:hallGlyph 3.8s ease-in-out infinite}
.depth-way [data-renderer="flat"] .point:nth-child(odd) button>span{animation-delay:-1.6s}
@keyframes hallGlyph{50%{transform:translateY(-1px) rotate(5deg);color:#fff3bf}}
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
</style>
