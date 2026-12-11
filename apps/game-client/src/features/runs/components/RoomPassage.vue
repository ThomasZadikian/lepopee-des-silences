<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue';
import passageUrl from '../../../assets/cinematics/room-passage.mp4?url';

const emit = defineEmits<{ finish: [] }>();
const dialog = ref<HTMLDialogElement>();
const video = ref<HTMLVideoElement>();
let deadline: ReturnType<typeof setTimeout>;
let finished = false;

function finish() {
  if (finished) return;
  finished = true;
  emit('finish');
}

function playing() {
  clearTimeout(deadline);
  deadline = setTimeout(finish, 6500);
}

onMounted(async () => {
  const media = video.value!;
  try {
    if (typeof dialog.value?.showModal === 'function') dialog.value.showModal();
    else dialog.value?.setAttribute('open', '');
    deadline = setTimeout(finish, 2200);
    try {
      await media.play();
    } catch (error) {
      if (finished) return;
      if (!(error instanceof DOMException) || error.name !== 'NotAllowedError') throw error;
      // Some browsers do not retain the exit click's permission across the API call.
      media.muted = true;
      await media.play();
    }
  } catch {
    finish();
  }
});

onBeforeUnmount(() => {
  finished = true;
  clearTimeout(deadline);
  video.value?.pause();
  dialog.value?.close?.();
});
</script>

<template>
  <dialog ref="dialog" class="room-passage" aria-label="Passage vers la salle suivante" @cancel.prevent="finish">
    <video ref="video" :src="passageUrl" playsinline preload="auto" aria-hidden="true"
      @playing.once="playing" @ended="finish" @error="finish" />
    <button type="button" autofocus @click="finish">Passer la transition <kbd aria-hidden="true">Échap</kbd></button>
  </dialog>
</template>

<style scoped>
.room-passage {
  position: fixed; inset: 0; width: 100%; height: 100%; max-width: none; max-height: none;
  margin: 0; padding: 0; border: 0; overflow: hidden; background: #000;
}
.room-passage::backdrop { background: #000; }
.room-passage video { display: block; width: 100%; height: 100%; object-fit: contain; }
.room-passage button {
  position: absolute; right: 1.5rem; bottom: 1.5rem; cursor: pointer;
  padding: .65rem .9rem; border: 1px solid #977b63; border-radius: 5px;
  color: #fff0d3; background: #141927; font: 600 .85rem/1.3 system-ui;
}
.room-passage button:focus-visible { outline: 2px solid #ffe6b9; outline-offset: 3px; }
.room-passage kbd { color: #e4c294; padding-left: .5em; }
</style>
