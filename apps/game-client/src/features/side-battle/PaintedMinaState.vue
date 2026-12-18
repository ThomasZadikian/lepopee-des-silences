<script setup lang="ts">
import { computed } from 'vue';
import type { CSSProperties } from 'vue';
import { minaStateTrace, type PaintedMinaState } from './paintedMinaStates';

const props = defineProps<{
  state: PaintedMinaState;
  placement: CSSProperties;
  progress: number;
  motion: boolean;
}>();
const trace = computed(() => minaStateTrace(props.state, props.progress, props.motion));
const style = computed<CSSProperties>(() => ({
  left:props.placement.left, top:props.placement.top,
  width:props.placement.width, height:props.placement.height,
  transform:props.placement.transform, transformOrigin:props.placement.transformOrigin,
  opacity:(trace.value?.opacity ?? 0) * (Number(props.placement.opacity) || 0),
  '--mina-dye':trace.value?.pigment,
  '--mina-light':trace.value?.shine,
}));
</script>

<template>
  <svg v-if="trace" :style="style" :data-mina-transition="state" class="painted-mina-state"
    viewBox="-90 -90 180 180" aria-hidden="true">
    <g class="light-from-thread" fill="none" stroke-linecap="round" stroke-linejoin="round">
      <path v-for="(ray,i) in trace.rays" :key="i" :d="ray" stroke="var(--mina-dye)" stroke-width="2.1" />
      <path v-for="(ray,i) in trace.rays" :key="`glow-${i}`" :d="ray" stroke="var(--mina-light)" stroke-width=".85" />
      <ellipse v-for="(ring,i) in trace.rings" :key="`ring-${i}`"
        :rx="ring.rx" :ry="ring.ry" :cy="ring.y" :opacity="ring.opacity" stroke="var(--mina-light)" stroke-width="1.45" />
    </g>
    <polygon v-for="(points,i) in trace.flashes" :key="`shard-${i}`" :points="points" class="spark" />
  </svg>
</template>

<style scoped>
.painted-mina-state {
  position:absolute;display:block;overflow:visible;pointer-events:none;
  filter:drop-shadow(0 0 3px var(--mina-dye));
}
.light-from-thread {opacity:.78}
.spark {fill:var(--mina-light);stroke:var(--mina-dye);stroke-width:1.35;opacity:.82}
</style>
