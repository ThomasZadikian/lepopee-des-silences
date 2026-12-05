<script setup lang="ts">
import { nextTick, ref, watch } from 'vue';
import type { JournalEntry } from './battleJournal';

const props = defineProps<{ entries: JournalEntry[] }>();
const expanded = ref(true);
const list = ref<HTMLOListElement>();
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
watch(expanded, open => { if (open) followLatest(); }, { flush: 'post' });
</script>

<template>
  <section class="battle-journal" aria-label="Journal de combat">
    <button class="journal-toggle" type="button" :aria-expanded="expanded" aria-controls="side-battle-journal"
      @click="expanded = !expanded">
      <span class="journal-title">Journal de combat</span>
      <span class="journal-count">{{ entries.length }} {{ entries.length === 1 ? 'entrée' : 'entrées' }}</span>
      <span class="journal-chevron" aria-hidden="true">{{ expanded ? '▾' : '▴' }}</span>
    </button>
    <div v-if="expanded" id="side-battle-journal" role="log" aria-label="Historique du combat" aria-relevant="additions">
      <p v-if="!entries.length" class="journal-empty">Les actions et leurs effets s’afficheront ici.</p>
      <ol v-else ref="list" class="journal-list" tabindex="0" aria-label="Actions, de la plus ancienne à la plus récente">
        <li v-for="entry in entries" :key="entry.id" :data-side="entry.side" class="journal-event">
          <div class="journal-action">
            <strong>{{ entry.actor }}</strong>
            <template v-if="entry.action"><span aria-hidden="true"> · </span>{{ entry.action }}</template>
            <span v-if="entry.target" class="journal-target"> → {{ entry.target }}</span>
          </div>
          <ul v-if="entry.results.length" class="journal-results">
            <li v-for="(result, i) in entry.results" :key="i">
              <span v-if="result.cause" class="journal-cause">{{ result.cause }} · </span>
              <span class="journal-target">{{ result.target }} :</span>
              <span v-for="(effect, j) in result.effects" :key="j" class="journal-effect" :data-tone="effect.tone">
                {{ effect.text }}
              </span>
            </li>
          </ul>
        </li>
      </ol>
    </div>
  </section>
</template>

<style scoped>
.battle-journal {
  color:#f6eee3; background:linear-gradient(145deg,#102d41f7,#081d30f5);
  border:1px solid #78c9c798; border-radius:4px 11px 6px 6px; box-shadow:0 10px 24px #05152475;
}
.journal-toggle {
  display:flex; align-items:center; gap:9px; width:100%; padding:8px 11px; cursor:pointer;
  background:#4d9d9a25; color:inherit; border:0; border-radius:inherit; text-align:left; font:inherit;
}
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
