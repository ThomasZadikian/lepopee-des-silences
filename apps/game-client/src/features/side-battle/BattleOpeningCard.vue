<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import type { Fighter } from './battle';
import { faceoffDuration, rarityDuration, type EntranceRarity, type OpeningPhase } from './battleEntrance';
import { openingPortraitFit, openingPortraitSize, OPENING_PORTRAIT_OVERLAP } from './fighterVisualScale';
import TurnActorPortrait from './TurnActorPortrait.vue';

const props = defineProps<{
  phase: OpeningPhase;
  roomName: string;
  fighters: readonly Fighter[];
  featured?: { fighter: Fighter; name: string; rarity: EntranceRarity; label: string };
  motion: boolean;
}>();
const emit = defineEmits<{ skip: [] }>();
const skip = ref<HTMLButtonElement>();
onMounted(() => skip.value?.focus({ preventScroll: true }));

const ranks = { front: 0, middle: 1, back: 2 } as const;
const order = (side: Fighter['side'], direction: number) => props.fighters
  .filter(unit => unit.side === side && unit.hp > 0)
  .sort((a, b) => direction * (ranks[a.rank] - ranks[b.rank]));
const phaseMs = computed(() => props.phase === 'faceoff' ? faceoffDuration(props.motion)
  : rarityDuration(props.motion, props.featured?.rarity));
const allies = computed(() => order('ally', -1));
const enemies = computed(() => order('enemy', 1));
const sides = computed(() => [
  { key: 'ally', label: 'Ton équipe', units: allies.value },
  { key: 'enemy', label: 'Adversaires', units: enemies.value },
] as const);
const rosterFit = computed(() => {
  const { height, width } = openingPortraitFit([allies.value, enemies.value]);
  return { '--tallest-portrait': height, '--widest-roster': width, '--portrait-overlap': OPENING_PORTRAIT_OVERLAP };
});
function portraitStyle(unit: Fighter, index: number) {
  const { height, width } = openingPortraitSize(unit);
  return { '--delay': `${110 + 80 * index}ms`, '--rank': ranks[unit.rank], '--portrait-height': height, '--portrait-width': width };
}
</script>

<template>
  <div class="encounter-intro" :class="{ still: !motion }" :data-opening-phase="phase" :style="{ '--phase-ms': `${phaseMs}ms` }"
    :data-featured="phase === 'rarity' ? featured?.rarity : undefined">
    <div v-if="phase === 'faceoff'" class="opening-faceoff" :style="rosterFit">
      <span class="opening-band" aria-hidden="true" />
      <svg class="opening-lines" viewBox="0 0 1024 576" preserveAspectRatio="none" fill="none" aria-hidden="true">
        <path d="M35 83V38h57m896 45V38h-57M35 493v45h57m896-45v45h-57" />
        <path class="opening-inner" d="M49 66V52h29m897 14V52h-29M49 509v15h29m897-15v15h-29" />
      </svg>
      <div class="opening-heading" role="status" aria-live="polite">
        <span>{{ roomName }}</span>
        <svg viewBox="0 0 52 33" fill="none" aria-hidden="true">
          <path d="M26 3 39 16.5 26 30 13 16.5 26 3Z M26 10 32.5 16.5 26 23 19.5 16.5Z M1 16.5h8m34 0h8" stroke="currentColor" />
        </svg>
        <strong>Début du combat</strong>
      </div>
      <div v-for="group in sides" :key="group.key" class="opening-group" :data-side="group.key"
        role="group" :aria-label="group.label">
        <ul class="opening-roster">
          <li v-for="(unit, index) in group.units" :key="unit.id" :data-opening-unit="unit.id"
            :style="portraitStyle(unit, index)">
            <TurnActorPortrait :fighter="unit" />
            <span class="opening-sr">{{ unit.name }}</span>
          </li>
        </ul>
        <span class="opening-side-label" aria-hidden="true">{{ group.label }}</span>
      </div>
    </div>

    <div v-else-if="featured" class="opening-rarity">
      <span class="encounter-rarity-warning" aria-hidden="true" />
      <span class="opening-band" aria-hidden="true" />
      <div class="opening-focus">
        <div class="opening-focus-portrait"><TurnActorPortrait :fighter="featured.fighter" /></div>
        <div class="opening-focus-copy" role="status" aria-live="polite">
          <span>◆ &nbsp; Présence {{ featured.label.toLocaleLowerCase('fr') }}</span>
          <strong>{{ featured.name }}</strong>
        </div>
      </div>
    </div>

    <button ref="skip" type="button" class="skip-entrance" data-skip-entrance @click="emit('skip')">
      Passer l’intro <kbd aria-hidden="true">Échap</kbd>
    </button>
  </div>
</template>

<style scoped>
.encounter-intro { position:absolute; inset:0; z-index:12; overflow:hidden; color:#fff1d6; }
.opening-faceoff,.opening-rarity { position:absolute; inset:0; isolation:isolate; overflow:hidden; }
.opening-faceoff {
  container-type:size;
  background:radial-gradient(ellipse at 18% 55%,#3b91753c,transparent 45%),
    radial-gradient(ellipse at 83% 55%,#7d3c4b50,transparent 47%),
    linear-gradient(180deg,#071019e8 0%,#09182277 26%,#09141a86 54%,#0d1117d9 86%,#090f16ee);
}
.opening-lines { position:absolute; inset:0; width:100%; height:100%; stroke:#f6ce9270; pointer-events:none; }
.opening-band { position:absolute; inset-inline:0; top:50%; transform:translateY(-50%);
  height:clamp(128px,29vh,235px); pointer-events:none;
  background:
    linear-gradient(90deg,transparent 1%,color-mix(in srgb,var(--opening-accent,#ffdaa1),transparent 63%) 24% 76%,transparent 99%) top / 100% 1px no-repeat,
    linear-gradient(90deg,transparent 1%,color-mix(in srgb,var(--opening-accent,#ffdaa1),transparent 63%) 24% 76%,transparent 99%) bottom / 100% 1px no-repeat,
    linear-gradient(90deg,#0b14254d,#0c1724ee 29% 71%,#0b14254d);
  box-shadow:0 12px 35px #02050846; }
.opening-inner { stroke:#f6ce9248; }
.opening-heading { position:absolute; top:50%; left:50%; transform:translate(-50%,-50%); z-index:5; text-align:center;
  width:29%; display:grid; justify-items:center; gap:clamp(4px,1.2vh,12px); isolation:isolate;
  text-shadow:0 3px 13px #010309; }
.opening-heading > span,.opening-side-label,.opening-focus-copy > span {
  color:var(--opening-accent,#ffdaa1); font:700 clamp(9px,1vw,12px)/1.2 system-ui; letter-spacing:.28em; text-transform:uppercase;
}
.opening-heading > svg { width:clamp(27px,4vw,47px); height:clamp(16px,4vh,30px); color:#f7ce91; }
.opening-heading > strong {
  width:100%; padding:0 4px clamp(4px,1.75vh,15px);
  font:italic 400 clamp(20px,3.8vw,61px)/1.04 Georgia,serif; text-wrap:balance;
}
.opening-heading::after { content:""; width:clamp(62px,13vw,135px); height:1px;
  background:linear-gradient(90deg,transparent,#ffe1a3,transparent); }
.opening-group { position:absolute; bottom:19%; left:2%; width:34%; height:59%; display:flex; flex-direction:column; }
.opening-group[data-side=enemy] { left:auto; right:2%; --slide:60px; --opening-accent:#f1c8b7; }
.opening-group[data-side=ally] { --slide:-60px; --opening-accent:#b7ebd8; }
.opening-roster {
  --height-unit:min(calc(52cqh / var(--tallest-portrait)),calc(33cqw / var(--widest-roster)));
  width:100%; flex:1; min-height:0; padding:0; margin:0; display:flex; align-items:flex-end; justify-content:center;
  list-style:none; user-select:none;
}
.opening-roster > li { position:relative; flex:0 0 calc(var(--height-unit) * var(--portrait-width)); min-width:0;
  height:calc(var(--height-unit) * var(--portrait-height)); z-index:calc(4 - var(--rank));
  filter:drop-shadow(0 10px 10px #08080cb5); }
.opening-roster > li + li { margin-left:calc(-1 * var(--portrait-overlap) * var(--height-unit)); }
.opening-roster :deep(.turn-actor-portrait) { height:100%; }
.opening-side-label { text-align:center; width:100%; padding-top:clamp(5px,1.15vh,12px); text-shadow:0 2px 6px #000; }
.opening-sr { position:absolute; width:1px; height:1px; padding:0; overflow:hidden; clip-path:inset(50%); white-space:nowrap; }
.opening-rarity { background:radial-gradient(ellipse at 27% 55%,color-mix(in srgb,var(--opening-tint) 35%,transparent),transparent 62%),
  linear-gradient(90deg,#091928ce,#07131cef 72%,#0a1a2ed9); }
.encounter-intro[data-featured=uncommon] { --opening-tint:#68d795; --opening-accent:#c9fadb; }
.encounter-intro[data-featured=rare] { --opening-tint:#57b9ff; --opening-accent:#b9e3ff; }
.encounter-intro[data-featured=epic] { --opening-tint:#b67dff; --opening-accent:#e0bbff; }
.encounter-intro[data-featured=legendary] { --opening-tint:#ff9e4f; --opening-accent:#ffc47b; }
.encounter-intro[data-featured=chromatic] { --opening-tint:#d9b8ff; --opening-accent:#fff0d6; }
.encounter-rarity-warning { position:absolute; inset:0; pointer-events:none; opacity:.72;
  box-shadow:inset 0 0 48px color-mix(in srgb,var(--opening-tint) 55%,transparent),
    inset 0 0 0 2px color-mix(in srgb,var(--opening-accent) 56%,transparent); }
.encounter-intro[data-featured=chromatic] .encounter-rarity-warning {
  background:var(--chromatic-wheel);
  mask-image:radial-gradient(ellipse at center,transparent 58%,#0002 77%,#0008 91%,#000 100%);
}
.opening-focus { position:absolute; inset:6% 6% 8%; display:grid; grid-template-columns:minmax(0,.86fr) minmax(0,1.14fr); align-items:center; gap:3%; }
.opening-focus-portrait { height:100%; min-height:0; padding:1vh 1vw;
  filter:drop-shadow(0 0 17px color-mix(in srgb,var(--opening-tint) 47%,transparent)) drop-shadow(0 9px 10px #0008); }
.opening-focus-copy { position:relative; isolation:isolate; display:grid; gap:9px; color:#fff5e3; min-width:0;
  padding:clamp(12px,3vh,26px) clamp(8px,2vw,24px); text-shadow:0 3px 11px #020408; }
.opening-focus-copy > strong { font:400 clamp(25px,4.6vw,65px)/1.08 Georgia,serif; overflow-wrap:anywhere; text-wrap:balance; }
.skip-entrance { position:absolute; z-index:8; bottom:clamp(9px,2.4vh,22px); right:clamp(12px,3vw,34px); cursor:pointer;
  background:#121d2b; color:#fff1da; border:1px solid #a48d69; border-radius:5px; padding:6px 10px;
  font:500 12px/1.2 system-ui; }
.skip-entrance kbd { color:#f5d399; padding-left:.35em; }
.skip-entrance:focus-visible { outline:2px solid #ffe6b9; outline-offset:3px; }
@media (prefers-reduced-motion:no-preference) {
  .encounter-intro:not(.still) .opening-faceoff { animation:opening-veil var(--phase-ms) ease-in-out both; }
  .encounter-intro:not(.still) .opening-heading { animation:opening-title 490ms ease-out 180ms both; }
  .encounter-intro:not(.still) .opening-roster > li { animation:opening-lineup 640ms cubic-bezier(.15,.72,.2,1) var(--delay) both; }
  .encounter-intro:not(.still) .opening-rarity { animation:opening-veil var(--phase-ms) ease-in-out both; }
  .encounter-intro:not(.still) .opening-focus { animation:opening-title 340ms ease-out both; }
  .encounter-intro:not(.still) .encounter-rarity-warning { animation:opening-warning 1.24s ease-in-out both; }
}
@keyframes opening-veil { 0% { opacity:.35; } 11%,93% { opacity:1; } 100% { opacity:.35; } }
@keyframes opening-title { from { opacity:0; margin-top:10px; } to { opacity:1; margin-top:0; } }
@keyframes opening-lineup { from { opacity:0; transform:translateX(var(--slide)) scale(.97); } to { opacity:1; transform:none; } }
@keyframes opening-warning { 0% { opacity:.24; } 27% { opacity:1; } 53% { opacity:.4; } 80% { opacity:.92; } 100% { opacity:.72; } }
</style>
