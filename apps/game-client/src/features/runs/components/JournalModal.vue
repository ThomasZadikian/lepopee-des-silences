<script setup lang="ts">
import { GAME_TITLE } from '../../../shared/config/branding';
import { computed, onMounted, ref, watch } from 'vue';
import { useRunStore } from '../stores/runStore';
import type { RunJournalEntryDto } from '../types/runTypes';

const props = defineProps<{ embedded?: boolean }>();
const emit = defineEmits<{ close: [] }>();

const runStore = useRunStore();
const journalDialog = ref<HTMLDialogElement | null>(null);
const shelf = ref<'echoes' | 'objects' | 'notes'>('echoes');
const pinnedEntries = ref<string[]>([]);

const pinStorageKey = computed(() => {
  const runId = runStore.currentRun?.id;
  return runId ? `palace:journal-pins:${runId}` : null;
});

function readPins(key: string) {
  try {
    const saved: unknown = JSON.parse(sessionStorage.getItem(key) ?? '[]');
    return Array.isArray(saved) ? saved.filter((value): value is string => typeof value === 'string') : [];
  } catch {
    return [];
  }
}

watch(pinStorageKey, (key) => { pinnedEntries.value = key ? readPins(key) : []; }, { immediate: true });

function entryKey(entry: RunJournalEntryDto, index: number) {
  return `${entry.roomIndex}:${index}:${entry.text}`;
}

function togglePin(key: string) {
  const entries = pinnedEntries.value;
  pinnedEntries.value = entries.includes(key) ? entries.filter((entry) => entry !== key) : [...entries, key];
  if (!pinStorageKey.value) return;
  try {
    sessionStorage.setItem(pinStorageKey.value, JSON.stringify(pinnedEntries.value));
  } catch {
    // The current modal still retains its pins with storage disabled.
    return;
  }
}

onMounted(() => {
  const dialog = journalDialog.value;
  if (!dialog || props.embedded) return;
  if (dialog.showModal) dialog.showModal();
  else dialog.setAttribute('open', '');
});

function handleEscape(event: KeyboardEvent) {
  if (props.embedded) return;
  event.preventDefault();
  event.stopPropagation();
  emit('close');
}

type JournalPage = {
  roomIndex: number;
  roomNumber: number;
  roomDisplayName: string | null;
  entries: RunJournalEntryDto[];
};

const pages = computed<JournalPage[]>(() => {
  const entries = runStore.currentRun?.journalEntries ?? [];
  const byRoom = new Map<number, JournalPage>();

  for (const entry of entries) {
    let page = byRoom.get(entry.roomIndex);
    if (!page) {
      page = {
        roomIndex: entry.roomIndex,
        roomNumber: entry.roomNumber,
        roomDisplayName: entry.roomDisplayName,
        entries: [],
      };
      byRoom.set(entry.roomIndex, page);
    }
    page.entries.push(entry);
  }

  return [...byRoom.values()].sort((a, b) => a.roomIndex - b.roomIndex);
});

const pageIndex = ref(0);

// Jump to the latest page whenever the journal gains a new room — the player
// almost always wants to see what was just written, not page 1.
watch(
  pages,
  (newPages) => {
    pageIndex.value = newPages.length > 0 ? newPages.length - 1 : 0;
  },
  { immediate: true },
);

const currentPage = computed<JournalPage | null>(() => pages.value[pageIndex.value] ?? null);
const hasPages = computed(() => pages.value.length > 0);

const notes = computed(() => pages.value.flatMap((page) => page.entries.flatMap((entry, index) => {
  const key = entryKey(entry, index);
  return pinnedEntries.value.includes(key) ? [{ entry, key }] : [];
})));

function visitPage(index: number) {
  pageIndex.value = index;
  shelf.value = 'echoes';
}

function goToPreviousPage() {
  if (pageIndex.value > 0) pageIndex.value -= 1;
}

function goToNextPage() {
  if (pageIndex.value < pages.value.length - 1) pageIndex.value += 1;
}
</script>

<template>
  <component
    :is="embedded ? 'div' : 'dialog'"
    ref="journalDialog"
    :class="embedded ? 'jm-embedded' : 'jm-backdrop'"
    aria-labelledby="palace-journal-title"
    @click.self="!embedded && $emit('close')"
    @keydown.esc="handleEscape"
    @cancel.prevent="$emit('close')"
  >
    <div class="jm-panel carnet-paper">
      <button v-if="!embedded" type="button" class="jm-close" @click="$emit('close')" aria-label="Fermer">✕</button>

      <section class="jm-atlas">
        <span class="jm-eyebrow">{{ GAME_TITLE }}</span>
        <h2 id="palace-journal-title" class="jm-title">Carnet du Pèlerin</h2>
        <p class="jm-atlas__note">Itinéraire · salles consignées</p>
        <nav v-if="hasPages" aria-label="Salles consignées" class="jm-route">
          <button
            v-for="(page, i) in pages"
            :key="page.roomIndex"
            type="button"
            :aria-current="i === pageIndex ? 'true' : undefined"
            @click="visitPage(i)"
          ><span aria-hidden="true">◇</span> {{ page.roomDisplayName || `Salle ${page.roomNumber}` }}</button>
        </nav>
      </section>
      <section class="jm-scroll">
        <div class="jm-shelves" aria-label="Rubriques du carnet">
          <button type="button" :aria-pressed="shelf === 'echoes'" @click="shelf = 'echoes'">Échos</button>
          <button type="button" :aria-pressed="shelf === 'objects'" @click="shelf = 'objects'">Objets</button>
          <button type="button" :aria-pressed="shelf === 'notes'" @click="shelf = 'notes'">Notes</button>
        </div>
        <div v-if="shelf === 'objects'" class="jm-list">
          <h3>Objets de la besace</h3>
          <ul v-if="runStore.currentRun?.inventoryItems?.length">
            <li v-for="item in runStore.currentRun.inventoryItems" :key="item.id">
              {{ item.displayName }} <span v-if="item.quantity > 1">×{{ item.quantity }}</span>
            </li>
          </ul>
          <p v-else>Aucun objet dans la besace.</p>
        </div>
        <div v-else-if="shelf === 'notes'" class="jm-list">
          <h3>Notes de passage</h3>
          <ul v-if="notes.length">
            <li v-for="{ entry, key } in notes" :key="key">
              {{ entry.text }}
              <button type="button" @click="togglePin(key)">Retirer la note</button>
            </li>
          </ul>
          <p v-else>Aucune note épinglée. Les Échos permettent d’en garder une ici.</p>
        </div>
        <div v-else-if="!hasPages" class="jm-empty-quote">
          <div class="jm-empty-quote__speaker">○ Carnet</div>
          <div class="jm-empty-quote__text">
            Les pages sont encore vierges. <em>Elles ne le resteront pas longtemps.</em>
            Chaque salle que tu traverseras désormais y laissera sa trace.
          </div>
        </div>

        <template v-else-if="currentPage">
          <div class="jm-section-header">
            <span class="jm-section-header__line jm-section-header__line--left" />
            <span class="jm-section-header__diamond" />
            <span class="jm-section-header__label">
              Salle {{ currentPage.roomNumber }}<template v-if="currentPage.roomDisplayName"> — {{ currentPage.roomDisplayName }}</template>
            </span>
            <span class="jm-section-header__diamond" />
            <span class="jm-section-header__line jm-section-header__line--right" />
          </div>

          <div class="jm-timeline">
            <div class="jm-timeline__line" />
            <div v-for="(entry, i) in currentPage.entries" :key="i" class="jm-point">
              <span class="jm-point__marker" />
              <div>
                <p class="jm-point__text">{{ entry.text }}</p>
                <button
                  type="button"
                  class="jm-pin"
                  :aria-pressed="pinnedEntries.includes(entryKey(entry, i))"
                  @click="togglePin(entryKey(entry, i))"
                >{{ pinnedEntries.includes(entryKey(entry, i)) ? 'Écho épinglé' : 'Épingler l’Écho' }}</button>
              </div>
            </div>
          </div>
        </template>

        <div v-if="shelf === 'echoes' && pages.length > 1" class="jm-pager">
          <button :disabled="pageIndex === 0" @click="goToPreviousPage">
            ‹ Salle précédente
          </button>
          <span class="jm-pager__status">Page {{ pageIndex + 1 }} / {{ pages.length }}</span>
          <button :disabled="pageIndex === pages.length - 1" @click="goToNextPage">
            Salle suivante ›
          </button>
        </div>

      </section>
    </div>
  </component>
</template>

<style scoped>
.jm-backdrop {
  position: fixed;
  inset: 0;
  z-index: var(--z-modal);
  width: 100%;
  height: 100%;
  max-width: none;
  max-height: none;
  margin: 0;
  border: 0;
  background: transparent;
  color: inherit;
  padding: var(--space-4);
}
.jm-backdrop[open] { display: grid; place-items: center; }
.jm-backdrop::backdrop { background: #10191ddd; }
.jm-panel {
  --ink: #273630;
  --ink-2: #3a4b41;
  --ink-4: #496258;
  --mint-dim: #365447;
  --panel-2: #e0d9c4;
  --line: #9a9e85;
  --line-soft: #a7ac936d;
  position: relative;
  width: min(940px, 92vw);
  min-height: min(430px, 85vh);
  max-height: 86vh;
  display: grid;
  grid-template-columns: minmax(0, 0.9fr) minmax(0, 1.1fr);
  overflow: hidden;
  border: 1px solid #eee3c5;
  border-radius: 8px;
  background: #efe7d1;
  color: var(--ink);
  box-shadow: 0 22px 65px #0008;
}
.jm-atlas { padding: 2rem; background: #ded8c0; overflow-y: auto; border-right: 1px solid var(--line); }
.jm-atlas__note { color: var(--ink-4); font-size: 0.82rem; }
.jm-route { display: grid; gap: 0.45rem; border-inline-start: 1px dashed var(--line); padding-inline-start: 0.7rem; }
.jm-route button, .jm-shelves button, .jm-list button, .jm-pager button, .jm-pin {
  width: fit-content;
  border: 1px solid var(--line);
  padding: 0.3rem 0.65rem;
  color: var(--ink);
  background: transparent;
  border-radius: 4px;
  font: inherit;
  font-size: 0.82rem;
  text-align: start;
  cursor: pointer;
}
.jm-route button[aria-current="true"], .jm-shelves button[aria-pressed="true"], .jm-pin[aria-pressed="true"] { background: #30493f; color: #fff3da; }
.jm-shelves { display: flex; flex-wrap: wrap; gap: 0.35rem; padding-right: 2.2rem; }
.jm-list h3 { font-family: var(--font-display); color: var(--ink); }
.jm-list li { margin-block: 0.65rem; }
.jm-pager button:disabled { opacity: 0.55; cursor: default; }
.jm-pin { margin-top: 0.45rem; }
.jm-panel button:focus-visible { outline: 2px solid #214e41; outline-offset: 3px; }

.jm-close {
  all: unset;
  position: absolute;
  top: 16px;
  right: 16px;
  z-index: 2;
  cursor: pointer;
  color: var(--ink-4);
  font-size: 12px;
  padding: 4px;
  transition: color .15s;
}
.jm-close:hover { color: var(--mint-dim); }

.jm-scroll {
  overflow-y: auto;
  padding: 2rem;
}

.jm-eyebrow {
  font-family: var(--font-mono);
  font-size: 10px;
  letter-spacing: 0.14em;
  text-transform: uppercase;
  color: var(--ink-4);
}

.jm-title {
  font-family: var(--font-display);
  font-style: italic;
  font-weight: 400;
  font-size: clamp(26px, 3.6vw, 38px);
  line-height: 1.1;
  margin: 10px 0 0;
  color: var(--ink);
}

/* ── Empty state ── */
.jm-empty-quote {
  margin-top: 28px;
  padding: 15px 20px;
  border-left: 2px solid var(--mint-dim);
  background: var(--panel-2);
}

.jm-empty-quote__speaker {
  font-family: var(--font-mono);
  font-size: 10px;
  letter-spacing: 0.14em;
  text-transform: uppercase;
  color: var(--mint-dim);
  margin-bottom: 6px;
}

.jm-empty-quote__text {
  font-size: 15px;
  line-height: 1.55;
  color: var(--ink-2);
  font-style: italic;
  max-width: 560px;
}

.jm-empty-quote__text em {
  color: var(--mint-dim);
  font-style: normal;
}

/* ── Section header ── */
.jm-section-header {
  position: relative;
  display: flex;
  align-items: center;
  gap: 14px;
  margin: 34px 0 22px;
}

.jm-section-header__line {
  height: 1px;
  flex: 1 1 0%;
  background: var(--line);
}

.jm-section-header__diamond {
  width: 6px;
  height: 6px;
  transform: rotate(45deg);
  background: var(--mint-dim);
  flex-shrink: 0;
}

.jm-section-header__label {
  font-family: var(--font-mono);
  font-size: 10px;
  letter-spacing: 0.14em;
  text-transform: uppercase;
  color: var(--ink-3);
  white-space: nowrap;
}

/* ── Timeline: point-by-point roadmap of what happened in this room ── */
.jm-timeline {
  position: relative;
  padding-left: 6px;
}

.jm-timeline__line {
  position: absolute;
  left: 14px;
  top: 6px;
  bottom: 6px;
  width: 1px;
  background: var(--line);
}

.jm-point {
  position: relative;
  padding-left: 40px;
  margin-bottom: 18px;
}
.jm-point:last-child { margin-bottom: 0; }

.jm-point__marker {
  position: absolute;
  left: 9px;
  top: 4px;
  width: 10px;
  height: 10px;
  transform: rotate(45deg);
  background: var(--void);
  border: 1px solid var(--mint-dim);
  z-index: 2;
}

.jm-point__text {
  font-size: 14.5px;
  line-height: 1.6;
  font-style: italic;
  color: var(--ink-2);
  background: var(--panel-2);
  border-left: 1px solid var(--line-soft);
  padding: 10px 16px;
  margin: 0;
}

/* ── Pagination ── */
.jm-pager {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  margin-top: 34px;
  padding-top: 18px;
  border-top: 1px solid var(--line-soft);
}

.jm-pager__status {
  font-family: var(--font-mono);
  font-size: 11px;
  color: var(--ink-4);
  white-space: nowrap;
}

</style>

<style scoped>
/* Signal : atlas sombre; aucun changement aux données ou aux actions du carnet. */
.jm-backdrop::backdrop { background: #0c1519cf; }
.jm-panel {
  --ink: #eef2e8;
  --ink-2: #dce5db;
  --ink-4: #acc0b6;
  --mint-dim: #c1eeb7;
  --panel-2: #253332;
  --line: #57716a;
  --line-soft: #57716a78;
  border-color: var(--line);
  background: #182322;
}
.jm-atlas { background: #1d2b29; }
.jm-title { font-style: normal; font-size: clamp(1.65rem, 3.2vw, 2.45rem); letter-spacing: -0.035em; }
.jm-route button[aria-current="true"], .jm-shelves button[aria-pressed="true"], .jm-pin[aria-pressed="true"] {
  border-color: var(--mint-dim);
  background: #344c43;
  color: var(--ink);
}
.jm-panel button:focus-visible { outline-color: var(--mint-dim); }
</style>
