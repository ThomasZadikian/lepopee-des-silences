<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import type { RunPartyMemberDto } from '../../types/runTypes';
import { itemsApi } from '../../../party/api/itemsApi';

const props = defineProps<{
  member: RunPartyMemberDto;
  section: 'grimoire' | 'equipement' | 'statistiques';
}>();
const itemNames = ref<Record<string, string>>({});
const activeSkills = computed(() => (props.member.skills ?? []).filter(
  (skill) => skill.temporarySlot !== 'DevToolsReserve',
));

watch(() => [props.section, props.member.equippedItemKeys] as const, async ([section, keys]) => {
  if (section !== 'equipement' || !keys?.length || Object.keys(itemNames.value).length) return;
  try {
    const { items } = await itemsApi.listActive();
    itemNames.value = Object.fromEntries(items.map((item) => [item.key, item.displayName]));
  } catch {
    // The run's item keys remain available if the Catalogue cannot be reached.
  }
}, { immediate: true });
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
    <template v-else-if="section === 'equipement'">
      <p>Ce compagnon est lié à cette traversée. Son équipement ne peut pas être modifié dans le Vestiaire permanent.</p>
      <ul v-if="member.equippedItemKeys?.length">
        <li v-for="key in member.equippedItemKeys" :key="key">{{ itemNames[key] ?? key }}</li>
      </ul>
      <p v-else>Aucun objet équipé.</p>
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
  padding: .85rem 1rem;
  border: 1px solid var(--line-soft);
  border-radius: .35rem;
  color: var(--ink);
}
h3, p { margin: 0 0 .45rem; }
ul { padding-inline-start: 1.15rem; }
dl { display: flex; gap: 1.25rem; flex-wrap: wrap; margin: .55rem 0 0; }
dt { color: var(--ink-4); font-size: .85rem; }
dd { margin: 0; }
</style>
