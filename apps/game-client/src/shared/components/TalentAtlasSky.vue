<script setup lang="ts">
withDefaults(defineProps<{ motion?: boolean; heroic?: boolean }>(), { motion: true });
const motes = Array.from({ length: 60 }, (_, i) => ({
  x: (133 * i + 17 * i * i + 32) % 895,
  y: (37 * i + 9 * i * i + 21) % 410,
  radius: i % 7 === 0 ? 1.65 : .7,
  fade: .20 + (i % 5) * .105,
}));
</script>

<template>
  <div class="atlas-sky" :class="{ 'atlas-sky--moving': motion, 'atlas-sky--heroic': heroic }" aria-hidden="true">
    <div class="atlas-nebula" />
    <svg viewBox="0 0 900 414" preserveAspectRatio="none" focusable="false">
      <path class="atlas-star-traces" d="M75 132l85 20 57-46 54 37 34-65M577 308l53-42 71 45 93-20 41 59M647 72l38-29 88 71 70-18" />
      <circle v-for="(dot, index) in motes" :key="index" :cx="dot.x" :cy="dot.y"
        :r="dot.radius" :opacity="dot.fade" :fill="index % 7 === 0 ? '#ffe4ae' : '#cbd1b2'" />
      <g class="atlas-stars atlas-stars--light">
        <path d="M114 81v16m-8-8h16m580 89v12m-6-6h12M383 307v13m-6-6h12" />
      </g>
      <g class="atlas-stars atlas-stars--distant">
        <path d="M329 49v10m-5-5h10M840 254v14m-7-7h14M207 355v12m-6-6h12" />
      </g>
    </svg>
  </div>
</template>

<style scoped>
.atlas-sky { position: absolute; inset: 0; overflow: hidden; pointer-events: none; }
.atlas-sky svg { display: block; width: 100%; height: 100%; }
.atlas-nebula {
  position: absolute; inset: -14%;
  background: radial-gradient(ellipse at 23% 60%, #7a9c6530, transparent 39%),
    radial-gradient(ellipse at 78% 47%, #aa965b27, transparent 38%),
    radial-gradient(ellipse at 59% 12%, #ddbb8020, transparent 36%);
  opacity: .76;
}
.atlas-sky--heroic .atlas-nebula {
  background: radial-gradient(ellipse at 20% 61%, #d99d5334, transparent 38%),
    radial-gradient(ellipse at 79% 26%, #e2c47a27, transparent 46%);
}
.atlas-star-traces { fill: none; stroke: #c7cbb0; stroke-width: .8; opacity: .18; }
.atlas-stars { stroke: #ffe4ae; stroke-width: 1.1; stroke-linecap: round; opacity: .50; }
.atlas-stars--distant { stroke: #d9d7bb; opacity: .40; }
@media (prefers-reduced-motion: no-preference) {
  .atlas-sky--moving .atlas-nebula { animation: atlas-drift 23s ease-in-out infinite alternate; }
  .atlas-sky--moving .atlas-stars--light { animation: atlas-glimmer 6s ease-in-out infinite alternate; }
  .atlas-sky--moving .atlas-stars--distant { animation: atlas-glimmer 9s -3s ease-in-out infinite alternate-reverse; }
}
@keyframes atlas-drift { from { transform: translate(-2%, 1%); } to { transform: translate(3%, -2%); } }
@keyframes atlas-glimmer { from { opacity: .20; } to { opacity: .69; } }
</style>
