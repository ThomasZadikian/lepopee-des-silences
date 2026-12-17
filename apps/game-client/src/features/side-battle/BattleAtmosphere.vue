<script setup lang="ts">
defineProps<{ motion: boolean }>();

// Deterministic placements: no animation loop, random re-render or event listeners.
const motes = Array.from({length:15}, (_, index) => {
  const x = 7 + index * 6.05 + (index % 3 - 1) * 1.4;
  const y = 16 + (index * 29 % 53);
  const size = 1.3 + (index % 4) * .5;
  return { left:x+'%', top:y+'%', width:size+'px', height:size+'px',
    '--mote-time':(12 + index % 8)+'s', '--mote-delay':-(index*1.75)+'s',
    '--mote-drift':(index % 2 ? -1 : 1)*(9+index%4*6)+'px' };
});
</script>

<template>
  <div class="battle-atmosphere" :data-motion="motion || undefined" aria-hidden="true">
    <i v-for="(style,index) in motes" :key="index" :style="style" />
  </div>
</template>

<style scoped>
.battle-atmosphere { position:absolute; inset:0; z-index:1; pointer-events:none; overflow:hidden; }
i { position:absolute; border-radius:50%; background:#ffdf9a; opacity:.2; box-shadow:0 0 5px 1px #e7aa6142; }
.battle-atmosphere[data-motion] i { animation:float-mote var(--mote-time) var(--mote-delay) ease-in-out infinite; }
@keyframes float-mote {
  0%,100% { opacity:0; transform:translate(0,14px); }
  24%,64% { opacity:.4; }
  81% { opacity:.16; }
  99% { transform:translate(var(--mote-drift),-34px); }
}
@media (prefers-reduced-motion:reduce) { .battle-atmosphere[data-motion] i { animation:none; } }
</style>
