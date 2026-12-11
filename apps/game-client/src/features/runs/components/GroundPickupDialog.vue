<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref, watch } from 'vue';

import { itemOriginLabel } from '../../../shared/formatters/itemOrigin';
import { itemRarityMeta } from '../../../shared/theme/typeColors';
import type { GroundItemDto, RunItemDto } from '../types/runTypes';

const props = defineProps<{
  item: GroundItemDto;
  candidates: readonly RunItemDto[];
  busy: boolean;
}>();
const emit = defineEmits<{ swap: [heldItemId: string]; leave: [] }>();
const dialog = ref<HTMLDialogElement | null>(null);
const leaveButton = ref<HTMLButtonElement | null>(null);
let opener: HTMLElement | null = null;

onMounted(() => {
  opener = document.activeElement instanceof HTMLElement ? document.activeElement : null;
  if (typeof dialog.value?.showModal === 'function') dialog.value.showModal();
  else dialog.value?.setAttribute('open', '');
  leaveButton.value?.focus({ preventScroll: true });
});

onBeforeUnmount(() => {
  if (typeof dialog.value?.close === 'function') dialog.value.close();
  if (opener?.isConnected) opener.focus({ preventScroll: true });
});

watch(() => props.item.id, () => leaveButton.value?.focus({ preventScroll: true }), { flush: 'post' });

function leave() {
  if (!props.busy) emit('leave');
}
</script>

<template>
  <dialog ref="dialog" class="ground-choice carnet-paper"
    aria-labelledby="ground-choice-reason ground-choice-title"
    aria-describedby="ground-choice-help" @cancel.prevent="leave">
    <div class="ground-choice__layout">
      <header>
        <p id="ground-choice-reason" class="es-kicker">Besace pleine</p>
        <h2 id="ground-choice-title" class="es-h2">{{ item.displayName }}</h2>
        <p class="ground-choice__origin">Provenance : {{ itemOriginLabel(item.origin) }}</p>
        <p id="ground-choice-help" class="es-body">
          Choisis un objet à déposer dans cette salle, ou laisse le butin au sol.
        </p>
      </header>
      <ul v-if="candidates.length" class="ground-choice__items" aria-label="Objets pouvant être déposés">
        <li v-for="candidate in candidates" :key="candidate.id">
          <button type="button" class="ground-choice__item" :disabled="busy" @click="emit('swap', candidate.id)">
            <span class="ground-choice__name">{{ candidate.displayName }}</span>
            <small class="ground-choice__meta">
              <span v-if="candidate.quantity > 1">×{{ candidate.quantity }} ·</span>
              <span class="ground-choice__rarity" aria-hidden="true"
                :style="{ background: itemRarityMeta(candidate.rarity).code === 'chromatic' ? 'var(--item-rarity-prism)' : itemRarityMeta(candidate.rarity).color }" />
              {{ itemRarityMeta(candidate.rarity).label }}
            </small>
          </button>
        </li>
      </ul>
      <p v-else class="es-body">Aucun objet de la besace ne peut être déposé.</p>
      <footer>
        <button ref="leaveButton" type="button" class="es-btn" :disabled="busy" autofocus @click="leave">
          Laisser {{ item.displayName }} au sol
        </button>
      </footer>
    </div>
  </dialog>
</template>

<style scoped>
.ground-choice {
  width: min(660px, calc(100vw - 3rem));
  max-width: none;
  max-height: calc(100dvh - 3rem);
  margin: auto;
  padding: clamp(1.25rem, 3vw, 2rem);
  border: 1px solid var(--carnet-edge);
  border-radius: 12px;
  color: var(--ink);
  background: var(--carnet-parchment);
  box-shadow: var(--carnet-shadow);
  overscroll-behavior: contain;
}
.ground-choice::backdrop {
  background: rgb(16 27 22 / .58);
  backdrop-filter: blur(2px);
}
.ground-choice__layout {
  display: grid;
  gap: .9rem;
  grid-template-rows: auto minmax(0, 1fr) auto;
  max-height: calc(100dvh - 7rem);
}
.ground-choice__layout :is(.es-kicker, .es-h2, .es-body, .ground-choice__origin) {
  margin-block: 0 .32rem;
}
.ground-choice__origin {
  font-size: .85rem;
  color: var(--ink-3);
}
.ground-choice__items {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(13rem, 100%), 1fr));
  align-content: start;
  gap: .6rem;
  min-height: 0;
  overflow: auto;
  overscroll-behavior: contain;
  list-style: none;
  margin: 0;
  padding: .3rem;
}
.ground-choice__item {
  display: grid;
  align-content: start;
  width: 100%;
  height: 100%;
  gap: .35rem;
  padding: .7rem .75rem;
  border: 1px solid var(--line);
  border-radius: 8px;
  background: var(--panel);
  color: var(--ink);
  font: inherit;
  text-align: left;
}
.ground-choice__item:not(:disabled) { cursor: pointer; }
.ground-choice__item:not(:disabled):hover {
  border-color: var(--line-strong);
  background: var(--panel-2);
}
.ground-choice__item:disabled { opacity: .7; }
.ground-choice__name { font-weight: 650; }
.ground-choice__meta {
  display: flex;
  align-items: center;
  gap: .32rem;
  color: var(--ink-3);
}
.ground-choice__rarity {
  width: .66rem;
  height: .66rem;
  flex: 0 0 .66rem;
  border-radius: 50%;
  border: 1px solid var(--ink-3);
}
</style>
