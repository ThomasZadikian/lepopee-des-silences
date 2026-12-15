<script setup lang="ts">
import { computed, reactive } from 'vue';
import { turnPulseMs } from './turnPulseTiming';
import type { Fighter } from './battle';
import { journalFighterName } from './battleJournal';
import { enemyPortrait } from './enemyPortraits';
import { heroPortrait } from './heroPortraits';
import { asSvgPath, profileDesigns } from './figureProfiles';

const props = defineProps<{ fighters: Fighter[]; roster: Fighter[]; round: number; activeId?: string; turnPulse?: { id: number; actorId: string } | null }>();

// Square close-ups in the same model coordinates as the fallback silhouettes.
const closeUps: Record<string, [x: number, y: number, size: number]> = {
  porteur: [-.58, -2.29, 1.16],
  mina: [-.59, -1.65, 1.04],
  'elise-canon': [-.63, -2.28, 1.22],
  'mane-canon': [-.42, -2.16, 1.12],
  thomas: [-.53, -2.43, 1.22],
  john: [-.14, -2.05, 1.13],
  wayfinder: [-.52, -2.57, 1.24],
  'veilleur-tapis': [-1.65, -2.9, 1.55],
  'veilleur-lanterne': [-1.65, -2.9, 1.55],
  majordome: [-.66, -2.99, 1.26],
  'porteur-plateau': [-.63, -2.57, 1.24],
  'sentinelle-seuil': [-1.04, -2.7, 1.49],
  'oeil-du-visionnaire': [-1.26, -2.16, 2.45],
  homoncule: [-.88, -2.46, 1.42],
  'enfant-argile': [-.78, -1.72, 1.24],
  'echo-colere': [-.98, -2.52, 1.3],
  'echo-politesse': [-1.18, -2.49, 1.43],
  'imperatrice-vipere': [-1.27, -2.96, 1.49],
  'grand-mannequin': [-.70, -2.47, 1.3],
  'training-dummy': [-.58, -2.00, 1.08],
  'training-warden': [-.79, -2.41, 1.24],
  clay: [-1.24, -1.44, 1.32],
  mask: [-.9, -2.19, 1.55],
  'unknown-enemy': [-.78, -1.84, 1.49],
};
function portrait(fighter: Fighter) {
  const ownFigure = Object.hasOwn(closeUps, fighter.figure) && (fighter.side === 'ally' || !heroPortrait(fighter.figure));
  const figure = ownFigure ? fighter.figure : fighter.side === 'ally' ? 'porteur' : 'unknown-enemy';
  const [x, y, size] = closeUps[figure]!;
  return { viewBox: `${x} ${y} ${size} ${size}`, layers: profileDesigns[figure]?.layers };
}
const failed = reactive(new Set<string>());
const tiles = computed(() => props.fighters.map(fighter => {
  const name = journalFighterName(props.roster, fighter.id) ?? fighter.name;
  const caption = fighter.figure === 'training-dummy' || fighter.figure === 'grand-mannequin'
    ? name.replace(' d’entraînement', '') : name;
  const face = (fighter.side === 'ally' ? heroPortrait(fighter.figure) : enemyPortrait(fighter.figure))?.face;
  return { fighter, icon: portrait(fighter), name, caption, face: face && !failed.has(face) ? face : undefined };
}));
</script>

<template>
  <nav class="initiative-rail" aria-label="Ordre des tours">
    <strong class="initiative-round" :aria-label="`Tour ${round}`">Tour {{ round }}</strong>
    <ol class="initiative-list">
      <li v-for="{ fighter, icon, name, caption, face } in tiles" :key="fighter.id" :data-side="fighter.side" :data-unit="fighter.id"
        :aria-current="activeId === fighter.id ? 'step' : undefined">
        <span class="initiative-name" :title="name" :aria-label="name">
          {{ caption }}
        </span>
        <span class="initiative-portrait">
          <span v-if="turnPulse?.actorId === fighter.id" :key="turnPulse.id" class="initiative-pulse"
            :style="{ '--turn-pulse-time': `${turnPulseMs}ms` }" aria-hidden="true" />
          <img v-if="face" :key="face" :src="face" alt="" decoding="async" @error="failed.add(face)" />
          <svg v-else :viewBox="icon.viewBox" aria-hidden="true">
            <path v-for="layer in icon.layers" :key="layer.name" :d="asSvgPath(layer)" :fill="layer.color" />
          </svg>
        </span>
      </li>
    </ol>
  </nav>
</template>

<style scoped>
.initiative-rail {
  --tile-size:clamp(28px,5.3dvh,46px);
  position:absolute; z-index:1; top:clamp(99px,16vh,162px); bottom:12px; left:8px;
  width:clamp(66px,6.65vw,89px); min-height:0;
  display:flex; flex-direction:column; gap:7px; padding:8px 4px; box-sizing:border-box;
  background:linear-gradient(180deg,#0d3042eb,#081e2fdb 82%,#081e2f55);
  border:1px solid #6faeaa70; border-radius:12px 12px 8px 8px;
  box-shadow:0 6px 20px #06182655; text-align:center;
}
.initiative-round { color:#ffe19e; font-size:11px; letter-spacing:.09em; text-transform:uppercase }
.initiative-list {
  margin:0; padding:2px 3px 4px; display:grid; gap:6px; list-style:none; overflow:auto;
  scrollbar-width:thin; scrollbar-color:#92c4bf #102d43; overscroll-behavior:contain;
}
.initiative-list li { display:grid; justify-items:center; gap:2px; min-width:0; --tone:#8bd5cf }
.initiative-list li[data-side='enemy'] { --tone:#eca790 }
.initiative-name {
  font:700 clamp(8px,1.55dvh,10px)/1.1 system-ui; color:#f7ecd9;
  width:100%; overflow:hidden; display:-webkit-box; -webkit-line-clamp:2; -webkit-box-orient:vertical;
}
.initiative-portrait {
  position:relative; box-sizing:border-box; width:var(--tile-size); height:var(--tile-size);
  overflow:hidden; border:1px solid var(--tone); border-radius:6px;
  background:radial-gradient(ellipse at 50% 30%,#47717a,#142a41 74%); opacity:.88;
}
.initiative-portrait svg { display:block; width:100%; height:100% }
.initiative-portrait img { display:block; width:100%; height:100%; object-fit:cover; }
li[data-side='enemy'] .initiative-portrait { background:radial-gradient(ellipse at 50% 30%,#684655,#262231 74%) }
li[aria-current='step'] .initiative-portrait { border-color:#ffe19e; box-shadow:0 0 0 1px #ffe19e,0 0 10px #ffe19e65; opacity:1 }
li[aria-current='step'] .initiative-name { color:#ffe19e }
.initiative-pulse { position:absolute; inset:0; z-index:1; pointer-events:none; opacity:0;
  background:linear-gradient(155deg,#ffeac196,#ffeac119); box-shadow:inset 0 0 0 2px #fff0c1; }
@media (prefers-reduced-motion:no-preference) {
  .initiative-pulse { animation:initiative-pulse var(--turn-pulse-time) ease-out both; }
}
@keyframes initiative-pulse { 0% { opacity:.15 } 22% { opacity:1 } 100% { opacity:0 } }
</style>
