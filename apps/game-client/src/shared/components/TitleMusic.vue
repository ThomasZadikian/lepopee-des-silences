<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref, watch } from 'vue';

import titleTrack from '../../assets/palace-title/noctis-memoria-title.ogg';

const props = defineProps<{ suspended: boolean }>();
const audio = ref<HTMLAudioElement | null>(null);
const playing = ref(false);
const preferenceKey = 'leds.infinite-way.title-music';
const titleVolume = 0.22;

function musicAllowed() {
  try {
    return localStorage.getItem(preferenceKey) !== 'off';
  } catch {
    return true;
  }
}

function remember(allowed: boolean) {
  try {
    localStorage.setItem(preferenceKey, allowed ? 'on' : 'off');
  } catch {
    // The control still works for this visit if storage is unavailable.
  }
}

async function play() {
  const player = audio.value;
  if (!player || props.suspended) return;
  player.volume = titleVolume;
  try {
    await player.play();
  } catch {
    // An autoplay restriction must never block the title screen.
  }
}

function pause() {
  audio.value?.pause();
  playing.value = false;
}

function toggle() {
  if (props.suspended) return;
  if (audio.value?.paused === false) {
    remember(false);
    pause();
    return;
  }
  remember(true);
  void play();
}

onMounted(() => {
  if (musicAllowed()) void play();
});
watch(() => props.suspended, suspended => {
  if (suspended) pause();
}, { flush: 'sync' });
onBeforeUnmount(pause);
</script>

<template>
  <div class="title-music">
    <audio ref="audio" :src="titleTrack" loop preload="none" @play="playing = true" @pause="playing = false" @error="playing = false" />
    <button
      type="button"
      class="title-music__toggle"
      :aria-pressed="playing"
      :disabled="suspended"
      @click="toggle"
    >
      <span aria-hidden="true">♪</span> Musique
    </button>
  </div>
</template>

<style scoped>
.title-music { position: absolute; top: 10px; right: 6.75rem; }
.title-music__toggle {
  min-height: 32px;
  padding: .2rem .6rem;
  color: var(--ink-3);
  background: #100e20;
  border: 1px solid var(--line-soft);
  border-radius: 4px;
  font: 600 .65rem var(--font);
  letter-spacing: .08em;
  cursor: pointer;
}
.title-music__toggle[aria-pressed='true'] { color: var(--gold-hi); border-color: var(--line); }
.title-music__toggle span { margin-right: .25em; }
</style>
