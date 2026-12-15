<script setup lang="ts">
defineProps<{ direction: 'entry' | 'return'; frame: 'cover' | 'reveal' }>();
</script>

<template>
  <div class="handoff" :data-combat-handoff="direction" :data-handoff-frame="frame" aria-hidden="true">
    <i v-if="direction === 'return'" class="handoff__seam" />
    <svg v-else class="handoff__spiral" viewBox="0 0 1000 600" preserveAspectRatio="xMidYMid slice" fill="none">
      <path d="M-90 468C137 636 468 620 663 489C813 387 826 234 708 153C607 84 443 109 381 201C331 276 396 356 484 352C541 350 586 320 583 279"
        stroke="#e5b489" stroke-opacity=".27" stroke-width="2" />
      <path d="M1092 68C882-66 566-39 363 87C222 174 200 301 292 395C379 484 560 480 655 405C736 341 724 242 655 189"
        stroke="#cf8899" stroke-opacity=".19" stroke-width="3" />
    </svg>
  </div>
</template>

<style scoped>
/* Allow a dissolve across the native-dialog boundary without retaining both scenes. */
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
[data-combat-handoff='entry'] {
  background: radial-gradient(ellipse at 50% 40%, #5d374d 0%, #38243a 42%, #1a1226 88%);
}
[data-combat-handoff='entry'][data-handoff-frame='cover'] {
  animation: spiral-dissolve-in var(--spiral-cover, 360ms) ease-in both;
}
[data-combat-handoff='entry'][data-handoff-frame='reveal'] {
  animation: spiral-dissolve-out var(--spiral-reveal, 450ms) cubic-bezier(.25,.5,.5,1) both;
}
.handoff__spiral {
  position:absolute; inset:0; width:100%; height:100%;
  transform-origin:50% 40%;
  animation: spiral-traces-in var(--spiral-cover, 360ms) ease-out both;
}
[data-handoff-frame='reveal'] .handoff__spiral {
  animation: spiral-traces-out var(--spiral-reveal, 450ms) ease-out both;
}
@keyframes spiral-dissolve-in { 0%,25% { opacity:0; } 100% { opacity:.9; } }
@keyframes spiral-dissolve-out { from { opacity:.9; } to { opacity:0; } }
@keyframes spiral-traces-in { from { transform:rotate(-19deg) scale(1.24); } to { transform:rotate(0) scale(1); } }
@keyframes spiral-traces-out { from { transform:rotate(0) scale(1); } to { transform:rotate(12deg) scale(.86); } }
@keyframes hall-veil-in { from { opacity:0; } to { opacity:.76; } }
@keyframes hall-veil-out { from { opacity:.76; } to { opacity:0; } }
@keyframes hall-seam-out { from { translate:-4% 0; } to { translate:5% 0; } }
@media (prefers-reduced-motion: reduce) { .handoff { display:none; } }
</style>
