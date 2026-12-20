<script setup lang="ts">
import { nextTick, ref, watch } from 'vue';
import DialogueHistoryPortrait from './DialogueHistoryPortrait.vue';
import { usePalaceDialogueHistory } from './dialogueHistory';
import { palaceSpeakerName } from './palaceDialogue';

const history = usePalaceDialogueHistory();
const runId = history?.runId;
const conversations = history?.conversations;
const expanded = ref(false);
const dialog = ref<HTMLDialogElement>();
const trigger = ref<HTMLButtonElement>();
const scroll = ref<HTMLElement>();

async function open() {
  expanded.value = true;
  await nextTick();
  const panel = dialog.value;
  if (!panel) return;
  if (panel.showModal) panel.showModal();
  else panel.setAttribute('open', '');
  if (scroll.value) scroll.value.scrollTop = scroll.value.scrollHeight;
}

function close() {
  dialog.value?.close?.();
  expanded.value = false;
  trigger.value?.focus({ preventScroll: true });
}

if (runId) watch(runId, () => { if (expanded.value) close(); });
</script>

<template>
  <div v-if="runId" class="dialogue-history">
    <button ref="trigger" class="dialogue-history__button" type="button" aria-haspopup="dialog"
      :aria-expanded="expanded" data-dialogue-history-open @click.stop="open">
      <span aria-hidden="true">◇</span> Historique
    </button>
    <dialog v-if="expanded" ref="dialog" class="dialogue-history__panel"
      aria-label="Historique des dialogues" @keydown.stop @cancel.prevent.stop="close"
      @click.stop.self="close">
      <div class="dialogue-history__sheet">
        <header class="dialogue-history__heading">
          <div>
            <small>L’Écho · Carnet de la traversée</small>
            <h2>Historique des dialogues</h2>
          </div>
          <button type="button" class="dialogue-history__button" data-dialogue-history-close autofocus @click="close">Fermer</button>
        </header>
        <div ref="scroll" class="dialogue-history__scroll" tabindex="0" aria-label="Répliques par scène">
          <p v-if="!conversations?.length" class="dialogue-history__empty">Aucune réplique entendue dans cette traversée.</p>
          <section v-for="(scene, index) in conversations" :key="index" class="dialogue-history__scene">
            <h3>{{ scene.title }}</h3>
            <ol>
              <li v-for="(line, number) in scene.lines" :key="number" :class="{ 'is-thought': line.kind === 'thought' }">
                <DialogueHistoryPortrait :line="line" />
                <div>
                  <strong>{{ palaceSpeakerName(line, history?.porteurName?.value) }}</strong>
                  <small v-if="line.kind === 'thought'">Pensée intérieure</small>
                  <p>{{ line.text }}</p>
                </div>
              </li>
            </ol>
          </section>
        </div>
      </div>
    </dialog>
  </div>
</template>

<style scoped>
.dialogue-history { color: #fff1d7; text-align: start; font-family: var(--font, system-ui, sans-serif); }
.dialogue-history__button {
  padding: .35rem .7rem; border: 1px solid #ecd09f61; border-radius: .55rem;
  background: #27232d; color: #fff1d7; cursor: pointer; font: 650 .79rem/1.3 var(--font, system-ui, sans-serif);
}
.dialogue-history__button span { margin-right: .18rem; color: #e8bb82; }
.dialogue-history__button:hover { background: #49404b; }
.dialogue-history__button:focus-visible, .dialogue-history__scroll:focus-visible { outline: 2px solid #f4d8ac; outline-offset: 3px; }
.dialogue-history__panel {
  width: min(94vw, 46rem); max-width: none; max-height: 85dvh;
  padding: 0; border: 1px solid #dcb48674; border-radius: 1.25rem;
  color: #fff1d7; background: linear-gradient(145deg, #564c57, #302d39 44%, #272531);
  box-shadow: 0 1.6rem 5rem #100d18cc; overflow: hidden; box-sizing: border-box;
}
.dialogue-history__panel::backdrop { background: #18141c99; }
.dialogue-history__sheet { display: flex; flex-direction: column; max-height: 83dvh; }
.dialogue-history__heading {
  display: flex; align-items: center; justify-content: space-between; gap: .75rem; flex-shrink: 0;
  padding: clamp(.85rem, 3vw, 1.45rem); border-bottom: 1px solid #dcb48645;
}
.dialogue-history__heading h2 { margin: .25rem 0 0; font: 600 clamp(1.25rem, 3vw, 1.83rem)/1.14 var(--font-display, Georgia, serif); }
.dialogue-history__heading small, .dialogue-history__scene h3 {
  color: #f0c995; font: 650 .7rem/1.4 var(--font, system-ui, sans-serif); letter-spacing: .12em; text-transform: uppercase;
}
.dialogue-history__scroll { padding: .95rem clamp(.8rem, 3vw, 1.45rem) 1.45rem; overflow: auto; overscroll-behavior: contain; }
.dialogue-history__scene + .dialogue-history__scene { margin-top: 1.2rem; }
.dialogue-history__scene h3 { margin: 0 0 .45rem; }
.dialogue-history__scene ol { list-style: none; display: grid; gap: .5rem; padding: 0; margin: 0; }
.dialogue-history__scene li {
  display: flex; gap: .8rem; align-items: center; padding: .5rem .75rem;
  background: #6a5e6833; border: 1px solid #f4d8ac2e; border-radius: .85rem;
}
.dialogue-history__scene li div { min-width: 0; overflow-wrap: anywhere; }
.dialogue-history__scene li strong { color: #f9dbac; font-family: var(--font-display, Georgia, serif); }
.dialogue-history__scene li small { display: inline-block; margin-left: .5rem; color: #ead9c5; }
.dialogue-history__scene p { white-space: pre-wrap; margin: .2rem 0 0; font: 400 1.05rem/1.45 var(--font-display, Georgia, serif); }
.dialogue-history__scene .is-thought p { font-style: italic; }
.dialogue-history__empty { margin: 0; color: #ead9c5; }
</style>
