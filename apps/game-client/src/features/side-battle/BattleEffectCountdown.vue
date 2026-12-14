<script setup lang="ts">
defineProps<{ turns: number }>();
</script>

<template>
  <span class="condition-countdown" aria-hidden="true">{{ turns }} t</span>
</template>

<style scoped>
.condition-countdown {
  display:inline-block; padding-inline-start:4px; white-space:nowrap;
  border-inline-start:1px solid #fff5da40; color:#f6ebd0;
  font:650 10px/1 system-ui; font-variant-numeric:tabular-nums;
}
</style>
