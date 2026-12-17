<script setup lang="ts">
import { onMounted, ref } from 'vue';
import PalaceDialogue from '../dialogue/PalaceDialogue.vue';
import type { PalaceDialogueLine } from '../dialogue/palaceDialogue';

defineProps<{
  line: PalaceDialogueLine;
  previous?: PalaceDialogueLine;
  motion: boolean;
}>();
defineEmits<{ advance: [] }>();
const dialog = ref<HTMLDialogElement>();

onMounted(() => {
  dialog.value?.showModal();
  dialog.value?.querySelector<HTMLButtonElement>('[data-dialogue-advance]')?.focus({ preventScroll: true });
});
</script>

<template>
  <dialog ref="dialog" class="combat-dialogue" aria-label="L’Écho · Dialogue de combat"
    closedby="none" @cancel.prevent.stop @keydown.stop @pointerdown.stop @pointerdown.self.prevent>
    <p class="combat-dialogue__kicker">L’Écho</p>
    <PalaceDialogue :line="line" :previous="previous" :motion="motion" keep-advance-label @advance="$emit('advance')" />
  </dialog>
</template>

<style scoped>
.combat-dialogue {
  inset: 0;
  margin: auto;
  box-sizing: border-box;
  width: min(52rem, calc(100vw - 2rem));
  max-height: calc(100dvh - 2rem);
  padding: clamp(1rem, 3vw, 2.2rem);
  border: 1px solid #edcd986e;
  border-radius: 1.15rem;
  color: #fff1d7;
  background: radial-gradient(ellipse at 12% 66%, #4f3e52 0%, transparent 64%), #272333;
  box-shadow: 0 1.4rem 5rem #100d18cc, inset 0 1px #fff3d220;
}
.combat-dialogue::backdrop { background: #100d1ccc; }
.combat-dialogue__kicker {
  margin: 0 0 .75rem;
  color: #f0c995;
  font: 700 .8rem/1.2 var(--font, system-ui, sans-serif);
  letter-spacing: .19em;
  text-transform: uppercase;
}
.combat-dialogue :deep(.palace-echo) {
  min-height: var(--echo-portrait-height);
}
.combat-dialogue :deep(.palace-echo__advance) {
  min-height: 2.75rem;
  min-width: 7rem;
  color: #f5d399;
  background: #392a3f;
  font-size: .95rem;
}
.combat-dialogue :deep(.palace-echo__advance:hover) { background: #493547; color: #ffe4b2; }
</style>
