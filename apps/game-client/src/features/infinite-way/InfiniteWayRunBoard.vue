<script setup lang="ts">
import { computed, defineAsyncComponent, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import type { NodeDto, RoomDto } from '../runs/types/runTypes';
import type { createHallBoard } from './hallBoard';

const props = defineProps<{ room: RoomDto; busy: boolean; vitality?: number; roomNumber?: number }>();
const emit = defineEmits<{ enter: [nodeId: string]; exit: [nodeId: string]; laws: []; compareLoot: [itemId: string]; motion: [enabled: boolean] }>();
const labels: Record<string, [string, string, string]> = {
  Entry: ['Entrée', '◇', 'hall-entree'], Exit: ['Porte', '◇', 'hall-sortie'],
  Combat: ['Combat', '✷', 'veilleur'], Elite: ['Élite', '✷', 'veilleur'], Rare: ['Rencontre rare', '✹', 'veilleur'],
  RoomBoss: ['Gardien', '✷', 'veilleur'], FinalBoss: ['Gardien final', '✷', 'veilleur'],
  Item: ['Objet', '✦', 'salon'], Rest: ['Repos', '◔', 'the'], Npc: ['Rencontre', '◈', 'majordome'],
  Merchant: ['Marchand', '¤', 'majordome'], Curse: ['Malédiction', '✧', 'tapis'], Memory: ['Mémoire', '▤', 'registre'],
};
type Plotted = { id: string; x: number; y: number; asset: string; name: string; glyph: string; node?: NodeDto };
const motionKey = 'leds.infinite-way.hall.motion';
const motion = ref(true);
const HallSideBattle = defineAsyncComponent(() => import('../side-battle/HallSideBattle.vue'));
const prototypeOpen = ref(false);
const prototypeTrigger = ref<HTMLButtonElement>();
const canTestPrototype = computed(() => import.meta.env.DEV && props.room.catalogRoomKey === 'room.halldentree');
function closePrototype() {
  prototypeOpen.value = false;
  void nextTick(() => prototypeTrigger.value?.focus());
}
const canvas = ref<HTMLDivElement>();
const renderer = ref('flat');
let preference: MediaQueryList | undefined;
let manual = false;
let scene: ReturnType<typeof createHallBoard> | undefined;
let generation = 0;
const start: Plotted = { id: 'start', x: 50, y: 90, asset: 'hall-entree', name: 'Entrée', glyph: '◇' };

function display(node: NodeDto) {
  const [name, glyph, asset] = labels[node.type] ?? ['Événement', '◇', 'registre'];
  if (node.type === 'Exit') return [node.exitDestinationDisplayName ?? 'Poursuivre', glyph, asset];
  if (node.type === 'Npc' && node.row === 0 && props.room.catalogRoomKey === 'room.halldentree')
    return ['Majordome', glyph, asset];
  return [name, glyph, asset];
}

const plotted = computed(() => {
  const maximum = Math.max(...props.room.nodes.map(node => node.row), 0);
  const rows = new Map<number, NodeDto[]>();
  for (const node of props.room.nodes) {
    if (!rows.has(node.row)) rows.set(node.row, []);
    rows.get(node.row)?.push(node);
  }
  return [start, ...Array.from(rows.entries()).flatMap(([row, nodes]) =>
    nodes.sort((a, b) => a.lane - b.lane).map((node, slot): Plotted => {
      const [name, glyph, asset] = display(node);
      return { id: node.id, x: (slot + .5) * 100 / nodes.length, y: 72 - row * 60 / Math.max(1, maximum),
        name: name ?? '', glyph: glyph ?? '◇', asset: asset ?? 'registre', node };
    }))];
});
const reachable = computed(() => new Set(props.room.availableNodes.map(node => node.id)));
const passed = computed(() => new Set(['start', ...props.room.nodes.filter(node =>
  node.state === 'Resolved' || node.state === 'Selected').map(node => node.id)]));
const current = computed(() => props.room.nodes.filter(node => passed.value.has(node.id))
  .reduce<NodeDto | undefined>((a, n) => !a || n.row > a.row ? n : a, undefined)?.id ?? 'start');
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

function updateScene() {
  scene?.update({ current: current.value, reachable: [...reachable.value], motion: motion.value && !props.busy && !prototypeOpen.value });
}
async function replaceScene() {
  const token = ++generation;
  scene?.dispose(); scene = undefined; renderer.value = 'flat';
  await nextTick();
  try {
    const { createHallBoard: build } = await import('./hallBoard');
    if (!canvas.value || token !== generation) return;
    scene = build(canvas.value, plotted.value, () => { renderer.value = 'flat'; }, props.room.theme);
    renderer.value = 'three';
    updateScene();
  } catch { /* HTML graph stays playable with no GPU */ }
}
function osMotion() {
  if (!manual) motion.value = !(preference?.matches ?? false);
}
function toggleMotion() {
  motion.value = !motion.value;
  manual = true;
  try { localStorage.setItem(motionKey, motion.value ? 'on' : 'off'); } catch { /* current page only */ }
}
function choose(node?: NodeDto) {
  if (!node || !reachable.value.has(node.id) || props.busy) return;
  if (node.type === 'Exit') emit('exit', node.id);
  else emit('enter', node.id);
}
watch([current, reachable, motion, prototypeOpen, () => props.busy], updateScene);
watch(motion, value => emit('motion', value));
watch(() => props.room.id, () => {
  prototypeOpen.value = false;
  void replaceScene();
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
  void replaceScene();
});
onBeforeUnmount(() => {
  generation++;
  scene?.dispose();
  preference?.removeEventListener('change', osMotion);
});
</script>

<template>
  <section class="run-way" :class="{ still: !motion }" aria-label="Carte Infinite Way">
    <header>
      <div><p>Infinite Way · Pièce {{ roomNumber ?? room.depth + 1 }}</p><h1>{{ room.catalogName ?? room.theme }}</h1></div>
      <div class="tools">
        <span v-if="vitality !== undefined">{{ vitality }} PV</span>
        <button type="button" @click="emit('laws')">Lois</button>
        <button v-if="canTestPrototype" ref="prototypeTrigger" type="button" :disabled="busy"
          @click="prototypeOpen = true">Tester le combat de profil</button>
        <button v-if="room.grid?.groundItems?.[0]" type="button" :disabled="busy"
          @click="emit('compareLoot', room.grid.groundItems[0].id)">Butin à comparer</button>
        <button type="button" :aria-pressed="motion" @click="toggleMotion">Animations : {{ motion ? 'oui' : 'non' }}</button>
      </div>
    </header>
    <div class="graph" :data-renderer="renderer">
      <div ref="canvas" class="view" aria-hidden="true"></div>
      <div class="shade" aria-hidden="true"></div>
      <svg viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
        <path v-for="{ key, from, to } in ancestry" :key="key"
          :class="{ walked: passed.has(from.id) && passed.has(to.id), lit: from.id === current && reachable.has(to.id),
            spark: motion && to.id === current }"
          :d="`M ${from.x} ${from.y} C ${from.x} ${(from.y + to.y)/2}, ${to.x} ${(from.y + to.y)/2}, ${to.x} ${to.y}`"
          pathLength="1" vector-effect="non-scaling-stroke" />
      </svg>
      <div v-for="point in plotted" :key="point.id" class="point"
        :class="{ active: point.id === current, reachable: reachable.has(point.id), visited: passed.has(point.id) }"
        :style="{ left: `${point.x}%`, top: `${point.y}%` }">
        <button v-if="reachable.has(point.id)" type="button" :disabled="busy" @click="choose(point.node)">
          <span aria-hidden="true">{{ point.glyph }}</span>{{ point.name }}<small v-if="point.node?.combatRiskTier">{{ point.node.combatRiskTier }}</small>
        </button>
        <span v-else class="locked"><span aria-hidden="true">{{ point.glyph }}</span> {{ point.name }}</span>
      </div>
    </div>
    <p class="reading">Choisis un nœud éclairé. Les branches se rejoignent, mais tes choix et leurs conséquences restent.</p>
    <HallSideBattle v-if="prototypeOpen" :motion="motion" @close="closePrototype" />
  </section>
</template>

<style scoped>
.run-way{--gold:#ffda99;--aqua:#c6ffeb;height:100%;min-height:0;box-sizing:border-box;display:grid;grid-template-rows:auto minmax(0,1fr) auto;gap:7px;padding:8px clamp(14px,3vw,42px) 57px;color:#f5eef9;background:radial-gradient(ellipse at 38% 30%,#3f2a4d,#15101d 81%);font:14px/1.35 system-ui}
header{display:flex;align-items:end;justify-content:space-between;gap:10px;padding-bottom:7px;border-bottom:1px solid #6e537b}header p{font-size:10px;color:var(--gold);letter-spacing:.18em;text-transform:uppercase;margin:0;font-weight:650}h1{font:clamp(22px,3.8vw,42px)/1.07 Georgia,serif;margin:3px 0 0}
.tools{display:flex;align-items:center;gap:8px;flex-wrap:wrap;justify-content:end;color:#faddaa}.tools button{background:#33243d;color:#fff4f5;border:1px solid #896a91;border-radius:6px;padding:5px 8px;cursor:pointer}
.graph{position:relative;overflow:hidden;isolation:isolate;border:1px solid #71567d;border-radius:13px;background:radial-gradient(ellipse at 50% 43%,#654a68,#2a1d36 64%,#171123 100%)}
.view,.shade,svg{pointer-events:none;position:absolute;inset:0;width:100%;height:100%}.view :deep(canvas){display:block;width:100%;height:100%}.graph[data-renderer="flat"] .view{visibility:hidden}.shade{background:radial-gradient(ellipse at 50% 55%,transparent 23%,#110f1c99 90%)}
path{fill:none;stroke:#c0a9d2;opacity:.34;stroke-width:1.55}.lit{stroke:var(--aqua);opacity:.97;stroke-width:2.5}.walked{stroke:var(--gold);opacity:1;stroke-width:2.6}.spark{stroke-dasharray:1;animation:draw .42s ease-out both}@keyframes draw{from{stroke-dashoffset:1;opacity:.4}to{stroke-dashoffset:0;opacity:1}}
.point{position:absolute;transform:translate(-50%,-50%);white-space:nowrap;z-index:1}.point button,.locked{font:inherit;background:#21152ddd;border:1px solid #644f73;color:#e5d8ed;padding:4px 7px;border-radius:7px;display:block;text-align:center}.point button{cursor:pointer;color:var(--aqua);border-color:#9bd9c5;min-width:76px}.point button:hover:not(:disabled){background:#40354f}.point button:disabled{opacity:.62;cursor:wait}.point span span,.point button span{margin-right:4px}.point small{display:block;color:#ecd1b9;font-size:9px}.point.reachable,.point.active{z-index:2}.point.active .locked{color:var(--gold);border-color:var(--gold)}.point.visited .locked{color:#f3d9ae}.graph[data-renderer="three"] .point.reachable,.graph[data-renderer="three"] .point.active{margin-top:11px}
.point button:focus-visible,.tools button:focus-visible{outline:2px solid #fff3cc;outline-offset:3px}.reading{margin:0;color:#d4c3df;font-size:11px}.still *{animation:none!important}
@media(max-width:850px){.point button,.locked{font-size:10px;min-width:45px;padding:3px 4px}.point small{display:none}.tools button{font-size:11px}}
</style>
