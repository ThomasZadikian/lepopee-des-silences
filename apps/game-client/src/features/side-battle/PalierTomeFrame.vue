<script setup lang="ts">
import { computed } from 'vue';
import { palierTomeArt } from './palierCombatArt';
import type { PalierTomeAction } from './palierTome';

const props = defineProps<{ action: PalierTomeAction; motion: boolean }>();
const pose = computed(() => {
  if (!props.motion) return { url: palierTomeArt.face, x: 0, y: 0, w: 1000, h: 697 };
  if (props.action === 'dos') return { url: palierTomeArt.dos, x: 25, y: -56, w: 950, h: 900 };
  if (props.action === 'ferme') return { url: palierTomeArt.ferme, x: 190, y: 65, w: 620, h: 608 };
  if (props.action === 'tourner') return { url: palierTomeArt.tourne, x: 0, y: -75, w: 1000, h: 870 };
  return { url: palierTomeArt.face, x: 0, y: 0, w: 1000, h: 697 };
});
</script>

<template>
  <g :data-palier-tome="motion ? action : 'face'">
    <image :href="palierTomeArt.pupitre" x="155" y="458" width="690" height="822" />
    <image :href="pose.url" :x="pose.x" :y="pose.y" :width="pose.w" :height="pose.h" />
    <g v-if="motion && (action === 'ecrire' || action === 'raturer')" fill="none" stroke="#60078a" stroke-linecap="round">
      <path d="M553 380q17 -21 29 5t30 -4 23 -6l60 10q30 10 54 -4l74 -7"
        stroke-width="6" pathLength="1" :class="{ 'tome-ink': action === 'ecrire' }" />
      <path v-if="action === 'raturer'" class="tome-strike" d="M817 398 558 364 808 419"
        stroke="#4b006e" stroke-width="9" pathLength="1" />
    </g>
  </g>
</template>

<style scoped>
.tome-ink, .tome-strike { stroke-dasharray:1; animation:tome-mark 1.85s linear both }
.tome-strike { animation-duration: .54s }
@keyframes tome-mark { from { stroke-dashoffset:1 } to { stroke-dashoffset:0 } }
</style>
