<script setup lang="ts">
import { computed, nextTick, ref } from 'vue';
import TalentAtlasScreen from '../../shared/components/TalentAtlasScreen.vue';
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
const list = ref<HTMLElement>();
const detailHeading = ref<HTMLElement>();
let detailOpener: HTMLElement | null = null;

async function inspect(rank: number, event: MouseEvent) {
  detailOpener = event.currentTarget instanceof HTMLElement ? event.currentTarget : null;
  selected.value = rank;
  if (event.detail === 0) {
    await nextTick();
    detailHeading.value?.focus({ preventScroll: true });
  }
}

async function clearDetail() {
  const rank = selected.value;
  selected.value = null;
  await nextTick();
  if (detailOpener?.isConnected && detailOpener.tabIndex >= 0) detailOpener.focus({ preventScroll: true });
  else if (rank != null) list.value?.querySelector<HTMLButtonElement>(`[data-enemy-talent="${rank}"]`)?.focus({ preventScroll: true });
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
  <TalentAtlasScreen mode="enemy" :title="name" subtitle="Atlas des Veilles · Dossier de combat"
    close-label="Retour au dossier" @close="emit('close')">
    <div class="rings-content" :class="{ 'rings-content--detail': !!active }">
      <nav ref="list" class="rings-index rings-panel" aria-label="Talents actifs">
        <p class="rings-kicker">Anneaux classiques</p>
        <h3>Talents actifs</h3>
        <p v-if="level != null" class="rings-meta">Niveau {{ level }}<template v-if="bonus != null"> · +{{ bonus }} % aux caractéristiques de base</template></p>
        <p class="rings-meta">{{ talents.branchName || 'Aucune branche active' }}
          <template v-if="talents.branchName"> · {{ talents.branchRank }}/{{ talents.branchSize }}</template>
        </p>
        <ul>
          <li v-for="point in points" :key="point.rank">
            <button type="button" :aria-pressed="active?.rank === point.rank"
              :data-enemy-talent="point.rank" @click="inspect(point.rank, $event)">
              <small>{{ pointLabel(point.entry.kind, point.rank) }}</small>
              <strong>{{ point.entry.name }}</strong>
            </button>
          </li>
        </ul>
      </nav>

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
          <button v-for="point in points" :key="point.rank" type="button" tabindex="-1"
            class="rings-star" :class="{ 'rings-core': point.rank === 0, 'rings-final': point.entry.kind === 'final' }"
            :aria-pressed="active?.rank === point.rank" :aria-label="point.entry.name" :title="point.entry.name"
            :style="{ left: `${point.x / 3.6}%`, top: `${point.y / 3.6}%` }" @click="inspect(point.rank, $event)">
            <img v-if="point.rank === 0 && portrait" :src="portrait" alt="" />
            <span v-else>{{ point.rank === 0 ? '✦' : point.entry.kind === 'final' ? '◆' : point.rank }}</span>
          </button>
        </div>
      </div>

      <section v-if="active" class="rings-inspector rings-panel" aria-label="Détail du talent" data-enemy-talent-detail>
        <button class="rings-detail-close" type="button" aria-label="Fermer le détail du talent" @click="clearDetail">×</button>
        <div aria-live="polite">
          <p class="rings-kicker">{{ pointLabel(active.entry.kind, active.rank) }}</p>
          <h3 ref="detailHeading" tabindex="-1">{{ active.entry.name }}</h3>
          <p class="rings-detail">{{ active.entry.detail }}</p>
          <p v-if="active.entry.kind !== 'innate'" class="rings-bonus">Ce point de talent ajoute +10 % aux caractéristiques de base.</p>
        </div>
      </section>
    </div>

    <footer class="rings-footer">
      <span>Consultation · seuls les talents actifs sont détaillés.</span>
      <span><kbd>Échap</kbd> Retour au dossier</span>
    </footer>
  </TalentAtlasScreen>
</template>

<style scoped>
.rings-footer { display: flex; flex-wrap: wrap; justify-content: space-between; gap: .35rem 1rem; padding: .8rem 0;
  color: #c9d8cd; font: 500 .78rem/1.45 system-ui; }
.rings-kicker { margin: 0; color: #edca89; font: 750 .68rem/1.45 system-ui; letter-spacing: .12em; text-transform: uppercase; }
.rings-content h3 { margin: .2em 0; color: #fff1d2; font: 500 1.65rem/1.15 var(--font-display, Georgia), serif; }
.rings-content { flex: 1; display: grid; grid-template-columns: minmax(185px, .26fr) minmax(0, 1fr);
  gap: .75rem; min-height: max(410px, 60dvh); }
.rings-content--detail { grid-template-columns: minmax(185px, .26fr) minmax(0, 1fr) clamp(220px,24%,340px); }
.rings-panel { min-width:0; border:1px solid #8e7b594d; border-radius:.55rem; background:#152327; overflow-wrap:anywhere; }
.rings-index,.rings-inspector { padding:.75rem; }
.rings-meta { margin:.28rem 0; color:#bcd3c7; font-size:.78rem; }
.rings-index ul { display:grid; gap:.3rem; padding:0; margin:.6rem 0 0; list-style:none; }
.rings-index button {
  display:grid; justify-items:start; gap:.05rem; width:100%; padding:.28rem .48rem;
  text-align:left; color:#e5eee2; background:#1b302e; border:1px solid #83a79665;
  border-radius:.28rem; cursor:pointer;
}
.rings-index button small { color:#b8cfc0; font-size:.63rem; }
.rings-index button strong { line-height:1.2; font-size:.89rem; }
.rings-index button[aria-pressed=true] { border-color:#eed399; color:#fff0c9; background:#344331; }
.rings-index button:hover { background:#314440; }
.rings-map { position: relative; display: grid; place-items: center; isolation: isolate; overflow: hidden;
  background: radial-gradient(ellipse at center,#46716177,transparent 58%), #101d2a; }
.rings-constellation { position: relative; width: min(96%, 68dvh); aspect-ratio: 1; }
.rings-constellation svg { display: block; width: 100%; height: 100%; }
.rings-guide { fill:none; stroke:#86ab991f; }
[data-ring-track] { fill:none; stroke:#92bdab67; stroke-dasharray:1.6 4.5; stroke-width:.9; }
[data-ring-track].current { stroke:#efd39a; stroke-width:1.5; stroke-dasharray:none; }
.rings-trail { fill:none; stroke:#f9db9978; stroke-width:1.4; }
[data-empty-ring] { fill:#14252e; stroke:#8aaf9f80; }
.rings-star {
  position:absolute; transform:translate(-50%,-50%); display:grid; place-items:center;
  box-sizing:border-box; width:clamp(24px,3vw,32px); height:clamp(24px,3vw,32px); padding:0;
  border-radius:50%; border:1px solid #9cd6ba; color:#c8f1dd; background:#163432;
  font:750 .75rem system-ui; cursor:pointer; overflow:hidden;
}
.rings-star:is(:hover,[aria-pressed=true]) { border-color:#f6d395; color:#262819; background:#f6d395; box-shadow:0 0 13px #f6d39594; }
.rings-star.rings-core { width:14%; height:14%; border-color:#f6d395; font-size:1.3rem; }
.rings-star.rings-core img { display:block; width:100%; height:100%; object-fit:cover; background:#1a3030; }
.rings-star.rings-final:not([aria-pressed=true]) { border-color:#f6d395; color:#f6d395; }
.rings-inspector { position: relative; background:linear-gradient(150deg,#2c342e,#142328 75%); }
.rings-inspector h3 { padding-right: 1.55rem; }
.rings-detail-close { position: absolute; right: .6rem; top: .55rem; width: 2rem; height: 2rem;
  color: #fff0cf; background: #20302f; border: 1px solid #8e7b597e; border-radius: .4rem; cursor: pointer; font-size: 1.2rem; }
.rings-detail { color:#eee7d7; margin:.65rem 0; }
.rings-bonus { padding:.45rem; color:#cae7d8; background:#28423d; border-left:2px solid #8bc3ab; font-size:.78rem; }
button:focus-visible { outline:2px solid #ffe6aa; outline-offset:2px; }
@media (max-width:920px) {
  .rings-content { grid-template-columns: minmax(165px, .38fr) minmax(0, 1fr); }
  .rings-inspector { grid-column:1 / -1; }
}
</style>
