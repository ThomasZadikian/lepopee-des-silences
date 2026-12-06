<script setup lang="ts">
import { ref, useId } from 'vue';
import type { CombatantStatusEffectDto } from '../combat/types/combatContracts';

defineProps<{
  effects: readonly CombatantStatusEffectDto[];
  side: 'left' | 'center' | 'right';
}>();

const tooltipPrefix = useId();
const pointer = ref<number>();
const focus = ref<number>();
const dismissed = ref(false);

function reveal(index: number, interaction: 'pointer' | 'focus') {
  (interaction === 'pointer' ? pointer : focus).value = index;
  dismissed.value = false;
}

function visible(index: number) {
  return !dismissed.value && (pointer.value ?? focus.value) === index;
}

function dismiss(event: KeyboardEvent, index: number) {
  if (!visible(index)) return;
  event.preventDefault();
  event.stopPropagation();
  dismissed.value = true;
}

function amount(effect: CombatantStatusEffectDto) {
  const size = Math.abs(effect.signedPerTickAmount ?? effect.perTickAmount);
  return size ? `${effect.kind === 'DamageOverTime' ? '−' : '+'}${size}` : '0';
}

function cadence(effect: CombatantStatusEffectDto) {
  if (effect.tickIntervalTurns === 1) return 'par tour';
  if (effect.tickIntervalTurns != null && effect.tickIntervalTurns > 1)
    return `tous les ${effect.tickIntervalTurns} tours`;
  return 'par application';
}

function origin(source: NonNullable<CombatantStatusEffectDto['sources']>[number]) {
  if (source.actionName && source.casterName) return `${source.actionName} · par ${source.casterName}`;
  if (source.actionName) return source.actionName;
  if (source.casterName) return `Action de ${source.casterName}`;
  return 'Origine non renseignée';
}
</script>

<template>
  <div v-if="effects.length" class="battle-conditions" :data-edge="side" aria-label="Effets dans la durée"
    @pointerleave="pointer = undefined">
    <span v-for="(effect, i) in effects" :key="effect.key + ':' + i" class="condition"
      :data-kind="effect.kind" @pointerenter="reveal(i, 'pointer')">
      <button type="button" class="condition-badge"
        :aria-label="`${effect.displayName} · ${effect.kind === 'DamageOverTime' ? 'dégâts continus' : 'soins continus'}`"
        :aria-describedby="visible(i) ? `${tooltipPrefix}-${i}` : undefined"
        @focus="reveal(i, 'focus')" @blur="focus = undefined" @keydown.esc="dismiss($event, i)">
        <span aria-hidden="true">{{ effect.kind === 'DamageOverTime' ? '◆' : '✚' }}</span>
        {{ amount(effect) }}
      </button>
      <span v-if="visible(i)" :id="`${tooltipPrefix}-${i}`" class="condition-tooltip" role="tooltip">
        <b>{{ effect.displayName }}{{ effect.stacks > 1 ? ` ×${effect.stacks}` : '' }}</b>
        <span>{{ amount(effect) }} PV {{ cadence(effect) }}</span>
        <span v-if="effect.nextTickInTurns != null">
          {{ effect.nextTickInTurns <= 1 ? 'À la prochaine activation de la cible' : `Dans ${effect.nextTickInTurns} activations de la cible` }}
        </span>
        <template v-if="effect.sources?.length">
          <span v-for="(source, j) in effect.sources" :key="j" class="condition-source">{{ origin(source) }}</span>
        </template>
        <span v-else class="condition-source">Origine non renseignée</span>
      </span>
    </span>
  </div>
</template>

<style scoped>
.battle-conditions { display:flex; flex-wrap:wrap; justify-content:center; gap:3px; margin-block-start:2px; pointer-events:auto }
.condition { --condition-color:#ffd0a1; position:relative }
.condition[data-kind='HealOverTime'] { --condition-color:#cbf4c8 }
.condition-badge {
  display:flex; align-items:center; gap:3px; padding:2px 4px; min-height:19px;
  border:1px solid color-mix(in srgb,var(--condition-color),transparent 40%);
  border-radius:4px; background:#0b2637; color:var(--condition-color);
  font:700 10px/1 system-ui; font-variant-numeric:tabular-nums; cursor:help;
}
.condition-badge:is(:focus-visible,:hover) { outline:1px solid #fff4bc; outline-offset:1px; background:#173951 }
.condition-tooltip {
  z-index:1; position:absolute; bottom:100%; left:50%; translate:-50% 0;
  display:grid; gap:4px; min-width:152px; width:max-content; max-width:225px;
  box-sizing:border-box; padding:9px 10px; text-align:left; overflow-wrap:anywhere;
  border:1px solid #bd9a60; border-radius:6px; background:#142935; color:#fff1d4;
  font:500 11px/1.35 system-ui; box-shadow:0 6px 18px #04101aac;
}
.condition-tooltip b { color:var(--condition-color); font-weight:800 }
.condition-source { color:#e7d2ab }
[data-edge='left'] .condition-tooltip { left:0; translate:none }
[data-edge='right'] .condition-tooltip { left:auto; right:0; translate:none }
</style>
