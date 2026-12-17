<script setup lang="ts">
import { computed, reactive } from 'vue';
import type { Fighter } from './battle';
import { journalFighterName } from './battleJournal';
import { enemyNameRarityAttrs } from './battleRarity';
import './battlePalette.css';
import { enemyPortrait } from './enemyPortraits';
import { heroPortrait } from './heroPortraits';
import { asSvgPath, profileDesigns } from './figureProfiles';

const props = defineProps<{ fighters: Fighter[]; roster: Fighter[]; round: number; activeId?: string;
  canInspect?: boolean; inspectable?: ReadonlySet<string> }>();
const emit = defineEmits<{ inspect: [id: string] }>();
const mayInspect = (fighter: Fighter) => props.canInspect && (fighter.side === 'ally' || props.inspectable?.has(fighter.id));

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
    <ol class="initiative-list">
      <li v-for="{ fighter, icon, name, caption, face } in tiles" :key="fighter.id" :data-side="fighter.side" :data-unit="fighter.id"
        :aria-current="activeId === fighter.id ? 'step' : undefined">
        <span class="initiative-name" :title="name" :aria-label="name">
          <span data-battle-rarity-name v-bind="fighter.side === 'enemy' ? enemyNameRarityAttrs(fighter.rarity) : undefined">{{ caption }}</span>
        </span>
        <component :is="mayInspect(fighter) ? 'button' : 'span'" class="initiative-portrait"
          :type="mayInspect(fighter) ? 'button' : undefined"
          :aria-label="mayInspect(fighter) ? 'Fiche : ' + name : undefined"
          @click="mayInspect(fighter) && emit('inspect', fighter.id)">
          <img v-if="face" :key="face" :src="face" alt="" decoding="async" @error="failed.add(face)" />
          <svg v-else :viewBox="icon.viewBox" aria-hidden="true">
            <path v-for="layer in icon.layers" :key="layer.name" :d="asSvgPath(layer)" :fill="layer.color" />
          </svg>
        </component>
      </li>
    </ol>
    <strong class="initiative-round" :aria-label="`Tour ${round}`">Tour {{ round }}</strong>
  </nav>
</template>

<style scoped>
.initiative-rail {
  --tile-size:clamp(29px,5.9dvh,63px);
  position:absolute; z-index:3; top:clamp(12px,2.4vh,24px); left:50%; translate:-50% 0;
  display:flex; flex-direction:column; align-items:center; text-align:center;
}
.initiative-round {
  margin-top:3px; padding:2px 12px; color:#edc382; background:#14101fdb; border:1px solid #d6ad7150; border-radius:3px;
  font:750 clamp(9px,.85vw,12px)/1.2 system-ui; letter-spacing:.18em; text-transform:uppercase;
}
.initiative-list {
  margin:0; padding:4px 8px 8px; display:flex; align-items:center; gap:clamp(4px,.9vw,15px); list-style:none;
}
.initiative-list li { position:relative; display:grid; justify-items:center; gap:2px; min-width:0; --tone:#9ed0e6 }
.initiative-list li[data-side='enemy'] { --tone:#f2ad98 }
.initiative-name {
  position:absolute; z-index:2; left:50%; bottom:100%; translate:-50% -3px; white-space:nowrap; padding:3px 6px;
  opacity:0; pointer-events:none; background:#14101f; color:#f7ecd9; border-radius:3px;
  font:700 clamp(8px,1.55dvh,11px)/1.1 system-ui;
}
li:is(:hover,:focus-within) .initiative-name { opacity:1; }
.initiative-portrait {
  position:relative; padding:0; display:block; box-sizing:border-box; width:var(--tile-size); height:var(--tile-size);
  overflow:hidden; border:1px solid var(--tone); border-radius:50%;
  background:radial-gradient(ellipse at 50% 30%,#47717a,#142a41 74%); opacity:.94;
}
button.initiative-portrait { cursor:pointer; }
button.initiative-portrait:focus-visible { outline:2px solid #fff4bc; outline-offset:3px; }
li[aria-current='step'] .initiative-portrait { width:calc(var(--tile-size) * 1.16); height:calc(var(--tile-size) * 1.16); }
li[aria-current='step']::after { content:'◆'; position:absolute; bottom:-12px; color:#ffda8b; font-size:12px; }
@media (max-width:950px) { .initiative-rail { top:48px; --tile-size:clamp(26px,5.8dvh,44px); } }
.initiative-portrait svg { display:block; width:100%; height:100% }
.initiative-portrait img { display:block; width:100%; height:100%; object-fit:cover; }
li[data-side='enemy'] .initiative-portrait { background:radial-gradient(ellipse at 50% 30%,#684655,#262231 74%) }
li[aria-current='step'] .initiative-portrait { border-color:#ffe19e; box-shadow:0 0 0 1px #ffe19e,0 0 10px #ffe19e65; opacity:1 }
li[aria-current='step'] .initiative-name { color:#ffe19e }
</style>
