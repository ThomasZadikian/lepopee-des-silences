<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue';

defineProps<{ label: string }>();
const emit = defineEmits<{ close: [] }>();
const dialog = ref<HTMLDialogElement | null>(null);
let opener: HTMLElement | null = null;

onMounted(() => {
  opener = document.activeElement instanceof HTMLElement ? document.activeElement : null;
  if (typeof dialog.value?.showModal === 'function') dialog.value.showModal();
  else dialog.value?.setAttribute('open', '');
});

onBeforeUnmount(() => {
  if (typeof dialog.value?.close === 'function') dialog.value.close();
  if (opener?.isConnected) opener.focus({ preventScroll: true });
});

function dismissFromBackdrop(event: MouseEvent) {
  if (!dialog.value || event.target !== dialog.value) return;
  const r = dialog.value.getBoundingClientRect();
  if (event.clientX < r.left || event.clientX > r.right || event.clientY < r.top || event.clientY > r.bottom)
    emit('close');
}
</script>

<template>
  <dialog ref="dialog" class="carnet-dialog" :aria-label="label"
    @cancel.prevent="$emit('close')" @click="dismissFromBackdrop">
    <div class="carnet-dialog__body">
      <button class="carnet-close" type="button" aria-label="Fermer le carnet" autofocus @click="$emit('close')">×</button>
      <slot />
    </div>
  </dialog>
</template>
