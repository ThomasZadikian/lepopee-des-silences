<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue';

const props = withDefaults(defineProps<{
  /** Controls the stage's max width — echo (confirmation) < card (default resolution) < wide (grids) < dialogue (full-bleed, positions itself). */
  size?: 'echo' | 'card' | 'wide' | 'dialogue' | 'merchant';
  motion?: boolean;
  /** Another screen transition already handles the reveal. */
  immediate?: boolean;
  nocturne?: boolean;
}>(), { size: 'card', motion: true });

// L'assombrissement de la carte se joue d'abord, seul — le contenu du nœud (dialogue,
// carte de résolution...) n'apparaît, et ne démarre (typewriter, timers...), qu'une fois
// cette transition terminée. Durée alignée sur .node-overlay__backdrop ci-dessous.
const BACKDROP_MS = 400;
const contentReady = ref(false);

let timer: ReturnType<typeof setTimeout> | undefined;
onMounted(() => {
  if (props.immediate || !props.motion || matchReducedMotion()) contentReady.value = true;
  else timer = setTimeout(() => { contentReady.value = true; }, BACKDROP_MS);
});
onBeforeUnmount(() => clearTimeout(timer));
function matchReducedMotion() {
  return globalThis.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false;
}
</script>

<template>
  <div class="node-overlay" :class="{ 'node-overlay--merchant': size === 'merchant', 'node-overlay--still': !motion, 'node-overlay--nocturne nocturne-ui': nocturne }" role="presentation">
    <div class="node-overlay__backdrop" aria-hidden="true" />
    <div v-if="contentReady" class="node-overlay__stage" :class="[`node-overlay__stage--${size}`, { 'carnet-paper carnet-event': size !== 'dialogue' && size !== 'merchant' && !nocturne, 'node-overlay__paper--nocturne': size !== 'dialogue' && size !== 'merchant' && nocturne }]">
      <slot />
    </div>
  </div>
</template>

<style scoped>
.node-overlay {
  position: fixed;
  inset: 0;
  z-index: var(--z-overlay, 40);
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 24px;
}

.node-overlay__backdrop {
  position: absolute;
  inset: 0;
  background: rgba(12, 13, 18, 0.72);
  backdrop-filter: blur(4px);
  animation: node-overlay-fade 0.4s ease;
}

.node-overlay__stage {
  position: relative;
  max-height: min(86vh, 780px);
  overflow-y: auto;
  animation: node-overlay-rise 0.4s cubic-bezier(0.5, 0, 0.5, 1);
}

.node-overlay--merchant .node-overlay__backdrop {
  background: rgb(0 0 0 / 65%);
  backdrop-filter: none;
}
.node-overlay__stage--merchant { max-height: 100%; overflow: visible; }
.node-overlay--still .node-overlay__backdrop, .node-overlay--still .node-overlay__stage { animation: none; }
.node-overlay__stage--echo { width: min(420px, 92vw); }
.node-overlay__stage--card { width: min(640px, 92vw); }
.node-overlay__stage--wide { width: min(900px, 94vw); }
.node-overlay__stage--dialogue {
  width: 100%;
  height: 100%;
  max-height: none;
  overflow: visible;
}

@keyframes node-overlay-fade {
  from { opacity: 0; }
  to { opacity: 1; }
}

@keyframes node-overlay-rise {
  from { opacity: 0; transform: translateY(10px); }
  to { opacity: 1; transform: none; }
}

@media (prefers-reduced-motion: reduce) {
  .node-overlay__backdrop,
  .node-overlay__stage {
    animation: none;
  }
}

.node-overlay--nocturne:not(.node-overlay--merchant) .node-overlay__backdrop {
  background:rgb(6 6 13 / 79%); backdrop-filter:blur(3px);
}
.node-overlay__paper--nocturne {
  color:var(--ink); background:var(--carnet-parchment);
  border:1px solid var(--line); border-radius:var(--nocturne-radius); padding:clamp(.65rem,1.8vw,1.2rem);
  box-shadow:var(--carnet-shadow);
}
</style>
