<script setup lang="ts">
import { computed, ref } from 'vue';
import { palaceDialoguePortraits, type PalaceDialogueLine } from './palaceDialogue';

const props = defineProps<{ line: PalaceDialogueLine }>();
const failed = ref<string[]>([]);
const portrait = computed(() => palaceDialoguePortraits(props.line).find(source => !failed.value.includes(source)));
function onError(event: Event) {
  const source = (event.currentTarget as HTMLImageElement).getAttribute('src');
  if (source) failed.value.push(source);
}
</script>

<template>
  <div v-if="portrait" class="history-portrait">
    <img :key="portrait" :src="portrait" loading="lazy" decoding="async" alt="" @error="onError" />
  </div>
</template>

<style scoped>
.history-portrait {
  flex: 0 0 3.2rem;
  height: 4.25rem;
  overflow: hidden;
  border: 1px solid #cda77a45;
  border-radius: .7rem;
  background: radial-gradient(ellipse at 50% 30%, #846b5b59, #282632 76%);
}
.history-portrait img { display: block; width: 100%; height: 100%; object-fit: contain; object-position: center bottom; }
</style>
