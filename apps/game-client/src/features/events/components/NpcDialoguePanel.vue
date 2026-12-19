<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import PalaceDialogue from '../../dialogue/PalaceDialogue.vue';
import { revealDialogueText, useDialogueMotion } from '../../dialogue/dialogueReveal';
import { preloadDialogueExpressions } from '../../dialogue/dialoguePortraitPreload';
import { usePalaceDialogueHistory } from '../../dialogue/dialogueHistory';
import type { PalaceDialogueLine } from '../../dialogue/palaceDialogue';
import type { NpcDialogueViewDto, NarrativeFragmentDto } from '../../runs/types/runTypes';

const props = withDefaults(defineProps<{
  dialogue: NpcDialogueViewDto | null;
  echoes: NarrativeFragmentDto[];
  ended: boolean;
  isLoading: boolean;
  motion?: boolean;
}>(), { motion: undefined });

const emit = defineEmits<{
  selectChoice: [choiceId: string];
  continue: [];
}>();

const lines = computed(() => (props.dialogue?.lines ?? []).filter((line) => line.trim()));
const choices = computed(() => props.dialogue?.choices ?? []);

// Keep only the current reply and its immediate predecessor. Snapshot speaker
// identity when a reply starts so the next dialogue node cannot rename it.
const activeLine = ref<PalaceDialogueLine>();
const previousLine = ref<PalaceDialogueLine>();
const history = usePalaceDialogueHistory();
let remember: ReturnType<NonNullable<typeof history>['conversation']> | undefined;
let lastNpcKey: string | undefined;

function showLine(line: PalaceDialogueLine) {
  previousLine.value = activeLine.value;
  activeLine.value = line;
}

const typingText = ref('');
const lineIndex = ref(0);
const typing = ref(false);
const showChoices = ref(false);
const motionAllowed = useDialogueMotion(() => props.motion);
let cancelReveal: (() => void) | undefined;

const visibleLine = computed(() => activeLine.value && (typing.value
  ? { ...activeLine.value, text: typingText.value }
  : activeLine.value));

function clearTimer() { cancelReveal?.(); cancelReveal = undefined; }

function finishLine() {
  clearTimer();
  if (typing.value && activeLine.value) remember?.(activeLine.value);
  typing.value = false;
  typingText.value = '';
  if (lineIndex.value >= lines.value.length - 1 && !props.ended) {
    showChoices.value = true;
  }
}

function typeLine(text: string) {
  const dialogue = props.dialogue;
  if (!dialogue) return;
  clearTimer();
  showLine({
    speakerId: dialogue.speakerDefinitionKey || dialogue.npcKey,
    speakerName: dialogue.speaker,
    text,
  });
  typing.value = true;
  typingText.value = '';
  if (!motionAllowed.value) {
    finishLine();
    return;
  }
  cancelReveal = revealDialogueText(text, false, (shown, done) => {
    typingText.value = shown;
    if (done) finishLine();
  });
}

function advance() {
  if (props.isLoading) return;
  if (typing.value) {
    finishLine();
  } else if (lineIndex.value < lines.value.length - 1) {
    typeLine(lines.value[++lineIndex.value]);
  }
}

function pick(choiceId: string) {
  if (props.isLoading || !showChoices.value) return;
  const choice = choices.value.find((candidate) => candidate.choiceId === choiceId);
  if (!choice) return;
  const reply: PalaceDialogueLine = { speakerId: 'player', speakerName: 'Toi', text: choice.label };
  showLine(reply);
  remember?.(reply);
  showChoices.value = false;
  emit('selectChoice', choiceId);
}

const canAdvance = computed(() => !props.ended && (typing.value || lineIndex.value < lines.value.length - 1));

watch(() => props.dialogue, (dialogue) => {
  if (dialogue) preloadDialogueExpressions(['player', dialogue.speakerDefinitionKey || dialogue.npcKey]);
  clearTimer();
  typing.value = false;
  lineIndex.value = 0;
  showChoices.value = false;
  if (!dialogue || dialogue.npcKey !== lastNpcKey) {
    // When the server closes the encounter, keep the last exchange visible
    // alongside its consequences until the player leaves.
    if (dialogue || !props.ended) {
      activeLine.value = undefined;
      previousLine.value = undefined;
    }
  }
  if (dialogue && dialogue.npcKey !== lastNpcKey) {
    remember = history?.conversation(() => `Rencontre · ${dialogue.speaker}`);
  }
  lastNpcKey = dialogue?.npcKey;
  if (lines.value.length) typeLine(lines.value[0]);
  else if (dialogue && !props.ended) showChoices.value = true;
}, { immediate: true });
watch(motionAllowed, allowed => { if (!allowed && typing.value) finishLine(); });
watch(() => props.ended, (ended) => { if (ended) showChoices.value = false; });

function onKey(e: KeyboardEvent) {
  if (!canAdvance.value || e.defaultPrevented || e.code !== 'Space') return;
  if (e.target instanceof Element && e.target.closest('button, input, select, textarea, a, [contenteditable]')) return;
  e.preventDefault();
  advance();
}
onMounted(() => window.addEventListener('keydown', onKey));
onBeforeUnmount(() => { clearTimer(); window.removeEventListener('keydown', onKey); });
</script>

<template>
  <div class="npc-root">
    <div class="npc-wrap carnet-paper">
      <div v-if="visibleLine" class="npc-history" :class="{ 'npc-history--typing': typing }"
           @click="canAdvance && advance()" @keydown.enter.self.prevent.stop="canAdvance && advance()"
           @keydown.space.self.prevent.stop="canAdvance && advance()">
        <PalaceDialogue
          :line="visibleLine" :reveal="false"
          :previous="previousLine"
          :advanceable="canAdvance"
          :spoken-text="activeLine?.text"
          :advance-label="typing ? 'Afficher la réplique' : 'Continuer'"
          :disabled="isLoading"
          @advance="advance"
        />
      </div>
      <p v-else-if="!dialogue && !ended" class="npc-empty">Une présence</p>

      <div v-if="echoes.length" class="npc-echoes">
        <p
          v-for="(echo, i) in echoes"
          :key="i"
          class="npc-echo"
          :style="{ animationDelay: (i * 90) + 'ms' }"
        >{{ echo.text }}</p>
      </div>

      <!-- Choices -->
      <div v-if="showChoices && !ended" class="npc-choices">
        <button
          v-for="(choice, idx) in choices"
          :key="choice.choiceId"
          class="npc-choice"
          :style="{ animationDelay: (idx * 80) + 'ms' }"
          :disabled="isLoading"
          @click="pick(choice.choiceId)"
        >
          <span class="npc-choice__l">{{ choice.label }}</span>
          <span class="npc-choice__a">→</span>
        </button>
        <template v-if="!choices.length">
          <p class="npc-empty">Le silence s'installe…</p>
          <!-- Defensive fallback: if the backend ever returns an empty choice
               list while the encounter isn't formally "ended" (e.g. every
               choice was filtered out by an unmet requirement), still offer
               a way out instead of a silent dead end. -->
          <button class="npc-exit" :disabled="isLoading" @click="emit('continue')">
            <span class="npc-exit__l">Se retirer du seuil</span>
            <span class="npc-exit__a">→</span>
          </button>
        </template>
      </div>

      <!-- Ended -->
      <div v-else-if="ended" class="npc-end">
        <button class="npc-exit" :disabled="isLoading" @click="emit('continue')">
          <span class="npc-exit__l">Se retirer du seuil</span>
          <span class="npc-exit__a">→</span>
        </button>
      </div>
    </div>

  </div>
</template>

<style scoped>
.npc-root {
  position: relative; width: 100%; height: 100%; overflow-y: auto;
  display: flex; flex-direction: column;
  color: var(--ink); font-family: var(--font); -webkit-font-smoothing: antialiased;
}
.npc-wrap {
  width: min(940px, 100%);
  box-sizing: border-box;
  margin: auto auto 0;
  padding: clamp(8px, 3vh, 32px) 0;
  display: flex; flex-direction: column; align-items: stretch; gap: 12px;
}
.npc-history--typing { cursor: pointer; }
.npc-echoes, .npc-choices, .npc-end { width: min(560px, 100%); align-self: flex-end; }
.npc-echo { margin: 0 0 6px; padding-left: 12px; border-left: 2px solid var(--mint-dim); color: var(--ink-3); font-size: 13px; line-height: 1.55; opacity: 0; animation: npcRise .5s ease forwards; }

/* Choices */
.npc-choices { display: flex; flex-direction: column; gap: 8px; }
.npc-choice {
  display: flex; align-items: center; gap: 12px; width: 100%; padding: 12px 16px; cursor: pointer; text-align: left;
  color: var(--ink-2); border: 1px solid var(--line); background: rgba(12, 13, 18, 0.55);
  opacity: 0; transform: translateY(10px); animation: npcRise .45s ease forwards;
  transition: border-color .2s ease, color .2s ease;
}
.npc-choice:hover:not(:disabled) { color: var(--ink); border-color: var(--mint-dim); }
.npc-choice:disabled { opacity: .5; cursor: default; }
.npc-choice__l { flex: 1; font-family: var(--font-display); font-style: italic; font-size: 15px; }
.npc-choice__a { color: var(--ink-4); transition: transform .16s ease; }
.npc-choice:hover:not(:disabled) .npc-choice__a { transform: translateX(5px); color: var(--mint-dim); }
@keyframes npcRise { to { opacity: 1; transform: none; } }
.npc-empty { color: var(--ink-4); font-style: italic; text-align: center; }

.npc-end { display: flex; justify-content: flex-end; }
.npc-exit {
  display: flex; align-items: center; justify-content: center; gap: 12px;
  padding: 12px 22px; cursor: pointer; text-align: center;
  color: var(--ink-2); border: 1px solid var(--line); background: rgba(12, 13, 18, 0.55);
  opacity: 0; transform: translateY(10px); animation: npcRise .45s ease forwards;
  transition: border-color .2s ease, color .2s ease;
}
.npc-exit:hover:not(:disabled) { color: var(--ink); border-color: var(--mint-dim); }
.npc-exit:disabled { opacity: .5; cursor: default; }
.npc-exit__l { font-family: var(--font-display); font-size: 15px; font-style: italic; }
.npc-exit__a { color: var(--ink-4); transition: transform .16s ease; }
.npc-exit:hover:not(:disabled) .npc-exit__a { transform: translateX(5px); color: var(--mint-dim); }

@media (prefers-reduced-motion: reduce) {
  .npc-echo, .npc-choice, .npc-exit { animation: none; opacity: 1; transform: none; }
}
</style>
