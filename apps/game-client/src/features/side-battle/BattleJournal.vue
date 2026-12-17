<script setup lang="ts">
import { computed, nextTick, ref, useId, watch } from 'vue';
import type { JournalEntry } from './battleJournal';

const props = defineProps<{ entries: JournalEntry[]; compact?: boolean }>();
const expanded = ref(!props.compact);
const list = ref<HTMLOListElement>();
const journalId = useId();
const hoveredAction = ref<number>();
const focusedAction = ref<number>();
const dismissedAction = ref<number>();
const tooltip = computed(() => {
  const id = hoveredAction.value ?? focusedAction.value;
  return id === dismissedAction.value ? undefined : props.entries.find(entry => entry.id === id && entry.description);
});
function describeAction(id: number, by: 'pointer' | 'keyboard') {
  dismissedAction.value = undefined;
  (by === 'pointer' ? hoveredAction : focusedAction).value = id;
}
function dismissDescription() {
  dismissedAction.value = hoveredAction.value ?? focusedAction.value;
}
function descriptionId(id: number) {
  return `${journalId}-description-${id}`;
}
function followLatest() {
  const box = list.value;
  if (box) box.scrollTop = box.scrollHeight;
}
watch(() => props.entries, async (entries, previous) => {
  const box = list.value;
  if (box && entries.length >= previous.length && box.scrollHeight - box.clientHeight - box.scrollTop > 12) return;
  await nextTick();
  followLatest();
});
watch(expanded, open => {
  if (open) followLatest();
  else hoveredAction.value = focusedAction.value = dismissedAction.value = undefined;
}, { flush: 'post' });
</script>

<template>
  <section class="battle-journal carnet-paper" aria-label="Journal de combat">
    <button class="journal-toggle" type="button" :aria-expanded="expanded" aria-controls="side-battle-journal"
      @click="expanded = !expanded">
      <span class="journal-title">Journal de combat</span>
      <span class="journal-count">{{ entries.length }} {{ entries.length === 1 ? 'entrée' : 'entrées' }}</span>
      <span class="journal-chevron" aria-hidden="true">{{ expanded ? '▾' : '▴' }}</span>
    </button>
    <p v-if="compact && !expanded && entries.length" class="journal-latest">
      <strong>{{ entries.at(-1)?.actor }}</strong><template v-if="entries.at(-1)?.action"> · {{ entries.at(-1)?.action }}</template>
    </p>
    <div v-if="expanded" id="side-battle-journal" role="log" aria-label="Historique du combat" aria-relevant="additions">
      <p v-if="!entries.length" class="journal-empty">Les actions et leurs effets s’afficheront ici.</p>
      <ol v-else ref="list" class="journal-list" tabindex="0" aria-label="Actions, de la plus ancienne à la plus récente">
        <li v-for="entry in entries" :key="entry.id" :data-side="entry.side" class="journal-event">
          <div class="journal-action">
            <strong>{{ entry.actor }}</strong>
            <template v-if="entry.action">
              <span aria-hidden="true"> · </span>
              <span v-if="entry.description" class="journal-spell" tabindex="0"
                :aria-describedby="descriptionId(entry.id)"
                @pointerenter="describeAction(entry.id, 'pointer')" @pointerleave="hoveredAction = undefined"
                @focus="describeAction(entry.id, 'keyboard')" @blur="focusedAction = undefined"
                @keydown.esc.prevent.stop="dismissDescription">{{ entry.action }}</span>
              <span v-else>{{ entry.action }}</span>
              <span v-if="entry.description" :id="descriptionId(entry.id)" class="sr-only">{{ entry.description }}</span>
            </template>
            <span v-if="entry.target" class="journal-target"> → {{ entry.target }}</span>
          </div>
          <ul v-if="entry.results.length" class="journal-results">
            <li v-for="(result, i) in entry.results" :key="i">
              <span v-if="result.cause" class="journal-cause">{{ result.cause }} · </span>
              <span class="journal-target">{{ result.target }} : </span>
              <span v-for="(effect, j) in result.effects" :key="j" class="journal-effect" :data-tone="effect.tone">
                <template v-if="j > 0"> · </template>{{ effect.text }}
              </span>
            </li>
          </ul>
        </li>
      </ol>
    </div>
    <!-- Outside the scrolling list so even the bottom entry has an unclipped tooltip. -->
    <div v-if="expanded && tooltip" class="journal-tooltip" role="tooltip" aria-hidden="true">
      <strong>{{ tooltip.action }}</strong>
      <p>{{ tooltip.description }}</p>
    </div>
  </section>
</template>

<style scoped>
.battle-journal {
  position:relative; color:#f6eee3; background:linear-gradient(145deg,#102d41f7,#081d30f5);
  border:1px solid #78c9c798; border-radius:4px 11px 6px 6px; box-shadow:0 10px 24px #05152475;
}
.journal-toggle {
  display:flex; align-items:center; gap:9px; width:100%; padding:8px 11px; cursor:pointer;
  background:#4d9d9a25; color:inherit; border:0; border-radius:inherit; text-align:left; font:inherit;
}
.journal-latest { overflow:hidden; padding:0 10px 6px; margin:0; text-overflow:ellipsis; white-space:nowrap; font-size:11px; }
.journal-title { flex:1; font-weight:750; letter-spacing:.03em }
.journal-count { color:#bcd8db; font-size:11px }
.journal-chevron { color:#a0eae2 }
.journal-toggle:hover { background:#4d9d9a48 }
:is(.journal-toggle,.journal-list):focus-visible { outline:2px solid #a0eae2; outline-offset:-2px }
.journal-empty { margin:0; padding:8px 11px; color:#bcd8db; font-size:12px }
.journal-list {
  box-sizing:border-box; max-height:clamp(72px,calc(16vh - 12px),126px); overflow:auto; overscroll-behavior:contain;
  margin:0; padding:3px 9px 5px; list-style:none; scrollbar-color:#659eaa #10283a;
}
.journal-event { list-style:none; padding:5px 7px; border-left:2px solid #ddbd77; margin:4px 0; background:#608d9b13; overflow-wrap:anywhere }
.journal-event[data-side=ally] { border-left-color:#83d9cd }
.journal-event[data-side=enemy] { border-left-color:#f19887 }
.journal-action { font-size:13px }
.journal-spell { text-decoration:underline dotted #c7e9e9; text-underline-offset:3px; cursor:help; border-radius:2px }
.journal-spell:hover { color:#b2f3e7 }
.journal-spell:focus-visible { outline:2px solid #a0eae2; outline-offset:2px }
.journal-tooltip {
  position:absolute; z-index:1; inset:auto auto calc(100% + 5px) 0; box-sizing:border-box;
  width:max-content; max-width:min(360px,100%); background:#081d30; color:#f6eee3;
  box-shadow:0 6px 21px #061725ac; border:1px solid #90d9d3; border-radius:6px; padding:8px 10px;
  pointer-events:none; font-size:12px; line-height:1.45; overflow-wrap:anywhere;
}
.journal-tooltip strong { color:#b2f3e7 }
.journal-tooltip p { margin:3px 0 0; white-space:pre-line }
.sr-only {
  position:absolute; width:1px; height:1px; padding:0; margin:-1px; overflow:hidden;
  clip-path:inset(50%); white-space:nowrap; border:0; user-select:none;
}
.journal-event[data-side=ally] strong { color:#b2f3e7 }
.journal-event[data-side=enemy] strong { color:#ffc3b5 }
.journal-results { list-style:none; padding:1px 0 0 8px; margin:0; font-size:12px; line-height:1.55 }
.journal-target { color:#d5e0e8 }
.journal-cause { color:#edca89 }
.journal-effect { display:inline-block; margin-left:6px; color:#fbdfa4 }
.journal-effect[data-tone=damage] { color:#ffb8a8; font-weight:750 }
.journal-effect[data-tone=heal] { color:#a8ebc3; font-weight:750 }
.journal-effect[data-tone=guard] { color:#a7e4f0 }
</style>
