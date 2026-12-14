<script setup lang="ts">
import { onMounted, onBeforeUnmount, ref, useId } from 'vue';

withDefaults(defineProps<{
  mode: 'hero' | 'enemy';
  title: string;
  subtitle: string;
  closeLabel?: string;
}>(), { closeLabel: 'Retour à la traversée' });
const emit = defineEmits<{ close: [] }>();
const id = useId();
const dialog = ref<HTMLDialogElement>();
const back = ref<HTMLButtonElement>();
let opener: HTMLElement | null = null;

onMounted(() => {
  opener = document.activeElement instanceof HTMLElement ? document.activeElement : null;
  if (typeof dialog.value?.showModal === 'function') dialog.value.showModal();
  else dialog.value?.setAttribute('open', '');
  back.value?.focus({ preventScroll: true });
});

onBeforeUnmount(() => {
  dialog.value?.close?.();
  if (opener?.isConnected) opener.focus({ preventScroll: true });
});

function handleKey(event: KeyboardEvent) {
  if (event.key !== 'Escape') return;
  event.preventDefault();
  if (!event.repeat) emit('close');
}
</script>

<template>
  <dialog ref="dialog" class="talent-atlas-screen" :data-talent-atlas="mode" :aria-labelledby="id" closedby="closerequest"
    @pointerdown.stop @click.stop @keydown.stop="handleKey" @cancel.prevent.stop="emit('close')">
    <div class="atlas-frame">
      <header class="atlas-masthead">
        <div>
          <p>{{ subtitle }}</p>
          <h2 :id="id">{{ title }}</h2>
        </div>
        <button ref="back" class="atlas-back" type="button" autofocus @click="emit('close')">
          <span aria-hidden="true">←</span> {{ closeLabel }}
        </button>
      </header>
      <div class="atlas-page"><slot /></div>
    </div>
  </dialog>
</template>

<style scoped>
.talent-atlas-screen {
  position: fixed; inset: 0; box-sizing: border-box;
  width: 100%; max-width: none; height: 100dvh; max-height: none;
  margin: 0; padding: 0; border: 0; overflow: auto; overscroll-behavior: contain;
  color: #f5ecd9; color-scheme: dark; background: #0c151c;
  background-image: linear-gradient(120deg, #253833, transparent 56%), radial-gradient(ellipse at 91% 110%, #2f2538, transparent 65%);
}
.talent-atlas-screen::backdrop { background: #070d15; }
.atlas-frame { box-sizing: border-box; display: flex; flex-direction: column; min-height: 100%; gap: .75rem; padding: clamp(.75rem, 2vw, 2rem); max-width: 1920px; margin: auto; }
.atlas-masthead { display: flex; justify-content: space-between; align-items: center; gap: .75rem; border-bottom: 1px solid #d5bd7f50; padding: 0 0 .75rem; }
.atlas-masthead p { margin: 0 0 .28rem; color: #e6c78c; font: 700 .68rem/1.3 system-ui; letter-spacing: .16em; text-transform: uppercase; }
.atlas-masthead h2 { margin: 0; color: #fff0cf; font: 500 clamp(1.75rem, 3.2vw, 3rem)/1.07 var(--font-display, Georgia), serif; }
.atlas-back { border: 1px solid #9c8456; background: #20302f; color: #fff1d2; border-radius: .4rem; padding: .55rem .85rem; cursor: pointer; font: 660 .84rem/1.3 system-ui; }
.atlas-back:hover { background: #324840; }
.atlas-back:focus-visible { outline: 2px solid #fff0ba; outline-offset: 3px; }
.atlas-page { min-width: 0; flex: 1; display: flex; flex-direction: column; }
@media (max-height: 780px) {
  .atlas-frame { padding-block: .8rem; }
  .atlas-masthead { padding-bottom: .55rem; }
  .atlas-masthead h2 { font-size: 2rem; }
}
</style>
