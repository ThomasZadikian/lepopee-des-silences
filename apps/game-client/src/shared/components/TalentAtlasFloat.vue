<script setup lang="ts">
defineProps<{
  side: 'left' | 'right';
  label: string;
  closeLabel: string;
  navigation?: boolean;
}>();
defineEmits<{ close: [] }>();
</script>

<template>
  <component :is="navigation ? 'nav' : 'aside'" class="atlas-floating-panel carnet-paper"
    :data-atlas-float="side" :aria-label="label">
    <button class="atlas-floating-panel__close" type="button" :aria-label="closeLabel" @click="$emit('close')">×</button>
    <slot />
  </component>
</template>

<style scoped>
.atlas-floating-panel {
  position: absolute; z-index: 3; inset-block-start: .7rem;
  inline-size: min(19rem, 40%); max-block-size: calc(100% - 1.4rem);
  box-sizing: border-box; padding: 1rem; overflow: auto; overscroll-behavior: contain;
  border: 1px solid var(--carnet-edge); border-radius: .65rem;
  box-shadow: 0 .75rem 1.7rem #12231790, inset 0 0 0 3px #ab865436;
  overflow-wrap: anywhere;
}
.atlas-floating-panel[data-atlas-float=left] { inset-inline-start: .7rem; }
.atlas-floating-panel[data-atlas-float=right] { inset-inline-end: .7rem; }
.atlas-floating-panel__close {
  float: right; margin: -.43rem -.4rem .3rem .6rem; width: 2rem; height: 2rem;
  color: var(--ink); background: var(--panel); border: 1px solid var(--line);
  border-radius: .4rem; cursor: pointer; font-size: 1.2rem;
}
.atlas-floating-panel__close:hover { background: var(--raise); }
.atlas-floating-panel__close:focus-visible { outline: 2px solid var(--mint); outline-offset: 2px; }
</style>
