<script setup lang="ts">
import { computed } from 'vue';
const props = defineProps<{ cooldown: { remaining: number; total: number } }>();
const label = computed(() => `Recharge : ${props.cooldown.remaining} ${props.cooldown.remaining === 1 ? 'tour restant' : 'tours restants'}`);
const track = computed(() => `${100 * props.cooldown.remaining / Math.max(props.cooldown.remaining, props.cooldown.total, 1)}%`);
</script>

<template>
  <span class="recharge" :style="{ '--cooldown-track': track }" :title="label">
    <b aria-hidden="true">{{ cooldown.remaining }}</b>
    <span class="visually-hidden">{{ label }}</span>
  </span>
</template>

<style scoped>
.recharge { flex:none; position:relative; isolation:isolate; display:grid; place-items:center; width:24px; height:24px; border-radius:50%;
  background:conic-gradient(#efcb89 var(--cooldown-track),#91a6b63d 0); color:#ffe4a8; font:850 12px/1 system-ui;
  font-variant-numeric:tabular-nums }
.recharge::before { content:""; position:absolute; inset:2px; z-index:-1; border-radius:50%; background:#152538 }
</style>
