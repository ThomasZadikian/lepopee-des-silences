<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { hallCombatBackdropUrl } from './hallCombatBackdrop';

defineProps<{ dimmed: boolean }>();
const emit = defineEmits<{ ready: [ready: boolean] }>();
const image = ref<HTMLImageElement>();
const ready = ref(false);

function setReady(next: boolean) {
  ready.value = next;
  emit('ready', next);
}

onMounted(() => {
  // A warm image can already be complete before Vue attaches its listener.
  if (image.value?.complete && image.value.naturalWidth) setReady(true);
});
</script>

<template>
  <div class="hall-battle-backdrop" :data-dimmed="dimmed || undefined"
    :data-hall-combat-backdrop="ready ? 'vitraux' : 'loading'" aria-hidden="true">
    <img ref="image" :src="hallCombatBackdropUrl" alt="" fetchpriority="high" decoding="async"
      @load="setReady(true)" @error="setReady(false)" />
  </div>
</template>

<style scoped>
.hall-battle-backdrop {
  position: absolute;
  inset: 0;
  overflow: hidden;
  pointer-events: none;
  background: #070811;
}
.hall-battle-backdrop img {
  position: absolute;
  inset: 0 auto 0 50%;
  height: 100%;
  width: auto;
  max-width: none;
  translate: -50% 0;
}
.hall-battle-backdrop[data-dimmed] img { filter: brightness(.72); }
/* Ratios wider than the illustration gain soft side margins, not lost walls
   or warped floor perspective. Portrait/narrow viewports crop symmetrically. */
@media (min-aspect-ratio: 919/428) {
  .hall-battle-backdrop img {
    mask-image: linear-gradient(90deg, transparent, #000 7%, #000 93%, transparent);
  }
}
</style>
