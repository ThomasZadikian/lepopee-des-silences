<script setup lang="ts">
import { computed } from 'vue';
import type { RunPartyMemberDto } from '../../types/runTypes';
import PalaceWardrobePortrait from './PalaceWardrobePortrait.vue';

const props = defineProps<{ member: RunPartyMemberDto }>();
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
const families = [
  { title: 'Ressources', glyph: '◆', keys: ['MaxVitality', 'Mana'] },
  { title: 'Offensive', glyph: '✦', keys: ['AttackPower', 'MagicAttack', 'Focus'] },
  { title: 'Défense', glyph: '◇', keys: ['Defense', 'MagicDefense', 'StartingGuard', 'Evasion'] },
  { title: 'Tempo', glyph: '»', keys: ['Speed'] },
];
const groups = computed(() => {
  const values = props.member.combatStats ?? [];
  const indexed = new Map(values.map(row => [row.stat, row]));
  const known = families.map(family => ({
    ...family, rows: family.keys.flatMap(key => indexed.get(key) ?? []),
  }));
  const mapped = new Set(families.flatMap(family => family.keys));
  return [...known, { title: 'Autres', glyph: '·', rows: values.filter(row => !mapped.has(row.stat)) }]
    .filter(group => group.rows.length);
});
const formatDelta = (value: number | null) => value === null ? '—' : value > 0 ? `+${value}` : `${value}`;
</script>

<template>
  <section class="run-ally-loadout" :aria-label="`Fiche de ${member.displayName}`">
    <div class="run-ally-loadout__portrait">
      <PalaceWardrobePortrait :definition-key="member.definitionKey" />
    </div>
    <div class="run-ally-loadout__profile">
      <header class="run-ally-loadout__header">
        <h3>{{ member.displayName }}</h3>
        <span v-if="member.combatLevel">Niveau {{ member.combatLevel }}</span>
      </header>
      <template v-if="groups.length">
        <p class="run-ally-loadout__note"><strong>Au prochain combat</strong> · Hors effets temporaires, lois et conditions de salle.</p>
        <p v-if="member.projectedVitality != null || member.projectedMana != null" class="run-ally-loadout__projection">
          <span v-if="member.projectedVitality != null">{{ member.projectedVitality }} PV au départ</span>
          <span v-if="member.projectedMana != null">{{ member.projectedMana }} mana au départ</span>
        </p>
        <table class="run-ally-loadout__stats">
          <caption class="sr-only">Répartition des statistiques de {{ member.displayName }}</caption>
          <thead>
            <tr>
              <th scope="col">Caractéristique</th>
              <th scope="col">Base</th>
              <th scope="col">Tenue</th>
              <th scope="col">Talents</th>
              <th scope="col">Total</th>
            </tr>
          </thead>
          <tbody v-for="group in groups" :key="group.title">
            <tr class="run-ally-loadout__group">
              <th scope="rowgroup" colspan="5"><span aria-hidden="true">{{ group.glyph }}</span> {{ group.title }}</th>
            </tr>
            <tr v-for="stat in group.rows" :key="stat.stat" :data-stat="stat.stat">
              <th scope="row">{{ statNames[stat.stat] ?? stat.stat }}</th>
              <td>{{ stat.base ?? '—' }}</td>
              <td class="run-ally-loadout__gear">{{ formatDelta(stat.equipment) }}</td>
              <td class="run-ally-loadout__talents">{{ formatDelta(stat.talents) }}</td>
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
    </div>
  </section>
</template>

<style scoped>
.run-ally-loadout { container-type:inline-size; display:grid; grid-template-columns:minmax(10rem, 29%) minmax(0,1fr);
  gap:clamp(.65rem,2vw,1.3rem); color:#f9ecd4; background:#171b28; border:1px solid #92714d;
  border-radius:.6rem; padding:clamp(.7rem,2vw,1rem); }
.run-ally-loadout__portrait { align-self:stretch; display:grid; place-items:center; min-width:0;
  background:radial-gradient(ellipse at 50% 59%,#76594a 0,#353343 48%,#171b28 78%); border-radius:.45rem; }
.run-ally-loadout__portrait :deep(.wardrobe-portrait) { width:min(100%,17rem); aspect-ratio:3/4; }
.run-ally-loadout__profile { min-width:0; }
.run-ally-loadout__header { display:flex; flex-wrap:wrap; gap:.35rem .8rem; align-items:baseline; padding-bottom:.4rem;
  border-bottom:1px solid #7e6043; }
.run-ally-loadout__header h3 { margin:0; font:400 clamp(1.3rem,2.4vw,2rem)/1.15 var(--font-display,Georgia); }
.run-ally-loadout__header span { color:#f3ce91; font-weight:650; }
.run-ally-loadout__note { font-size:.86rem; margin:.6rem 0; color:#dac6a8; }
.run-ally-loadout__note strong { color:#f7d8a2; }
.run-ally-loadout__projection { display:flex; flex-wrap:wrap; gap:.3rem .6rem; margin:.2rem 0 .65rem; font-size:.8rem; }
.run-ally-loadout__projection span { border:1px solid #735b42; border-radius:.3rem; padding:.22rem .45rem; }
.run-ally-loadout__stats { width:100%; border-collapse:collapse; font-variant-numeric:tabular-nums; }
.run-ally-loadout__stats caption { position:absolute; width:1px; height:1px; overflow:hidden; clip-path:inset(50%); white-space:nowrap; }
.run-ally-loadout__stats :is(th,td) { text-align:right; padding:.3rem .55rem; border-bottom:1px solid #453d3c; }
.run-ally-loadout__stats th:first-child { text-align:left; overflow-wrap:anywhere; }
.run-ally-loadout__stats thead th { font-size:.84rem; color:#dbc298; }
.run-ally-loadout__group th:first-child { text-align:left; font-size:.82rem; letter-spacing:.08em; text-transform:uppercase;
  color:#fee2ae; background:#263c39; border-block:1px solid #715c42; }
.run-ally-loadout__group span { color:#e2bb79; margin-right:.25rem; }
.run-ally-loadout__gear { color:#b9daef; }
.run-ally-loadout__talents { color:#c7e4c0; }
.run-ally-loadout__stats td:last-child { background:#29273a; }
.run-ally-loadout dl { display:flex; flex-wrap:wrap; gap:1.2rem; }
.run-ally-loadout dd { margin:0; }
@media (max-width:780px) {
  .run-ally-loadout { grid-template-columns:minmax(0,1fr); }
  .run-ally-loadout__portrait :deep(.wardrobe-portrait) { width:min(100%,12rem); }
  .run-ally-loadout__stats :is(th,td) { padding:.28rem .22rem; }
}
</style>
