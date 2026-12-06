<script setup lang="ts">
defineProps<{ currentPage: number; totalPages: number }>();
const emit = defineEmits<{ previous: []; next: [] }>();
</script>

<template>
  <div class="grimoire-pagination">
    <button
      type="button"
      class="grimoire-page-btn"
      :disabled="currentPage <= 1"
      @click="emit('previous')"
    >
      ‹ Précédent
    </button>
    <span class="grimoire-page-indicator">Page {{ currentPage }} / {{ totalPages }}</span>
    <button
      type="button"
      class="grimoire-page-btn"
      :disabled="currentPage >= totalPages"
      @click="emit('next')"
    >
      Suivant ›
    </button>
  </div>
</template>

<style scoped>
.grimoire-pagination {
  display: flex;
  align-items: center;
  justify-content: center;
  flex-wrap: wrap;
  gap: .5rem;
  padding-top: 8px;
}

.grimoire-page-btn {
  font: 650 .865rem/1.3 var(--font);
  min-height: 2.25rem;
  padding: .35rem .65rem;
  border-radius: 5px;
  border: 1px solid var(--line-soft);
  background: transparent;
  color: var(--ink-3);
  cursor: pointer;
  transition: opacity 0.15s, border-color 0.15s, color 0.15s;
}

.grimoire-page-btn:disabled {
  opacity: 0.63;
  cursor: not-allowed;
}

.grimoire-page-btn:not(:disabled):hover {
  border-color: var(--ink-3);
  color: var(--ink-2);
}

.grimoire-page-indicator {
  font: .865rem/1.3 var(--font);
  font-variant-numeric: tabular-nums;
  color: var(--ink-3);
}
</style>
