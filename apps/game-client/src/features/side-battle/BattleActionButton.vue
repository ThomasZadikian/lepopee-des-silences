<script setup lang="ts">
import { computed } from 'vue';
import { useEmotionalRegisterCatalog } from '../emotional-registers/store';
import type { LiveCommand } from './liveBattle';

const props = defineProps<{ command: LiveCommand; busy: boolean; selected: boolean }>();
const registers = useEmotionalRegisterCatalog();
const register = computed(() => registers.definitionOf(props.command.register));
const emit = defineEmits<{ choose: [command: LiveCommand] }>();
const recharge = computed(() => {
  const cooldown = props.command.cooldown;
  if (!cooldown || cooldown.remaining <= 0) return null;
  const { remaining, total } = cooldown;
  return {
    remaining,
    label: `Recharge : ${remaining} ${remaining === 1 ? 'tour restant' : 'tours restants'}`,
    track: `${100 * remaining / Math.max(remaining, total)}%`,
  };
});
</script>

<template>
  <div class="command-row" :data-cooling-down="recharge ? 'true' : undefined"
    :title="command.unavailableReason ?? command.description">
    <button type="button" :disabled="command.disabled || busy || !!recharge"
      :aria-expanded="command.needsTarget || command.key === 'move' ? selected : undefined"
      :data-action-key="command.key" :data-spell-register="register?.code"
      :style="{ '--spell-tint': register?.color }" @click="emit('choose', command)">
      <span class="command-text">
        {{ command.label }}
        <small v-if="command.quantity">×{{ command.quantity }}</small>
        <small v-if="command.manaCost">{{ command.manaCost }} M</small>
        <small v-if="command.chargeCost">{{ command.chargeCost }} C</small>
        <span v-if="register" class="command-register"><span aria-hidden="true">{{ register.glyph }}</span> {{ register.displayName }}</span>
        <span v-if="command.spellKind" class="command-register">{{ command.spellKind }}</span>
      </span>
      <span v-if="recharge" class="recharge" :style="{ '--cooldown-track': recharge.track }"
        :title="recharge.label">
        <b aria-hidden="true">{{ recharge.remaining }}</b>
        <span class="visually-hidden">{{ recharge.label }}</span>
      </span>
    </button>
  </div>
</template>

<style scoped>
.command-row button { width:100%; min-height:28px; text-align:left; padding:4px 7px; border-radius:3px 7px 3px 3px;
  display:flex; align-items:center; justify-content:space-between; gap:5px; background:#103548; border:1px solid #7bbebb68;
  color:#fff7e7; font:750 13px/1.2 system-ui; cursor:pointer }
.command-row button:is(:hover,[aria-expanded=true]):not(:disabled) { border-color:#ffe4a4; background:#22505c }
.command-row button:focus-visible { outline:2px solid #fff4bc; outline-offset:3px }
.command-text { min-width:0; overflow-wrap:anywhere }
.command-register {
  display:block; font-size:10px; font-weight:700; margin-block-start:2px; color:inherit;
}
.command-register > span { margin-right:2px; }

.command-row button:disabled { cursor:default; opacity:.72 }
.command-row[data-cooling-down] button:disabled { background:#182d3e; border-color:#849ba580; opacity:1; color:#d5e0e5 }
.recharge { flex:none; position:relative; isolation:isolate; display:grid; place-items:center; width:24px; height:24px; border-radius:50%;
  background:conic-gradient(#efcb89 var(--cooldown-track),#91a6b63d 0); color:#ffe4a8; font:850 12px/1 system-ui;
  font-variant-numeric:tabular-nums }
.recharge::before { content:""; position:absolute; inset:2px; z-index:-1; border-radius:50%; background:#152538 }
</style>
