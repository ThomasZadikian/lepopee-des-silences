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
const statNames: Record<string, string> = {
  MaxVitality: 'Vitalité maximale',
  Mana: 'Mana maximal',
  AttackPower: 'Attaque physique',
  MagicAttack: 'Attaque magique',
  Defense: 'Défense physique',
  MagicDefense: 'Défense magique',
  StartingGuard: 'Garde initiale',
  Speed: 'Vitesse',
  Focus: 'Focus',
  Evasion: 'Esquive (points)',
};
const formatDelta = (value: number | null) => value === null ? '—' : value > 0 ? `+${value}` : `${value}`;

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
    <template v-else-if="section === 'statistiques' && member.combatStats?.length">
      <div class="run-ally-loadout__context">
        <strong>Niveau {{ member.combatLevel }}</strong>
        <span>{{ member.projectedVitality ?? member.currentVitality }} PV actuels</span>
        <span>{{ member.projectedMana ?? member.mana }} mana actuel</span>
      </div>
      <p>Valeurs au début du prochain combat, hors effets temporaires, lois et conditions de salle.</p>
      <table class="run-ally-loadout__stats">
        <caption class="sr-only">Répartition des statistiques de {{ member.displayName }}</caption>
        <thead>
          <tr>
            <th scope="col">Caractéristique</th>
            <th scope="col">Base</th>
            <th scope="col">Équipement</th>
            <th scope="col">Talents</th>
            <th scope="col">Total</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="stat in member.combatStats" :key="stat.stat" :data-stat="stat.stat">
            <th scope="row">{{ statNames[stat.stat] ?? stat.stat }}</th>
            <td>{{ stat.base ?? '—' }}</td>
            <td>{{ formatDelta(stat.equipment) }}</td>
            <td>{{ formatDelta(stat.talents) }}</td>
            <td><strong>{{ stat.total }}</strong></td>
          </tr>
        </tbody>
      </table>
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
.run-ally-loadout__context { display: flex; flex-wrap: wrap; gap: .35rem 1rem; margin-block: .4rem; }
.run-ally-loadout__stats { width: 100%; border-collapse: collapse; font-variant-numeric: tabular-nums; }
.run-ally-loadout__stats :is(th, td) { padding: .5rem .3rem; border-bottom: 1px solid var(--line-soft); text-align: right; }
.run-ally-loadout__stats th:first-child { text-align: left; }
.run-ally-loadout__stats tbody td:last-child { background: var(--panel-2); }
</style>
