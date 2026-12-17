<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue';
import BattleEffectCountdown from './BattleEffectCountdown.vue';
import { useBattleStatusTooltipOwner } from './battleStatusTooltipOwner';

defineProps<{ label: string; detail: string; edge: 'left' | 'center' | 'right'; turns?: number }>();
const tooltipId = useId();
const { ownsTooltip, claimTooltip } = useBattleStatusTooltipOwner(tooltipId);
const hovered = ref(false);
const focused = ref(false);
const dismissed = ref(false);
const visible = computed(() => ownsTooltip.value && (hovered.value || focused.value) && !dismissed.value);
watch(ownsTooltip, owns => {
  if (!owns) hovered.value = focused.value = dismissed.value = false;
});
function show(from: 'pointer' | 'focus') {
  claimTooltip();
  (from === 'pointer' ? hovered : focused).value = true;
  dismissed.value = false;
}

function dismiss(event: KeyboardEvent) {
  if (!visible.value) return;
  event.preventDefault();
  event.stopPropagation();
  dismissed.value = true;
}
</script>

<template>
  <span class="protection-badge" :data-edge="edge"
    @pointerenter="show('pointer')" @pointerleave="hovered = false">
    <button type="button" class="protection-button"
      :aria-label="turns === undefined ? undefined : `${label} · ${turns === 1 ? 'Dernier tour' : turns + ' tours restants'}`"
      :aria-describedby="visible ? tooltipId : undefined"
      @focus="show('focus')" @blur="focused = false" @keydown.esc="dismiss">
      <span aria-hidden="true">◇</span> {{ label }}
      <BattleEffectCountdown v-if="turns !== undefined" :turns="turns" />
    </button>
    <span v-if="visible" :id="tooltipId" class="protection-tooltip" role="tooltip">{{ detail }}</span>
  </span>
</template>

<style scoped>
.protection-badge { position:relative; justify-self:center; pointer-events:auto; }
.protection-button { border:0; border-radius:3px; padding:0 2px; background:transparent; color:#a7f6bd;
  font:700 .73rem/1.2 system-ui; cursor:help; }
.protection-button:is(:focus-visible,:hover) { outline:1px solid #a7f6bd; outline-offset:1px; background:#173951; }
.protection-tooltip { position:absolute; z-index:2; bottom:100%; left:50%; translate:-50% 0;
  width:clamp(165px,21vw,236px); padding:7px 9px; border:1px solid #70b58b; border-radius:5px;
  background:#102a31; color:#ecfff1; font:500 11px/1.35 system-ui; text-align:left; box-shadow:0 6px 14px #04101aac; }
.protection-badge[data-edge='left'] .protection-tooltip { left:0; translate:none; }
.protection-badge[data-edge='right'] .protection-tooltip { left:auto; right:0; translate:none; }
</style>
