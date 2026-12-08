<script setup lang="ts">
import { computed } from 'vue';
import type { DeveloperTrainingScenario } from '../runs/types/runTypes';

type TalentPreset = Extract<DeveloperTrainingScenario, `talent-${string}` | 'talents-first-row'>;
const model = defineModel<TalentPreset | null>({ required: true });
defineProps<{ disabled: boolean }>();

const branches = [
  { id: 'talent-interposition', number: 'I', name: 'Interposition', tone: 'amber', hint: 'Rejoindre le rang',
    path: 'M6 17 12 7l6 10M12 7v14M8 11l4-4 4 4',
    detail: 'Lorsqu’il intercepte, le Porteur prend le rang qu’occupait l’allié protégé.' },
  { id: 'talent-designation', number: 'II', name: 'Garde désignée', tone: 'mint', hint: 'Protéger un allié choisi',
    path: 'M12 3 19 6v5c0 5-7 9-7 9s-7-4-7-9V6l7-3ZM12 8v7m-3-3.5h6',
    detail: 'Choisis un allié au lancement de Contre-garde. Le Porteur encaisse 5 % de moins et sa riposte inflige 5 % de plus.' },
  { id: 'talent-repli', number: 'III', name: 'Repli couvert', tone: 'violet', hint: 'Faire reculer l’allié',
    path: 'M6 5l6 5 6-5M6 10l6 5 6-5M6 15l6 5 6-5',
    detail: 'Après le coup intercepté, l’allié protégé recule d’un rang, sans dépenser son action.' },
] as const;
const selected = computed(() => branches.find(branch => branch.id === model.value));
const all = computed(() => model.value === 'talents-first-row');
const title = computed(() => all.value ? 'Les trois talents' : selected.value?.name ?? 'Contre-garde seule');
const detail = computed(() => all.value
  ? 'Les trois effets s’appliquent au même sort. Le Porteur prend le rang initial de l’allié désigné, puis celui-ci recule après le coup.'
  : selected.value?.detail ?? 'Le Porteur intercepte le premier coup physique monocible contre un autre allié. Il riposte au corps à corps s’il reste debout.');

function choose(preset: TalentPreset | null) {
  model.value = preset;
}
</script>

<template>
  <div class="talent-atlas">
    <div class="atlas-map" aria-label="Contre-garde et les trois talents de la première ligne">
      <div class="map-folio" aria-hidden="true">FIG. 01 <span>✦</span> CONTRE-GARDE</div>
      <svg class="map-orbit" viewBox="0 0 360 200" aria-hidden="true">
        <circle v-for="radius in [39, 67, 94, 122]" :key="radius" cx="180" cy="67" :r="radius" />
        <path d="M22 67h316M180 0v180" />
        <path d="M180 0v12m-6-6h12M34 61v12m-6-6h12M326 61v12m-6-6h12M180 182v12m-6-6h12" />
      </svg>
      <div class="root-node">
        <div class="root-seal" aria-hidden="true">
          <svg viewBox="0 0 48 48" fill="none">
            <path d="M24 4 43 24 24 44 5 24 24 4Z" opacity=".48" />
            <path d="M24 11 34 15v9c0 5-10 12-10 12S14 29 14 24v-9l10-4Z" />
            <path d="m18.5 24 4 4 7.5-9" />
          </svg>
        </div>
        <span class="root-title">Contre-garde</span>
        <span class="root-kind">Protection réactive · Sort inné</span>
      </div>
      <div class="constellation" role="group" aria-label="Talents de la première ligne">
        <svg class="branch-links" viewBox="0 0 600 57" preserveAspectRatio="none" aria-hidden="true">
          <path :class="{ lit: all || model === branches[0].id }" class="tone-amber" d="M300 0v9q0 12-18 12H118q-18 0-18 16v20" />
          <path :class="{ lit: all || model === branches[1].id }" class="tone-mint" d="M300 0v57" />
          <path :class="{ lit: all || model === branches[2].id }" class="tone-violet" d="M300 0v9q0 12 18 12h164q18 0 18 16v20" />
        </svg>
        <button v-for="branch in branches" :key="branch.id" type="button" class="branch-node"
          :class="`tone-${branch.tone}`" :data-talent-node="branch.id" :disabled="disabled"
          :aria-pressed="all || model === branch.id" @click="choose(branch.id)">
          <span class="branch-icon" aria-hidden="true"><svg viewBox="0 0 24 24"><path :d="branch.path" /></svg></span>
          <span class="branch-number" aria-hidden="true">{{ branch.number }}</span>
          <strong>{{ branch.name }}</strong>
          <span class="branch-hint">{{ branch.hint }}</span>
        </button>
      </div>
    </div>

    <div class="atlas-reading">
      <div aria-live="polite">
        <span class="reading-kicker">Configuration d’essai</span>
        <h2>{{ title }}</h2>
        <p>{{ detail }}</p>
      </div>
      <div class="atlas-presets" role="group" aria-label="Configurations rapides">
        <button type="button" :disabled="disabled" :aria-pressed="model === null"
          data-talent-preset="none" @click="choose(null)">Sans talent</button>
        <button type="button" :disabled="disabled" :aria-pressed="all"
          data-talent-preset="all" @click="choose('talents-first-row')">Les trois ensemble</button>
      </div>
    </div>
  </div>
</template>

<style scoped>
.talent-atlas { min-width: 0; }
.atlas-map { --atlas-gold: #f2cf92; isolation: isolate; position: relative; overflow: hidden;
  padding: 18px clamp(14px, 2.5vw, 26px) 20px; border: 1px solid #867549; border-radius: 12px;
  color: #fff3d4; color-scheme: dark;
  background: radial-gradient(ellipse at 50% 2%, #324e3c, transparent 70%),
    radial-gradient(ellipse at 5% 90%, #302d37 1%, transparent 58%), #142925;
  box-shadow: inset 0 0 0 4px #f4d39614, 0 8px 18px #3a291d30;
}
.map-folio { color: #f0d7a6; font: 700 .59rem/1.3 system-ui; letter-spacing: .16em; }
.map-folio span { margin-inline: 5px; }
.map-orbit { position: absolute; z-index: -1; width: min(390px, 72%); left: 50%; top: -50px;
  transform: translateX(-50%); fill: none; stroke: #f4dca3; stroke-width: .5; opacity: .31; pointer-events: none; }
.root-node { display: grid; justify-items: center; gap: 1px; }
.root-seal { display: grid; place-items: center; width: 65px; height: 65px; border-radius: 50%;
  border: 1px solid #d5b77b; background: radial-gradient(circle, #4a5942, #223b31); color: var(--atlas-gold);
  box-shadow: 0 0 0 5px #f4d99313, 0 0 28px #d5ba633b; margin-block: 0 8px; }
.root-seal svg { width: 44px; height: 44px; stroke: currentColor; stroke-width: 1.65; stroke-linejoin: round; }
.root-title { font: 600 clamp(1.42rem, 3vw, 1.84rem)/1.07 var(--font-display, Georgia, serif); }
.root-kind { font: 600 .77rem/1.4 system-ui; color: #e8d7b6; }
.constellation { position: relative; display: grid; grid-template-columns: repeat(3,minmax(0,1fr)); padding-top: 37px; }
.branch-links { position: absolute; inset: 0 0 auto; width: 100%; height: 38px; pointer-events: none; }
.branch-links path { fill: none; stroke: var(--branch); stroke-width: 1.25; opacity: .45; vector-effect: non-scaling-stroke; }
.branch-links path.lit { opacity: 1; stroke-width: 2; }
.tone-amber { --branch: #f1c57e; }
.tone-mint { --branch: #a7e5cd; }
.tone-violet { --branch: #e0c3f5; }
.branch-node { position: relative; display: grid; justify-items: center; gap: 3px;
  margin-inline: clamp(4px, 1vw, 10px); padding: 8px 5px 9px; color: #fff3d4; font: inherit; text-align: center;
  background: #10251fe8; border: 1px solid color-mix(in srgb,var(--branch),transparent 58%); border-radius: 8px;
  cursor: pointer; transition: background .16s ease, box-shadow .16s ease;
}
.branch-node::before { content: ''; position: absolute; width: 6px; height: 6px; border-radius: 50%;
  background: var(--branch); top: -4px; left: calc(50% - 3px); }
.branch-node[aria-pressed=true] { border-color: var(--branch); background: color-mix(in srgb, var(--branch) 18%, #122a23);
  box-shadow: inset 0 0 0 1px var(--branch), 0 0 14px color-mix(in srgb, var(--branch), transparent 78%); }
.branch-node:hover:not(:disabled) { background: color-mix(in srgb,var(--branch) 18%,#132821); }
.branch-node:focus-visible { outline: 2px solid #fff4bc; outline-offset: 3px; }
.branch-node:disabled, .atlas-presets button:disabled { cursor: default; opacity: .7; }
.branch-icon { display: grid; place-items: center; width: 35px; height: 35px; color: var(--branch); }
.branch-icon svg { width: 28px; height: 28px; fill: none; stroke: currentColor; stroke-width: 1.6;
  stroke-linecap: round; stroke-linejoin: round; }
.branch-number { position: absolute; top: 8px; right: 9px; color: var(--branch); font: 600 .68rem Georgia,serif; }
.branch-node strong { font: 600 clamp(.93rem, 1.75vw, 1.22rem)/1.13 var(--font-display,Georgia,serif); }
.branch-hint { color: #e5d8bb; font: .72rem/1.24 system-ui; }
.atlas-reading { display: grid; grid-template-columns: minmax(0,1fr) max-content; align-items: center;
  gap: 10px 24px; padding: 15px 0 11px; border-bottom: 1px solid var(--line-soft); }
.reading-kicker { color: var(--gold); font: 750 .63rem/1.3 system-ui; letter-spacing: .14em; text-transform: uppercase; }
.atlas-reading h2 { font: 600 1.28rem/1.07 var(--font-display,Georgia,serif); margin: .25rem 0 .4rem; }
.atlas-reading p { margin: 0; max-width: 60ch; color: var(--ink-3); font-size: .83rem; }
.atlas-presets { display: grid; gap: 5px; }
.atlas-presets button { cursor: pointer; font: 650 .77rem system-ui; color: var(--ink);
  padding: 7px 10px; border: 1px solid var(--line); border-radius: 5px; background: #f8ebcc; }
.atlas-presets button[aria-pressed=true] { background: #283f31; color: #fff2ce; border-color: #283f31; }
.atlas-presets button:focus-visible { outline: 2px solid #263e30; outline-offset: 2px; }
@media (max-width: 650px) {
  .atlas-reading { grid-template-columns: 1fr; }
  .atlas-presets { display: flex; flex-wrap: wrap; }
  .branch-number { display: none; }
}
@media (prefers-reduced-motion: reduce) { .branch-node { transition: none; } }
</style>
