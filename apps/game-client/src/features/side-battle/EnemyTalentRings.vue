<script setup lang="ts">
import { computed, nextTick, ref } from 'vue';
import TalentAtlasFloat from '../../shared/components/TalentAtlasFloat.vue';
import { oppositeTalentAtlasEdge } from '../../shared/components/talentAtlasDock';
import PalaceMenuScreen from '../../shared/components/PalaceMenuScreen.vue';
import TalentAtlasSky from '../../shared/components/TalentAtlasSky.vue';
import type { EnemyTalentTreeDto } from '../combat/types/combatContracts';

const props = defineProps<{
  name: string;
  portrait?: string;
  level?: number | null;
  talents: EnemyTalentTreeDto;
  bonus?: number | null;
  motion?: boolean;
}>();
const emit = defineEmits<{ close: [] }>();
const selected = ref<number | null>(null);
const map = ref<HTMLElement>();
const indexOpen = ref(false);
const indexToggle = ref<HTMLButtonElement>();
const detailSide = ref<'left' | 'right'>('right');
const detailHeading = ref<HTMLElement>();
let detailOpener: HTMLElement | null = null;

function closeIndex() {
  indexOpen.value = false;
  indexToggle.value?.focus({ preventScroll: true });
}

async function inspect(rank: number, event: MouseEvent, fromIndex = false) {
  detailOpener = event.currentTarget instanceof HTMLElement ? event.currentTarget : null;
  detailSide.value = fromIndex ? 'right' : oppositeTalentAtlasEdge(detailOpener, map.value);
  if (detailSide.value === 'left' || fromIndex) indexOpen.value = false;
  if (fromIndex) detailOpener = indexToggle.value ?? null;
  selected.value = rank;
  if (event.detail === 0 || fromIndex) {
    await nextTick();
    detailHeading.value?.focus({ preventScroll: true });
  }
}

async function clearDetail() {
  selected.value = null;
  await nextTick();
  if (detailOpener?.isConnected) detailOpener.focus({ preventScroll: true });
  detailOpener = null;
}

const center = 180;
// The Island's Sentinelle publishes lower-case kinds and calls a branch node "talent".
const entries = computed(() => props.talents.talents.map(entry => ({
  ...entry, kind: entry.kind === 'talent' ? 'branch' : entry.kind.toLowerCase(),
})));
const innate = computed(() => entries.value.find((entry) => entry.kind === 'innate'));
const classical = computed(() => entries.value.filter((entry) => entry.kind === 'branch'));
const final = computed(() => entries.value.find((entry) => entry.kind === 'final'));
const classicalCount = computed(() => Math.max(classical.value.length, props.talents.branchSize));
const rings = computed(() => {
  const count = classicalCount.value + (final.value ? 1 : 0);
  return Array.from({ length: count }, (_, index) => {
    const radius = 30 + (index + 1) * 127 / Math.max(5, count);
    const angle = (-115 + index * 75) * Math.PI / 180;
    return {
      rank: index + 1,
      radius,
      x: center + Math.cos(angle) * radius,
      y: center + Math.sin(angle) * radius,
      entry: index === classicalCount.value ? final.value : classical.value[index],
    };
  });
});
const points = computed(() => [
  ...(innate.value ? [{ rank: 0, entry: innate.value, x: center, y: center }] : []),
  ...rings.value.flatMap((ring) => ring.entry ? [{ ...ring, entry: ring.entry }] : []),
]);
const active = computed(() => points.value.find((point) => point.rank === selected.value));

function pointLabel(kind: string, rank: number) {
  if (kind === 'innate') return 'Talent inné';
  if (kind === 'final') return 'Talent final';
  return `Anneau ${String(rank).padStart(2, '0')}`;
}
</script>

<template>
  <PalaceMenuScreen mode="enemy" nocturne :title="name" subtitle="Atlas des Veilles · Dossier de combat"
    :motion="motion ?? true" close-label="Retour au dossier" @close="emit('close')">
    <div class="rings-toolbar">
      <button ref="indexToggle" class="rings-index-toggle" type="button" :aria-expanded="indexOpen"
        @click="indexOpen = !indexOpen; if (indexOpen && detailSide === 'left') selected = null">Talents actifs</button>
      <p v-if="level != null" class="rings-meta">Niveau {{ level }}<template v-if="bonus != null"> · +{{ bonus }} % aux caractéristiques de base</template></p>
      <p class="rings-meta">{{ talents.branchName || 'Aucune branche active' }}
        <template v-if="talents.branchName"> · {{ talents.branchRank }}/{{ talents.branchSize }}</template>
      </p>
    </div>

    <div ref="map" class="rings-content">
      <TalentAtlasFloat v-if="indexOpen" navigation class="rings-index" side="left" label="Talents actifs"
        close-label="Fermer la liste des talents" @close="closeIndex">
        <p class="rings-kicker">Anneaux classiques</p>
        <h3>Talents actifs</h3>
        <ul>
          <li v-for="point in points" :key="point.rank">
            <button type="button" :aria-pressed="active?.rank === point.rank"
              :data-enemy-talent-index="point.rank" @click="inspect(point.rank, $event, true)">
              <small>{{ pointLabel(point.entry.kind, point.rank) }}</small>
              <strong>{{ point.entry.name }}</strong>
            </button>
          </li>
        </ul>
      </TalentAtlasFloat>

      <div class="rings-map rings-panel">
        <TalentAtlasSky :motion="motion" />
        <div class="rings-constellation">
          <svg viewBox="0 0 360 360" focusable="false" aria-hidden="true">
            <path d="M22 180H338M180 22V338M68 68L292 292M292 68L68 292" class="rings-guide" />
            <circle v-for="ring in rings" :key="ring.rank" data-ring-track
              :cx="center" :cy="center" :r="ring.radius" :class="{ current: active?.rank === ring.rank }" />
            <polyline :points="points.map(({ x, y }) => `${x},${y}`).join(' ')" class="rings-trail" />
            <circle v-for="ring in rings.filter((entry) => !entry.entry)" :key="ring.rank"
              data-empty-ring :cx="ring.x" :cy="ring.y" r="4" />
          </svg>
          <button v-for="point in points" :key="point.rank" type="button"
            class="rings-star" :data-enemy-talent="point.rank" :class="{ 'rings-core': point.rank === 0, 'rings-final': point.entry.kind === 'final' }"
            :aria-pressed="active?.rank === point.rank" :aria-label="point.entry.name" :title="point.entry.name"
            :style="{ left: `${point.x / 3.6}%`, top: `${point.y / 3.6}%` }" @click="inspect(point.rank, $event)">
            <img v-if="point.rank === 0 && portrait" :src="portrait" alt="" />
            <span v-else>{{ point.rank === 0 ? '✦' : point.entry.kind === 'final' ? '◆' : point.rank }}</span>
          </button>
        </div>
      </div>

      <TalentAtlasFloat v-if="active" class="rings-inspector" :side="detailSide" label="Détail du talent"
        close-label="Fermer le détail du talent" data-enemy-talent-detail @close="clearDetail">
        <div aria-live="polite">
          <p class="rings-kicker">{{ pointLabel(active.entry.kind, active.rank) }}</p>
          <h3 ref="detailHeading" tabindex="-1">{{ active.entry.name }}</h3>
          <p class="rings-detail">{{ active.entry.detail }}</p>
          <p v-if="active.entry.kind !== 'innate'" class="rings-bonus">Ce point de talent ajoute +10 % aux caractéristiques de base.</p>
        </div>
      </TalentAtlasFloat>
    </div>

    <footer class="rings-footer">
      <span>Consultation · seuls les talents actifs sont détaillés.</span>
      <span><kbd>Échap</kbd> Retour au dossier</span>
    </footer>
  </PalaceMenuScreen>
</template>

<style scoped>
.rings-footer { display: flex; flex-wrap: wrap; justify-content: space-between; gap: .35rem 1rem; padding: .8rem 0;
  color: #c9d8cd; font: 500 .78rem/1.45 system-ui; }
.rings-kicker { margin: 0; color: var(--gold); font: 750 .68rem/1.45 system-ui; letter-spacing: .12em; text-transform: uppercase; }
.rings-content h3 { margin: .2em 0; color: var(--ink); font: 500 1.65rem/1.15 var(--font-display, Georgia), serif; }
.rings-content { flex: 1; position: relative; isolation: isolate; display: grid;
  min-height: max(410px, 67dvh); }
.rings-panel { min-width: 0; border: 1px solid #8e7b594d; border-radius: .55rem; background: var(--panel-2); }
.rings-toolbar { display: flex; flex-wrap: wrap; align-items: center; gap: .45rem .9rem; margin-bottom: .45rem; }
.rings-index-toggle { color: #fff1d2; background: var(--panel-2); border: 1px solid #9c8456; border-radius: .4rem;
  padding: .35rem .65rem; cursor: pointer; font: 660 .84rem/1.3 system-ui; }
.rings-index-toggle[aria-expanded=true] { background: var(--raise); }
.rings-meta { margin: 0; color: #bcd3c7; font: 500 .78rem/1.3 system-ui; }
.rings-index ul { display:grid; gap:.3rem; padding:0; margin:.6rem 0 0; list-style:none; }
.rings-index ul button {
  display:grid; justify-items:start; gap:.05rem; width:100%; padding:.28rem .48rem;
  text-align:left; color:var(--ink); background:var(--panel); border:1px solid var(--line);
  border-radius:.28rem; cursor:pointer;
}
.rings-index ul button small { color:var(--ink-3); font-size:.63rem; }
.rings-index ul button strong { line-height:1.2; font-size:.89rem; }
.rings-index ul button[aria-pressed=true] { border-color:var(--carnet-edge); color:#fff0c9; background:var(--carnet-forest); }
.rings-index ul button[aria-pressed=true] small { color:#f0dfb6; }
.rings-index ul button:not([aria-pressed=true]):hover { background:var(--raise); }
.rings-map { position: relative; display: grid; place-items: center; isolation: isolate; overflow: hidden;
  background: var(--carnet-engraving); }
.rings-constellation { position: relative; width: min(96%, 78dvh); aspect-ratio: 1; }
.rings-constellation svg { display: block; width: 100%; height: 100%; }
.rings-guide { fill:none; stroke:#9d81b72c; }
[data-ring-track] { fill:none; stroke:#b0a1c875; stroke-dasharray:1.6 4.5; stroke-width:.9; }
[data-ring-track].current { stroke:#efd39a; stroke-width:1.5; stroke-dasharray:none; }
.rings-trail { fill:none; stroke:#f9db9978; stroke-width:1.4; }
[data-empty-ring] { fill:var(--carnet-deep); stroke:#9d89b680; }
.rings-star {
  position:absolute; transform:translate(-50%,-50%); display:grid; place-items:center;
  box-sizing:border-box; width:clamp(24px,3vw,32px); height:clamp(24px,3vw,32px); padding:0;
  border-radius:50%; border:1px solid #bda7df; color:#e0cdf5; background:var(--carnet-deep);
  font:750 .75rem system-ui; cursor:pointer; overflow:hidden;
}
.rings-star:is(:hover,[aria-pressed=true]) { border-color:#f6d395; color:#f6d395; background:#423129; box-shadow:0 0 13px #f6d39594; }
.rings-star.rings-core { width:14%; height:14%; border-color:#f6d395; font-size:1.3rem; }
.rings-star.rings-core img { display:block; width:100%; height:100%; object-fit:cover; background:var(--panel); }
.rings-star.rings-final:not([aria-pressed=true]) { border-color:#f6d395; color:#f6d395; }
.rings-detail { color:var(--ink); margin:.65rem 0; }
.rings-bonus { padding:.45rem; color:var(--mint); background:var(--wash-sap); border-left:2px solid var(--sap); font-size:.78rem; }
button:focus-visible { outline:2px solid #ffe6aa; outline-offset:2px; }
</style>
