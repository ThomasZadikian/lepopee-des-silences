<script setup lang="ts">
import { computed } from 'vue';
import { heroPortrait } from '../../side-battle/heroPortraits';
import type { HallRestHero } from './hallRestScenes';

const props = defineProps<{ cast: readonly HallRestHero[]; speaker: string }>();
const figures = computed(() => {
  const heroes = props.cast.length > 2 ? props.cast.filter(hero => hero === props.speaker) : props.cast;
  return heroes.flatMap((id, index) => {
    const source = heroPortrait(id === 'mane' ? 'mane-canon' : id)?.figure;
    return source ? [{ id, source, side: heroes.length < 2 || index === 1 ? 'right' : 'left' }] : [];
  });
});
</script>

<template>
  <div class="rest-portraits" aria-hidden="true">
    <img v-for="figure in figures" :key="figure.id" :src="figure.source"
      :data-rest-camp-portrait="figure.id" :data-rest-side="figure.side"
      :data-rest-speaker="String(figure.id === speaker)"
      alt="" decoding="async" draggable="false" />
  </div>
</template>

<style scoped>
.rest-portraits { position: absolute; inset: 0; pointer-events: none; z-index: 1; }
.rest-portraits img {
  position: absolute; bottom: 8%; width: 25%; height: 77%; object-fit: contain; object-position: center bottom;
  opacity: .46; filter: brightness(.67) saturate(.78) drop-shadow(0 .6rem 1rem #0a0712c6);
  transition: opacity .18s ease, filter .18s ease;
}
.rest-portraits img[data-rest-side='left'] { left: 7%; }
.rest-portraits img[data-rest-side='right'] { right: 7%; }
.rest-portraits img[data-rest-speaker='true'] {
  opacity: 1; filter: drop-shadow(0 .6rem 1rem #100916e0) drop-shadow(0 0 .45rem #d3a77642);
}
@media (max-width: 650px) {
  .rest-portraits img { bottom: 11%; width: 31%; }
  .rest-portraits img[data-rest-side='left'] { left: 2%; }
  .rest-portraits img[data-rest-side='right'] { right: 2%; }
}
@media (prefers-reduced-motion: reduce) { .rest-portraits img { transition: none; } }
</style>
