<script setup lang="ts">
import { defineAsyncComponent, nextTick, ref, useId } from 'vue';

defineProps<{ runId: string }>();

const DevToolsPanel = defineAsyncComponent(() => import('./DevToolsPanel.vue'));
const dialog = ref<HTMLDialogElement | null>(null);
const trigger = ref<HTMLButtonElement | null>(null);
const opened = ref(false);
const dialogId = useId();

async function open() {
  if (opened.value) return;
  opened.value = true;
  await nextTick();
  dialog.value?.showModal();
}

function close() {
  dialog.value?.close();
}

function onClosed() {
  opened.value = false;
  trigger.value?.focus();
}
</script>

<template>
  <div class="devtools-launcher">
    <button ref="trigger" class="devtools-launcher__trigger carnet-leather" type="button" title="DevTools"
      aria-haspopup="dialog" :aria-controls="dialogId" :aria-expanded="opened" @click="open">
      DevTools
    </button>
    <dialog :id="dialogId" ref="dialog" class="devtools-launcher__dialog" aria-label="DevTools de la traversée"
      @keydown.stop @cancel.stop @close="onClosed">
      <DevToolsPanel v-if="opened" :run-id="runId" @close="close" />
    </dialog>
  </div>
</template>

<style scoped>
.devtools-launcher { align-self: center; }
.devtools-launcher__trigger {
  cursor: pointer;
  min-height: 34px;
  padding: 5px 10px;
  border: 1px solid oklch(0.65 0.16 62 / .62);
  border-radius: 6px;
  background: #281e18;
  color: #ffdaab;
  font: inherit;
  font-size: .75rem;
}
.devtools-launcher__trigger:hover, .devtools-launcher__trigger:focus-visible { background: #422b20; }
.devtools-launcher__dialog {
  margin: 14px 14px auto auto;
  width: min(820px, calc(100vw - 28px));
  max-height: calc(100dvh - 28px);
  padding: 0;
  border: 0;
  background: transparent;
  overflow: auto;
}
.devtools-launcher__dialog::backdrop { background: rgb(5 8 11 / .3); }
.devtools-launcher__dialog :deep(.devtools-panel) {
  position: static;
  inset: auto;
  width: auto;
  max-height: none;
  overflow: visible;
  box-sizing: border-box;
}
</style>
