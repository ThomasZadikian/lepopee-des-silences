<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';

const props = defineProps<{ target: BattleAnchors[string]; animated: boolean }>();
const ember = computed(() => ({
  x: props.target.groundX * 10 + Math.max(16, (props.target.width ?? 7) * 2.85),
  y: (props.target.y * .31 + props.target.feet * .69) * 6,
  scale: Math.min(1.3, Math.max(.74, props.target.fxScale ?? 1)),
}));
</script>

<template>
  <svg class="watcher-lantern-vfx" :class="{ 'watcher-lantern-vfx--moving': animated }"
    data-watcher-lantern="burn" viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g :transform="`translate(${ember.x} ${ember.y}) scale(${ember.scale})`">
      <ellipse class="lantern-ember-aura" rx="9" ry="8" />
      <path class="lantern-ember" d="M-1 6Q-8 5-5-2L-3 1Q1-3 0-9Q7-6 4-2Q9 5-1 6Z" />
      <path class="lantern-hot" d="M0 5Q-4 3 0 0Q4 3 0 5Z" />
    </g>
  </svg>
</template>

<style scoped>
.watcher-lantern-vfx { position:absolute; inset:0; width:100%; height:100%; pointer-events:none; overflow:hidden; z-index:1; }
.lantern-ember { fill:#4cbaff; filter:drop-shadow(0 0 4px #72d9ff); }
.lantern-hot { fill:#e7fcff; }
.lantern-ember-aura { fill:#20a1ff48; filter:blur(2px); }
@media (prefers-reduced-motion:no-preference) {
  .watcher-lantern-vfx--moving .lantern-ember-aura { animation:lantern-glimmer 2.8s ease-in-out infinite alternate; }
}
@keyframes lantern-glimmer { from { opacity:.56; } to { opacity:.92; } }
</style>
