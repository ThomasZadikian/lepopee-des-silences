<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import { replayHall, type HallSnapshot } from '../features/infinite-way/infiniteWayHallApi';
import { hallPositions } from '../features/infinite-way/hallLayout';
import type { createHallBoard } from '../features/infinite-way/hallBoard';

const motionKey = 'leds.infinite-way.hall.motion';
const state = ref<HallSnapshot>();
const error = ref('');
const busy = ref(false);
const preferredReduced = ref(false);
const overrideMotion = ref<boolean>();
const motion = computed(() => overrideMotion.value ?? !preferredReduced.value);
const renderMode = ref('flat');
const sceneHost = ref<HTMLElement>();
const heading = ref<HTMLElement>();
const lastEdge = ref('');
let board: ReturnType<typeof createHallBoard> | undefined;
let preference: MediaQueryList | undefined;
let mounted = false;

const current = computed(() => state.value?.currentNodeId ?? 'hall-entree');
const visits = computed(() => state.value?.visits ?? []);
const latest = computed(() => visits.value.at(-1));
const choices = computed(() => state.value?.choices ?? []);
const choiceIds = computed(() => new Set(choices.value.map(choice => choice.id)));
const visited = computed(() => new Set(['hall-entree', ...visits.value.map(visit => visit.nodeId)]));
const taken = computed(() => new Set(visits.value.map((visit, index) =>
  `${visits.value[index - 1]?.nodeId ?? 'hall-entree'}:${visit.nodeId}`)));
const steps = computed(() => (state.value?.nodes ?? []).flatMap(node => {
  const position = hallPositions.find(pos => pos.id === node.id);
  return position ? [{ ...node, ...position }] : [];
}));
const lines = computed(() => (state.value?.edges ?? []).flatMap(link => {
  const from = hallPositions.find(p => p.id === link.from);
  const to = hallPositions.find(p => p.id === link.to);
  return from && to ? [{ from, to, key: `${link.from}:${link.to}` }] : [];
}));
const icons: Record<string, string> = {
  'hall-entree': '◇', majordome: '♙', tapis: '▰', salon: '✦',
  the: '☕', registre: '▤', veilleur: '◈', 'hall-sortie': '◇',
};

function updatePreference() { preferredReduced.value = preference?.matches ?? false; }
function toggleMotion() {
  overrideMotion.value = !motion.value;
  lastEdge.value = '';
  try { localStorage.setItem(motionKey, overrideMotion.value ? 'on' : 'off'); } catch { /* still applies for this visit */ }
}

async function load(seed?: number, path: string[] = [], focus = false) {
  if (busy.value) return;
  busy.value = true; error.value = '';
  const previous = current.value;
  try {
    const reply = await replayHall(seed, path);
    if (!mounted) return;
    state.value = reply;
    lastEdge.value = reply.visits.length > 0 && reply.currentNodeId !== previous
      ? `${previous}:${reply.currentNodeId}` : '';
    if (focus) {
      await nextTick();
      heading.value?.focus({ preventScroll: true });
    }
  } catch (reason) {
    if (mounted) error.value = reason instanceof Error ? reason.message : 'Le Hall ne répond pas.';
  } finally { busy.value = false; }
}

function choose(id: string) {
  if (!state.value || !choiceIds.value.has(id)) return;
  void load(state.value.seed, [...visits.value.map(visit => visit.pathToken), id], true);
}
function answer(id: string) {
  const pending = state.value?.pendingEvent;
  if (!state.value || !pending?.choices.some(choice => choice.choiceId === id)) return;
  void load(state.value.seed, [...visits.value.slice(0, -1).map(visit => visit.pathToken), `${pending.nodeId}~${id}`], true);
}

function updateBoard() {
  board?.update({ current: current.value, reachable: choices.value.map(choice => choice.id), motion: motion.value });
}
watch([current, choices, motion], updateBoard);

onMounted(() => {
  mounted = true;
  try {
    const stored = localStorage.getItem(motionKey);
    if (stored === 'on' || stored === 'off') overrideMotion.value = stored === 'on';
  } catch { /* system preference is enough */ }
  preference = window.matchMedia('(prefers-reduced-motion: reduce)');
  updatePreference();
  preference.addEventListener('change', updatePreference);
  void load();

  void import('../features/infinite-way/hallBoard').then(({ createHallBoard }) => {
    if (!mounted || !sceneHost.value) return;
    try {
      board = createHallBoard(sceneHost.value, hallPositions, () => { renderMode.value = 'flat'; });
      updateBoard();
      renderMode.value = 'three';
    } catch { /* glyphs, paths, and actions remain usable without WebGL */ }
  }).catch(() => { /* keep the fallback if the renderer module cannot load */ });
});

onBeforeUnmount(() => {
  mounted = false;
  preference?.removeEventListener('change', updatePreference);
  board?.dispose();
});
</script>

<template>
  <main class="hall" :class="{ still: !motion }">
    <header class="masthead">
      <div>
        <p class="eyebrow">Infinite Way · Pièce pilote</p>
        <h1>Hall d’entrée</h1>
      </div>
      <nav class="head-actions" aria-label="Options du prototype">
        <RouterLink to="/infinite-way/arborescence">Arborescence V2</RouterLink>
        <RouterLink to="/palais">Retour au jeu</RouterLink>
        <button type="button" class="button" :aria-pressed="motion" @click="toggleMotion">
          Animations : {{ motion ? 'oui' : 'non' }}
        </button>
      </nav>
    </header>

    <div class="workspace">
      <section class="board-panel" aria-label="Plateau du Hall">
        <div class="board-header">
          <span class="eyebrow">Palais · niveau 01</span>
          <span v-if="state">{{ visits.length }} / 3 passages</span>
        </div>
        <div class="board" :data-renderer="renderMode">
          <div ref="sceneHost" class="scene" aria-hidden="true"></div>
          <div class="floor-fallback" aria-hidden="true"></div>
          <div class="vignette" aria-hidden="true"></div>
          <svg class="paths" viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
            <path v-for="line in lines" :key="line.key"
              :class="{ next: current === line.from.id && choiceIds.has(line.to.id), travelled: taken.has(line.key), pulse: motion && lastEdge === line.key }"
              :d="`M ${line.from.x} ${line.from.y} C ${line.from.x} ${(line.from.y + line.to.y) / 2}, ${line.to.x} ${(line.from.y + line.to.y) / 2}, ${line.to.x} ${line.to.y}`"
              pathLength="1" vector-effect="non-scaling-stroke" />
          </svg>
          <div v-for="point in steps" :key="point.id" class="station"
            :class="{ current: current === point.id, passed: visited.has(point.id), reachable: choiceIds.has(point.id) }"
            :style="{ left: `${point.x}%`, top: `${point.y}%` }">
            <button v-if="choiceIds.has(point.id)" type="button" class="station-face"
              :aria-label="`Plateau : ${point.label}, ${point.eventType}`" :disabled="busy" @click="choose(point.id)">
              <span class="symbol" aria-hidden="true">{{ icons[point.id] }}</span>
              <span class="station-label">{{ point.label }}</span>
              <span class="station-type">{{ point.eventType }}</span>
            </button>
            <div v-else class="station-face inactive">
              <span class="symbol" aria-hidden="true">{{ icons[point.id] }}</span>
              <span class="station-label">{{ point.label }}</span>
              <span v-if="current === point.id" class="station-type">Position actuelle</span>
            </div>
          </div>
        </div>
        <div class="legend"><span><i class="here"></i> Parcouru</span><span><i class="next"></i> À portée</span><span><i></i> À venir</span></div>
      </section>

      <aside class="decision" aria-label="Journal et décisions">
        <div class="decision-head">
          <p class="eyebrow">Carnet du seuil</p>
          <dl v-if="state" class="stats">
            <div><dt>Vitalité</dt><dd data-hall-vitality>{{ state.vitality }} <small>/ 100</small></dd></div>
            <div><dt>Indices</dt><dd>{{ state.clues }}</dd></div>
            <div><dt>Fragments</dt><dd>{{ state.fragments }}</dd></div>
          </dl>
          <p v-if="state?.soiledCarpet" class="trace">Le Majordome a remarqué la trace sur son tapis.</p>
        </div>
        <section class="decision-body" :aria-busy="busy">
          <p v-if="error" class="error" role="alert">{{ error }}</p>
          <button v-if="!state && error" class="button" type="button" @click="load()">Réessayer</button>
          <h2 ref="heading" tabindex="-1">{{ state?.isComplete ? 'Hall traversé' : latest?.title ?? 'Comment entrer ?' }}</h2>
          <p class="narration" aria-live="polite">{{ latest?.text ?? 'Un tapis bordeaux relie le seuil à l’autre bout du Hall. Le Majordome attend, et les salons longent les murs.' }}</p>
          <section v-if="state?.pendingEvent" class="options" aria-label="Réponses à l’événement">
            <button v-for="choice in state.pendingEvent.choices" :key="choice.choiceId"
              :disabled="busy" type="button" @click="answer(choice.choiceId)">
              <strong>{{ choice.label }}</strong><small>{{ choice.consequencePreview }}</small>
            </button>
          </section>
          <section v-else-if="choices.length" class="options" aria-label="Chemins possibles">
            <button v-for="choice in choices" :key="choice.id" :disabled="busy" type="button" @click="choose(choice.id)">
              <span class="choice-symbol" aria-hidden="true">{{ icons[choice.id] }}</span>
              <strong>{{ choice.label }}</strong><small>{{ choice.hint }}</small>
            </button>
          </section>
          <p v-if="state?.isComplete" class="tip">Rejoue la même graine pour essayer une autre entrée sans changer le tirage du Hall.</p>
          <details v-if="visits.length > 1">
            <summary>Relire mon passage</summary>
            <ol><li v-for="visit in visits" :key="visit.nodeId"><b>{{ visit.title }}</b> : {{ visit.text }}</li></ol>
          </details>
        </section>
        <footer v-if="state" class="decision-foot">
          <button type="button" class="button" :disabled="busy" @click="load(state.seed, [], true)">Rejouer le Hall</button>
          <button type="button" class="button secondary" :disabled="busy" @click="load(undefined, [], true)">Autre graine</button>
        </footer>
      </aside>
    </div>
    <footer class="footer"><span>Prototype local · Aucune sauvegarde modifiée</span><span v-if="state">Graine {{ state.seed }}</span></footer>
  </main>
</template>

<style scoped>
.hall{--gold:#ffda99;--fade:#c3b4cd;--teal:#b3f4dc;--line:#5c4767;--panel:#1b1725;color:#f8efe9;background:radial-gradient(ellipse at 38% 25%,#382744,#100d18 72%);height:100dvh;min-height:0;box-sizing:border-box;display:grid;grid-template-rows:auto minmax(0,1fr) auto;gap:12px;padding:14px clamp(14px,3vw,42px) 9px;font:14px/1.44 system-ui,sans-serif}
.masthead,.workspace,.footer{width:100%;max-width:1540px;min-width:0;margin-inline:auto}
.masthead{display:flex;justify-content:space-between;align-items:end;gap:12px;padding:0 0 9px;border-bottom:1px solid var(--line)}
.eyebrow{margin:0;color:var(--gold);font-size:10px;font-weight:650;letter-spacing:.18em;text-transform:uppercase}
h1{font:clamp(29px,4vw,47px)/1.02 Georgia,serif;margin:3px 0 0}
.head-actions{display:flex;flex-wrap:wrap;justify-content:end;align-items:center;gap:9px 14px}
.head-actions a{color:var(--teal);font-size:12px;text-decoration:none}.head-actions a:hover{text-decoration:underline}
.button{color:#ffebce;background:#3a2945;border:1px solid #80678b;border-radius:7px;padding:7px 10px;font:inherit;cursor:pointer;white-space:nowrap}
.button:hover:not(:disabled){background:#514064}.button:disabled,.options button:disabled,.station-face:disabled{opacity:.64;cursor:wait}
.head-actions .button{font-size:12px;color:#f6e5f6}
.workspace{display:grid;grid-template-columns:minmax(0,2fr) minmax(270px,1fr);gap:13px;min-height:0}
.board-panel,.decision{border:1px solid var(--line);border-radius:13px;overflow:hidden;background:var(--panel);min-width:0;min-height:0}
.board-panel{display:grid;grid-template-rows:auto minmax(0,1fr) auto}
.board{position:relative;min-height:0;overflow:hidden;isolation:isolate;background:#15101e}
.board-header,.legend{display:flex;justify-content:space-between;align-items:center;gap:8px;padding:9px 13px;color:var(--fade);font-size:11px}
.legend{justify-content:start;border-top:1px solid var(--line)}.legend span{display:inline-flex;align-items:center;gap:6px}
.legend i{display:inline-block;width:7px;height:7px;border-radius:50%;background:#a190ab}.legend i.here{background:var(--gold)}.legend i.next{background:var(--teal)}
.scene,.vignette,.floor-fallback,.paths{position:absolute;inset:0;width:100%;height:100%;pointer-events:none}
.scene :deep(canvas){display:block;width:100%;height:100%}
.floor-fallback{background:linear-gradient(90deg,transparent 35%,#672c47 35% 65%,transparent 65%),repeating-linear-gradient(45deg,#282037 0 15px,#31243a 15px 29px);opacity:.85}
.vignette{background:radial-gradient(ellipse at 50% 49%,transparent 25%,#100d1a70 76%,#100d1a9c)}
.board[data-renderer="three"] .floor-fallback,.board[data-renderer="flat"] .scene{display:none}
.paths path{fill:none;stroke:#bbb0d3;stroke-width:1.55;opacity:.38}.paths .next{stroke:var(--teal);stroke-width:2.4;opacity:1}.paths .travelled{stroke:var(--gold);stroke-width:2.8;opacity:1}
.paths .pulse{stroke-dasharray:1;stroke-dashoffset:0;animation:draw-link .43s ease-out both}
@keyframes draw-link{from{stroke-dashoffset:1;opacity:.45}to{stroke-dashoffset:0;opacity:1}}
.station{position:absolute;transform:translate(-50%,-50%);width:min(25%,145px);display:flex;justify-content:center;text-align:center;z-index:1}
.station-face{position:relative;display:grid;justify-items:center;gap:1px;min-width:75px;border:1px solid #a68eb299;border-radius:7px;padding:4px 8px;background:#1d132bd9;color:#f7ecfb;font:inherit;cursor:pointer}
.station-face:hover{background:#39314c}.station-face.inactive{cursor:default;border-color:transparent;background:#1d1429a8;color:#decfe6}
.station.reachable .station-face{border-color:var(--teal);color:var(--teal)}.station.current .station-face{border-color:var(--gold);color:var(--gold);background:#292035e6}
.station.passed:not(.current) .station-face{color:#eac48b}.station.reachable,.station.current{z-index:2}
.station-label{font-size:12px;font-weight:650;white-space:nowrap}.station-type{font-size:9px;white-space:nowrap;color:#e3cce4}.symbol{font-size:13px;line-height:1}
.board[data-renderer="three"] .station.reachable .symbol,.board[data-renderer="three"] .station.current .symbol{display:none}
.board[data-renderer="three"] .station.reachable,.board[data-renderer="three"] .station.current{margin-top:12px}
.decision{display:grid;grid-template-rows:auto minmax(0,1fr) auto}.decision-head,.decision-foot{padding:10px 13px;border-bottom:1px solid var(--line)}
.stats{display:grid;grid-template-columns:repeat(3,1fr);gap:5px;margin:6px 0 0}.stats div{min-width:0;text-align:center;border-right:1px solid var(--line)}.stats div:last-child{border-right:0}
.stats dt{color:var(--fade);font-size:11px}.stats dd{font:26px Georgia,serif;margin:1px 0 0;color:var(--gold)}.stats small{font:11px system-ui;color:var(--fade)}
.trace{font-size:11px;margin:7px 0 0;color:#ffb8a9}.decision-body{min-height:0;overflow:auto;overscroll-behavior:contain;padding:13px;color:#f2e8ee}
.decision-body h2{font:27px/1.08 Georgia,serif;margin:1px 0 0}.narration{margin:9px 0 12px;color:#e1d3e2}.options{display:grid;gap:7px}
.options button{border:1px solid #735b80;border-radius:7px;background:#332440;color:#fff4fb;text-align:left;padding:7px 9px;font:inherit;cursor:pointer}.options button:hover:not(:disabled){border-color:var(--teal);background:#433453}
.options strong,.options small{display:block}.options small{font-size:11px;color:#d9cadf;margin-top:1px}.choice-symbol{float:right;color:var(--gold);font-size:15px}
.tip,.decision-body details{font-size:12px;color:var(--fade)}.decision-body details{margin-top:12px}.decision-body summary{cursor:pointer;color:var(--teal)}
.decision-body ol{padding-left:17px}.decision-foot{display:flex;gap:7px;flex-wrap:wrap;border-top:1px solid var(--line);border-bottom:0}
.decision-foot .button{font-size:12px}.secondary{background:transparent}.error{color:#ffb9ab}
.footer{display:flex;justify-content:space-between;gap:8px;color:#beacca;font-size:10px}
button:focus-visible,a:focus-visible,h2:focus-visible,summary:focus-visible{outline:2px solid #fff2be;outline-offset:2px}
.still *{animation:none!important;transition:none!important}
@media(max-width:760px){.hall{height:auto;min-height:100dvh}.workspace{grid-template-columns:1fr}.board{height:clamp(365px,58vh,530px)}.decision-body{overflow:visible}.head-actions{gap:6px}.head-actions a{font-size:10px}.head-actions .button{font-size:10px}}
@media(max-height:580px) and (min-width:761px){.hall{gap:6px;padding-block:6px}.masthead{padding-bottom:4px}.board-header,.legend{padding-block:5px}.station-face{min-width:64px;padding:2px 6px}.station-label{font-size:10px}.station-type{font-size:8px}.station .symbol{font-size:9px}}
</style>
