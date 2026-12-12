<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, useId } from 'vue';
import type { DamageMeterDto } from '../combat/types/combatContracts';
import { damageMeterExport, damageOf, damageRate, meterSources, meterTotals, type MeterSide } from './damageMeterView';

const props = defineProps<{
  report: DamageMeterDto;
  context?: Readonly<Record<string, unknown>>;
}>();
const emit = defineEmits<{ close: [] }>();
const titleId = useId();
const dialog = ref<HTMLDialogElement>();
const closeButton = ref<HTMLButtonElement>();
let opener: HTMLElement | null = null;
onMounted(() => {
  opener = document.activeElement instanceof HTMLElement ? document.activeElement : null;
  if (typeof dialog.value?.showModal === 'function') dialog.value.showModal();
  else dialog.value?.setAttribute('open', '');
  closeButton.value?.focus({ preventScroll: true });
});
onBeforeUnmount(() => {
  dialog.value?.close?.();
  if (opener?.isConnected) opener.focus({ preventScroll: true });
});
function handleKey(event: KeyboardEvent) {
  if (event.key !== 'Escape') return;
  event.preventDefault();
  if (!event.repeat) emit('close');
}

const labels = { Player: 'Alliés', Enemy: 'Ennemis', Unattributed: 'Sans source précise' } as const;
const side = ref<MeterSide>('Player');
const preferredSource = ref<string>();
const currentEntries = computed(() => props.report.entries.filter(entry => entry.side === side.value));
const sources = computed(() => meterSources(currentEntries.value));
const activeSource = computed(() => sources.value.find(source => source.id === preferredSource.value) ?? sources.value[0]);
const totals = computed(() => meterTotals(currentEntries.value));
const tabSides = computed<MeterSide[]>(() => props.report.entries.some(entry => entry.side === 'Unattributed')
  ? ['Player', 'Enemy', 'Unattributed'] : ['Player', 'Enemy']);
function selectTab(next: MeterSide) {
  side.value = next;
  preferredSource.value = undefined;
}

const whole = new Intl.NumberFormat('fr-FR');
const rate = new Intl.NumberFormat('fr-FR', { maximumFractionDigits: 2 });
const rateLabel = (total: number, denominator: number) => {
  const value = damageRate(total, denominator);
  return value == null ? '—' : rate.format(value);
};
const error = ref(false);
function exportJson() {
  error.value = false;
  const blob = new Blob([JSON.stringify(damageMeterExport(props.report, props.context), null, 2)], { type: 'application/json' });
  const a = document.createElement('a');
  let url: string | undefined;
  try {
    url = URL.createObjectURL(blob);
    a.href = url;
    const id = typeof props.context?.combatId === 'string'
      ? props.context.combatId.replace(/[^\w-]/g, '').slice(0, 40) : '';
    a.download = `degats-combat${id ? `-${id}` : ''}.json`;
    document.body.append(a);
    a.click();
  } catch {
    error.value = true;
  } finally {
    a.remove();
    if (url) {
      const usedUrl = url;
      setTimeout(() => URL.revokeObjectURL(usedUrl), 0);
    }
  }
}
</script>

<template>
  <dialog ref="dialog" class="damage-meter" data-damage-meter closedby="none" :aria-labelledby="titleId"
    @pointerdown.stop @click.stop @keydown.stop="handleKey" @cancel.prevent.stop="emit('close')">
    <header class="meter-header">
      <div>
        <p class="meter-kicker">Journal de combat · Statistiques</p>
        <h2 :id="titleId">Compteur de dégâts</h2>
      </div>
      <button ref="closeButton" type="button" class="meter-close" data-damage-meter-close @click="emit('close')">
        Fermer <span aria-hidden="true">×</span>
      </button>
    </header>

    <div class="meter-body">
      <p v-if="report.partial" class="meter-warning" role="status">Mesure partielle : certains dégâts ou modifications du combat n’ont pas été enregistrés.</p>
      <div class="meter-toolbar">
        <div class="meter-tabs" role="group" aria-label="Camp dont on consulte les dégâts">
          <button v-for="tab in tabSides" :key="tab" type="button" :data-meter-side="tab"
            :aria-pressed="side === tab" @click="selectTab(tab)">{{ labels[tab] }}</button>
        </div>
        <p>{{ rate.format(report.seconds) }} s relevées · {{ report.rounds }} {{ report.rounds === 1 ? 'manche' : 'manches' }}</p>
      </div>

      <dl class="meter-summary" :aria-label="`Totaux : ${labels[side]}`">
        <div><dt>PV retirés</dt><dd data-meter-total>{{ whole.format(totals.total) }}</dd></div>
        <div><dt>Dégâts / seconde</dt><dd data-meter-dps>{{ rateLabel(totals.total, report.seconds) }}</dd></div>
        <div><dt>Dégâts / manche</dt><dd data-meter-round>{{ rateLabel(totals.total, report.rounds) }}</dd></div>
        <div><dt>Absorbés par la garde</dt><dd data-meter-guard>{{ whole.format(totals.guard) }}</dd></div>
      </dl>

      <div v-if="activeSource" class="meter-grid">
        <nav class="meter-roster" :aria-label="`Sources de dégâts : ${labels[side]}`">
          <h3>Sources</h3>
          <ul>
            <li v-for="source in sources" :key="source.id">
              <button type="button" class="meter-source" data-meter-source
                :aria-pressed="activeSource.id === source.id" @click="preferredSource = source.id">
                <strong>{{ source.name }}</strong>
                <span>{{ whole.format(source.total.total) }} PV</span>
                <i class="meter-bar" aria-hidden="true">
                  <i :style="{ width: `${totals.total > 0 ? source.total.total * 100 / totals.total : 0}%` }" />
                </i>
              </button>
            </li>
          </ul>
        </nav>

        <section class="meter-breakdown" aria-label="Détail des dégâts par technique">
          <div class="meter-breakdown-title">
            <h3>{{ activeSource.name }}</h3>
            <span>{{ rateLabel(activeSource.total.total, report.seconds) }} DPS · {{ rateLabel(activeSource.total.total, report.rounds) }} PV / manche</span>
          </div>
          <div class="meter-table-area" tabindex="0" aria-label="Tableau des techniques, défilement horizontal si nécessaire">
            <table>
              <caption>Dégâts relevés par technique ou effet</caption>
              <thead>
                <tr><th scope="col">Technique / effet</th><th scope="col">Total PV</th>
                  <th scope="col">Normaux</th><th scope="col">Critiques</th>
                  <th scope="col">Périodiques</th><th scope="col">Absorbés</th></tr>
              </thead>
              <tbody>
                <tr v-for="(entry, index) in activeSource.entries" :key="`${entry.skillKey ?? entry.skillName}:${index}`" data-meter-technique>
                  <th scope="row">
                    <strong>{{ entry.skillName }}</strong>
                    <small v-if="entry.hits || entry.criticalHits || entry.periodicHits || entry.misses || entry.dodges || entry.immunities">
                      <span v-if="entry.hits">{{ entry.hits }} {{ entry.hits === 1 ? 'coup touché' : 'coups touchés' }}</span>
                      <span v-if="entry.criticalHits">{{ entry.criticalHits }} {{ entry.criticalHits === 1 ? 'critique' : 'critiques' }}</span>
                      <span v-if="entry.periodicHits">{{ entry.periodicHits }} {{ entry.periodicHits === 1 ? 'tick' : 'ticks' }}</span>
                      <span v-if="entry.misses">{{ entry.misses }} {{ entry.misses === 1 ? 'raté' : 'ratés' }}</span>
                      <span v-if="entry.dodges">{{ entry.dodges }} {{ entry.dodges === 1 ? 'esquive' : 'esquives' }}</span>
                      <span v-if="entry.immunities">{{ entry.immunities }} {{ entry.immunities === 1 ? 'immunité' : 'immunités' }}</span>
                    </small>
                  </th>
                  <td>{{ whole.format(damageOf(entry)) }}</td><td>{{ whole.format(entry.normal) }}</td>
                  <td class="meter-critical">{{ whole.format(entry.critical) }}</td>
                  <td>{{ whole.format(entry.periodic) }}</td><td class="meter-guard">{{ whole.format(entry.guard) }}</td>
                </tr>
              </tbody>
            </table>
          </div>
        </section>
      </div>
      <p v-else class="meter-empty">Aucun impact relevé pour ce camp.</p>

      <p class="meter-legend"><strong>PV retirés :</strong> hors garde et dégâts excédant les PV restants.
        <strong>DPS :</strong> du début du relevé à la dernière action validée, choix et attentes compris.
        Pour comparer des talents, privilégie les dégâts par manche, indépendants du rythme de jeu.</p>
    </div>

    <footer class="meter-footer">
      <p v-if="error" role="alert">Le téléchargement n’a pas pu démarrer.</p>
      <span v-else><kbd>Échap</kbd> Retour au combat</span>
      <button type="button" class="meter-export" data-meter-export @click="exportJson">Exporter le relevé (JSON) <span aria-hidden="true">↓</span></button>
    </footer>
  </dialog>
</template>

<style scoped>
.damage-meter {
  box-sizing:border-box; width:min(1040px,calc(100vw - 2rem)); max-width:none;
  max-height:calc(100dvh - 2rem); margin:auto; padding:0; overflow:auto;
  color:#eee7d8; background:#0f1b1e; color-scheme:dark; border:1px solid #a48b56;
  border-radius:.8rem; box-shadow:0 24px 70px #02070bd6; font:500 .84rem/1.45 system-ui,sans-serif;
  scrollbar-color:#678a81 #14252a;
}
.damage-meter::backdrop { background:#091016bb; }
.meter-header,.meter-footer {
  display:flex; flex-wrap:wrap; align-items:center; justify-content:space-between;
  gap:.45rem 1rem; padding:.75rem 1rem; background:#172a2b; color:#d5e0d9;
}
.meter-header { border-bottom:1px solid #a68e596b; }
.meter-footer { border-top:1px solid #a68e596b; font-size:.75rem; }
.meter-footer p { margin:0; color:#ffc8a7; }
.meter-kicker {
  margin:0; color:#edca89; font:750 .68rem/1.45 system-ui,sans-serif;
  letter-spacing:.12em; text-transform:uppercase;
}
.meter-header h2,.meter-grid h3 { margin:.12em 0; color:#fff1d2; font:500 1.25rem/1.15 var(--font-display,Georgia),serif; }
.meter-header h2 { font-size:clamp(1.65rem,3vw,2.4rem); }
.damage-meter button {
  padding:.42rem .65rem; color:#f6ecd4; background:#253934; border:1px solid #876f46;
  border-radius:.35rem; cursor:pointer; font:650 .78rem/1.4 system-ui,sans-serif;
}
.damage-meter button:hover { background:#354a41; }
.damage-meter :is(button,.meter-table-area):focus-visible { outline:2px solid #ffe6aa; outline-offset:2px; }
.meter-close span,.meter-export span { margin-left:.3rem; }
.meter-body { padding:.85rem 1rem .7rem; }
.meter-toolbar { display:flex; align-items:center; flex-wrap:wrap; justify-content:space-between; gap:.3rem .6rem; }
.meter-toolbar p,.meter-breakdown-title span { margin:.15rem 0; color:#b9cbc6; font-variant-numeric:tabular-nums; }
.meter-tabs { display:flex; flex-wrap:wrap; gap:.35rem; }
.meter-tabs button[aria-pressed=true] { border-color:#eed399; color:#fff2cf; background:#3c4733; }
.meter-summary { display:grid; grid-template-columns:repeat(4,minmax(0,1fr)); gap:.45rem; margin:.6rem 0; }
.meter-summary div { padding:.55rem .65rem; border:1px solid #8e7b594d; background:#192c2c; border-radius:.4rem; }
.meter-summary dt { color:#c2d5cc; font-size:.75rem; }
.meter-summary dd { margin:0; color:#ffe7b0; font:700 clamp(1.15rem,2.2vw,1.65rem)/1.28 system-ui; font-variant-numeric:tabular-nums; }
.meter-grid { display:grid; grid-template-columns:minmax(155px, .7fr) minmax(0, 3fr); gap:.6rem; align-items:start; }
.meter-roster,.meter-breakdown { min-width:0; padding:.7rem; border:1px solid #8e7b594d; border-radius:.45rem; background:#162428; }
.meter-roster ul { display:grid; gap:.35rem; padding:0; margin:.5rem 0 0; list-style:none; }
.meter-roster .meter-source {
  display:grid; grid-template-columns:minmax(0,1fr) max-content; column-gap:.3rem; width:100%;
  text-align:left; color:#e4e9dc; background:#1b302e; border-color:#83a79665;
}
.meter-roster .meter-source strong { overflow-wrap:anywhere; }
.meter-roster .meter-source span { color:#dce7dc; font-variant-numeric:tabular-nums; }
.meter-roster .meter-source[aria-pressed=true] { border-color:#eed399; background:#344331; }
.meter-bar { grid-column:1/-1; display:block; height:.22rem; background:#0e2021; border-radius:1rem; margin-top:.3rem; }
.meter-bar i { display:block; height:100%; background:#9fcbab; border-radius:inherit; }
.meter-breakdown-title { display:flex; flex-wrap:wrap; align-items:baseline; justify-content:space-between; gap:.25rem .5rem; }
.meter-table-area { overflow-x:auto; margin-top:.45rem; }
.meter-breakdown table { width:100%; border-collapse:collapse; text-align:right; font-variant-numeric:tabular-nums; }
.meter-breakdown caption { text-align:left; color:#bbcdc6; margin-bottom:.35rem; font-size:.72rem; }
.meter-breakdown :is(th,td) { padding:.45rem .35rem; border-bottom:1px solid #8e7b594d; }
.meter-breakdown thead th { white-space:nowrap; color:#ddc497; font-size:.73rem; }
.meter-breakdown tr th:first-child { text-align:left; min-width:130px; }
.meter-breakdown tbody th { color:#f3e7d0; overflow-wrap:anywhere; }
.meter-breakdown tbody th small { display:flex; flex-wrap:wrap; gap:.12rem .45rem; margin-top:.17rem; color:#bdd1c7; font-weight:500; }
.meter-breakdown tbody th small span { white-space:nowrap; }
.meter-critical { color:#ffcbab; }
.meter-guard { color:#acd9eb; }
.meter-legend,.meter-empty,.meter-warning { margin:.58rem 0 0; color:#d3d9ce; }
.meter-legend { font-size:.74rem; }
.meter-empty,.meter-warning { padding:.55rem .7rem; background:#25332d; border-left:2px solid #9fbd9e; }
.meter-warning { margin:0 0 .55rem; background:#312a27; border-color:#e3ba80; color:#ffdfb9; }
@media (max-width:680px) {
  .meter-grid { grid-template-columns:minmax(0,1fr); }
  .meter-summary { grid-template-columns:repeat(2,minmax(0,1fr)); }
}
</style>
