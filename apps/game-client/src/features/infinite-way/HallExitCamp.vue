<script setup lang="ts">
import HallCampMarker from './HallCampMarker.vue';

defineProps<{ busy: boolean; motion: boolean }>();
const emit = defineEmits<{ rest: [] }>();
const hint = 'Une halte facultative : restaure 25 % des PV et du mana maximum des alliés debout.';
</script>

<template>
  <button class="exit-camp" type="button" :disabled="busy"
    aria-label="Se reposer au feu près de la sortie" :title="hint" @click="emit('rest')">
    <HallCampMarker :motion="motion && !busy" />
    <span>Halte du seuil</span>
  </button>
</template>

<style scoped>
.exit-camp {
  display: grid; justify-items: center; padding: 1px 5px 3px; border: 0; border-radius: .55rem;
  color: #ffe6b5; background: transparent; cursor: pointer;
}
.exit-camp svg {
  display: block; width: clamp(56px, 6vw, 89px); height: auto;
  filter: drop-shadow(0 2px 3px #201219c9);
}
.exit-camp span {
  white-space: nowrap; padding: 1px 6px; border: 1px solid #bc9362; border-radius: 5px;
  background: #30243ae8; font: 650 clamp(10px, 1vw, 12px)/1.4 system-ui;
}
.exit-camp:hover:not(:disabled) svg, .exit-camp:focus-visible svg { filter: drop-shadow(0 0 7px #f4ba6eaa) brightness(1.12); }
.exit-camp:focus-visible { outline: 2px solid #ffe4ad; outline-offset: 3px; }
.exit-camp:disabled { cursor: default; }
</style>
