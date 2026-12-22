<script setup lang="ts">
defineProps<{ place: 'camp' | 'temple'; drift: { x:number; z:number } }>();
</script>

<template>
  <div class="painted-atmosphere" :data-atmosphere="place" aria-hidden="true">
    <i :style="{transform:`translate(${drift.x}%, ${drift.z}%)`}"/>
    <b/>
  </div>
</template>

<style scoped>
.painted-atmosphere,.painted-atmosphere>*{position:absolute;inset:0;pointer-events:none}
.painted-atmosphere{z-index:2;mix-blend-mode:screen}
/* Dawn catches the ridge first. Let the moving mist drift independently
   of this fixed sidelight, while the central fire keeps a warmer core. */
[data-atmosphere=camp] i{
  background:radial-gradient(ellipse 32% 14% at 63% 34%,#f2c5bd41,transparent 83%),
    radial-gradient(ellipse 25% 10% at 40% 43%,#9fb5d732,transparent 82%);
}
[data-atmosphere=camp] b{
  background:radial-gradient(ellipse 51% 34% at 76% 10%,#f3aa856b 1%,#c88c9a48 38%,transparent 88%),
    radial-gradient(ellipse 19% 23% at 77% 31%,#f4b47e58,transparent 82%),
    radial-gradient(ellipse 24% 19% at 65% 48%,#ddaf8243,transparent 89%),
    radial-gradient(ellipse 14% 9% at 50.2% 57%,#d489353c,transparent 83%),
    radial-gradient(ellipse 12% 8% at 75% 64%,#cc88491f,transparent 81%);
}
[data-atmosphere=temple] i{
  background:radial-gradient(ellipse 28% 7% at 50% 63%,#e0c3aa49,transparent 83%);
  transform-origin:30% 64%;
  rotate:34deg;
}
[data-atmosphere=temple] b{
  background:radial-gradient(ellipse 15% 11% at var(--light-x) var(--light-y),#ed973132,transparent 86%);
}
@media (prefers-reduced-motion: reduce){.painted-atmosphere i{transform:none !important}}
</style>
