<script setup lang="ts">
import { nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import arrivalFilm from '../../assets/cinematics/palier-arrival-v2.mp4?url';
import tomeStill from '../../assets/cinematics/palier-arrival-tome.webp';
import { preloadDialogueExpressions } from '../dialogue/dialoguePortraitPreload';

const props = defineProps<{ motion: boolean }>();
const emit = defineEmits<{ complete: [] }>();
const osPreference = window.matchMedia?.('(prefers-reduced-motion: reduce)');
const mode = ref<'video' | 'still'>(props.motion && !osPreference?.matches ? 'video' : 'still');
const video = ref<HTMLVideoElement>();
const control = ref<HTMLButtonElement>();
const playing = ref(false);

const FIRST_FRAME_MS = 6500;
const VIDEO_STALL_MS = 5000;
let complete = false;
let mounted = false;
let paused = false;
let lastTime = 0;
let timeout: ReturnType<typeof setTimeout> | undefined;

function stop() {
  clearTimeout(timeout);
  if (!paused && video.value) {
    paused = true;
    video.value.pause();
  }
}

function finish() {
  if (complete) return;
  complete = true;
  stop();
  emit('complete');
}

function focusControl() {
  void nextTick(() => control.value?.focus({ preventScroll: true }));
}

function still() {
  if (!mounted || complete || mode.value === 'still') return;
  stop();
  mode.value = 'still';
  focusControl();
}

function watchProgress(delay: number) {
  if (!mounted || complete || mode.value !== 'video') return;
  clearTimeout(timeout);
  timeout = setTimeout(still, delay);
}

function started() {
  if (!mounted || complete || mode.value !== 'video') return;
  playing.value = true;
  watchProgress(VIDEO_STALL_MS);
}

function progress() {
  const time = video.value?.currentTime;
  if (time === undefined || time <= lastTime) return;
  lastTime = time;
  watchProgress(VIDEO_STALL_MS);
}

function ended() {
  if (mode.value === 'video') finish();
}

function onOsChange() {
  if (osPreference?.matches) still();
}

watch(() => props.motion, value => {
  if (!value && mounted && mode.value !== 'still') finish();
});

onMounted(() => {
  preloadDialogueExpressions(['porteur', 'mina', 'thomas', 'mane-canon']);
  mounted = true;
  osPreference?.addEventListener?.('change', onOsChange);
  focusControl();
  if (mode.value === 'still') return;
  watchProgress(FIRST_FRAME_MS);
  void video.value?.play().catch(still);
});
onBeforeUnmount(() => {
  mounted = false;
  stop();
  osPreference?.removeEventListener?.('change', onOsChange);
});
</script>

<template>
  <section class="palier-arrival" role="dialog" aria-modal="true" aria-label="Arrivée au Palier"
    :data-palier-arrival="mode"
    @keydown.esc.stop.prevent="finish" @keydown.tab.stop.prevent="control?.focus()">
    <video v-if="mode === 'video'" ref="video" class="scene" :class="{ 'scene--ready': playing }"
      :src="arrivalFilm" playsinline muted preload="auto" aria-hidden="true"
      @playing="started" @timeupdate="progress" @ended="ended" @error="still" />
    <img v-else class="scene scene--ready" :src="tomeStill" alt="Le Tome ouvert dans les archives du Palier." />
    <button ref="control" type="button" class="cinematic-control" data-palier-arrival-continue @click="finish">
      {{ mode === 'still' ? 'Continuer' : 'Passer' }}
    </button>
  </section>
</template>

<style scoped>
.palier-arrival {
  position: fixed; inset: 0; z-index: 8999; overflow: hidden; isolation: isolate;
  color: #e9dbc6; background: #08050d;
}
.scene {
  position: absolute; inset: 0; width: 100%; height: 100%;
  display: block; object-fit: contain; opacity: 0;
}
.scene--ready { opacity: 1; }
.cinematic-control {
  position: absolute; z-index: 2; right: clamp(1.2rem, 3vw, 3.5rem); bottom: clamp(1rem, 4vh, 3rem);
  border: 1px solid #b9935f9a; border-radius: .4rem; padding: .55em 1.2em; color: #f0dfc4;
  background: #160f19d9; font: 500 .9rem/1.35 system-ui; cursor: pointer;
}
.cinematic-control:hover { background: #342133; }
.cinematic-control:focus-visible { outline: 2px solid #efd0a0; outline-offset: 3px; }
</style>
