<script setup lang="ts">
import { hallSpiralCoverMs, hallSpiralRevealMs, returnCoverMs, returnRevealMs } from './hallCombatSpiralTiming';
import fracture from '../../assets/transitions/silences.webp';
defineProps<{ direction: 'entry' | 'return'; frame: 'cover' | 'reveal'; insideDialog?: boolean; rarity?: string }>();
</script>

<template>
  <div class="handoff" :data-combat-handoff="direction" :data-handoff-frame="frame" :data-rarity="rarity"
    :class="{ closing: frame === 'cover' && (direction === 'entry' ? !insideDialog : insideDialog) }"
    :style="{ '--span': (direction === 'entry'
      ? frame === 'cover' ? hallSpiralCoverMs : hallSpiralRevealMs
      : frame === 'cover' ? returnCoverMs : returnRevealMs) + 'ms' }">
    <img class="fracture" :src="fracture" alt="" />
    <p v-if="direction === 'return' && frame === 'cover' && !insideDialog"
      class="return-wait" role="status">Chargement de la carte…</p>
    <i v-for="i in 28" :key="i" :style="{ left: (i * 37 % 100) + '%', '--rise': (6 + i * 19 % 28) + 'vh',
      '--lag': (i * 17 % 120) + 'ms' }" />
  </div>
</template>

<style scoped>
/* On the receiving surface the first frame must already be fully opaque. */
.handoff {
  position:fixed; inset:0; z-index:8991; overflow:hidden; pointer-events:auto;
  background:radial-gradient(ellipse at center,#241920,#090810 72%);
}
[data-combat-handoff="entry"][data-handoff-frame="reveal"] { pointer-events:none; }
.fracture { position:absolute; width:112%; left:-6%; top:50%; transform:translateY(-50%); filter:hue-rotate(var(--hue,0deg)); }
[data-rarity="uncommon"] { --hue:105deg }
[data-rarity="rare"] { --hue:175deg }
[data-rarity="epic"] { --hue:228deg }
[data-rarity="legendary"] { --hue:-22deg }
[data-rarity="chromatic"] .fracture { animation:prism 720ms linear infinite; }
.return-wait {
  position:absolute; inset:auto 0 15%; margin:0; color:#e4cfaa; text-align:center;
  letter-spacing:.12em; font-size:.875rem; opacity:0;
  animation:wait-map 280ms ease-out 1400ms forwards;
}
@keyframes wait-map { to { opacity:1 } }
.closing { animation:ink var(--span) ease-in both; }
.closing .fracture { animation:wound var(--span) cubic-bezier(.22,.6,.4,1) both; }
[data-handoff-frame="reveal"] { animation:open var(--span) ease-out both; }
[data-handoff-frame="reveal"] .fracture { scale:1.04 1; transform-origin:50% 0; transition:scale var(--span); }
i { position:absolute; top:50%; width:3px; height:5px; background:#ffe5a0; box-shadow:0 0 7px #ec962a; opacity:0;
  animation:dust var(--span) ease-out var(--lag) both; }
i:nth-child(3n) { width:1px; height:2px; }
@keyframes ink { 0%,12% { opacity:0 } 94%,100% { opacity:1 } }
@keyframes wound { from { clip-path:inset(40% 100% 40% 0) } 67% { clip-path:inset(35% 0) } to { clip-path:inset(0) } }
@keyframes open { 0%,8% { opacity:1; clip-path:ellipse(100% 100% at 50% 50%); } 100% { opacity:0; clip-path:ellipse(65% 0 at 50% 50%); } }
@keyframes dust { 0% { opacity:0 } 30% { opacity:1 } 100% { opacity:0; transform:translate(1vw,calc(-1 * var(--rise))) rotate(155deg) } }
@keyframes prism { to { filter:hue-rotate(360deg) } }
</style>
