<script setup lang="ts">
defineProps<{ direction: 'entry' | 'return'; frame: 'cover' | 'reveal' }>();
</script>

<template>
  <div class="handoff" :data-combat-handoff="direction" :data-handoff-frame="frame" aria-hidden="true">
    <i class="handoff__seam" />
  </div>
</template>

<style scoped>
/* An inexpensive matched cut: the burgundy seam recalls the Hall carpet on
   either side of the swap. Neither renderer needs to stay mounted for it. */
.handoff {
  position: absolute;
  inset: 0;
  z-index: 8991;
  pointer-events: none;
  overflow: hidden;
  background: linear-gradient(172deg, #1d1424d9 4%, #291822d9 46%, #130d19f2 100%);
}
.handoff__seam {
  position: absolute;
  inset: 52% -10% auto;
  height: clamp(24px, 8vh, 82px);
  transform: skewY(-5deg);
  background: linear-gradient(90deg, transparent, #7a354c82 31%, #9a5c4a99 59%, transparent 96%);
  border-block-start: 1px solid #d5aa7766;
  mask-image: linear-gradient(90deg, transparent, #000 29% 71%, transparent);
}
[data-handoff-frame='cover'] { animation: hall-veil-in 180ms ease-out both; }
[data-handoff-frame='reveal'] { animation: hall-veil-out 340ms cubic-bezier(.2,.65,.25,1) both; }
[data-handoff-frame='reveal'] .handoff__seam { animation: hall-seam-out 340ms ease-out both; }
[data-combat-handoff='return'] .handoff__seam { transform: skewY(0); }
@keyframes hall-veil-in { from { opacity:0; } to { opacity:.76; } }
@keyframes hall-veil-out { from { opacity:.76; } to { opacity:0; } }
@keyframes hall-seam-out { from { translate:-4% 0; } to { translate:5% 0; } }
@media (prefers-reduced-motion: reduce) { .handoff { display:none; } }
</style>
