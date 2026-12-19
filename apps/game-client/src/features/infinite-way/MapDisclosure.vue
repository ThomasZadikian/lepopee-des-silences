<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue';

defineProps<{ active?: boolean }>();
const panel = ref<HTMLDetailsElement>();

function closeOutside(event: Event) {
  if (panel.value && !event.composedPath().includes(panel.value)) panel.value.open = false;
}
function listen() {
  stopListening();
  if (panel.value?.open) {
    document.addEventListener('pointerdown', closeOutside, true);
    document.addEventListener('focusin', closeOutside, true);
  }
}
function stopListening() {
  document.removeEventListener('pointerdown', closeOutside, true);
  document.removeEventListener('focusin', closeOutside, true);
}
function close(event: KeyboardEvent) {
  if (!panel.value?.open) return;
  event.stopPropagation();
  panel.value.open = false;
  panel.value.querySelector('summary')?.focus();
}
watch(panel, el => { if (!el) stopListening(); });
onBeforeUnmount(stopListening);
</script>
<template>
  <details v-if="active" ref="panel" class="hall-more" @toggle="listen" @keydown.esc="close">
    <summary><slot name="label" /></summary>
    <div class="hall-popover"><slot /></div>
  </details>
  <slot v-else />
</template>
