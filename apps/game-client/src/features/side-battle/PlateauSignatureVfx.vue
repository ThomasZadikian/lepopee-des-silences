<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';
import { trayFlight, trayChest, trayDepth, type PlateauVariant } from './plateauSignature';

type Anchor = BattleAnchors[string];
const props = withDefaults(defineProps<{
  variant: PlateauVariant;
  phase: 'cast' | 'impact';
  source?: Anchor;
  target: Anchor;
  duration: number;
  animated: boolean;
  continuation?: boolean;
  rebound?: boolean;
  landed?: boolean;
  delay?: number;
  shorten?: boolean;
}>(), { landed: false });
const travel = computed(() => props.source && props.source !== props.target &&
  (props.continuation || (props.phase === 'cast' && !['step', 'revers'].includes(props.variant)))
  ? trayFlight(props.source, props.target, props.rebound, props.shorten) : undefined);
const local = computed(() => {
  const p = props.phase === 'cast' ? props.source ?? props.target : props.target;
  const { x, y } = trayChest(p);
  return `translate(${x} ${y}) scale(${trayDepth(p)})`;
});
const elapsed = computed(() => props.continuation ? Math.min(165, Math.round(props.duration * .31)) : props.duration);
const style = computed(() => ({
  ...Object.fromEntries((travel.value?.stops ?? []).map(({ x, y }, i) => [`--stop-${i}`, `${x}px,${y}px`])),
  '--start-size': props.source ? trayDepth(props.source) : 1,
  '--end-size': trayDepth(props.target), '--dir': travel.value?.direction ?? -1,
  '--departure': `${props.delay ?? 0}ms`, '--flight': `${elapsed.value}ms`, '--impact-delay': `${props.continuation ? elapsed.value : 0}ms`,
  '--impact-life': `${Math.max(120, props.duration - (props.continuation ? elapsed.value : 0))}ms`,
}));
const sparks = Array.from({ length: 7 }, (_, i) => {
  const a = i * Math.PI * 2 / 7, r = 28 + i * 4;
  return { '--dx': `${Math.cos(a) * r}px`, '--dy': `${Math.sin(a) * r}px` };
});
</script>

<template>
  <svg class="plateau-signature" :class="{ 'plateau-signature--animated': animated }" :style="style"
    :data-plateau-signature="variant" :data-plateau-phase="continuation ? 'continuation' : phase"
    :data-plateau-rebound="rebound || undefined"
    viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g v-if="travel" class="tray-flight">
      <g class="tray-orbit">
        <path class="tray-slip" d="M-50 2Q-22-9 5-6M-49 10-7 7M-62-4q14-5 25-2" />
        <g class="tray-metal">
          <ellipse rx="25" ry="12" class="tray-edge" />
          <ellipse rx="20" ry="8" class="tray-rim" />
          <path class="tray-filigree" d="M-16 0q7-6 15-3m4 8q6-1 13-6m-20 1h8M0-3v6" />
        </g>
      </g>
    </g>
    <g v-if="travel" class="tray-static" :transform="`translate(${travel.to.x} ${travel.to.y}) scale(${trayDepth(target)})`">
      <ellipse rx="25" ry="11" class="tray-edge" />
      <ellipse rx="18" ry="7" class="tray-rim" />
    </g>

    <g v-if="!travel && phase === 'cast'" :transform="local">
      <g v-if="variant === 'step'" class="tray-defensive">
        <path class="tray-slip" d="M-46 43-22 39m1 9 44-7m0-14 22-4" />
        <ellipse rx="13" ry="26" class="tray-edge" transform="translate(-14 1) rotate(-23)" />
        <ellipse rx="8" ry="20" class="tray-rim" transform="translate(-14 1) rotate(-23)" />
        <path class="tray-step-halo" d="M-34-22Q-49-2-36 24M-40-26Q-59-3-44 27" />
      </g>
      <g v-else-if="variant === 'revers'" class="tray-reverse">
        <path d="M24 24Q-17 18-56-15Q-22 27 24 24Z" class="tray-edge" />
        <path d="M18 29Q-22 28-63-13" class="tray-slip" />
      </g>
    </g>

    <g v-if="phase === 'impact' && landed" :transform="local" data-plateau-contact>
      <g class="tray-impact">
        <path v-if="variant === 'revers'" d="M-38 27-20-6-10 5 7-25 16-8 39-12 25 8" class="tray-shatter" />
        <path v-else-if="variant === 'renverse'" d="M-45 8Q-12 25 10 5T44-3M-37 18q22 9 39 0m3 13 13-7" class="tray-spill" />
        <ellipse v-else rx="29" ry="16" class="tray-ring" />
        <circle v-for="(spark, i) in sparks" :key="i" :style="spark" :r="i % 3 === 0 ? 2.4 : 1.4" class="tray-spark" />
      </g>
    </g>
  </svg>
</template>

<style scoped>
.plateau-signature { position:absolute; inset:0; width:100%; height:100%; pointer-events:none; z-index:8; }
.plateau-signature path,.plateau-signature ellipse { stroke-linecap:round; stroke-linejoin:round; vector-effect:non-scaling-stroke; }
.tray-edge { fill:#735342; stroke:#ffe5ac; stroke-width:2; }
.tray-rim { fill:#d2a66c83; stroke:#e7bc81; stroke-width:1.25; }
.tray-filigree,.tray-slip,.tray-step-halo,.tray-shatter,.tray-spill,.tray-ring { fill:none; }
.tray-filigree { stroke:#fff0c8; stroke-width:1.1; }
.tray-slip { stroke:#edbc82; stroke-width:1.6; opacity:.72; }
.tray-step-halo { stroke:#ffdf91; stroke-width:1.7; }
.tray-shatter { stroke:#eb9e74; stroke-width:2.6; }
.tray-spill { stroke:#ffc890; stroke-width:2.1; }
.tray-ring { stroke:#f9d998; stroke-width:1.9; stroke-dasharray:6 4; }
.tray-spark { fill:#ffda8b; }
.tray-flight { display:none; }
@media (prefers-reduced-motion:no-preference) {
  .plateau-signature--animated .tray-flight { display:inline; animation:tray-flight var(--flight) linear var(--departure) both; }
  .plateau-signature--animated .tray-static { display:none; }
  .plateau-signature--animated .tray-orbit { animation:tray-spin var(--flight) linear both; }
  .plateau-signature--animated[data-plateau-signature='renverse'] .tray-metal { animation:tray-wobble var(--flight) linear both; }
  .plateau-signature--animated .tray-defensive { animation:tray-tilt var(--flight) ease-out both; }
  .plateau-signature--animated .tray-reverse { animation:tray-swipe var(--flight) ease-out both; }
  .plateau-signature--animated .tray-impact { animation:tray-impact var(--impact-life) ease-out var(--impact-delay) both; }
  .plateau-signature--animated .tray-spark { animation:tray-spark var(--impact-life) ease-out var(--impact-delay) both; }
}
@keyframes tray-flight {
  0% { transform:translate(var(--stop-0)) scale(var(--start-size)); opacity:0; }
  25% { transform:translate(var(--stop-1)) scale(calc((3 * var(--start-size) + var(--end-size)) / 4)); opacity:1; }
  50% { transform:translate(var(--stop-2)) scale(calc((var(--start-size) + var(--end-size)) / 2)); }
  75% { transform:translate(var(--stop-3)) scale(calc((var(--start-size) + 3 * var(--end-size)) / 4)); }
  96% { opacity:1; }
  100% { transform:translate(var(--stop-4)) scale(var(--end-size)); opacity:0; }
}
@keyframes tray-spin { from { transform:rotate(0); } to { transform:rotate(calc(var(--dir) * 480deg)); } }
@keyframes tray-wobble { 0%,100% { transform:scaleY(1); } 25%,75% { transform:scaleY(.38); } 50% { transform:scaleY(.8); } }
@keyframes tray-tilt { 0% { opacity:0; transform:rotate(-52deg); } 45%,83% { opacity:1; transform:rotate(0); } 100% { opacity:0; } }
@keyframes tray-swipe { 0% { opacity:0; transform:rotate(24deg); } 48%,72% { opacity:1; transform:rotate(-7deg); } 100% { opacity:0; transform:rotate(-18deg); } }
@keyframes tray-impact { 0% { opacity:0; } 14%,44% { opacity:1; } 100% { opacity:0; } }
@keyframes tray-spark { 0% { transform:translate(0,0); opacity:0; } 25% { opacity:1; } 100% { transform:translate(var(--dx),var(--dy)); opacity:0; } }
</style>
