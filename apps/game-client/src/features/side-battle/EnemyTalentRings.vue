<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, useId, watch } from 'vue';
import type { EnemyTalentTreeDto } from '../combat/types/combatContracts';

const props = defineProps<{
  name: string;
  portrait?: string;
  level?: number | null;
  talents: EnemyTalentTreeDto;
  bonus?: number | null;
}>();
const emit = defineEmits<{ close: [] }>();
const titleId = useId();
const modal = ref<HTMLDialogElement>();
const back = ref<HTMLButtonElement>();
const selected = ref(0);
let opener: HTMLElement | null = null;

onMounted(() => {
  opener = document.activeElement instanceof HTMLElement ? document.activeElement : null;
  if (typeof modal.value?.showModal === 'function') modal.value.showModal();
  else modal.value?.setAttribute('open', '');
  back.value?.focus({ preventScroll: true });
});

onBeforeUnmount(() => {
  modal.value?.close?.();
  if (opener?.isConnected) opener.focus({ preventScroll: true });
});

function handleKey(event: KeyboardEvent) {
  if (event.key !== 'Escape') return;
  event.preventDefault();
  if (!event.repeat) emit('close');
}

const center = 180;
const innate = computed(() => props.talents.talents.find((entry) => entry.kind === 'Innate'));
const classical = computed(() => props.talents.talents.filter((entry) => entry.kind === 'Branch'));
const final = computed(() => props.talents.talents.find((entry) => entry.kind === 'Final'));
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
const active = computed(() => points.value.find((point) => point.rank === selected.value) ?? points.value[0]);
watch(active, (point) => { if (point) selected.value = point.rank; }, { immediate: true });

function pointLabel(kind: EnemyTalentTreeDto['talents'][number]['kind'], rank: number) {
  if (kind === 'Innate') return 'Talent inné';
  if (kind === 'Final') return 'Talent final';
  return `Anneau ${String(rank).padStart(2, '0')}`;
}
</script>

<template>
  <dialog ref="modal" class="enemy-rings" :aria-labelledby="titleId" closedby="none"
    @pointerdown.stop @click.stop @keydown.stop="handleKey" @cancel.prevent.stop="emit('close')">
    <header class="rings-header">
      <div>
        <p class="rings-kicker">Dossier de combat · Les Anneaux du Palais</p>
        <h2 :id="titleId">{{ name }}</h2>
      </div>
      <button ref="back" class="rings-back" type="button" autofocus @click="emit('close')">← Retour au dossier</button>
    </header>

    <div class="rings-content">
      <nav class="rings-index rings-panel" aria-label="Talents actifs">
        <p class="rings-kicker">Anneaux classiques</p>
        <h3>Talents actifs</h3>
        <p v-if="level != null" class="rings-meta">Niveau {{ level }}<template v-if="bonus != null"> · +{{ bonus }} % aux caractéristiques de base</template></p>
        <p class="rings-meta">{{ talents.branchName || 'Aucune branche active' }}
          <template v-if="talents.branchName"> · {{ talents.branchRank }}/{{ talents.branchSize }}</template>
        </p>
        <ul>
          <li v-for="point in points" :key="point.rank">
            <button type="button" :aria-pressed="active?.rank === point.rank"
              :data-enemy-talent="point.rank" @click="selected = point.rank">
              <small>{{ pointLabel(point.entry.kind, point.rank) }}</small>
              <strong>{{ point.entry.name }}</strong>
            </button>
          </li>
        </ul>
      </nav>

      <div class="rings-map rings-panel">
        <svg viewBox="0 0 360 360" focusable="false" aria-hidden="true">
          <path d="M22 180H338M180 22V338M68 68L292 292M292 68L68 292" class="rings-guide" />
          <circle v-for="ring in rings" :key="ring.rank" data-ring-track
            :cx="center" :cy="center" :r="ring.radius" :class="{ current: active?.rank === ring.rank }" />
          <polyline :points="points.map(({ x, y }) => `${x},${y}`).join(' ')" class="rings-trail" />
          <circle v-for="ring in rings.filter((entry) => !entry.entry)" :key="ring.rank"
            data-empty-ring :cx="ring.x" :cy="ring.y" r="4" />
        </svg>
        <button v-for="point in points" :key="point.rank" type="button" tabindex="-1"
          class="rings-star" :class="{ 'rings-core': point.rank === 0, 'rings-final': point.entry.kind === 'Final' }"
          :aria-pressed="active?.rank === point.rank" :aria-label="point.entry.name" :title="point.entry.name"
          :style="{ left: `${point.x / 3.6}%`, top: `${point.y / 3.6}%` }" @click="selected = point.rank">
          <img v-if="point.rank === 0 && portrait" :src="portrait" alt="" />
          <span v-else>{{ point.rank === 0 ? '✦' : point.entry.kind === 'Final' ? '◆' : point.rank }}</span>
        </button>
      </div>

      <section class="rings-inspector rings-panel" data-enemy-talent-detail aria-live="polite">
        <template v-if="active">
          <p class="rings-kicker">{{ pointLabel(active.entry.kind, active.rank) }}</p>
          <h3>{{ active.entry.name }}</h3>
          <p class="rings-detail">{{ active.entry.detail }}</p>
          <p v-if="active.entry.kind !== 'Innate'" class="rings-bonus">Ce point de talent ajoute +10 % aux caractéristiques de base.</p>
        </template>
        <p v-else>Aucun talent actif renseigné.</p>
      </section>
    </div>

    <footer class="rings-footer">
      <span>Consultation · seuls les talents actifs sont détaillés.</span>
      <span><kbd>Échap</kbd> Retour au dossier</span>
    </footer>
  </dialog>
</template>

<style scoped>
.enemy-rings {
  box-sizing:border-box; width:min(940px,calc(100vw - 2rem)); max-width:none;
  max-height:calc(100dvh - 2rem); margin:auto; padding:0;
  color:#e8e4d7; color-scheme:dark; background:#0d191e;
  border:1px solid #9a8056; border-radius:.8rem;
  box-shadow:0 24px 70px #02070bd6; overflow:auto;
  font:500 .84rem/1.5 system-ui,sans-serif;
}
.enemy-rings::backdrop { background:#091016bb; }
.rings-header, .rings-footer {
  display:flex; flex-wrap:wrap; align-items:center; justify-content:space-between;
  gap:.35rem 1rem; padding:.75rem 1rem; background:#16262a; color:#d5e0d9;
}
.rings-header { border-bottom:1px solid #a68e594f; }
.rings-footer { border-top:1px solid #a68e594f; font-size:.75rem; }
.rings-kicker {
  margin:0; color:#edca89; font:750 .68rem/1.45 system-ui,sans-serif;
  letter-spacing:.12em; text-transform:uppercase;
}
.rings-header h2, .rings-content h3 { margin:.12em 0; color:#fff1d2; font:500 1.6rem/1.15 var(--font-display,Georgia),serif; }
.rings-header h2 { font-size:clamp(1.65rem,3vw,2.4rem); }
.rings-back { padding:.43rem .62rem; color:#f6ecd4; background:#253934; border:1px solid #876f46; border-radius:.35rem; cursor:pointer; }
.rings-back:hover { background:#354a41; }
.rings-content { display:grid; grid-template-columns:minmax(155px, .7fr) minmax(0,1.5fr) minmax(175px, .9fr); gap:.65rem; padding:.65rem; }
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
.rings-index button strong { line-height:1.2; font-size:.79rem; }
.rings-index button[aria-pressed=true] { border-color:#eed399; color:#fff0c9; background:#344331; }
.rings-index button:hover { background:#314440; }
.rings-map {
  position:relative; margin:auto 0; aspect-ratio:1; isolation:isolate;
  background:radial-gradient(ellipse at center,#46716177,transparent 58%),
    radial-gradient(circle at 20% 27%,#8ca9a5 1px,transparent 1.5px),
    radial-gradient(circle at 77% 66%,#8ca9a5 1px,transparent 1.5px),#101d2a;
}
.rings-map svg { display:block; width:100%; height:100%; overflow:visible; }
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
.rings-inspector { background:linear-gradient(150deg,#2c342e,#142328 75%); }
.rings-detail { color:#eee7d7; margin:.65rem 0; }
.rings-bonus { padding:.45rem; color:#cae7d8; background:#28423d; border-left:2px solid #8bc3ab; font-size:.78rem; }
.enemy-rings button:focus-visible { outline:2px solid #ffe6aa; outline-offset:2px; }
@media (max-width:680px) {
  .rings-content { grid-template-columns:minmax(0, 1fr) minmax(0, 1fr); }
  .rings-inspector { grid-column:1 / -1; }
}
</style>
