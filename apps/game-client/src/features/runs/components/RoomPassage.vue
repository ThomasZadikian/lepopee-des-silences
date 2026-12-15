<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue';
import passageUrl from '../../../assets/cinematics/room-passage.mp4?url';
import openingUrl from '../../../assets/cinematics/palace-opening.mp4?url';
import { chooseHallRestScene } from './hallRestScenes';

const props = withDefaults(defineProps<{ variant?: 'passage' | 'opening' | 'rest' }>(), { variant: 'passage' });

const videos = {
  passage: { url: passageUrl, label: 'Passage vers la salle suivante', skip: 'Passer la transition' },
  opening: { url: openingUrl, label: 'L’Ouverture du Palais', skip: 'Passer l’introduction' },
};
// The reader mounts only for a newly confirmed rest. Playback progress never re-rolls it.
const restShot = computed(() => props.variant === 'rest' ? chooseHallRestScene() : null);
const clip = computed(() => restShot.value
  ? { url: `${import.meta.env.BASE_URL}${restShot.value.path}`, label: 'Halte au feu du Hall', skip: 'Passer la scène' }
  : videos[props.variant === 'opening' ? 'opening' : 'passage']);

const emit = defineEmits<{ finish: [] }>();
const dialog = ref<HTMLDialogElement>();
const video = ref<HTMLVideoElement>();
let deadline: ReturnType<typeof setTimeout>;
let finished = false;
let lastPlaybackTime: number | undefined;
const VIDEO_STALL_MS = 5000;

function finish() {
  if (finished) return;
  finished = true;
  clearTimeout(deadline);
  emit('finish');
}

function playing() {
  clearTimeout(deadline);
  if (props.variant !== 'passage') lastPlaybackTime = video.value?.currentTime;
  deadline = setTimeout(finish, props.variant === 'passage' ? 6500 : VIDEO_STALL_MS);
}

function playbackProgress() {
  // Full cutscenes have no absolute cut-off while the video is playing.
  // Only actual progress buys more time; a frozen clip still releases the player.
  if (finished || lastPlaybackTime === undefined) return;
  const time = video.value?.currentTime;
  if (time === undefined || time <= lastPlaybackTime) return;
  lastPlaybackTime = time;
  clearTimeout(deadline);
  deadline = setTimeout(finish, VIDEO_STALL_MS);
}

onMounted(async () => {
  const media = video.value!;
  try {
    if (typeof dialog.value?.showModal === 'function') dialog.value.showModal();
    else dialog.value?.setAttribute('open', '');
    deadline = setTimeout(finish, props.variant === 'passage' ? 2200 : 6000);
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
  <dialog ref="dialog" class="room-passage" :aria-label="clip.label" :data-rest-scene="restShot?.id" @cancel.prevent="finish">
    <video ref="video" :src="clip.url" playsinline preload="auto" aria-hidden="true"
      @playing.once="playing" @timeupdate="playbackProgress" @ended="finish" @error="finish" />
    <button type="button" autofocus @click="finish">{{ clip.skip }} <kbd aria-hidden="true">Échap</kbd></button>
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
