<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { revealDialogueText, useDialogueMotion } from './dialogueReveal';
import DialogueHistoryButton from './DialogueHistoryButton.vue';
import { usePalaceDialogueHistory } from './dialogueHistory';
import { palaceDialoguePortraits, palaceExpressionSources, palaceSpeakerName, type PalaceDialogueLine } from './palaceDialogue';
import { preloadDialogueExpressions } from './dialoguePortraitPreload';

const props = withDefaults(defineProps<{
  line: PalaceDialogueLine;
  previous?: PalaceDialogueLine | null;
  compact?: boolean;
  hideHistory?: boolean;
  /** False when the host already manages the reveal and its choices. */
  reveal?: boolean;
  motion?: boolean;
  advanceable?: boolean;
  advanceLabel?: string;
  /** Keep the explicit advance label while the text is being revealed. */
  keepAdvanceLabel?: boolean;
  disabled?: boolean;
  /** Complete text for a host that manages its own reveal. */
  spokenText?: string;
  /** A host such as the Comptoir can already present this speaker in its own left pane. */
  portraitPresented?: boolean;
}>(), { advanceable: true, advanceLabel: 'Continuer', disabled: false, reveal: true, motion: undefined });

const history = usePalaceDialogueHistory();
const emit = defineEmits<{ advance: [] }>();
const failedSources = ref<string[]>([]);
const portrait = computed(() => props.portraitPresented ? undefined
  : palaceDialoguePortraits(props.line).find(source => !failedSources.value.includes(source)));
const paintedPortrait = computed(() => portrait.value !== undefined
  && palaceExpressionSources(props.line.speakerId).includes(portrait.value));
watch(() => props.portraitPresented ? undefined : props.line.speakerId, speakerId => {
  if (speakerId) preloadDialogueExpressions([speakerId]);
}, { immediate: true });
const previousLine = computed(() => props.previous?.text.trim() ? props.previous : null);

const motionAllowed = useDialogueMotion(() => props.motion);
const reveal = computed(() => props.reveal && motionAllowed.value);
const spoken = computed(() => props.spokenText ?? (reveal.value ? props.line.text : undefined));
const typing = ref(false);
const text = ref('');
let cancel: (() => void) | undefined;

function finishReveal() {
  cancel?.();
  cancel = undefined;
  text.value = props.line.text;
  typing.value = false;
}

watch([() => props.line, reveal], ([line, enabled], previous, onCleanup) => {
  if (!enabled || previous?.[0] === line || !line.text.trim()) {
    finishReveal();
    return;
  }
  text.value = '';
  typing.value = true;
  cancel = revealDialogueText(line.text, !!props.compact, (shown, done) => {
    text.value = shown;
    if (done) finishReveal();
  });
  onCleanup(() => cancel?.());
}, { immediate: true });

function advance() {
  if (props.disabled) return;
  if (typing.value) finishReveal();
  else emit('advance');
}

function markPortraitFailed(event: Event) {
  const source = (event.currentTarget as HTMLImageElement | null)?.getAttribute('src');
  if (source && !failedSources.value.includes(source)) failedSources.value.push(source);
}
</script>

<template>
  <div class="palace-echo" :class="{ 'palace-echo--compact': compact, 'palace-echo--portrait': portrait, 'palace-echo--expression': paintedPortrait }">
    <div v-if="previousLine" class="palace-echo__previous" data-dialogue-previous>
      <span>{{ palaceSpeakerName(previousLine, history?.porteurName?.value) }}</span>
      <p>{{ previousLine.text }}</p>
    </div>

    <img v-if="portrait" :key="portrait" class="palace-echo__portrait"
      :class="{ 'palace-echo__portrait--expression': paintedPortrait }" :src="portrait"
      decoding="async" draggable="false" alt="" @error="markPortraitFailed" />

    <section class="palace-echo__active" data-dialogue-active>
      <div aria-live="polite" aria-atomic="true">
        <p class="palace-echo__speaker">
          {{ palaceSpeakerName(line, history?.porteurName?.value) }}
          <span v-if="line.kind === 'thought'" class="palace-echo__kind">Pensée intérieure</span>
        </p>
        <p v-if="spoken !== undefined" class="palace-echo__spoken" data-dialogue-spoken>{{ spoken }}</p>
        <p class="palace-echo__text" :class="{ 'palace-echo__text--thought': line.kind === 'thought' }"
          :aria-hidden="spoken !== undefined ? 'true' : undefined"><span data-dialogue-text>{{ text }}</span><span
            v-if="spoken && spoken.length > text.length" class="palace-echo__unrevealed">{{ spoken.slice(text.length) }}</span></p>
      </div>
      <div class="palace-echo__actions">
        <DialogueHistoryButton v-if="!hideHistory" />
        <button v-if="advanceable" type="button" class="palace-echo__advance" data-dialogue-advance
          :disabled="disabled" @click.stop="advance">{{ typing && !keepAdvanceLabel ? 'Afficher la réplique' : advanceLabel }}</button>
      </div>
    </section>
  </div>
</template>

<style scoped>
.palace-echo {
  --echo-rail: clamp(5.5rem, 13vw, 9.2rem);
  --echo-portrait-height: clamp(8.5rem, 30vh, 15.6rem);
  --echo-margin: 0.6rem;
  display: grid;
  position: relative;
  isolation: isolate;
  align-items: end;
  min-width: 0;
  color: #fff5da;
  font: 400 1rem/1.45 var(--font, system-ui, sans-serif);
}
.palace-echo--portrait { padding-inline-start: var(--echo-rail); }
.palace-echo__portrait {
  position: absolute;
  inset-inline-start: 0;
  bottom: -0.15rem;
  width: calc(var(--echo-rail) + var(--echo-margin));
  height: var(--echo-portrait-height);
  object-fit: contain;
  object-position: center bottom;
  filter: drop-shadow(0 .75rem 1rem #101016c2) drop-shadow(0 0 .4rem #edb88540);
  pointer-events: none;
  z-index: 1;
}
.palace-echo--expression {
  --echo-rail: clamp(7rem, 18vw, 13rem);
  --echo-portrait-height: calc(var(--echo-rail) + var(--echo-margin));
}
.palace-echo__portrait--expression { aspect-ratio: 1; }
.palace-echo__active, .palace-echo__previous {
  min-width: 0;
  border: 1px solid #f4d8ac42;
  background: linear-gradient(130deg, #5d535e31, transparent 70%), #393642dd;
  box-shadow: 0 .55rem 1.8rem #1410187d, inset 0 1px #fff3d214;
  backdrop-filter: blur(12px);
  text-align: start;
}
.palace-echo__active { border-radius: 17px; padding: 0.85rem 1.18rem 0.8rem; }
.palace-echo--portrait .palace-echo__active { padding-inline-start: 1.3rem; }
.palace-echo__previous {
  justify-self: start;
  display: flex;
  align-items: baseline;
  gap: 0.52rem;
  max-width: 94%;
  margin: 0 0 0.35rem 0.6rem;
  padding: 0.37rem 0.7rem;
  border-radius: 10px;
  color: #f0dfc9;
  background: #393642d0;
  font-size: .82em;
}
.palace-echo__previous span {
  flex-shrink: 0;
  max-width: 43%;
  line-height: 1.2;
  overflow-wrap: anywhere;
  color: #f1cebd;
  font-weight: 650;
}
.palace-echo__previous p, .palace-echo__speaker, .palace-echo__text { margin: 0; overflow-wrap: anywhere; }
.palace-echo__previous p {
  display: -webkit-box;
  -webkit-box-orient: vertical;
  -webkit-line-clamp: 2;
  overflow: hidden;
}
.palace-echo__speaker {
  display: flex;
  align-items: baseline;
  flex-wrap: wrap;
  gap: .55rem;
  color: #fce0ac;
  font: 650 1.15em/1.25 var(--font-display, Georgia, serif);
}
.palace-echo__kind {
  color: #f2e3cd;
  border-inline-start: 1px solid #ceac8277;
  padding-inline-start: .55rem;
  font: 650 .62rem/1.25 var(--font, system-ui, sans-serif);
  text-transform: uppercase;
  letter-spacing: .08em;
}
.palace-echo__text {
  margin-block-start: .35rem;
  white-space: pre-wrap;
  font: 400 clamp(1.02rem, 1.6vw, 1.38rem)/1.35 var(--font-display, Georgia, serif);
}
.palace-echo__text--thought { font-style: italic; }
.palace-echo__unrevealed { visibility: hidden; }
.palace-echo__spoken {
  position: absolute; width: 1px; height: 1px; padding: 0; margin: -1px;
  overflow: hidden; clip-path: inset(50%); white-space: nowrap; border: 0;
}
.palace-echo__actions { display: flex; flex-wrap: wrap; align-items: center; gap: .45rem; margin-block-start: .55rem; }
.palace-echo__actions:empty { display: none; }
.palace-echo__advance {
  display: block;
  width: max-content;
  max-width: 100%;
  margin: 0 0 0 auto;
  padding: .35rem .7rem;
  border: 1px solid #ecd09f61;
  border-radius: 8px;
  background: #18162250;
  color: #fff1d7;
  cursor: pointer;
  font: 650 .79rem/1.25 var(--font, system-ui, sans-serif);
}
.palace-echo__advance:focus-visible { outline: 2px solid #f4d8ac; outline-offset: 3px; }
.palace-echo__advance:disabled { opacity: .63; cursor: default; }
.palace-echo--compact {
  --echo-rail: clamp(3.2rem, 6vw, 5.1rem);
  --echo-portrait-height: clamp(5.3rem, 15vh, 8rem);
  font-size: .85rem;
}
.palace-echo--compact.palace-echo--expression {
  --echo-rail: clamp(4.5rem, 10vw, 7rem);
  --echo-portrait-height: calc(var(--echo-rail) + var(--echo-margin));
}
.palace-echo--compact .palace-echo__active { padding: .48rem .7rem .54rem; border-radius: 13px; }
.palace-echo--compact .palace-echo__previous { padding: .28rem .52rem; margin-inline-start: .34rem; }
.palace-echo--compact .palace-echo__text { font: 500 .9rem/1.35 var(--font, system-ui, sans-serif); }
@media (max-width: 500px) {
  .palace-echo { --echo-rail: 4.5rem; --echo-portrait-height: 7.5rem; }
  .palace-echo--compact { --echo-rail: 3rem; --echo-portrait-height: 5.1rem; }
  .palace-echo--expression { --echo-rail: 5rem; --echo-portrait-height: calc(var(--echo-rail) + var(--echo-margin)); }
  .palace-echo--compact.palace-echo--expression { --echo-rail: 3.5rem; }
  .palace-echo__active, .palace-echo--portrait .palace-echo__active { padding: .68rem .72rem; }
  .palace-echo__previous { margin-inline-start: 0; max-width: 100%; }
}
</style>
