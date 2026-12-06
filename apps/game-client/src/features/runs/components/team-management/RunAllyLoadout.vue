<script setup lang="ts">
import { computed } from 'vue';
import type { RunPartyMemberDto } from '../../types/runTypes';

const props = defineProps<{
  member: RunPartyMemberDto;
  section: 'grimoire' | 'statistiques';
}>();
const activeSkills = computed(() => (props.member.skills ?? []).filter(
  (skill) => skill.temporarySlot !== 'DevToolsReserve',
));
</script>

<template>
  <section class="run-ally-loadout" :aria-label="`Fiche de ${member.displayName}`">
    <h3>{{ member.displayName }}</h3>
    <template v-if="section === 'grimoire'">
      <p>Ce compagnon n’a pas de grimoire permanent sur ce profil. Voici ses sorts de traversée.</p>
      <ul v-if="activeSkills.length">
        <li v-for="skill in activeSkills" :key="skill.key">
          {{ skill.displayName }}
          <small v-if="skill.temporarySlot === 'Grimoire'"> · Grimoire temporaire</small>
        </li>
      </ul>
      <p v-else>Aucun sort de traversée à afficher.</p>
    </template>
    <dl v-else>
      <div><dt>Vitalité</dt><dd>{{ member.currentVitality }} / {{ member.maxVitality }}</dd></div>
      <div><dt>Mana</dt><dd>{{ member.mana }}</dd></div>
      <div><dt>Garde</dt><dd>{{ member.guard }}</dd></div>
      <div><dt>Charge</dt><dd>{{ member.charge }}</dd></div>
    </dl>
  </section>
</template>

<style scoped>
.run-ally-loadout {
  padding: 1.05rem 1.2rem;
  border: 1px solid var(--line-soft);
  border-radius: .45rem;
  font-size: .95rem;
  background: var(--panel);
  color: var(--ink);
}
h3, p { margin: 0 0 .55rem; }
h3 { font: 400 1.5rem/1.1 var(--font-display); }
ul { padding-inline-start: 1.15rem; margin-block-end: 0; }
li + li { margin-top: .35rem; }
dl { display: flex; gap: 1.25rem; flex-wrap: wrap; margin: .55rem 0 0; }
dt { color: var(--ink-4); font-size: .85rem; }
dd { margin: 0; }
</style>
