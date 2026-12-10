<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import type { Fighter } from './battle';
import TurnActorPortrait from './TurnActorPortrait.vue';

const props = defineProps<{ fighter: Fighter; name: string; duration: number }>();
const emit = defineEmits<{ skip: [] }>();
const skip = ref<HTMLButtonElement>();
onMounted(() => skip.value?.focus({ preventScroll: true }));
const title = computed(() => {
  const name = props.name;
  if (/^le /i.test(name)) return 'Tour du ' + name.slice(3);
  if (/^la /i.test(name)) return 'Tour de la ' + name.slice(3);
  if (/^les /i.test(name)) return 'Tour des ' + name.slice(4);
  if (/^l[’']/i.test(name)) return 'Tour de ' + name[0]!.toLowerCase() + name.slice(1);
  return 'Tour de ' + name;
});
</script>

<template>
  <div class="turn-card" :data-side="fighter.side" :data-turn-actor="fighter.id" :style="{ '--turn-duration': duration + 'ms' }">
    <div class="turn-card__veil" />
    <div class="turn-card__panel">
      <div class="turn-card__portrait" aria-hidden="true"><TurnActorPortrait :fighter="fighter" /></div>
      <div class="turn-card__copy" role="status" aria-live="polite">
        <span>{{ fighter.side === 'ally' ? 'Équipe' : 'Adversaire' }}</span>
        <strong>{{ title }}</strong>
      </div>
    </div>
    <button ref="skip" type="button" class="turn-card__skip" @click="emit('skip')">Passer l’annonce <kbd aria-hidden="true">Échap</kbd></button>
  </div>
</template>

<style scoped>
.turn-card { --accent:#f4d097; position:absolute; z-index:20; inset:0; display:grid;
  place-items:center; overflow:hidden; }
.turn-card[data-side="enemy"] { --accent:#edbea8; }
.turn-card__veil { position:absolute; inset:0; background:
  radial-gradient(ellipse at 38% 51%, #11162360, #060913e6 78%),
  linear-gradient(102deg,#09101cbc,#17152280 48%,#070915c9);
  animation:turn-veil var(--turn-duration) ease-in-out both; }
.turn-card__panel { position:relative; isolation:isolate; display:grid; align-items:center;
  grid-template-columns:minmax(0, .8fr) minmax(0,1.2fr); gap:clamp(8px,2.4vw,36px);
  width:min(80%,830px); padding:0 clamp(16px,3vw,40px); animation:turn-reveal var(--turn-duration) ease both; }
.turn-card__panel::before { content:''; position:absolute; inset:19% -13%; z-index:-1; transform:skewX(-11deg);
  background:linear-gradient(90deg,transparent,#08101cee 24%,#101521eb 80%,transparent);
  border-block:1px solid color-mix(in srgb,var(--accent),transparent 74%); }
.turn-card__portrait { min-width:0; height:clamp(170px,59vh,465px); padding:6px; border:1px solid color-mix(in srgb,var(--accent),transparent 56%);
  border-radius:8px; background:radial-gradient(ellipse at 50% 54%,#263443eb,#141b2a 76%);
  box-shadow:0 20px 50px #05070aa6, 0 0 34px color-mix(in srgb,var(--accent),transparent 87%); }
.turn-card[data-side="enemy"] .turn-card__panel::before { left:35%; }
.turn-card[data-side="enemy"] .turn-card__portrait { border-color:transparent; background:none; box-shadow:none; }
.turn-card[data-side="enemy"] .turn-card__portrait :deep(img) { filter:drop-shadow(0 .45rem .45rem #0009); }
.turn-card__copy { display:grid; justify-items:start; gap:9px; color:#fff0d3; }
.turn-card__copy span { color:var(--accent); font:700 clamp(9px,1.05vw,12px)/1.1 system-ui; letter-spacing:.34em; text-transform:uppercase; }
.turn-card__copy strong { color:#fff0d3; font:500 clamp(20px,4.7vw,65px)/1.02 Georgia,serif; text-wrap:balance; text-shadow:0 4px 12px #000b; }
.turn-card__copy::after { content:''; width:min(74%,11rem); height:1px; margin-top:8px;
  background:linear-gradient(90deg,var(--accent),transparent); }
.turn-card__skip { position:absolute; bottom:max(14px,4vh); right:max(14px,4vw); cursor:pointer;
  padding:6px 12px; color:#f8e9d2; background:#141927; border:1px solid #977b63; border-radius:5px;
  font:500 12px/1.2 system-ui; animation:turn-veil var(--turn-duration) ease-in-out both; }
.turn-card__skip kbd { color:#e4c294; padding-left:.35em; }
.turn-card__skip:focus-visible { outline:2px solid #ffe6b9; outline-offset:3px; }
@keyframes turn-veil { 0%,100% { opacity:0 } 14%,86% { opacity:1 } }
@keyframes turn-reveal {
  0% { opacity:0; transform:translateX(-22px); }
  17%,84% { opacity:1; transform:translateX(0); }
  100% { opacity:0; transform:translateX(10px); }
}
@media (prefers-reduced-motion: reduce) {
  .turn-card__panel { animation-name:turn-veil; }
}
</style>
