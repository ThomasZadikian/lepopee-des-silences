<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import PalaceDialogue from '../dialogue/PalaceDialogue.vue';
import { usePalaceDialogueHistory } from '../dialogue/dialogueHistory';
import type { PalaceDialogueLine } from '../dialogue/palaceDialogue';

defineProps<{ motion: boolean }>();
const emit = defineEmits<{ complete: [] }>();
const script: readonly PalaceDialogueLine[] = [
  { speakerId: 'porteur', text: 'PLACEHOLDER' },
  { speakerId: 'mina', text: 'PLACEHOLDER' },
  { speakerId: 'thomas', text: 'PLACEHOLDER' },
  { speakerId: 'mane-canon', text: 'PLACEHOLDER' },
  { speakerId: 'porteur', text: 'PLACEHOLDER' },
];
const dialog = ref<HTMLDialogElement>();
const index = ref(0);
const line = computed(() => script[index.value] ?? script[0]!);
const remember = usePalaceDialogueHistory()?.conversation(() => 'Entrée au Palier');
let complete = false;

onMounted(() => {
  const box = dialog.value;
  if (box) {
    try {
      if (typeof box.showModal === 'function') box.showModal();
      else box.setAttribute('open', '');
    } catch { box.setAttribute('open', ''); }
    box.querySelector<HTMLButtonElement>('[data-dialogue-advance]')?.focus({ preventScroll: true });
  }
  remember?.(line.value);
});

function advance() {
  if (complete) return;
  if (index.value + 1 < script.length) {
    index.value++;
    remember?.(line.value);
    return;
  }
  complete = true;
  emit('complete');
}
</script>

<template>
  <dialog ref="dialog" class="palier-arrival-talk" data-palier-arrival-dialogue
    aria-labelledby="palier-arrival-dialogue-title" closedby="none" @cancel.prevent.stop @keydown.esc.stop>
    <p id="palier-arrival-dialogue-title">Le Palier</p>
    <PalaceDialogue :line="line" :previous="script[index - 1]" :motion="motion" @advance="advance" />
  </dialog>
</template>

<style scoped>
.palier-arrival-talk {
  position: fixed;
  inset: auto 0 clamp(2.5rem, 12vh, 7rem);
  margin: 0 auto;
  box-sizing: border-box;
  width: min(57rem, calc(100vw - 2rem));
  padding: clamp(1rem, 2.6vw, 2rem);
  border: 1px solid #bc966358;
  border-radius: 1.2rem;
  color: #f2e3ca;
  background: linear-gradient(135deg, #332833ee, #15121bed 68%);
  box-shadow: 0 1.6rem 5rem #090710bc;
}
.palier-arrival-talk::backdrop { background: #0c081693; }
#palier-arrival-dialogue-title {
  margin: 0 0 .75rem;
  color: #c9a980;
  font: 700 .76rem/1.2 system-ui, sans-serif;
  letter-spacing: .19em;
  text-transform: uppercase;
}
.palier-arrival-talk :deep(.palace-echo) { min-height: min(16rem, 31vh); }
</style>
