<script setup lang="ts">
import { computed, useId } from 'vue';
import SkillImpactArtwork from './SkillImpactArtwork.vue';
import type { BattleAnchors } from './formation';
import { spellAnimationMs } from './poses';
import { heroicGlyphs, talentStageDuration, type TalentStageCue } from './talentStageEffects';

const props = defineProps<{
  cue: TalentStageCue;
  point: BattleAnchors[string];
  animated: boolean;
  row?: BattleAnchors[string][];
  trailFrom?: BattleAnchors[string];
}>();
const gradientId = useId();
const style = computed(() => ({
  '--fx-x': `${props.point.groundX}%`,
  '--fx-feet': `${props.point.feet}%`,
  '--fx-center': `${(props.point.y + props.point.feet) / 2}%`,
  '--fx-width': `${Math.min(28, Math.max(12, (props.point.width ?? 7) * 1.65))}%`,
  '--fx-duration': `${talentStageDuration(props.cue)}ms`,
  '--slab-duration': `${spellAnimationMs(570)}ms`,
}));

const oathArc = computed(() => {
  const anchors = (props.row?.length ? props.row : [props.point]).slice().sort((a, b) => b.feet - a.feet);
  const a = anchors[0], b = anchors.at(-1)!;
  const x = a.groundX * 10, y = (a.y + a.feet) * 3;
  const x2 = b.groundX * 10, y2 = (b.y + b.feet) * 3;
  return {
    blade: `M${x - 99} ${y + 61} Q${x + 86} ${y + 26} ${x2 + 117} ${y2 - 60} Q${x2 + 41} ${y2 + 2} ${x - 99} ${y + 61}Z`,
    trail: `M${x - 112} ${y + 76} Q${x + 69} ${y + 48} ${x2 + 135} ${y2 - 53}`,
  };
});

// Deliberately deterministic: the same hit has the same silhouette in a replay.
const embers = Array.from({ length: 11 }, (_, i) => {
  const angle = (i * 2 * Math.PI) / 11 + (i % 3) * .063;
  const radius = 64 + (i * 13) % 39;
  return { angle: angle * 180 / Math.PI, ray: 15 + (i * 3) % 22,
    x: Math.cos(angle) * radius, y: Math.sin(angle) * radius };
});
const clockMarks = Array.from({ length: 12 }, (_, i) => i * 30);
const slabs = [
  { path: 'M-98 5-84-12-52-14-58 5Z', x: -67, y: -7, turn: -38 },
  { path: 'M56 5 52-14 84-12 98 5Z', x: 60, y: -32, turn: 28 },
  { path: 'M-88-12-82-47-58-52-54-16Z', x: -47, y: 29, turn: 34 },
  { path: 'M54-16 58-52 82-47 88-12Z', x: 39, y: 17, turn: -45 },
  { path: 'M-81-49-75-84-52-89-59-53Z', x: -86, y: -39, turn: -24 },
  { path: 'M59-53 52-89 75-84 81-49Z', x: 54, y: -48, turn: 43 },
  { path: 'M-74-86-65-119-43-121-51-91Z', x: -42, y: -65, turn: 53 },
  { path: 'M51-91 43-121 65-119 74-86Z', x: 77, y: -32, turn: -43 },
  { path: 'M-65-121Q-53-143-17-149L-11-132Q-33-130-43-123Z', x: -37, y: -44, turn: -37 },
  { path: 'M43-123Q33-130 11-132L17-149Q53-143 65-121Z', x: 40, y: -44, turn: 38 },
  { path: 'M-19-150 0-160 19-150 11-132 0-127-11-132Z', x: 11, y: -75, turn: 48 },
];
const glyphs = {
  'compassion-heal': 'M0-17V17M-17 0H17M0-23Q17-17 17 0T0 23Q-17 17-17 0T0-23Z',
  'compassion-damage': 'M-19 14-7-10-10 5 5-19 3 0 18-11 13 9 23 3 13 19 2 15-3 24Z',
  vengeance: 'M-22 8-14-10 0-19 14-10 22 8 0 19ZM-8-3 0 5 8-3M0-12v22',
  pity: 'M-21-19 18 17M-14-23l-9 10m37 30 9-9M-14 17 17-17M-18 12l8 9',
  'brotherly-love': 'M0-21 17-14V3Q15 16 0 22-15 16-17 3V-14ZM0-12v25m-8-12H8',
} as const;
const slabStyle = (item: typeof slabs[number], index: number) => ({
  '--dx': `${item.x}px`, '--dy': `${item.y}px`, '--turn': `${item.turn}deg`, '--slab-delay': `${spellAnimationMs(index * 24)}ms`,
});
</script>

<template>
  <div class="talent-stage-fx" :class="{ animated }" :style="style" :data-talent-fx="cue.kind"
    :data-fx-anchor="cue.anchorId" :data-fx-variant="'variant' in cue ? cue.variant : undefined" aria-hidden="true">
    <svg v-if="cue.kind === 'bomb'" class="bomb-geometry" viewBox="-110 -110 220 220">
      <g class="bomb-smoke">
        <path d="M-77-7-68-33-45-37-29-65-8-56 12-65 30-45 54-41 64-20 83-12 73 17 61 24 55 56 24 58 8 78-20 65-47 68-55 40-76 25Z" />
        <path d="M-89 12-51-44-31-27-6-94 18-56 54-71 55-40 96-45 77-16 99 5 66 27 68 70 35 65 21 91-14 75-40 89-50 47-90 38Z" />
      </g>
      <g class="bomb-wave">
        <path d="M-86 0Q-81-45-27-59Q21-75 61-45Q94-22 87 13Q75 46 41 59Q-4 82-52 52Q-92 32-86 0Z" />
        <path d="M-73-27-80-9M48-64l19 11M73 33 55 49M-59 46l23 16" />
      </g>
      <g class="bomb-core">
        <path d="M-46 6-29-10-37-41-12-26 5-53 14-20 42-31 31-4 55 8 27 17 29 43 2 28-24 47-22 22-48 18Z" />
        <path d="M-28 4-15-6-18-22-5-14 5-30 12-13 29-20 18-1 35 8 14 13 13 27 0 15-15 28-12 11Z" />
      </g>
      <g v-for="spark in embers" :key="spark.angle" class="ember-step"
        :style="{ '--dx': `${spark.x}px`, '--dy': `${spark.y}px` }">
        <path :transform="`rotate(${spark.angle})`" :d="`M0-3 ${spark.ray} 0 0 3-5 0Z`" />
      </g>
    </svg>

    <template v-else-if="cue.kind === 'last-oath'">
      <span class="oath-vignette" />
      <svg class="room-geometry oath-geometry" viewBox="0 0 1000 600" preserveAspectRatio="none">
        <defs>
          <linearGradient :id="gradientId" x1="0%" y1="100%" x2="100%" y2="0%">
            <stop offset="0%" stop-color="#f77838" stop-opacity="0" />
            <stop offset="42%" stop-color="#ffbb65" />
            <stop offset="81%" stop-color="#fff5c9" />
            <stop offset="100%" stop-color="#fff3d4" stop-opacity="0" />
          </linearGradient>
        </defs>
        <path class="oath-trail" :d="oathArc.trail" pathLength="100" />
        <path class="oath-blade" :d="oathArc.blade" :fill="`url(#${gradientId})`" />
        <g v-for="(slot, i) in row" :key="i" :transform="`translate(${slot.groundX * 10} ${(slot.y + slot.feet) * 3})`">
          <path class="oath-embers" d="M-20 13-38 19-24 8ZM12 3 26-11 20 4ZM-7-11-18-29-11-9ZM39 9 63 2 41 13Z" />
        </g>
      </svg>
    </template>

    <svg v-else-if="cue.kind === 'judgement'" class="room-geometry judgement-geometry"
      viewBox="0 0 1000 600" preserveAspectRatio="none">
      <defs>
        <radialGradient :id="gradientId">
          <stop offset="60%" stop-color="#36c478" stop-opacity="0" />
          <stop offset="88%" stop-color="#4ee6a1" stop-opacity=".24" />
          <stop offset="96%" stop-color="#a1ffd1" stop-opacity=".82" />
          <stop offset="100%" stop-color="#5aefa4" stop-opacity="0" />
        </radialGradient>
      </defs>
      <g :transform="`translate(${point.groundX * 10} ${point.feet * 6})`">
        <g class="judgement-origin">
          <ellipse rx="34" ry="15" />
          <path d="M-54-4-42-10m82 0L53-4M-16-16-2-29l18 13M-24 10-18 17m40-4 4-7" />
        </g>
        <g class="judgement-wave">
          <ellipse rx="870" ry="455" :fill="`url(#${gradientId})`" />
          <ellipse rx="830" ry="431" class="judgement-rim" />
          <ellipse rx="735" ry="392" class="judgement-trail" />
          <path class="judgement-trail" d="M793-168Q837-79 828 18M750 178Q669 267 544 324M568-318Q675-267 726-221" />
          <circle v-for="angle in clockMarks" :key="angle" class="judgement-spark" cy="-390"
            :r="angle % 60 === 0 ? 8 : 5" :transform="`scale(1.85 1) rotate(${angle})`" />
        </g>
      </g>
    </svg>

    <template v-else-if="cue.kind === 'the-world'">
      <span class="time-wash" />
      <svg class="room-geometry time-geometry" viewBox="0 0 1000 600" preserveAspectRatio="none">
        <path class="time-band time-band-a" d="M-50 114C173-22 283 290 522 179S821 48 1040 196L1040 221C826 67 749 88 526 206S199 15-50 143Z" />
        <path class="time-band time-band-b" d="M-50 360C173 205 283 572 522 456S821 330 1040 476L1040 505C826 351 749 363 526 484S199 247-50 406Z" />
        <g :transform="`translate(${point.groundX * 10} ${point.feet * 6})`">
          <g class="time-dial">
            <ellipse rx="156" ry="111" />
            <ellipse rx="129" ry="92" />
            <g transform="scale(1 .72)">
              <path v-for="angle in clockMarks" :key="angle" d="M0-156v14" :transform="`rotate(${angle})`" />
              <path class="time-hand" d="M0-110V0l61 39M-4 0h8M0-4v8" />
            </g>
          </g>
        </g>
      </svg>
    </template>

    <template v-else-if="cue.kind === 'heroic-accent'">
      <svg v-if="trailFrom" class="room-geometry heroic-trail" viewBox="0 0 1000 600" preserveAspectRatio="none"
        :style="{ '--heroic-color': heroicGlyphs[cue.variant].color }">
        <path pathLength="100" :d="`M${trailFrom.groundX * 10} ${trailFrom.feet * 6} Q${(trailFrom.groundX + point.groundX) * 5} ${(trailFrom.feet + point.feet) * 3 - 25} ${point.groundX * 10} ${point.feet * 6}`" />
      </svg>
      <svg class="heroic-glyph" :data-heroic-glyph="cue.variant"
        viewBox="-42 -34 84 68" :style="{ '--heroic-color': heroicGlyphs[cue.variant].color }">
        <path :d="heroicGlyphs[cue.variant].path" />
      </svg>
    </template>

    <template v-else-if="cue.kind === 'glyph'">
      <SkillImpactArtwork :variant="cue.variant === 'compassion-heal' ? 'mend'
        : cue.variant === 'brotherly-love' ? 'ward' : cue.variant === 'pity' ? 'flare' : 'ash'"
        :point="point" :duration="talentStageDuration(cue)" :animated="animated" />
      <svg class="minor-glyph" viewBox="-28 -28 56 56"><path :d="glyphs[cue.variant]" /></svg>
    </template>

    <SkillImpactArtwork v-else-if="cue.kind === 'skill-art'" :variant="cue.variant" :point="point"
      :trail-from="trailFrom" :duration="talentStageDuration(cue)" :animated="animated" />

    <svg v-else class="restore-geometry" viewBox="-111 -167 222 183">
      <ellipse class="restore-floor" cy="3" rx="99" ry="10" />
      <path class="restore-outline" d="M-97 5-64-122Q-52-151 0-161 52-151 64-122L97 5M-50-3-40-116Q-30-137 0-140 30-137 40-116L50-3" />
      <path v-for="(slab, i) in slabs" :key="slab.path" :d="slab.path" :style="slabStyle(slab, i)"
        class="restore-slab" :class="{ 'restore-vein': i % 2, 'restore-key': i === 10 }" />
    </svg>
  </div>
</template>

<style scoped>
.talent-stage-fx { position:absolute; inset:0; z-index:8; pointer-events:none; }
 .heroic-trail path { fill:none; stroke:var(--heroic-color); stroke-width:2.5;
  filter:drop-shadow(0 0 4px var(--heroic-color)); }
.animated .heroic-trail path { stroke-dasharray:100; animation:heroic-trail var(--fx-duration) ease-out both; }
@keyframes heroic-trail { 0% { opacity:0; stroke-dashoffset:100; } 45%,70% { opacity:.9; stroke-dashoffset:0; }
  100% { opacity:0; stroke-dashoffset:0; } }
.heroic-glyph { color:var(--heroic-color); position:absolute; width:clamp(50px,8%,110px); left:var(--fx-x);
  top:var(--fx-center); transform:translate(-50%,-50%); overflow:visible; stroke:currentColor; stroke-width:2;
  fill:none; stroke-linejoin:round; stroke-linecap:round; filter:drop-shadow(0 0 4px currentColor); opacity:.92; }
.animated .heroic-glyph { animation:heroic-sigil var(--fx-duration) ease-out both; }
.heroic-glyph[data-heroic-glyph='HeroicMobile'], .heroic-glyph[data-heroic-glyph='HeroicAnchor'],
.heroic-glyph[data-heroic-glyph='HeroicWave'] { top:var(--fx-feet); }
@keyframes heroic-sigil { 0% { opacity:0; transform:translate(-50%,-50%) scale(.65); } 25%,62% { opacity:1; }
  100% { opacity:0; transform:translate(-50%,-55%) scale(1.19); } }
.oath-vignette { position:absolute; inset:0; background:radial-gradient(ellipse at 60% 55%, #190e1622 10%, #130b16a3 67%, #0c0811db 100%); opacity:.65; }
.oath-blade { stroke:#ffe9a7; stroke-width:1.9; filter:drop-shadow(0 0 5px #ff8e4e); }
.oath-trail { fill:none; stroke:#d9593d; stroke-width:2.5; opacity:.8; }
.oath-embers { fill:#ffda8b; }
.animated .oath-vignette { animation:oath-dim var(--fx-duration) ease-in-out both; }
.animated .oath-blade, .animated .oath-embers { animation:oath-edge var(--fx-duration) ease-out both; }
.animated .oath-trail { stroke-dasharray:100; animation:oath-trail var(--fx-duration) ease-out both; }
@keyframes oath-dim { 0%,100% { opacity:0; } 23%,64% { opacity:.9; } }
@keyframes oath-edge { 0%,47%,100% { opacity:0; } 52%,65% { opacity:1; } }
@keyframes oath-trail { 0%,47% { stroke-dashoffset:100; opacity:0; } 58% { stroke-dashoffset:0; opacity:1; } 100% { stroke-dashoffset:0; opacity:0; } }
.room-geometry { position:absolute; inset:0; width:100%; height:100%; overflow:hidden; }
.bomb-geometry,.restore-geometry { position:absolute; overflow:visible; left:var(--fx-x); }
.bomb-geometry { width:clamp(115px,16%,232px); top:var(--fx-center); transform:translate(-50%,-50%); }
.talent-stage-fx[data-fx-variant='spread'] .bomb-geometry { width:clamp(92px,12%,170px); }
.talent-stage-fx[data-fx-variant='miniature'] .bomb-geometry { width:clamp(120px,17%,240px); }
.bomb-smoke { fill:#502741; opacity:.5; }
.bomb-smoke path + path { fill:#873850; }
.bomb-wave { stroke:#fa91b9; stroke-width:2.5; fill:none; }
.bomb-core { fill:#ff996d; stroke:#ffce96; stroke-width:1.75; }
.bomb-core path + path { fill:#ffe4ae; }
.ember-step { fill:#ffd19b; }
.ember-step:nth-of-type(even) { fill:#ff859f; }
.talent-stage-fx[data-fx-variant='spread'] .bomb-wave { stroke:#ffc878; }
.talent-stage-fx[data-fx-variant='miniature'] .bomb-wave { stroke:#e7adff; stroke-width:4; }
.bomb-core,.bomb-wave,.bomb-smoke,.judgement-origin,.judgement-wave,.time-dial {
  transform-box:fill-box;
  transform-origin:center;
}
.animated .bomb-core { animation:blast-core var(--fx-duration) ease-out both; }
.animated .bomb-smoke { animation:blast-smoke var(--fx-duration) ease-out both; }
.animated .bomb-wave { animation:blast-wave var(--fx-duration) ease-out both; }
.ember-step { transform:translate(calc(var(--dx) * .60), calc(var(--dy) * .60)); }
.animated .ember-step { animation:blast-ember var(--fx-duration) ease-out both; }
@keyframes blast-core { 0% { opacity:.55; scale:.22; } 14% { opacity:1; scale:1; } 48% { opacity:.45; } 72%,100% { opacity:0; scale:1.18; } }
@keyframes blast-smoke { 0% { opacity:.3; scale:.3; } 35% { opacity:.76; scale:.88; } 100% { opacity:0; scale:1.16; } }
@keyframes blast-wave { 0% { opacity:.84; scale:.16; } 43% { opacity:1; } 100% { opacity:0; scale:1.15; } }
@keyframes blast-ember { 0% { opacity:0; transform:translate(0,0) scale(.5); } 16% { opacity:1; } 65% { opacity:.66; } 100% { opacity:0; transform:translate(var(--dx),var(--dy)) scale(.55); } }

.judgement-origin { fill:#2da57540; stroke:#a2ffb6; stroke-width:2; }
.judgement-origin path { fill:none; }
.judgement-wave { opacity:.62; }
.judgement-rim { fill:none; stroke:#a8ffcb; stroke-width:4.5; filter:drop-shadow(0 0 6px #64e7a9); }
.judgement-spark { fill:#bdffd0; opacity:.83; }
.judgement-trail { fill:none; stroke:#57ffb1; stroke-width:2; opacity:.7; }
.animated .judgement-origin { animation:judgement-wake var(--fx-duration) ease-out both; }
.animated .judgement-wave { animation:judgement-wave var(--fx-duration) linear both; }
@keyframes judgement-wake { 0% { opacity:0; scale:.6; } 18% { opacity:1; scale:1; } 75%,100% { opacity:0; scale:2; } }
@keyframes judgement-wave { 0% { opacity:0; scale:.018; } 13% { opacity:.86; } 59% { opacity:.95; scale:1.24; } 100% { opacity:0; scale:1.6; } }

.time-wash { position:absolute; inset:0; background:radial-gradient(ellipse at var(--fx-x) var(--fx-feet), #e5dcff26 0,#4755a458 47%,#17112b94 100%); }
.time-band { fill:#b4adf2; opacity:.22; }
.time-dial { fill:none; stroke:#d4cbff; stroke-width:2.5; opacity:.75; }
.time-dial ellipse:nth-child(2) { stroke:#927faa; stroke-dasharray:4 9; }
.time-hand { stroke:#fff1b6; stroke-width:4; stroke-linecap:round; }
.animated .time-wash { animation:world-wash var(--fx-duration) ease-in-out both; }
.animated .time-band-a { animation:world-band var(--fx-duration) ease-in-out both; }
.animated .time-band-b { animation:world-band var(--fx-duration) ease-in-out reverse both; }
.animated .time-dial { animation:world-dial var(--fx-duration) ease-out both; }
@keyframes world-wash { 0%,100% { opacity:0; } 36%,73% { opacity:1; } }
@keyframes world-band { 0%,100% { opacity:0; transform:translate(-16%,-19%) skewY(-11deg); } 52%,74% { opacity:.29; transform:translate(0,0) skewY(0); } }
@keyframes world-dial { 0% { opacity:0; transform:rotate(-30deg) scale(.42); } 52%,78% { opacity:.85; transform:rotate(0) scale(1.15); } 100% { opacity:0; transform:rotate(0) scale(1.23); } }

.minor-glyph {
  position:absolute; width:clamp(35px,5%,76px); left:var(--fx-x); top:var(--fx-center); transform:translate(-50%,-50%);
  fill:#205d3b44; stroke:#a6f6c3; stroke-width:1.55; stroke-linecap:round; stroke-linejoin:round;
}
[data-fx-variant='compassion-damage'] .minor-glyph,[data-fx-variant='vengeance'] .minor-glyph { fill:#73273f65; stroke:#ff9eae; }
[data-fx-variant='pity'] .minor-glyph { fill:none; stroke:#ffbe8d; stroke-width:2.1; }
.animated .minor-glyph { animation:talent-glyph var(--fx-duration) ease-out both; }
@keyframes talent-glyph { 0% { opacity:0; scale:.52; } 24% { opacity:1; scale:1; } 75% { opacity:.63; } 100% { opacity:0; scale:1.18; } }

.restore-geometry { width:var(--fx-width); top:var(--fx-feet); transform:translate(-50%,-90%); }
.restore-floor { fill:#227d6552; stroke:#a5ffe9; stroke-width:1.75; }
.restore-outline { fill:none; stroke:#bfffe8; stroke-width:1.35; opacity:.8; }
.restore-slab { fill:#365473e8; stroke:#abe6e6; stroke-width:1.5; stroke-linejoin:round; }
.restore-vein { fill:#557e89eb; }
.restore-key { fill:#a5e5cabd; }
.animated .restore-slab { transform-box:fill-box; transform-origin:center;
  animation:restore-assembly var(--slab-duration) cubic-bezier(.15,.55,.22,1) var(--slab-delay) both; }
.animated .restore-geometry { animation:restore-reveal var(--fx-duration) ease-out both; }
.animated .restore-outline { animation:restore-outline var(--fx-duration) ease-out both; }
@keyframes restore-assembly {
  0% { opacity:0; transform:translate(var(--dx),var(--dy)) rotate(var(--turn)) scale(.68); }
  24% { opacity:.85; } 100% { opacity:1; transform:none; }
}
@keyframes restore-reveal { 0% { opacity:.38; } 15%,78% { opacity:1; } 100% { opacity:0; } }
@keyframes restore-outline { 0%,50% { opacity:0; } 76% { opacity:.83; } 100% { opacity:.48; } }
@media (prefers-reduced-motion: reduce) {
  .talent-stage-fx.animated * { animation:none; }
}
</style>
