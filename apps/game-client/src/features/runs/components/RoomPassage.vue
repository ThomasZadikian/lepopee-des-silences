<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import passageUrl from '../../../assets/cinematics/room-passage.mp4?url';
import openingUrl from '../../../assets/cinematics/palace-opening.mp4?url';
import PalaceDialogue from '../../dialogue/PalaceDialogue.vue';
import { preloadDialogueExpressions } from '../../dialogue/dialoguePortraitPreload';
import { usePalaceDialogueHistory } from '../../dialogue/dialogueHistory';
import { hallHimlitDialogue, hallHimlitOutroDialogue, hallRestDialogue, palaceOpeningDialogue, roomPassageDialogue, type CinematicDialogueCue } from './cinematicDialogue';
import { chooseHallRestScene, HALL_REST_MEDIA_REVISION } from './hallRestScenes';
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
    url: `${import.meta.env.BASE_URL}${restShot.value.path}?v=${HALL_REST_MEDIA_REVISION}`,
    label: 'Halte au feu du Hall',
    skip: 'Passer la scène',
    cues: hallRestDialogue[restShot.value.id],
  };
  return videos[props.variant === 'rest' ? 'passage' : props.variant];
});
watch(clip, ({ cues }) => {
  preloadDialogueExpressions(cues.flatMap(cue => cue.lines.map(line => line.speakerId)));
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
const VIDEO_STALL_MS = 5000;

function clearDeadline() {
  clearTimeout(deadline);
  deadline = undefined;
}

function watchProgress(timeout: number) {
  clearDeadline();
  deadline = setTimeout(fallbackDialogue, timeout);
}

function finish(fromBlack = false) {
  if (finished) return;
  finished = true;
  clearDeadline();
  activeCue.value = undefined;
  video.value?.pause();
  emit('finish', fromBlack);
}

function openCue(cue: CinematicDialogueCue) {
  nextCueIndex++;
  clearDeadline();
  activeCue.value = cue;
  lineIndex.value = 0;
  remember?.(cue.lines[0]);
  if (!mediaUnavailable.value) video.value?.pause();
}

function fallbackDialogue() {
  if (finished || mediaUnavailable.value) return;
  mediaUnavailable.value = true;
  clearDeadline();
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
}

function playbackProgress() {
  if (finished || mediaUnavailable.value || activeCue.value) return;
  const time = video.value?.currentTime;
  if (time === undefined || time <= lastPlaybackTime) return;
  lastPlaybackTime = time;
  const next = clip.value.cues[nextCueIndex];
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
  video.value?.pause();
  dialog.value?.close?.();
});
</script>

<template>
  <dialog ref="dialog" class="room-passage" :aria-label="clip.label" :data-rest-scene="restShot?.id"
    :data-treasure-scene="variant === 'treasure' || undefined"
    :data-hall-himlit-intro="variant === 'hall-himlit' || undefined"
    :data-hall-himlit-outro="variant === 'hall-himlit-outro' || undefined" @cancel.prevent="finish()">
    <video v-if="motion" ref="video" :src="clip.url" :hidden="mediaUnavailable" playsinline preload="auto" aria-hidden="true"
      :muted="variant === 'treasure' || variant === 'hall-himlit' || variant === 'hall-himlit-outro'"
      :class="{ 'rest-video': finishesBlack, 'rest-video--ready': firstFrame }"
      @playing="playing" @timeupdate="playbackProgress" @ended="ended" @error="fallbackDialogue" />
    <img v-if="reverseShot" class="room-passage__reverse" :src="reverseShot" alt="" />
    <div v-if="line" class="room-passage__dialogue">
      <PalaceDialogue :line="line" :previous="previous" :motion="motion ? undefined : false" @advance="advanceDialogue" />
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
