<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';
import type { HallReactionEffect } from './hallReactionEffects';
const props = defineProps<{
  variant: HallReactionEffect['kind']; target: BattleAnchors[string]; source?: BattleAnchors[string];
  strengthened: boolean; duration: number; animated: boolean;
}>();
const geometry = computed(() => {
  const { target, source } = props;
  const x = target.groundX * 10, y = target.feet * 6;
  const waist = (target.feet * .68 + target.y * .32) * 6;
  const scale = Math.max(.74, Math.min(1.3, target.fxScale ?? 1));
  const sx = source ? source.groundX * 10 : x;
  const sy = source ? (source.y * .74 + source.feet * .26) * 6 : waist;
  const bend = (sy + waist) / 2 + 11;
  return { floor: `translate(${x} ${y}) scale(${scale})`,
    chest: `translate(${x} ${waist}) scale(${scale})`,
    beam: `M${sx} ${sy} Q${(sx+x)/2} ${bend} ${x} ${waist}` };
});
</script>

<template>
  <svg class="hall-reaction" :class="{ 'hall-reaction--animated': animated }" :style="{ '--reaction-ms': `${duration}ms` }"
    :data-hall-reaction="variant" :data-strengthened="strengthened || undefined"
    viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g v-if="variant === 'watcher-pull'" class="reaction-fade">
      <path v-if="source" :d="geometry.beam" class="pull-shadow" />
      <path v-if="source" :d="geometry.beam" class="pull-thread" pathLength="1" />
      <g :transform="geometry.floor">
        <ellipse rx="23" ry="7" class="pull-ring" />
        <path d="M-25 2-36 6m14 1-10 5m50-12 9 2" class="pull-scrape" />
      </g>
    </g>
    <g v-else :transform="geometry.chest">
      <g class="reaction-fade">
        <path d="M-31-13-19-29-4-21-9 5-23 20-39 11ZM5-21 20-29 33-13 39 11 22 20 9 5Z" class="entourage-wing" />
        <path d="M-40 22-25 17-11 20M40 22 25 17 11 20" class="entourage-shards" />
        <path v-if="strengthened" d="M-26 8Q-15-1 0-22Q15-1 26 8M-10-17 0-30 10-17" class="entourage-reprise" />
      </g>
    </g>
  </svg>
</template>

<style scoped>
.hall-reaction { position:absolute; inset:0; width:100%; height:100%; pointer-events:none; }
.hall-reaction :is(path,ellipse) { stroke-linecap:round; stroke-linejoin:round; vector-effect:non-scaling-stroke; }
.pull-shadow,.pull-thread,.pull-scrape,.entourage-shards,.entourage-reprise { fill:none; }
.pull-shadow { stroke:#68c3cc66; stroke-width:5; }
.pull-thread { stroke:#cefcf3; stroke-width:1.55; }
.pull-ring { fill:#69a6ab4d; stroke:#9cf3e7; stroke-width:1.5; }
.pull-scrape { stroke:#a5dad6; stroke-width:1.3; }
.entourage-wing { fill:#68566773; stroke:#dab8aa; stroke-width:1.5; }
.entourage-shards { stroke:#c68a77; stroke-width:1.7; }
.entourage-reprise { stroke:#ffe0a2; stroke-width:2.1; }
@media(prefers-reduced-motion:no-preference) {
  .hall-reaction--animated .reaction-fade { animation:reaction-fade var(--reaction-ms) ease-out both; }
  .hall-reaction--animated .pull-thread { stroke-dasharray:.11 .04; animation:pull-thread var(--reaction-ms) linear both; }
}
@keyframes reaction-fade { 0% { opacity:.28; } 19%,56% { opacity:1; } 100% { opacity:0; } }
@keyframes pull-thread { to { stroke-dashoffset:.48; } }
</style>
