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
  <component :is="navigation ? 'nav' : 'aside'" class="atlas-floating-panel"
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
  color: #fff1d8; background: linear-gradient(150deg,#293e36,#142427 68%);
  border: 1px solid #c5ab706e; border-radius: .65rem;
  box-shadow: 0 .75rem 1.7rem #040a11a6, inset 0 0 0 2px #e6c8940b;
  overflow-wrap: anywhere;
}
.atlas-floating-panel[data-atlas-float=left] { inset-inline-start: .7rem; }
.atlas-floating-panel[data-atlas-float=right] { inset-inline-end: .7rem; }
.atlas-floating-panel__close {
  float: right; margin: -.43rem -.4rem .3rem .6rem; width: 2rem; height: 2rem;
  color: #fff0cf; background: #192f2d; border: 1px solid #8e7b597e;
  border-radius: .4rem; cursor: pointer; font-size: 1.2rem;
}
.atlas-floating-panel__close:hover { background: #3b5146; }
.atlas-floating-panel__close:focus-visible { outline: 2px solid #ffe6aa; outline-offset: 2px; }
</style>
