<script setup lang="ts">
import { computed, ref } from 'vue';
import type { Fighter } from './battle';
import { asSvgPath, profileDesigns } from './figureProfiles';
import { enemyPortrait } from './enemyPortraits';
import { heroPortrait } from './heroPortraits';

const props = defineProps<{ fighter: Fighter }>();
const approvedArt = computed(() => {
  const { figure, side } = props.fighter;
  return side === 'ally' ? heroPortrait(figure) : enemyPortrait(figure);
});
const failedSource = ref<string>();
const imageSource = computed(() => approvedArt.value?.figure === failedSource.value ? undefined : approvedArt.value?.figure);
const profile = computed(() => {
  const { figure, side } = props.fighter;
  // A non-hero must not accidentally borrow an allied portrait at a reused figure key.
  if (Object.hasOwn(profileDesigns, figure) && (side === 'ally' || !heroPortrait(figure)))
    return profileDesigns[figure]!;
  return profileDesigns[side === 'ally' ? 'porteur' : 'unknown-enemy']!;
});
const viewBox = computed(() => {
  // Fit every authored contour: a few models extend outside the framing used
  // on the battle grid, e.g. a spreading cape or the Veilleur's lantern.
  const [x, y, w, h] = profile.value.viewBox;
  let left = x, top = y, right = x + w, bottom = y + h;
  for (const layer of profile.value.layers) {
    for (const [px, py] of layer.outline) {
      left = Math.min(left, px);
      right = Math.max(right, px);
      top = Math.min(top, -py);
      bottom = Math.max(bottom, -py);
    }
  }
  const pad = Math.max(right - left, bottom - top) * .035;
  return [left - pad, top - pad, right - left + 2 * pad, bottom - top + 2 * pad].join(' ');
});
</script>

<template>
  <div class="turn-actor-portrait" aria-hidden="true">
    <img v-if="imageSource" :key="imageSource" :src="imageSource" alt="" decoding="async" draggable="false"
      @error="failedSource = imageSource" />
    <svg v-else :viewBox="viewBox" preserveAspectRatio="xMidYMax meet">
      <path v-for="layer in profile.layers" :key="layer.name" :d="asSvgPath(layer)" :fill="layer.color" />
    </svg>
  </div>
</template>

<style scoped>
.turn-actor-portrait { display:grid; width:100%; height:100%; min-width:0; min-height:0; pointer-events:none; }
.turn-actor-portrait :is(img,svg) { display:block; width:100%; height:100%; min-width:0; min-height:0; }
.turn-actor-portrait img { object-fit:contain; object-position:center bottom; }
.turn-actor-portrait svg { filter:drop-shadow(0 .45rem .45rem #0009); }
</style>
