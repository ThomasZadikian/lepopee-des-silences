<script setup lang="ts">
import type { RunPartyMemberDto } from '../runs/types/runTypes';
import { heroPortraitForDefinition } from '../side-battle/heroPortraits';

defineProps<{ members: readonly RunPartyMemberDto[]; disabled?: boolean }>();
defineEmits<{ inspect: [id: string, event: MouseEvent] }>();
</script>
<template>
  <aside class="nocturne-party" aria-label="Héros de la traversée">
    <button v-for="member in members" :key="member.id" type="button" class="nocturne-hero"
      :data-run-hero="member.id" :disabled="disabled" :data-ko="member.isDefeated || undefined"
      :aria-label="'Statistiques : ' + member.displayName" @click="$emit('inspect', member.id, $event)">
      <span class="nocturne-face" aria-hidden="true">
        <img v-if="heroPortraitForDefinition(member.definitionKey)?.face" :src="heroPortraitForDefinition(member.definitionKey)?.face" alt="">
        <span v-else>{{ member.displayName.slice(0,1) }}</span>
      </span>
      <span class="nocturne-hero-info">
        <span class="nocturne-hero-line"><strong>{{ member.displayName }}</strong>
          <span>{{ member.isDefeated ? 'K.O.' : member.currentVitality + ' PV' }}</span></span>
        <meter :aria-label="'Vitalité : ' + member.displayName" :value="member.currentVitality" :max="member.maxVitality" />
        <meter v-if="member.maxMana && !member.isDefeated" class="rail-mana"
          :aria-label="'Mana : ' + member.displayName" :value="member.mana" :max="member.maxMana" />
      </span>
    </button>
  </aside>
</template>
<style scoped>
.nocturne-party { display:grid; align-content:center; gap:clamp(.65rem,2.1vh,1.35rem); min-width:0; }
.nocturne-hero { display:grid; grid-template-columns:auto minmax(0,1fr); align-items:center; gap:clamp(.35rem,.8vw,.9rem);
  border:0; padding:4px clamp(4px,.5vw,8px); min-height:44px; border-radius:5px;
  background-image:var(--hud-etching,none),linear-gradient(90deg,#050507f2 0%,#08080ee8 72%,#0a0a118f 100%);
  background-size:144px 96px,100% 100%; background-repeat:repeat,no-repeat;
  box-shadow:inset 1px 0 #c6aa7435; color:inherit; text-align:left; cursor:pointer; }
.nocturne-hero:hover { color:#ffe4ad; background-image:var(--hud-etching,none),linear-gradient(90deg,#100e15fa,#0c0b13e8 72%,#0a0a11a6); }
.nocturne-hero:focus-visible { outline:1px solid #ffe4ad; outline-offset:3px; border-radius:3px; }
.nocturne-hero[data-ko] .nocturne-face { filter:grayscale(1); opacity:.72; }
.nocturne-face { display:grid; place-items:center; width:clamp(34px,3.8vw,60px); aspect-ratio:1; border-radius:50%;
  border:1px solid #bba076a9; overflow:hidden; background:#282337; color:#f0d9b4; font:600 1.05rem Georgia,serif; }
.nocturne-face img { width:100%; height:100%; object-fit:cover; }
.nocturne-hero-info { display:grid; gap:4px; min-width:0; }
.nocturne-hero-line { display:grid; grid-template-columns:minmax(0,1fr); gap:2px; min-width:0; }
.nocturne-hero-line strong { font:400 clamp(12px,1.1vw,17px)/1.1 Georgia,serif; min-width:0; overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }
.nocturne-hero-line span { color:#cbc3be; font:400 10px/1 system-ui; white-space:nowrap; }
meter { display:block; appearance:none; padding:0; width:100%; height:3px; background:#3a3441; border:0; }
meter::-webkit-meter-bar { background:#3a3441; border:0; border-radius:0; height:100%; }
meter::-webkit-meter-optimum-value { background:#9bc6ae; border-radius:0; }
meter::-moz-meter-bar { background:#9bc6ae; }
.rail-mana { height:2px; }
.rail-mana::-webkit-meter-optimum-value { background:#89a6d9; }
.rail-mana::-moz-meter-bar { background:#89a6d9; }
@media(max-width:1050px), (max-height:620px) {
  .nocturne-hero { grid-template-columns:1fr; justify-items:center; gap:3px; }
  .nocturne-hero-info { width:100%; }
  .nocturne-hero-line { position:absolute; width:1px; height:1px; clip-path:inset(50%); overflow:hidden; }
}
@media(max-width:720px) and (orientation:portrait) {
  .nocturne-party { display:flex; flex-wrap:wrap; gap:.3rem; padding-inline:0; }
  .nocturne-hero { width:43px; }
}
</style>
