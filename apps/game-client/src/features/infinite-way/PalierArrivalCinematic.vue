<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import roomArtwork from '../../assets/palier/fallback/ensemble.png';
import tomeArtwork from '../../assets/palier/fallback/tome.png';
import bookArtwork from '../../assets/palier/tome/face.png';
import porteur from '../../assets/hero-portraits/porteur-figure.webp';
import mina from '../../assets/hero-portraits/mina-figure.webp';
import thomas from '../../assets/hero-portraits/thomas-figure.webp';
import mane from '../../assets/hero-portraits/mane-figure.webp';
import { preloadDialogueExpressions } from '../dialogue/dialoguePortraitPreload';
import { PALIER_ARRIVAL_TEXT, palierArrivalMarks, samplePalierArrival } from './palierArrivalTiming';
import type { createPalierArrivalScene } from './palierArrivalScene';

const props = defineProps<{ motion: boolean }>();
const emit = defineEmits<{ complete: [] }>();
const host = ref<HTMLDivElement>();
const control = ref<HTMLButtonElement>();
const mode = ref<'loading' | 'three' | 'illustrated' | 'still'>('loading');
const frame = ref(samplePalierArrival(0));
const phase = computed(() => mode.value === 'still' ? 'reading' : frame.value.phase);
const tomeInFrame = computed(() => mode.value === 'still' || frame.value.phase === 'writing' || frame.value.phase === 'reading');
const fallbackHeroes = computed(() => frame.value.phase === 'travelling' || frame.value.phase === 'heroes' || frame.value.phase === 'fade');
const written = computed(() => mode.value === 'still' ? PALIER_ARRIVAL_TEXT : PALIER_ARRIVAL_TEXT.slice(0, frame.value.letters));
const portraits = [porteur, mina, thomas, mane];

let complete = false, mounted = false;
let handle = 0, timeout: ReturnType<typeof setTimeout> | undefined;
let scene: Awaited<ReturnType<typeof createPalierArrivalScene>> | undefined;
let preparation: AbortController | undefined;
let start = 0;
let osPreference: MediaQueryList | undefined;

function stop() {
  cancelAnimationFrame(handle);
  clearTimeout(timeout);
  preparation?.abort();
  preparation = undefined;
  scene?.dispose();
  scene = undefined;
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
  stop();
  mode.value = 'still';
  focusControl();
}

function tick(now: number) {
  if (!mounted || complete || mode.value === 'still') return;
  if (!start) start = now;
  const time = Math.min((now - start) / 1000, palierArrivalMarks.end);
  frame.value = samplePalierArrival(time);
  scene?.draw(frame.value, time);
  if (frame.value.complete) finish();
  else handle = requestAnimationFrame(tick);
}

function fallback() {
  if (!mounted || complete || mode.value === 'still' || mode.value === 'illustrated') return;
  const wasRendering = mode.value === 'three';
  stop();
  mode.value = 'illustrated';
  if (!wasRendering) start = 0;
  handle = requestAnimationFrame(tick);
}

async function begin() {
  if (!props.motion || osPreference?.matches) { still(); return; }
  const controller = new AbortController();
  preparation = controller;
  timeout = setTimeout(fallback, 6500);
  try {
    const { createPalierArrivalScene: build } = await import('./palierArrivalScene');
    if (!host.value || controller.signal.aborted) return;
    const result = await build(host.value, controller.signal, fallback);
    if (!mounted || complete || controller.signal.aborted) { result.dispose(); return; }
    clearTimeout(timeout);
    preparation = undefined;
    scene = result;
    mode.value = 'three';
    handle = requestAnimationFrame(tick);
  } catch {
    if (!controller.signal.aborted) fallback();
  }
}

function onOsChange() {
  if (osPreference?.matches && !complete) still();
}

watch(() => props.motion, value => {
  if (!value && mounted && mode.value !== 'still') finish();
});

onMounted(() => {
  preloadDialogueExpressions(['porteur', 'mina', 'thomas', 'mane-canon']);
  mounted = true;
  osPreference = window.matchMedia?.('(prefers-reduced-motion: reduce)');
  osPreference?.addEventListener?.('change', onOsChange);
  focusControl();
  void begin();
});
onBeforeUnmount(() => {
  mounted = false;
  stop();
  osPreference?.removeEventListener?.('change', onOsChange);
});
</script>

<template>
  <section class="palier-arrival" role="dialog" aria-modal="true" aria-label="Arrivée au Palier"
    :data-palier-arrival="mode" :data-palier-arrival-phase="phase" :data-palier-arrival-letters="written.length"
    @keydown.esc.stop.prevent="finish" @keydown.tab.stop.prevent="control?.focus()">
    <div ref="host" class="native-frame" aria-hidden="true" />
    <div v-if="(mode === 'illustrated' || mode === 'still')" class="illustrated" :class="{ 'is-reading': tomeInFrame, 'is-walking': fallbackHeroes, 'is-still': mode === 'still' }">
      <img class="illustrated__room" :src="roomArtwork" alt="" />
      <img class="illustrated__room" :src="tomeArtwork" alt="" />
      <img v-if="tomeInFrame" class="illustrated__book" :src="bookArtwork" alt="" />
      <div v-if="fallbackHeroes" class="illustrated__heroes" aria-hidden="true"
        :style="{ '--aura': frame.aura, '--walk': frame.walk }">
        <img v-for="portrait in portraits" :key="portrait" :src="portrait" alt="" />
      </div>
    </div>
    <div v-if="mode !== 'loading'" class="scene-grade" aria-hidden="true" />
    <p v-if="mode !== 'loading' && tomeInFrame" class="tome-caption" data-palier-arrival-caption
      :aria-hidden="written.length !== PALIER_ARRIVAL_TEXT.length ? true : undefined">{{ written }}</p>
    <div v-if="mode !== 'still' && mode !== 'loading'" class="blackout" :style="{ opacity: frame.black }" aria-hidden="true" />
    <button ref="control" type="button" class="cinematic-control" data-palier-arrival-continue @click="finish">
      {{ mode === 'still' ? 'Continuer' : 'Passer' }}
    </button>
  </section>
</template>

<style scoped>
.palier-arrival {
  position: fixed; inset: 0; z-index: 8999; overflow: hidden; isolation: isolate;
  color: #e9dbc6; background: #100a14;
}
.native-frame, .illustrated, .blackout { position: absolute; inset: 0; }
.native-frame :deep(canvas) { width: 100%; height: 100%; display: block; }
.illustrated { background: radial-gradient(ellipse at center, #30222c, #100a14 78%); }
.illustrated__room { position: absolute; width: 100%; height: 100%; inset: 0; object-fit: contain; }
.illustrated.is-reading .illustrated__room,
.illustrated.is-walking .illustrated__room { filter: brightness(.28) blur(4px); }
.illustrated__book {
  position: absolute; inset: 3% 12% 18%; width: 76%; height: 79%; object-fit: contain;
  filter: brightness(.84) drop-shadow(0 .6rem 2rem #100916e0);
}
.scene-grade {
  position: absolute; inset: 0; pointer-events: none;
  background: radial-gradient(ellipse at 50% 43%, transparent 36%, #120d1b33 72%, #0c0812b0 100%);
}
.tome-caption {
  position: absolute; inset: auto 0 clamp(4.5rem, 11vh, 7rem);
  box-sizing: border-box; width: min(81%, 47rem); min-height: 3.8em; margin: auto;
  padding: .65em clamp(1rem, 3vw, 2.2rem); text-align: center; text-wrap: pretty;
  border: 1px solid #a87b4e73; border-radius: .55rem;
  color: #fae7cd; background: #1a1220ed; box-shadow: 0 .45rem 2rem #0d0813bf;
  font: italic 500 clamp(16px, 2.1vw, 29px)/1.31 Georgia, serif;
}
.illustrated__heroes {
  position: absolute; inset: 10% 12% 9%; display: flex; justify-content: center;
  align-items: flex-end; gap: 1.2vw; transform: scale(calc(.9 + var(--walk, 0) * .1));
}
.illustrated__heroes img {
  min-width: 0; width: 23%; height: 100%; object-fit: contain; object-position: center bottom;
  filter: drop-shadow(0 0 calc(.12rem + var(--aura, 0) * .65rem) rgb(121 235 151 / calc(var(--aura, 0) * .68)));
}
.blackout { z-index: 1; background: #000; pointer-events: none; }
.cinematic-control {
  position: absolute; z-index: 2; right: clamp(1.2rem, 3vw, 3.5rem); bottom: clamp(1rem, 4vh, 3rem);
  border: 1px solid #b9935f9a; border-radius: .4rem; padding: .55em 1.2em; color: #f0dfc4;
  background: #160f19d9; font: 500 .9rem/1.35 system-ui; cursor: pointer;
}
.cinematic-control:hover { background: #342133; }
.cinematic-control:focus-visible { outline: 2px solid #efd0a0; outline-offset: 3px; }
</style>
