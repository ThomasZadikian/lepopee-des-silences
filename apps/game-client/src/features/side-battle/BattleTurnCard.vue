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
    <div class="turn-card__band" aria-hidden="true" />
    <div class="turn-card__panel">
      <div class="turn-card__portrait" aria-hidden="true"><TurnActorPortrait :fighter="fighter" /></div>
      <div class="turn-card__copy" role="status" aria-live="polite">
        <span>{{ fighter.side === 'ally' ? name : 'Adversaire' }}</span>
        <strong>{{ fighter.side === 'ally' ? 'À toi de jouer' : title }}</strong>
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
.turn-card__band { position:absolute; inset-inline:0; top:50%; transform:translateY(-50%);
  height:clamp(128px,29vh,235px); pointer-events:none;
  background:
    linear-gradient(90deg,transparent 1%,color-mix(in srgb,var(--accent),transparent 63%) 24% 76%,transparent 99%) top / 100% 1px no-repeat,
    linear-gradient(90deg,transparent 1%,color-mix(in srgb,var(--accent),transparent 63%) 24% 76%,transparent 99%) bottom / 100% 1px no-repeat,
    linear-gradient(90deg,#0b14254d,#0c1724ee 29% 71%,#0b14254d);
  box-shadow:0 12px 35px #02050846; animation:turn-veil var(--turn-duration) ease-in-out both; }
.turn-card__portrait { min-width:0; height:clamp(170px,59vh,465px); padding:7px; }
.turn-card__portrait :deep(img) { filter:drop-shadow(0 .45rem .45rem #0009); }
.turn-card__copy { display:grid; justify-items:start; gap:9px; color:#fff0d3; }
.turn-card__copy span { color:var(--accent); font:700 clamp(9px,1.05vw,12px)/1.1 system-ui; letter-spacing:.34em; text-transform:uppercase; }
.turn-card__copy strong { color:#fff0d3; font:500 clamp(20px,4.7vw,65px)/1.02 Georgia,serif; overflow-wrap:anywhere; text-wrap:balance; text-shadow:0 4px 12px #000b; }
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
