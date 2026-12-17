<script setup lang="ts">
import { computed } from 'vue';
import type { Fighter } from './battle';

const props = defineProps<{ fighter: Fighter }>();
const guard = computed(() => Math.max(0, props.fighter.guard ?? 0));
const guardWidth = computed(() => Math.min(1, guard.value / Math.max(1, props.fighter.maxHp)) * 100);
</script>

<template>
  <div class="resource-bars" :data-side="fighter.side">
    <span v-if="fighter.obscuredDossier" class="fighter-life" aria-label="Vitalité inconnue">??? PV</span>
    <template v-else>
      <span class="fighter-life">
        <span class="life-track">
          <meter :aria-label="'Vitalité : ' + fighter.name" :value="fighter.hp" :max="fighter.maxHp" />
          <span v-if="guard > 0 && fighter.hp > 0" class="guard-outline" data-guard-overlay
            :style="{ width: guardWidth + '%' }" role="img" :aria-label="'Garde : ' + guard + ' points'" />
        </span>
        <span>{{ fighter.hp ? fighter.hp + ' PV' : 'K.O.' }}</span>
      </span>
      <span v-if="fighter.hp && fighter.mana != null && fighter.maxMana" class="fighter-mana">
        <meter :aria-label="'Mana : ' + fighter.name" :value="fighter.mana" :max="fighter.maxMana" />
        <span>{{ fighter.mana }}/{{ fighter.maxMana }} mana</span>
      </span>
    </template>
  </div>
</template>

<style scoped>
.resource-bars { display:grid; gap:4px; min-width:0; --life-ink:#9fcead; }
.resource-bars[data-side='enemy'] { --life-ink:#e7907d; gap:2px; }
.fighter-life,.fighter-mana { display:grid; grid-template-columns:minmax(0,1fr) auto; gap:6px; align-items:center;
  text-align:right; font-size:clamp(9px,.83vw,12px); line-height:1.15; white-space:nowrap; font-variant-numeric:tabular-nums; }
.fighter-life[aria-label] { display:block; text-align:center; }
.fighter-mana { color:#bfcee8; }
.resource-bars[data-side='enemy'] .fighter-mana { font-size:9px; }
.life-track { position:relative; min-width:0; }
meter { display:block; appearance:none; width:100%; min-width:0; height:6px; border:0; padding:0;
  background:#393141; border-radius:1px; }
.fighter-mana meter { height:4px; }
meter::-webkit-meter-bar { background:#393141; border:0; border-radius:1px; height:100%; }
.fighter-life meter::-webkit-meter-optimum-value { background:var(--life-ink); border-radius:1px; }
.fighter-life meter::-moz-meter-bar { background:var(--life-ink); border-radius:1px; }
.fighter-mana meter::-webkit-meter-optimum-value { background:#88aade; border-radius:1px; }
.fighter-mana meter::-moz-meter-bar { background:#88aade; border-radius:1px; }
.guard-outline { position:absolute; box-sizing:border-box; top:-2px; bottom:-2px; left:0; min-width:1px; max-width:100%;
  border:1px solid #ffd66b; border-radius:2px; background:#ffd36d26;
  box-shadow:0 0 4px #db973da0,inset 0 0 4px #f4bc4b40; pointer-events:none; }
</style>
