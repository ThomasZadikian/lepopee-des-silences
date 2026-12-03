<script setup lang="ts">
import { computed, defineAsyncComponent, nextTick, onMounted, ref } from 'vue';
import { loadInfiniteWay, type WayResources, type WaySnapshot } from '../features/infinite-way/infiniteWayApi';

const PalaceProjection = defineAsyncComponent(() => import('../features/infinite-way/PalaceProjection.vue'));
const eventLabels: Record<string, string> = {
  Memory: 'Mémoire', Item: 'Objet', Rest: 'Repos', Merchant: 'Marchand', Npc: 'Rencontre', Curse: 'Malédiction',
};
const eventGlyphs: Record<string, string> = {
  Memory: '◇', Item: '✦', Rest: '◔', Merchant: '¤', Npc: '◈', Curse: '✧',
};
const state = ref<WaySnapshot | null>(null);
const loading = ref(false);
const error = ref('');
const resultHeading = ref<HTMLElement | null>(null);
const resourceLabels = { fragments: 'Fragments', indices: 'Indices', marques: 'Marques' } as const;

const path = computed(() => state.value?.visits.map(visit => visit.pathToken) ?? []);
const nodePath = computed(() => state.value?.visits.map(visit => visit.nodeId) ?? []);
const available = computed(() => new Set(state.value?.choices.map(choice => choice.id) ?? []));
const latest = computed(() => state.value?.visits.at(-1));
const selected = computed(() => new Set(['start', ...nodePath.value]));
const routeEdges = computed(() => new Set(nodePath.value.map((id, i) => `${nodePath.value[i - 1] ?? 'start'}:${id}`)));
const rows = [
  'Seuil', 'Six pistes', 'Détours', 'Premières jonctions', 'Galeries', 'Secondes jonctions', 'Dernière bifurcation', 'Arrivée',
];
const graph = computed(() => rows.flatMap((_, level) => {
  const nodes = state.value?.nodes.filter(node => node.level === level) ?? [];
  return nodes.map((node, i) => ({
    ...node, x: (i + 0.5) * 100 / nodes.length, y: (level + 0.5) * 100 / rows.length,
  }));
}));
const reachable = computed(() => {
  const edges = state.value?.edges ?? [];
  const found = new Set([state.value?.currentNodeId ?? 'start']);
  for (let layer = 0; layer < rows.length; layer++) {
    for (const edge of edges) if (found.has(edge.from)) found.add(edge.to);
  }
  return found;
});
const lines = computed(() => {
  const byId = new Map(graph.value.map(node => [node.id, node]));
  return (state.value?.edges ?? []).flatMap(edge => {
    const from = byId.get(edge.from);
    const to = byId.get(edge.to);
    return from && to ? [{
      key: `${edge.from}:${edge.to}`,
      from, to, next: available.value.has(to.id) && from.id === state.value?.currentNodeId,
    }] : [];
  });
});

async function request(seed?: number, nextPath: string[] = [], focus = false) {
  if (loading.value) return;
  loading.value = true;
  error.value = '';
  try {
    state.value = await loadInfiniteWay(seed, nextPath);
    if (focus) {
      await nextTick();
      resultHeading.value?.focus();
    }
  } catch (failure) {
    error.value = failure instanceof Error
      ? failure.message
      : 'Le moteur de jeu ne répond pas. Réessaie dans un instant.';
  } finally {
    loading.value = false;
  }
}

function choose(id: string) {
  if (!state.value || !available.value.has(id)) return;
  void request(state.value.seed, [...path.value, id], true);
}

function resolveEvent(id: string) {
  const pending = state.value?.pendingEvent;
  if (!state.value || !pending?.choices.some(choice => choice.choiceId === id)) return;
  const nextPath = [...path.value.slice(0, -1), pending.nodeId + '~' + id];
  void request(state.value.seed, nextPath, true);
}

function deltaText(delta: WayResources): string {
  return (Object.keys(resourceLabels) as (keyof WayResources)[])
    .filter(key => delta[key] !== 0)
    .map(key => `${delta[key] > 0 ? '+' : '−'}${Math.abs(delta[key])} ${resourceLabels[key].toLowerCase()}`)
    .join(' · ');
}

onMounted(() => { void request(); });
</script>

<template>
  <main class="way">
    <div class="top">
      <RouterLink class="back" to="/infinite-way">‹ Retour au Hall pilote</RouterLink>
      <span class="test-tag">ATELIER DE JEU · POC 02</span>
      <span v-if="state" class="seed">Graine {{ state.seed }}</span>
    </div>

    <header class="intro">
      <PalaceProjection />
      <div class="intro-veil"></div>
      <div class="intro-copy">
        <p class="eyebrow">Une projection du Palais</p>
        <h1>Infinite <em>Way</em></h1>
        <p>Chaque point déclenche un événement. Les chemins se rejoignent, mais le Palais se souvient du tien.</p>
      </div>
      <span class="projection-note">LE PALAIS · HORS DU TEMPS</span>
    </header>

    <p v-if="error" class="error" role="alert">{{ error }}</p>
    <div v-if="!state" class="loading-block">
      <p v-if="loading" role="status">Le moteur dessine les chemins…</p>
      <button v-else type="button" class="restart" @click="request()">Réessayer</button>
    </div>

    <div v-else class="stage">
      <section class="atlas" aria-labelledby="graph-title">
        <header class="panel-top">
          <div><p class="eyebrow">Plan de traversée</p><h2 id="graph-title">Les chemins</h2></div>
          <span class="depth">{{ path.length }} / {{ rows.length - 1 }} étapes</span>
        </header>
        <div class="atlas-body" :style="{ '--rows': rows.length }">
          <ol class="row-labels" aria-hidden="true">
            <li v-for="(row, level) in rows" :key="row"><small>0{{ level }}</small>{{ row }}</li>
          </ol>
          <div class="map" aria-label="Carte des ramifications">
            <svg viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
              <path
                v-for="line in lines"
                :key="line.key"
                :class="{ 'route-edge': routeEdges.has(line.key), 'next-edge': line.next, unreachable: !reachable.has(line.from.id) }"
                :d="`M ${line.from.x} ${line.from.y} C ${line.from.x} ${(line.from.y + line.to.y) / 2}, ${line.to.x} ${(line.from.y + line.to.y) / 2}, ${line.to.x} ${line.to.y}`"
                vector-effect="non-scaling-stroke"
              />
            </svg>
            <div
              v-for="node in graph"
              :key="node.id"
              class="point"
              :class="{ visited: selected.has(node.id), current: state.currentNodeId === node.id, opening: node.level === 1, dense: node.level === 2, unreachable: !reachable.has(node.id) }"
              :style="{ left: `${node.x}%`, top: `${node.y}%` }"
            >
              <button
                v-if="available.has(node.id)"
                type="button"
                class="dot is-choice"
                :disabled="loading"
                :aria-label="`Carte : ${node.label}`"
                @click="choose(node.id)"
              ><span aria-hidden="true">{{ eventGlyphs[node.eventType ?? ''] ?? '＋' }}</span></button>
              <span v-else class="dot" :title="node.label" :aria-label="node.label">{{ node.kind === 'junction' ? '◇' : '•' }}</span>
              <span v-if="node.level === 1 || node.kind === 'junction' || state.currentNodeId === node.id" class="node-label">{{ node.label }}</span>
            </div>
          </div>
        </div>
        <footer class="legend"><span><i class="legend-selected"></i> Parcouru</span><span><i class="legend-choice"></i> Accessible</span><span><i></i> À venir ou écarté</span></footer>
      </section>

      <section class="decision" aria-labelledby="decision-title">
        <header class="panel-top">
          <div><p class="eyebrow">Ta traversée</p><h2 id="decision-title">Ce que tu emportes</h2></div>
        </header>
        <dl class="resources">
          <div v-for="(label, key) in resourceLabels" :key="key"><dt>{{ label }}</dt><dd>{{ state.resources[key] }}</dd></div>
        </dl>
        <div class="decision-content" :aria-busy="loading">
          <p v-if="state.isComplete" class="eyebrow">Traversée terminée</p>
          <div v-if="latest" class="event-label">
            <span>{{ eventGlyphs[latest.event.eventType] }}</span>
            {{ eventLabels[latest.event.eventType] }} <span aria-hidden="true">·</span> {{ latest.event.title }}
          </div>
          <h3 ref="resultHeading" tabindex="-1">{{ latest?.title ?? 'Où vas-tu ?' }}</h3>
          <p v-if="latest && !state.pendingEvent" class="event-origin">{{ latest.event.description }}</p>
          <p class="result" aria-live="polite">{{ latest?.text ?? 'Les six pistes mènent quelque part. Les indices annoncent le genre de décision, pas le résultat.' }}</p>
          <p v-if="latest && deltaText(latest.delta)" class="delta">{{ deltaText(latest.delta) }}</p>
          <section v-if="state.pendingEvent" aria-label="Choix de l’événement" class="choices event-choices">
            <button v-for="choice in state.pendingEvent.choices" :key="choice.choiceId"
              type="button" :disabled="loading" @click="resolveEvent(choice.choiceId)">
              <strong>{{ choice.label }}</strong>
              <span>{{ choice.consequencePreview }}</span>
              <i aria-hidden="true">›</i>
            </button>
          </section>
          <section v-else-if="!state.isComplete" aria-label="Choix suivants" class="choices">
            <button v-for="choice in state.choices" :key="choice.id" type="button" :disabled="loading" @click="choose(choice.id)">
              <strong>{{ choice.label }}</strong>
              <span>{{ choice.hint }}</span>
              <i aria-hidden="true">↗</i>
            </button>
          </section>
          <details v-if="state.visits.length > 1" class="journal">
            <summary>Relire mon trajet ({{ state.visits.length }} étapes)</summary>
            <ol>
              <li v-for="visit in state.visits" :key="visit.nodeId"><b>{{ visit.title }}</b><p>{{ visit.text }}</p></li>
            </ol>
          </details>
        </div>
        <footer class="restart-row">
          <button type="button" class="restart" :disabled="loading" @click="request(state.seed, [], true)">Rejouer cette graine</button>
          <button type="button" class="restart" :disabled="loading" @click="request(undefined, [], true)">Autre graine</button>
        </footer>
      </section>
    </div>
    <p class="disclaimer">Prototype local. La partie d’Infinite Way n’est pas enregistrée et n’affecte ni ta progression ni tes sauvegardes.</p>
  </main>
</template>

<style scoped>
.way { --ink:#141021; --panel:#181524; --line:#443652; --muted:#bcb2cd; --gold:#f4cd94; --teal:#b9f4e3; min-height:100vh; box-sizing:border-box; color:#f6f2e9; padding:24px clamp(18px,4vw,70px) 25px; background:radial-gradient(ellipse at 29% 15%,#33274f 0%,transparent 54%),#100e1a; font:15px/1.5 system-ui,sans-serif; }
.top,.intro,.stage,.disclaimer,.loading-block,.error { max-width:1420px; margin-inline:auto; }
.top { display:flex; align-items:center; gap:20px; justify-content:space-between; border-bottom:1px solid var(--line); padding-bottom:14px; }
.back,.test-tag,.seed,.eyebrow,.depth { font-size:11px; letter-spacing:.13em; }
.back { color:var(--teal); text-decoration:none; }.back:hover { text-decoration:underline; }
.test-tag,.seed,.depth { color:var(--muted); }.test-tag { text-align:center; }
.intro { position:relative; isolation:isolate; display:grid; align-items:center; min-height:275px; margin-block:13px 15px; padding:24px clamp(15px,3vw,44px); border-radius:17px; overflow:hidden; background:radial-gradient(ellipse at 68% 16%,#83689c 0%,#3f2a58 38%,#181021 76%); border:1px solid #6c527680; }
.intro .projection { inset:0 0 0 24%; z-index:-3; }
.intro-veil { position:absolute; inset:0; z-index:-2; background:linear-gradient(90deg,#181122 2%,#20142ce8 22%,#2518326b 52%,transparent 74%),linear-gradient(0deg,#18112282,transparent 32%); }
.intro-copy { max-width:490px; }.projection-note { position:absolute; right:22px; bottom:14px; color:#d5c6e7; font-size:9px; letter-spacing:.2em; }
.intro h1 { font:clamp(43px,6vw,78px)/1 Georgia,serif; margin:4px 0 8px; letter-spacing:-.05em; }.intro em { color:var(--gold); font-weight:normal; }.intro-copy > p:last-child { color:#c0cbd5; margin:10px 0 0; }
.eyebrow { text-transform:uppercase; color:var(--teal); font-weight:630; margin:0; }
.stage { display:grid; grid-template-columns:minmax(0,1.8fr) minmax(280px,1fr); gap:16px; align-items:start; }
.atlas,.decision,.loading-block { background:var(--panel); border:1px solid var(--line); border-radius:14px; }
.panel-top { display:flex; justify-content:space-between; align-items:center; gap:8px; padding:14px 18px; border-bottom:1px solid var(--line); }
h2 { font:25px/1.13 Georgia,serif; margin:3px 0 0; }.atlas-body { display:flex; padding:0 12px 0 18px; }
.row-labels { flex:0 0 106px; display:grid; grid-template-rows:repeat(var(--rows),1fr); list-style:none; padding:0; margin:0; border-right:1px solid var(--line); }
.row-labels li { display:flex; align-items:center; gap:7px; color:var(--muted); font-size:11px; line-height:1.2; border-bottom:1px solid  #3c2b49; padding-right:6px; }.row-labels li:last-child { border-bottom:0; }.row-labels small { color:#7891a4; font-variant-numeric:tabular-nums; }
.map { position:relative; flex:1; min-width:0; min-height:530px; }
.map svg { position:absolute; inset:0; width:100%; height:100%; overflow:visible; }.map path { fill:none; stroke:#6e5d89; stroke-width:1; }.map .next-edge { stroke:#c4f3e4; stroke-width:1.5; }.map .route-edge { stroke:var(--gold); stroke-width:2.5; }
.map path.unreachable { opacity:.27; }.point.unreachable:not(.visited) { opacity:.45; }
.point.dense .dot:not(.is-choice) { min-width:17px; height:17px; font-size:10px; }
.map { background-color:#21182c; background-image:repeating-linear-gradient(to bottom,transparent 0 calc(100% / var(--rows) - 1px),#3b2e47 calc(100% / var(--rows) - 1px) calc(100% / var(--rows))),radial-gradient(ellipse at 52% 38%,#533b69 0%,transparent 65%); }
.point { position:absolute; z-index:1; transform:translate(-50%,-50%); }.point.current { z-index:2; }
.dot { display:grid; place-items:center; box-sizing:border-box; min-width:20px; height:20px; padding:0; border:1px solid #587081; border-radius:50%; background:#1b2936; color:#a0b7c8; font:15px/1 system-ui,sans-serif; }
.is-choice { min-width:30px; height:30px; color:#0d2826; background:var(--teal); border-color:#c5f5e9; cursor:pointer; }.is-choice:hover { background:#cffcf1; }.is-choice:disabled { cursor:wait; opacity:.65; }
.visited .dot { border-color:var(--gold); background:#433525; color:var(--gold); }.current .dot { box-shadow:0 0 0 4px #f2c87936; background:var(--gold); color:#2c2212; }
.node-label { position:absolute; left:50%; top:calc(100% + 3px); transform:translateX(-50%); white-space:nowrap; font-size:10px; text-align:center; color:var(--muted); background:var(--panel); padding:0 2px; border-radius:2px; }
.point.current .node-label { color:var(--gold); }
.legend,.restart-row { display:flex; flex-wrap:wrap; gap:10px 16px; padding:12px 18px; border-top:1px solid var(--line); }.legend span { display:inline-flex; align-items:center; gap:6px; color:var(--muted); font-size:11px; }.legend i { width:8px; height:8px; border-radius:50%; background:#587081; }.legend .legend-selected { background:var(--gold); }.legend .legend-choice { background:var(--teal); }
.resources { display:grid; grid-template-columns:repeat(3,1fr); margin:0; padding:12px 14px; border-bottom:1px solid var(--line); }.resources > div { text-align:center; border-right:1px solid var(--line); }.resources > div:last-child { border-right:0; }.resources dt { color:var(--muted); font-size:11px; }.resources dd { font:23px Georgia,serif; margin:3px 0 0; color:var(--gold); }
.event-label { display:flex; align-items:center; gap:7px; color:#d9bcee; font-size:10px; letter-spacing:.1em; text-transform:uppercase; font-weight:650; margin-bottom:5px; }
.event-origin { margin:5px 0 0; color:#c6a9da; font-size:12px; }
.event-choices button { border-color:#856497; background:#392846; }
.decision-content { padding:14px 18px; }.decision-content h3 { margin:0; font:25px Georgia,serif; }.result { margin:8px 0 12px; color:#d5dde5; }.delta { margin:1px 0 12px; color:var(--gold); font-size:13px; font-weight:650; }
.choices { display:grid; grid-template-columns:repeat(2,minmax(0,1fr)); gap:8px; }.choices button { position:relative; padding:9px 23px 10px 10px; border:1px solid #665379; border-radius:8px; color:#f8f6f0; text-align:left; background:#29213a; cursor:pointer; font:inherit; }.choices button:hover:not(:disabled) { border-color:var(--teal); background:#413553; }.choices button:disabled { cursor:wait; opacity:.64; }.choices strong,.choices span { display:block; line-height:1.35; }.choices strong { font-size:13px; }.choices span { color:#b5c6d1; font-size:11px; margin-top:4px; }.choices i { position:absolute; top:8px; right:8px; color:var(--teal); font-style:normal; }
.journal { margin-top:15px; color:var(--muted); font-size:12px; }.journal summary { cursor:pointer; color:var(--teal); }.journal ol { padding-left:19px; }.journal p { margin:1px 0 7px; }
.restart { border:1px solid #735f88; border-radius:6px; background:#30243e; color:#deebef; padding:6px 10px; cursor:pointer; }.restart:disabled { opacity:.55; cursor:wait; }.restart:hover:not(:disabled) { border-color:var(--teal); }
.error,.loading-block { padding:12px 18px; }.error { background:#3e252a; border-radius:6px; color:#ffd2d3; }.disclaimer { color:var(--muted); margin-top:16px; font-size:11px; }
button:focus-visible,a:focus-visible,h3:focus-visible { outline:2px solid #fff3c9; outline-offset:3px; }
@media(max-width:920px) { .stage { grid-template-columns:1fr; }.map { min-height:470px; } }
@media(max-width:570px) { .intro .projection { inset:0 -16% 0 12%; }.intro h1{font-size:45px;}.projection-note{display:none;}.intro { min-height:205px; }.top { gap:8px; }.test-tag { display:none; }.atlas-body { padding-left:8px; }.row-labels { flex-basis:45px; }.row-labels li { font-size:0; }.row-labels small { font-size:11px; }.is-choice { min-width:23px; height:23px; }.point.opening:not(.current) .node-label { display:none; }.map { min-height:390px; } }
</style>
