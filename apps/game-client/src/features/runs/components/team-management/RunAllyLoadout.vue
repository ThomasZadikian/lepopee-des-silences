<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref } from 'vue';
import type { RunPartyMemberDto } from '../../types/runTypes';
import PalaceWardrobePortrait from './PalaceWardrobePortrait.vue';

const props = defineProps<{ member: RunPartyMemberDto }>();

const families = [
  [
    { key: 'MaxVitality', label: 'Vitalité maximale' },
    { key: 'Mana', label: 'Mana maximal' },
  ],
  [
    { key: 'AttackPower', label: 'Attaque physique' },
    { key: 'MagicAttack', label: 'Attaque magique' },
    { key: 'Focus', label: 'Focus' },
  ],
  [
    { key: 'Defense', label: 'Défense physique' },
    { key: 'MagicDefense', label: 'Défense magique' },
    { key: 'StartingGuard', label: 'Garde initiale' },
    { key: 'Evasion', label: 'Esquive (points)' },
  ],
  [{ key: 'Speed', label: 'Vitesse' }],
];

const orderedRows = computed(() => {
  const values = props.member.combatStats ?? [];
  const indexed = new Map(values.map(row => [row.stat, row]));
  const known = families.flatMap(family => family.flatMap(({ key, label }) => {
    const stat = indexed.get(key);
    indexed.delete(key);
    return stat ? [{ stat, label }] : [];
  }).map((row, i) => ({ ...row, startsFamily: i === 0 })));
  const other = [...indexed.values()].map((stat, i) => ({ stat, label: stat.stat, startsFamily: i === 0 }));
  return [...known, ...other];
});

const compact = ref(false);
let compactMedia: MediaQueryList | undefined;
const updateCompact = () => { compact.value = compactMedia?.matches ?? false; };
onMounted(() => {
  compactMedia = window.matchMedia?.('(max-height: 520px) and (orientation: landscape)');
  updateCompact();
  compactMedia?.addEventListener('change', updateCompact);
});
onUnmounted(() => compactMedia?.removeEventListener('change', updateCompact));

const tables = computed(() => compact.value && orderedRows.value.length > 5
  ? [orderedRows.value.slice(0, 5), orderedRows.value.slice(5)]
  : [orderedRows.value]);
const formatDelta = (value: number | null) => value === null ? '—' : value > 0 ? `+${value}` : `${value}`;
</script>

<template>
  <section class="run-ally-loadout" :aria-label="`Fiche de ${member.displayName}`">
    <header class="run-ally-loadout__header">
      <div>
        <h3>{{ member.displayName }}</h3>
        <span v-if="member.combatLevel" class="run-ally-loadout__level">Niveau {{ member.combatLevel }}</span>
      </div>
      <p v-if="orderedRows.length" class="run-ally-loadout__resources">
        <span>{{ member.currentVitality }} PV / {{ member.maxVitality }}</span>
        <span v-if="member.maxMana != null">{{ member.mana }} mana / {{ member.maxMana }}</span>
      </p>
    </header>
    <div class="run-ally-loadout__body">
      <div class="run-ally-loadout__portrait" aria-hidden="true">
        <PalaceWardrobePortrait :definition-key="member.definitionKey" />
      </div>
      <div class="run-ally-loadout__profile">
        <template v-if="orderedRows.length">
          <p class="run-ally-loadout__note"><strong>Caractéristiques actuelles</strong><span>Hors effets temporaires, lois et conditions de salle.</span></p>
          <div class="run-ally-loadout__tables" :class="{ 'run-ally-loadout__tables--compact': tables.length > 1 }">
            <table v-for="(rows, index) in tables" :key="index" class="run-ally-loadout__stats">
              <caption class="sr-only">
                Répartition des statistiques de {{ member.displayName }}{{ tables.length > 1 ? ` (${index + 1}/${tables.length})` : '' }}
              </caption>
              <thead>
                <tr>
                  <th scope="col">Attribut</th>
                  <th scope="col">Base</th>
                  <th scope="col">Tenue</th>
                  <th scope="col">Talents</th>
                  <th scope="col">Total</th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="row in rows" :key="row.stat.stat" :data-stat="row.stat.stat"
                  :class="{ 'run-ally-loadout__family-start': row.startsFamily }">
                  <th scope="row">{{ row.label }}</th>
                  <td>{{ row.stat.base ?? '—' }}</td>
                  <td class="run-ally-loadout__gear">{{ formatDelta(row.stat.equipment) }}</td>
                  <td class="run-ally-loadout__talents">{{ formatDelta(row.stat.talents) }}</td>
                  <td class="run-ally-loadout__total"><strong>{{ row.stat.total }}</strong></td>
                </tr>
              </tbody>
            </table>
          </div>
        </template>
        <dl v-else>
          <div><dt>Vitalité</dt><dd>{{ member.currentVitality }} / {{ member.maxVitality }}</dd></div>
          <div><dt>Mana</dt><dd>{{ member.mana }}</dd></div>
          <div><dt>Garde</dt><dd>{{ member.guard }}</dd></div>
          <div><dt>Charge</dt><dd>{{ member.charge }}</dd></div>
        </dl>
      </div>
    </div>
  </section>
</template>

<style scoped>
.run-ally-loadout {
  container-type: inline-size;
  min-width: 0;
  display: grid;
  gap: clamp(.55rem, 1.4dvh, 1rem);
  margin: 0 auto;
  width: 100%;
  color: #fff1d9;
}
.run-ally-loadout__header {
  display: flex;
  flex-wrap: wrap;
  align-items: baseline;
  justify-content: space-between;
  gap: .35rem .85rem;
  padding-bottom: .55rem;
  border-bottom: 1px solid #cba76759;
}
.run-ally-loadout__header > div {
  display: flex;
  flex-wrap: wrap;
  align-items: baseline;
  gap: .2rem .75rem;
}
.run-ally-loadout__header h3 {
  margin: 0;
  font: 400 clamp(1.25rem, 3.8dvh, 2.5rem)/1.08 var(--font-display, Georgia);
}
.run-ally-loadout__level {
  color: #edc681;
  font: 600 .78rem/1.3 Arial, sans-serif;
  letter-spacing: .08em;
  text-transform: uppercase;
}
.run-ally-loadout__resources {
  display: flex;
  flex-wrap: wrap;
  gap: .25rem .8rem;
  margin: 0;
  color: #bfb9ca;
  font: .85rem/1.3 Arial, sans-serif;
  font-variant-numeric: tabular-nums;
}
.run-ally-loadout__resources span:first-child { color: #b9e5d3; }
.run-ally-loadout__resources span + span { color: #aacafa; }
.run-ally-loadout__body {
  display: grid;
  grid-template-columns: minmax(0, 26%) minmax(0, 1fr);
  gap: clamp(1.25rem, 4vw, 4rem);
  align-items: stretch;
}
.run-ally-loadout__portrait {
  display: grid;
  place-items: center;
  min-width: 0;
  background: radial-gradient(ellipse at 50% 46%, #5a415670, transparent 70%);
}
.run-ally-loadout__portrait :deep(.wardrobe-portrait) {
  width: 100%;
  height: clamp(9rem, 39dvh, 32rem);
  aspect-ratio: auto;
}
.run-ally-loadout__profile { min-width: 0; }
.run-ally-loadout__note {
  display: flex;
  flex-wrap: wrap;
  justify-content: space-between;
  gap: .18rem .8rem;
  margin: 0 0 .45rem;
  color: #bfb9ca;
  font: .8rem/1.25 Arial, sans-serif;
}
.run-ally-loadout__note strong { color: #edc681; }
.run-ally-loadout__tables { display: grid; gap: clamp(.65rem, 2vw, 2rem); }
.run-ally-loadout__tables--compact { grid-template-columns: repeat(2, minmax(0, 1fr)); }
.run-ally-loadout__stats {
  width: 100%;
  table-layout: fixed;
  border-collapse: collapse;
  font: clamp(.83rem, min(1.18vw, 2.1dvh), 1.27rem)/1.18 Arial, sans-serif;
  font-variant-numeric: tabular-nums;
}
.run-ally-loadout__stats caption {
  position: absolute;
  width: 1px;
  height: 1px;
  overflow: hidden;
  clip-path: inset(50%);
  white-space: nowrap;
}
.run-ally-loadout__stats :is(th, td) {
  text-align: right;
  padding: clamp(.24rem, .68dvh, .47rem) .55em;
  border-bottom: 1px solid #ffefce21;
  overflow-wrap: anywhere;
}
.run-ally-loadout__stats th:first-child { text-align: left; width: 42%; }
.run-ally-loadout__stats tbody th { font-weight: normal; }
.run-ally-loadout__stats thead th { color: #edc681; font-weight: 600; }
.run-ally-loadout__stats tbody tr:not(:first-child).run-ally-loadout__family-start > * {
  border-top: 1px solid #c8a26566;
}
.run-ally-loadout__gear { color: #abd1f6; }
.run-ally-loadout__talents { color: #abe4cd; }
.run-ally-loadout__total { color: #f5d6a1; background: #e6b4610d; }
.run-ally-loadout dl { display: flex; flex-wrap: wrap; gap: 1.2rem; }
.run-ally-loadout dd { margin: 0; }

@container (max-width: 46rem) {
  .run-ally-loadout__body { grid-template-columns: minmax(0, 1fr); gap: 0; }
  .run-ally-loadout__portrait { display: none; }
}
@container (max-width: 28rem) {
  .run-ally-loadout__stats th:first-child { width: 34%; }
  .run-ally-loadout__stats :is(th, td) { padding: .23rem .23em; }
}
@media (orientation: portrait), (max-height: 520px) and (orientation: landscape) {
  .run-ally-loadout__body { grid-template-columns: minmax(0, 1fr); gap: 0; }
  .run-ally-loadout__portrait { display: none; }
}
@media (max-height: 520px) and (orientation: landscape) {
  .run-ally-loadout { gap: .28rem; }
  .run-ally-loadout__header { padding-bottom: .28rem; }
  .run-ally-loadout__header h3 { font-size: 1.18rem; }
  .run-ally-loadout__note { margin-bottom: .25rem; }
  .run-ally-loadout__stats { font-size: .8rem; }
  .run-ally-loadout__stats th:first-child { width: 38%; }
  .run-ally-loadout__stats :is(th, td) { padding: .15rem .24em; }
}
</style>
