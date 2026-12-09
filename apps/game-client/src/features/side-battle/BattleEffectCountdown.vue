<script setup lang="ts">
defineProps<{ turns: number }>();
</script>

<template>
  <span class="condition-countdown" aria-hidden="true">{{ turns }} t</span>
</template>

<style scoped>
.condition-countdown {
  display:inline-block; padding:2px 3px; border-radius:3px; white-space:nowrap;
  background:#e8eef328; color:#fff5da; font:700 10px/1 system-ui; font-variant-numeric:tabular-nums;
}
</style>
