<script setup lang="ts">
import { computed, onBeforeUnmount, shallowRef, watch } from 'vue';
import type { Fighter } from './battle';
import type { BattleAnchors } from './formation';
import { isTimeSuspended, thawedByReplay } from './minaTimeSuspension';

const props = defineProps<{ fighters: readonly Fighter[]; points: BattleAnchors; animated: boolean }>();
const suspended = computed(() => props.fighters.filter(isTimeSuspended));
const thaw = shallowRef<ReadonlyMap<string, number>>(new Map());
const timeouts = new Map<string, ReturnType<typeof setTimeout>>();
let serial = 0;

watch(() => props.fighters, (after, before) => {
  const now = new Map(thaw.value);
  const inactive = new Set(after.filter(fighter => fighter.hp > 0 && !isTimeSuspended(fighter)).map(fighter => fighter.id));
  for (const id of now.keys()) if (!inactive.has(id)) {
    clearTimeout(timeouts.get(id));
    timeouts.delete(id);
    now.delete(id);
  }
  for (const id of thawedByReplay(before, after)) {
    clearTimeout(timeouts.get(id));
    now.set(id, ++serial);
    timeouts.set(id, setTimeout(() => {
      const current = new Map(thaw.value);
      current.delete(id);
      thaw.value = current;
      timeouts.delete(id);
    }, 420));
  }
  thaw.value = now;
});
onBeforeUnmount(() => { for (const timer of timeouts.values()) clearTimeout(timer); });
const marks = computed(() => [
  ...suspended.value.map(({ id }) => ({ id, phase: 'hold' as const, key: id })),
  ...[...thaw.value].map(([id, n]) => ({ id, phase: 'thaw' as const, key: `${id}:${n}` })),
].flatMap(mark => {
  const p = props.points[mark.id];
  if (!p) return [];
  const height = Math.max(20, (p.feet - p.y) * 6);
  return [{ ...mark, x: p.groundX * 10, y: p.feet * 6 - height * .38,
    rx: Math.max(18, (p.width ?? 5) * 5), ry: height * .36 }];
}));
</script>

<template>
  <svg v-if="marks.length" class="suspension-targets" :class="{ animated }"
    viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g v-for="mark in marks" :key="mark.key" :data-time-suspension="mark.phase" :data-time-target="mark.id"
      :transform="`translate(${mark.x} ${mark.y})`">
      <g v-if="mark.phase === 'hold'" class="held-time">
        <ellipse class="held-orbit" :rx="mark.rx" :ry="mark.ry" />
        <path class="held-spark" :d="`M${mark.rx} -6v12m-5-6h10M${-mark.rx} -9v8m-3-4h6`" />
        <path class="held-notch" :d="`M${-mark.rx*.64} ${mark.ry*.75}l-4 5m${mark.rx*1.28+4} -5 4 5`" />
      </g>
      <g v-else class="resumed-time">
        <ellipse class="resumed-orbit" :rx="mark.rx" :ry="mark.ry" />
        <path class="resumed-dashes" :d="`M${-mark.rx} 0l-10 0M${mark.rx} 0l10 0M0 ${-mark.ry}v-8M0 ${mark.ry}v8`" />
      </g>
    </g>
  </svg>
</template>

<style scoped>
.suspension-targets { position:absolute; z-index:8; inset:0; width:100%; height:100%; overflow:hidden; pointer-events:none; }
.held-orbit,.resumed-orbit { fill:none; stroke:#c3b4ed; stroke-width:1.15; stroke-dasharray:12 26 5 20; opacity:.83; }
.held-spark,.held-notch,.resumed-dashes { fill:none; stroke:#ede6fd; stroke-width:1.25; stroke-linecap:round; opacity:.81; }
.held-time,.resumed-time { filter:drop-shadow(0 0 3px #a38beea8); }
.resumed-time { opacity:.76; }
.resumed-orbit { stroke:#f5dcad; stroke-dasharray:9 16; }
.resumed-dashes { stroke:#fff0c2; }
@media (prefers-reduced-motion:no-preference) {
  .animated .held-time { animation:time-stop-target 250ms ease-out both; }
  .animated .resumed-time { animation:time-resume-target 420ms ease-out both; }
}
@keyframes time-stop-target { from { opacity:0; transform:scale(1.14); } to { opacity:1; transform:scale(1); } }
@keyframes time-resume-target { 0% { opacity:.9; transform:scale(.92); } 100% { opacity:0; transform:scale(1.3); } }
</style>
