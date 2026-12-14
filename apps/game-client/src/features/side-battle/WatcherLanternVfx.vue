<script setup lang="ts">
import { computed, useId } from 'vue';
import type { BattleAnchors } from './formation';
import { projectedLanternArc } from './watcherLantern';

const props = defineProps<{
  phase: 'flight' | 'burn';
  target: BattleAnchors[string];
  animated: boolean;
  source?: BattleAnchors[string];
  contact?: number;
}>();
const formId = useId();
const reduceMotion = typeof window !== 'undefined' && window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
const moving = computed(() => props.animated && !reduceMotion);
const arc = computed(() => props.source ? projectedLanternArc(props.source, props.target) : undefined);
const timing = computed(() => {
  const contact = props.contact ?? 450;
  const lead = Math.round(contact * .13);
  return { lead, travel: contact - lead };
});
const depth = (point: BattleAnchors[string]) => Math.min(1.3, Math.max(.74, point.fxScale ?? 1));
const sourceDepth = computed(() => props.source ? depth(props.source) : 1);
const targetDepth = computed(() => depth(props.target));

const ember = computed(() => ({
  x: props.target.groundX * 10 + Math.max(16, (props.target.width ?? 7) * 2.85),
  y: (props.target.y * .31 + props.target.feet * .69) * 6,
  scale: targetDepth.value,
}));
// Each spark follows the same arc a few pixels off the cage, and vanishes on contact.
const sparks = [{ dx: -4, dy: 8, size: 2.7 }, { dx: -8, dy: -7, size: 3.2 },
  { dx: 4, dy: 1, size: 2.0 }, { dx: 3, dy: -10, size: 1.8 }];
const flightStyle = computed(() => ({
  ...Object.fromEntries((arc.value?.stops ?? []).map(({ x, y }, index) => [`--toss-${index}`, `${x}px, ${y}px`])),
  '--toss-lead': `${timing.value.lead}ms`,
  '--toss-time': `${timing.value.travel}ms`,
  '--toss-start-size': sourceDepth.value,
  '--toss-end-size': targetDepth.value,
  '--toss-start-angle': `${-24 * (arc.value?.direction ?? 1)}deg`,
  '--toss-end-angle': `${31 * (arc.value?.direction ?? 1)}deg`,
}));
function sparkTiming(index: number) {
  const lag = 23 + index * 23;
  return { '--toss-lead': `${timing.value.lead + lag}ms`, '--spark-time': `${Math.max(1, timing.value.travel - lag)}ms` };
}
</script>

<template>
  <svg class="watcher-lantern-vfx" :class="{ 'watcher-lantern-vfx--moving': moving }"
    :data-watcher-lantern="phase" viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g v-if="phase === 'flight' && arc">
      <defs>
        <g :id="formId" class="lantern-cage">
          <ellipse class="lantern-aura" rx="22" ry="24" />
          <path class="lantern-ring" d="M-5-17C-9-24 8-24 5-17M-10-12-5-17H5L10-12" />
          <path class="lantern-window" d="M-9-11H9L11 12 7 15H-7L-11 12Z" />
          <path class="lantern-trim" d="M-9-12H9M-11 11H11M-8 15H8M-5-11-6 10M5-11 6 10" />
          <path class="lantern-flame" d="M0 10Q-8 5-3-1L-2 2Q3-4 0-9Q8-4 4 2L5 0Q7 7 0 10Z" />
          <path class="lantern-hot" d="M0 8Q-4 6 0 1Q4 6 0 8Z" />
        </g>
      </defs>
      <g class="lantern-still" :transform="`translate(${arc.from.x} ${arc.from.y}) scale(${sourceDepth})`">
        <use :href="`#${formId}`" />
      </g>
      <g v-if="moving" class="lantern-travel" :style="flightStyle">
        <g class="lantern-toss">
          <g class="lantern-toss__tilt"><use :href="`#${formId}`" /></g>
        </g>
        <g v-for="(spark, index) in sparks" :key="index" class="lantern-spark" :style="sparkTiming(index)">
          <circle :cx="spark.dx" :cy="spark.dy" :r="spark.size" />
        </g>
      </g>
    </g>

    <g v-else-if="phase === 'burn'" :transform="`translate(${ember.x} ${ember.y}) scale(${ember.scale})`">
      <ellipse class="lantern-ember-aura" rx="9" ry="8" />
      <path class="lantern-ember" d="M-1 6Q-8 5-5-2L-3 1Q1-3 0-9Q7-6 4-2Q9 5-1 6Z" />
      <path class="lantern-hot" d="M0 5Q-4 3 0 0Q4 3 0 5Z" />
    </g>
  </svg>
</template>

<style scoped>
.watcher-lantern-vfx { position:absolute; inset:0; width:100%; height:100%; pointer-events:none; overflow:hidden; z-index:8; }
.watcher-lantern-vfx[data-watcher-lantern='burn'] { z-index:1; }
.lantern-aura { fill:#34b8ff32; filter:drop-shadow(0 0 7px #57bdff); }
.lantern-ring,.lantern-trim { fill:none; stroke:#d0f7ff; stroke-width:1.55; stroke-linecap:round; stroke-linejoin:round; }
.lantern-window { fill:#132f49d9; stroke:#75daff; stroke-width:1.6; stroke-linejoin:round; }
.lantern-flame,.lantern-ember { fill:#4cbaff; filter:drop-shadow(0 0 4px #72d9ff); }
.lantern-hot { fill:#e7fcff; }
.lantern-spark { fill:#a9ecff; }
.lantern-ember-aura { fill:#20a1ff48; filter:blur(2px); }
@media (prefers-reduced-motion:no-preference) {
  .watcher-lantern-vfx--moving .lantern-still { display:none; }
  .lantern-toss { animation:lantern-flight var(--toss-time) linear var(--toss-lead) both,
    lantern-travel-glow var(--toss-time) ease-out var(--toss-lead) both; }
  .lantern-toss__tilt { animation:lantern-tilt var(--toss-time) ease-in-out var(--toss-lead) both; }
  .lantern-spark { animation:lantern-flight var(--toss-time) linear var(--toss-lead) both,
    lantern-spark-glow var(--spark-time) ease-out var(--toss-lead) both; }
  .watcher-lantern-vfx--moving .lantern-ember-aura {
    animation:lantern-glimmer 2.8s ease-in-out infinite alternate;
  }
}
@media (prefers-reduced-motion:reduce) { .lantern-travel { display:none; } }
@keyframes lantern-flight {
  0% { transform:translate(var(--toss-0)); }
  25% { transform:translate(var(--toss-1)); }
  50% { transform:translate(var(--toss-2)); }
  75% { transform:translate(var(--toss-3)); }
  100% { transform:translate(var(--toss-4)); }
}
@keyframes lantern-travel-glow { 0%,100% { opacity:0; } 15%,88% { opacity:1; } }
@keyframes lantern-tilt {
  0% { transform:rotate(var(--toss-start-angle)) scale(var(--toss-start-size)); }
  55% { transform:rotate(0) scale(calc((var(--toss-start-size) + var(--toss-end-size)) / 2)); }
  100% { transform:rotate(var(--toss-end-angle)) scale(var(--toss-end-size)); }
}
@keyframes lantern-spark-glow { 0%,100% { opacity:0; } 28% { opacity:.72; } }
@keyframes lantern-glimmer { from { opacity:.56; } to { opacity:.92; } }
</style>
