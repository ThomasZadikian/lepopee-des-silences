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
[data-atmosphere=camp] i{
  background:radial-gradient(ellipse 29% 15% at 59% 34%,#9fb5fa21,transparent 83%),
    radial-gradient(ellipse 17% 12% at 36% 41%,#879cb117,transparent 80%);
}
[data-atmosphere=camp] b{
  background:radial-gradient(ellipse 14% 9% at 50.2% 57%,#d489353c,transparent 83%),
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
