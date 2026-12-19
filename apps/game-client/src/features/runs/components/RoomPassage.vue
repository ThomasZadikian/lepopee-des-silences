<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import passageUrl from '../../../assets/cinematics/room-passage.mp4?url';
import openingUrl from '../../../assets/cinematics/palace-opening.mp4?url';
import restUrl from '../../../assets/cinematics/hall-rest-common.mp4?url';
import restStill from '../../../assets/cinematics/hall-rest-common-still.webp';
import HallRestPortraits from './HallRestPortraits.vue';
import { heroPortrait } from '../../side-battle/heroPortraits';
import PalaceDialogue from '../../dialogue/PalaceDialogue.vue';
import { preloadDialogueExpressions } from '../../dialogue/dialoguePortraitPreload';
import { usePalaceDialogueHistory } from '../../dialogue/dialogueHistory';
import { hallHimlitDialogue, hallHimlitOutroDialogue, hallRestDialogue, palaceOpeningDialogue, roomPassageDialogue, type CinematicDialogueCue } from './cinematicDialogue';
import { chooseHallRestScene, HALL_REST_TIMING, sampleHallRestFrame } from './hallRestScenes';
import { hallTreasureScenes, type HallTreasureHero } from './hallTreasureScenes';

const props = withDefaults(defineProps<{
  variant?: 'passage' | 'passage-silent' | 'opening' | 'rest' | 'treasure' | 'hall-himlit' | 'hall-himlit-outro';
  motion?: boolean;
  roomNumber?: number;
  treasureHero?: HallTreasureHero;
}>(), { variant: 'passage', treasureHero: 'porteur', motion: true });

const videos = {
  passage: { url: passageUrl, label: 'Passage vers la salle suivante', skip: 'Passer la transition', cues: roomPassageDialogue },
  'passage-silent': { url: passageUrl, label: 'Passage vers la salle suivante', skip: 'Passer la transition', cues: [] },
  opening: { url: openingUrl, label: 'L’Ouverture du Palais', skip: 'Passer l’introduction', cues: palaceOpeningDialogue },
  'hall-himlit': { url: `${import.meta.env.BASE_URL}cinematics/hall-himlit-intro.mp4?v=3`,
    label: 'Him’Lit au seuil du Hall', skip: 'Passer la scène', cues: hallHimlitDialogue },
  'hall-himlit-outro': { url: `${import.meta.env.BASE_URL}cinematics/hall-himlit-outro.mp4?v=4`,
    label: 'Après le duel de Him’Lit', skip: 'Passer la scène', cues: hallHimlitOutroDialogue },
} as const;

// The reader mounts only for a newly confirmed rest. Playback progress never re-rolls it.
const restShot = computed(() => props.variant === 'rest' ? chooseHallRestScene() : null);
const clip = computed(() => {
  if (props.variant === 'treasure') return {
    url: `${import.meta.env.BASE_URL}cinematics/${hallTreasureScenes[props.treasureHero]}`,
    label: 'Ramassage du trésor',
    skip: 'Passer la scène',
    cues: [] as CinematicDialogueCue[],
  };
  if (restShot.value) return {
    url: restUrl,
    label: 'Halte au feu du Hall',
    skip: 'Passer la scène',
    cues: hallRestDialogue[restShot.value.id],
  };
  return videos[props.variant === 'rest' ? 'passage' : props.variant];
});
watch(clip, ({ cues }) => {
  if (restShot.value) {
    for (const id of restShot.value.cast) {
      const portrait = heroPortrait(id === 'mane' ? 'mane-canon' : id);
      if (portrait) new Image().src = portrait.figure;
    }
  } else preloadDialogueExpressions(cues.flatMap(cue => cue.lines.map(line => line.speakerId)));
}, { immediate: true });
const finishesBlack = computed(() => props.variant === 'rest' || props.variant === 'treasure' || props.variant === 'hall-himlit-outro');

const remember = usePalaceDialogueHistory()?.conversation(() => props.roomNumber
  ? `${clip.value.label} · Salle ${props.roomNumber}` : clip.value.label);

const emit = defineEmits<{ finish: [fromBlack: boolean] }>();
const dialog = ref<HTMLDialogElement>();
const video = ref<HTMLVideoElement>();
const skip = ref<HTMLButtonElement>();
const activeCue = ref<CinematicDialogueCue>();
const lineIndex = ref(0);
const mediaUnavailable = ref(false);
const firstFrame = ref(false);
const restTime = ref(0);
const restPhase = computed(() => {
  if (!restShot.value) return undefined;
  if (mediaUnavailable.value || !props.motion) return 'still';
  if (activeCue.value) return 'dialogue';
  return restTime.value >= HALL_REST_TIMING.dialogueAtSeconds ? 'outro' : 'intro';
});
const restFrame = computed(() => restShot.value
  ? sampleHallRestFrame(restShot.value, restTime.value, props.motion && !mediaUnavailable.value) : null);
const restTransform = computed(() => restFrame.value ? {
  transform: `translate(${restFrame.value.x}%, ${restFrame.value.y}%) scale(${restFrame.value.zoom})`,
} : undefined);
const line = computed(() => activeCue.value?.lines[lineIndex.value]);
// Only this scene cuts back to the listeners while the film clock is paused.
const reverseShot = computed(() => {
  if (props.variant !== 'hall-himlit' || !activeCue.value || mediaUnavailable.value) return;
  const first = nextCueIndex === 1;
  if (lineIndex.value < (first ? 2 : 1)) return;
  return first ? new URL('../../../assets/cinematics/reverence-0.webp', import.meta.url).href
    : new URL('../../../assets/cinematics/reverence-1.webp', import.meta.url).href;
});
const previous = computed(() => activeCue.value?.lines[lineIndex.value - 1]);
watch(activeCue, (cue) => {
  if (finished) return;
  if (cue) dialog.value?.querySelector<HTMLButtonElement>('[data-dialogue-advance]')?.focus({ preventScroll: true });
  else if (document.activeElement === document.body) skip.value?.focus({ preventScroll: true });
}, { flush: 'post' });

let nextCueIndex = 0;
let deadline: ReturnType<typeof setTimeout> | undefined;
let finished = false;
let lastPlaybackTime = 0;
let restCallback: number | undefined;
const VIDEO_STALL_MS = 5000;

function clearDeadline() {
  clearTimeout(deadline);
  deadline = undefined;
}

function watchProgress(timeout: number) {
  clearDeadline();
  deadline = setTimeout(fallbackDialogue, timeout);
}

function clearRestCamera() {
  if (restCallback !== undefined) video.value?.cancelVideoFrameCallback?.(restCallback);
  restCallback = undefined;
}

function followRestCamera() {
  const media = video.value;
  if (!restShot.value || !media?.requestVideoFrameCallback || finished || mediaUnavailable.value
    || activeCue.value || restCallback !== undefined) return;
  restCallback = media.requestVideoFrameCallback((_, frame) => {
    restCallback = undefined;
    updatePlayback(frame.mediaTime);
    followRestCamera();
  });
}

function finish(fromBlack = false) {
  if (finished) return;
  finished = true;
  clearDeadline();
  clearRestCamera();
  activeCue.value = undefined;
  video.value?.pause();
  emit('finish', fromBlack);
}

function openCue(cue: CinematicDialogueCue) {
  nextCueIndex++;
  clearDeadline();
  clearRestCamera();
  activeCue.value = cue;
  lineIndex.value = 0;
  remember?.(cue.lines[0]);
  if (!mediaUnavailable.value) video.value?.pause();
}

function fallbackDialogue() {
  if (finished || mediaUnavailable.value) return;
  mediaUnavailable.value = true;
  clearDeadline();
  clearRestCamera();
  if (!activeCue.value) {
    const next = clip.value.cues[nextCueIndex];
    if (next) openCue(next);
    else finish();
  }
  video.value?.pause();
}

async function playVideo() {
  const media = video.value;
  if (!media || finished || mediaUnavailable.value) return;
  try {
    try {
      await media.play();
    } catch (error) {
      if (finished || mediaUnavailable.value || activeCue.value) return;
      if (!(error instanceof DOMException) || error.name !== 'NotAllowedError' || media.muted) throw error;
      // Some browsers do not retain the exit click's permission across the API call.
      media.muted = true;
      await media.play();
    }
  } catch {
    // An earlier play() can reject after a cue has already paused the media intentionally.
    if (!activeCue.value) fallbackDialogue();
  }
}

function playing() {
  // A queued playing/timeupdate event must not restart the watchdog while the player reads.
  if (finished || mediaUnavailable.value || activeCue.value) return;
  firstFrame.value = true;
  watchProgress(VIDEO_STALL_MS);
  followRestCamera();
}

function playbackProgress() {
  if (restCallback === undefined) updatePlayback(video.value?.currentTime);
}

function updatePlayback(time: number | undefined) {
  if (finished || mediaUnavailable.value || activeCue.value) return;
  if (time === undefined || time <= lastPlaybackTime) return;
  lastPlaybackTime = time;
  const next = clip.value.cues[nextCueIndex];
  if (restShot.value) restTime.value = next ? Math.min(time, next.atSeconds) : time;
  if (next && time >= next.atSeconds) openCue(next);
  else watchProgress(VIDEO_STALL_MS);
}

function advanceDialogue() {
  const cue = activeCue.value;
  if (finished || !cue) return;
  if (lineIndex.value + 1 < cue.lines.length) {
    const next = cue.lines[++lineIndex.value];
    if (next) remember?.(next);
    return;
  }
  // Skip the half-second safety margin for delayed timeupdate events after a reverse shot.
  const media = video.value;
  if (reverseShot.value && media && media.currentTime < cue.atSeconds + .5)
    media.currentTime = cue.atSeconds + .5;
  activeCue.value = undefined;
  if (mediaUnavailable.value) {
    const next = clip.value.cues[nextCueIndex];
    if (next) openCue(next);
    else finish();
    return;
  }
  watchProgress(VIDEO_STALL_MS);
  void playVideo();
}

function ended() {
  // A final cue can be crossed without a last timeupdate on some media implementations.
  if (activeCue.value || clip.value.cues[nextCueIndex]) fallbackDialogue();
  else finish(finishesBlack.value && !mediaUnavailable.value);
}

onMounted(() => {
  try {
    if (typeof dialog.value?.showModal === 'function') dialog.value.showModal();
    else dialog.value?.setAttribute('open', '');
  } catch {
    dialog.value?.setAttribute('open', '');
  }
  if (!props.motion) { fallbackDialogue(); return; }
  watchProgress(props.variant === 'passage' || props.variant === 'passage-silent' ? 2200 : 6000);
  void playVideo();
});

watch(() => props.motion, enabled => { if (!enabled) fallbackDialogue(); });

onBeforeUnmount(() => {
  finished = true;
  clearDeadline();
  clearRestCamera();
  video.value?.pause();
  dialog.value?.close?.();
});
</script>

<template>
  <dialog ref="dialog" class="room-passage" :aria-label="clip.label" :data-rest-scene="restShot?.id"
    :data-rest-phase="restPhase" :class="{ 'room-passage--camp': restShot }"
    :data-treasure-scene="variant === 'treasure' || undefined"
    :data-hall-himlit-intro="variant === 'hall-himlit' || undefined"
    :data-hall-himlit-outro="variant === 'hall-himlit-outro' || undefined" @cancel.prevent="finish()">
    <div class="room-passage__media" :class="{ 'rest-stage': restShot }">
      <video v-if="motion" ref="video" :src="clip.url" :hidden="mediaUnavailable" playsinline preload="auto" aria-hidden="true"
        :muted="!!restShot || variant === 'treasure' || variant === 'hall-himlit' || variant === 'hall-himlit-outro'"
        :class="{ 'rest-video': finishesBlack, 'rest-video--ready': firstFrame }" :style="restTransform"
        @playing="playing" @timeupdate="playbackProgress" @ended="ended" @error="fallbackDialogue" />
      <img v-if="restShot && mediaUnavailable" class="rest-still" :src="restStill" alt="" />
      <div v-if="restShot && line" class="rest-shadow" aria-hidden="true" />
      <HallRestPortraits v-if="restShot && line" :cast="restShot.cast" :speaker="line.speakerId" />
      <div v-if="restFrame?.black" class="rest-curtain" :style="{ opacity: restFrame.black }" aria-hidden="true" />
    </div>
    <img v-if="reverseShot" class="room-passage__reverse" :src="reverseShot" alt="" />
    <div v-if="line" class="room-passage__dialogue">
      <PalaceDialogue :line="line" :previous="previous" :portrait-presented="!!restShot" :motion="motion ? undefined : false" @advance="advanceDialogue" />
    </div>
    <button ref="skip" class="room-passage__skip" type="button" autofocus @click="finish()">{{ clip.skip }} <kbd aria-hidden="true">Échap</kbd></button>
  </dialog>
</template>

<style scoped>
.room-passage {
  position: fixed; inset: 0; width: 100%; height: 100%; max-width: none; max-height: none;
  margin: 0; padding: 0; border: 0; overflow: hidden; background: #000;
}
.room-passage::backdrop { background: #000; }
.room-passage__media { position: absolute; inset: 0; }
.rest-stage {
  width: min(100vw, calc(100dvh * 16 / 9)); aspect-ratio: 16 / 9; height: auto; margin: auto;
  inset: auto; top: 50%; left: 50%; transform: translate(-50%, -50%); overflow: hidden;
}
.rest-stage video { transform-origin: 0 0; }
.rest-still { position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover; }
.rest-shadow, .rest-curtain { position: absolute; inset: 0; pointer-events: none; }
.rest-shadow { background: linear-gradient(0deg, #0d0815d0, #18102250 58%, #110b1833); }
.rest-curtain { background: #08050d; z-index: 2; }
.room-passage--camp .room-passage__dialogue { max-width: min(72vw, 40rem); }

.room-passage video { display: block; width: 100%; height: 100%; object-fit: contain; }
.room-passage__reverse { position: absolute; inset: 0; width: 100%; height: 100%; object-fit: contain; pointer-events: none; }
.room-passage video[hidden] { display: none; }
.room-passage .rest-video { opacity: 0; transition: opacity 380ms ease-out; }
.room-passage .rest-video--ready { opacity: 1; }
@media (prefers-reduced-motion: reduce) { .room-passage .rest-video { opacity: 1; transition: none; } }
.room-passage__dialogue {
  position: absolute; z-index: 1;
  inset-inline: max(1rem, env(safe-area-inset-left), env(safe-area-inset-right));
  bottom: max(clamp(1rem, 7vh, 4rem), env(safe-area-inset-bottom));
  max-width: min(76vw, 58rem); margin-inline: auto;
}
@media (max-width: 650px) { .room-passage__dialogue { max-width: none; } }
.room-passage__skip {
  position: absolute; z-index: 2; cursor: pointer;
  right: max(1.5rem, env(safe-area-inset-right)); top: max(1.5rem, env(safe-area-inset-top));
  padding: .65rem .9rem; border: 1px solid #977b63; border-radius: 5px;
  color: #fff0d3; background: #141927; font: 600 .85rem/1.3 system-ui;
}
.room-passage__skip:focus-visible { outline: 2px solid #ffe6b9; outline-offset: 3px; }
.room-passage__skip kbd { color: #e4c294; padding-left: .5em; }
</style>
