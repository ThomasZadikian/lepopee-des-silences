<script setup lang="ts">
import { onBeforeUnmount, onMounted } from 'vue';

const props = defineProps<{ enabled: boolean }>();
const emit = defineEmits<{ open: [] }>();

function open() {
  if (props.enabled) emit('open');
}

function onShortcut(event: KeyboardEvent) {
  if (!props.enabled || event.key.toLowerCase() !== 'j' || event.defaultPrevented
    || event.repeat || event.isComposing || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
  if (event.target instanceof HTMLElement
    && event.target.closest('input, textarea, select, [contenteditable], [role="dialog"], dialog')) return;
  event.preventDefault();
  open();
}

onMounted(() => window.addEventListener('keydown', onShortcut));
onBeforeUnmount(() => window.removeEventListener('keydown', onShortcut));
</script>

<template>
  <button
    type="button"
    class="palace-journal-button"
    aria-keyshortcuts="J"
    :title="enabled ? 'Ouvrir le Carnet du Pèlerin' : 'Carnet indisponible'"
    :disabled="!enabled"
    @click="open"
  ><kbd aria-hidden="true">J</kbd> Carnet</button>
</template>

<style scoped>
.palace-journal-button {
  position: absolute;
  z-index: 15;
  inset-block-start: 0.6rem;
  inset-inline-end: 0.8rem;
  padding: 0.45rem 0.7rem;
  border: 1px solid var(--line);
  border-radius: 4px;
  background: var(--panel);
  color: var(--ink);
  font: inherit;
  cursor: pointer;
}
.palace-journal-button kbd { color: var(--gold); margin-inline-end: 0.2rem; }
.palace-journal-button:disabled { opacity: 0.6; cursor: default; }
.palace-journal-button:focus-visible { outline: 2px solid var(--gold); outline-offset: 3px; }
</style>

<style scoped>
.palace-journal-button {
  background: #172121f5;
  color: #eef4ea;
  border-color: #60777188;
  border-radius: 0.45rem;
}
.palace-journal-button:focus-visible { outline-color: #c1eeb7; }
.palace-journal-button kbd {
  color: #c1eeb7;
  border: 1px solid #9fb99b71;
  border-radius: 0.24rem;
  padding: 0.12rem 0.24rem;
}
</style>
