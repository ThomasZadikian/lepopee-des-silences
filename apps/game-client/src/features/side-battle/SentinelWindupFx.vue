<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';

const props = defineProps<{
  variant: 'wave' | 'lintel';
  source: BattleAnchors[string];
  target: BattleAnchors[string];
  contacted: boolean;
  lead: number;
  animated: boolean;
}>();
const projection = computed(() => {
  const { source: a, target: b } = props;
  const dir = b.groundX >= a.groundX ? 1 : -1;
  const scale = (point: typeof a) => Math.max(.74, Math.min(1.32, point.fxScale ?? 1));
  const ax = a.groundX * 10 + dir * 16 * scale(a);
  const ay = a.feet * 6;
  const bx = b.groundX * 10, by = b.feet * 6;
  const finish = props.contacted ? .94 : .74;
  const dx = (bx - ax) * finish, dy = (by - ay) * finish;
  return { ax, ay, dx, dy, endScale: scale(b), startScale: scale(a), dir,
    trace: `M${ax} ${ay} Q${ax + dx * .5} ${ay + dy * .5 + 6} ${ax + dx} ${ay + dy}` };
});
const style = computed(() => ({
  '--wind-lead': `${props.lead}ms`,
  '--wind-dx': `${projection.value.dx}px`,
  '--wind-dy': `${projection.value.dy}px`,
  '--wind-from': projection.value.startScale,
  '--wind-to': projection.value.endScale,
}));
</script>

<template>
  <svg class="sentinel-windup" :class="{ 'windup--moving': animated }" :style="style"
    :data-sentinel-windup="variant" :data-windup-contact="contacted"
    viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <template v-if="variant === 'wave'">
      <path :d="projection.trace" class="wave-mark" pathLength="1" />
      <g :transform="`translate(${projection.ax} ${projection.ay})`">
        <g class="wave-flight">
          <g :transform="`scale(${projection.dir} 1)`">
            <ellipse cy="2" rx="33" ry="8" class="wave-reflection" />
            <path d="M-26 5Q17-17-20-64Q18-58 34-28Q36-9 12 3Q-6 10-26 5Z" class="wave-mass" />
            <path d="M-17 2Q21-18-9-56M-37 1-51-2M-22-19-40-26M13 5Q27 8 37 2" class="wave-light" />
            <path d="M-42-9l-5-3 5-2 2 2ZM-31-34l-4-4 5-2 2 3ZM-45 8l-6-2 3-3 7 3Z" class="wave-dust" />
          </g>
        </g>
      </g>
    </template>
    <g v-else :transform="`translate(${projection.ax} ${projection.ay}) scale(${projection.dir * projection.startScale} ${projection.startScale})`">
      <g class="lintel-coil">
        <path d="M-32-37Q-4-93 37-77Q7-66-14-26Q-28-9-37-4Z" class="lintel-trace" />
        <path d="M-39-21Q-17-68 20-84M-31-22Q-16-48-2-58M-41 4Q-16 12 26 3" class="lintel-light" />
        <path d="M-50-18l7-7 3 6-5 3ZM28-82l7-4 4 3-6 4ZM-27-58l5-8 3 4-2 5Z" class="stone-dust" />
      </g>
    </g>
  </svg>
</template>

<style scoped>
.sentinel-windup { position:absolute; inset:0; width:100%; height:100%; pointer-events:none; }
.sentinel-windup path { vector-effect:non-scaling-stroke; stroke-linecap:round; stroke-linejoin:round; }
.wave-mark { fill:none; stroke:#a695d0; stroke-width:1.6; opacity:.5; }
.wave-flight { opacity:.9; scale:var(--wind-from); }
.wave-reflection { fill:#ad8fc66e; }
.wave-mass { fill:#725894aa; stroke:#b79be1; stroke-width:1.4; }
.wave-light,.lintel-light { fill:none; stroke:#e9d8ff; stroke-width:2; }
.wave-dust { fill:#c4afe9; }
.lintel-light { stroke:#ffe5bd; }
.lintel-trace { fill:#ad754661; stroke:#d4a674; stroke-width:1.8; }
.stone-dust { fill:#d5a77d; }
@media(prefers-reduced-motion:no-preference) {
  .windup--moving .wave-mark { stroke-dasharray:1; animation:mark var(--wind-lead) ease-out both; }
  .windup--moving .wave-flight { animation:wave-travel var(--wind-lead) cubic-bezier(.45,.1,.76,1) both; }
  .windup--moving .lintel-coil { animation:coil var(--wind-lead) ease-out both; }
}
@keyframes mark {
  0%,20% { stroke-dashoffset:1; opacity:0; }
  67% { opacity:.63; }
  100% { stroke-dashoffset:0; opacity:0; }
}
@keyframes wave-travel {
  0% { opacity:0; translate:0 0; scale:calc(var(--wind-from) * .52); }
  23% { opacity:1; translate:0 0; scale:var(--wind-from); }
  79% { opacity:.94; }
  100% { opacity:0; translate:var(--wind-dx) var(--wind-dy); scale:var(--wind-to); }
}
@keyframes coil {
  0% { opacity:0; transform:translate(-9px,12px) scale(.8); }
  36%,65% { opacity:1; transform:none; }
  100% { opacity:0; transform:translate(24px,8px) scale(1.06); }
}
</style>
