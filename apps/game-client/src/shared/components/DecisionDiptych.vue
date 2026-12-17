<script setup lang="ts">
import { watch } from 'vue';

const props = defineProps<{
  modelValue: boolean;
  title: string;
  description?: string;
  confirmLabel?: string;
  cancelLabel?: string;
  danger?: boolean;
  nocturne?: boolean;
}>();

const emit = defineEmits<{
  'update:modelValue': [value: boolean];
  confirm: [];
}>();

function onConfirm() {
  emit('confirm');
}

function onCancel() {
  emit('update:modelValue', false);
}

function onKeydown(e: KeyboardEvent) {
  if (e.key === 'Escape') onCancel();
}

watch(() => props.modelValue, (open) => {
  if (open) document.addEventListener('keydown', onKeydown);
  else document.removeEventListener('keydown', onKeydown);
});
</script>

<template>
  <Teleport to="body">
    <Transition name="fade">
      <div v-if="modelValue" class="diptych-overlay" @click.self="onCancel" @keydown.esc.stop="onCancel">
        <div class="diptych carnet-paper" :class="{ 'nocturne-ui': nocturne }">
          <button type="button" class="diptych__side diptych__side--cancel" @click="onCancel">
            <span class="diptych__label">{{ cancelLabel ?? 'Annuler' }}</span>
            <span class="diptych__glyph" aria-hidden="true">✕</span>
          </button>

          <div class="diptych__center">
            <p class="es-kicker">Confirmation</p>
            <h3 class="es-h2">{{ title }}</h3>
            <p v-if="description" class="es-lede es-dim diptych__desc">{{ description }}</p>
          </div>

          <button
            type="button"
            class="diptych__side diptych__side--confirm"
            :class="{ 'diptych__side--danger': danger }"
            @click="onConfirm"
          >
            <span class="diptych__label">{{ confirmLabel ?? 'Confirmer' }}</span>
            <span class="diptych__glyph" aria-hidden="true">→</span>
          </button>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<style scoped>
.diptych-overlay {
  position: fixed;
  inset: 0;
  z-index: var(--z-modal);
  display: flex;
  align-items: center;
  justify-content: center;
  background: rgba(0, 0, 0, 0.8);
  backdrop-filter: blur(6px);
}

.diptych {
  display: grid;
  grid-template-columns: 1fr auto 1fr;
  width: min(680px, 90vw);
  min-height: 200px;
}

.diptych__side {
  font: inherit;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: var(--space-3);
  padding: var(--space-6);
  cursor: pointer;
  transition: background 0.2s ease;
}

.diptych__side--cancel {
  background: var(--panel);
  border: 1px solid var(--line);
  border-right: none;
}

.diptych__side--cancel:hover {
  background: var(--panel-2);
}

.diptych__side--confirm {
  background: var(--panel);
  border: 1px solid var(--mint-dim);
  border-left: none;
  color: var(--mint-dim);
}

.diptych__side--confirm:hover {
  background: var(--panel-2);
}

.diptych__side--danger {
  border-color: var(--danger-dim);
  color: var(--danger-dim);
}

.diptych__side--danger:hover {
  background: var(--panel-2);
}

.diptych__label {
  font-family: var(--font-mono);
  font-size: 10px;
  letter-spacing: 0.14em;
  text-transform: uppercase;
}

.diptych__glyph {
  font-size: 1.5rem;
  opacity: 0.5;
}

.diptych__center {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: var(--space-2);
  padding: var(--space-6) var(--space-4);
  background: var(--bg);
  border-top: 1px solid var(--line);
  border-bottom: 1px solid var(--line);
  text-align: center;
}

.diptych__desc {
  max-width: 280px;
  margin: 0;
}
</style>
