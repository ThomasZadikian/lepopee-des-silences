<script setup lang="ts">
import { computed, useId } from 'vue';

const props = withDefaults(defineProps<{
  phase: 'cast' | 'distortion' | 'wave';
  sourceX?: number;
  sourceY?: number;
  motion?: boolean;
  painted?: boolean;
  step?: number;
}>(), { motion: true, step: 0 });

const id = useId();
const source = computed(() => ({
  x: (props.sourceX ?? (props.phase === 'wave' ? 38 : 71)) * 10,
  y: (props.sourceY ?? (props.phase === 'wave' ? 55 : 35)) * 6,
}));
const book = { x: 500, y: 272 };
const glyphs = Array.from('LECTUM∷·∞');
const travel = computed(() => {
  const { x, y } = source.value;
  return `M ${x} ${y} Q ${(x + book.x) / 2} ${Math.min(y, book.y) - 74} ${book.x} ${book.y + 3}`;
});
</script>

<template>
  <div class="rewrite" :class="['rewrite--' + phase, { 'rewrite--still': !motion }]"
    :data-himlit-rewrite="phase" aria-hidden="true">
    <i class="rewrite__veil" />
    <svg class="rewrite__scene" viewBox="0 0 1000 600" preserveAspectRatio="none">
      <defs>
        <linearGradient :id="id + '-ink'" x1="0" x2="1" y1="0" y2="1">
          <stop stop-color="#fbe8b6" />
          <stop offset=".42" stop-color="#eaa19c" />
          <stop offset=".75" stop-color="#ae7be5" />
          <stop offset="1" stop-color="#70d3cd" />
        </linearGradient>
        <linearGradient :id="id + '-paper'" x1="0" x2="1" y1="0" y2="1">
          <stop stop-color="#fff0bd" />
          <stop offset=".62" stop-color="#e0b778" />
          <stop offset="1" stop-color="#76525f" />
        </linearGradient>
        <radialGradient :id="id + '-halo'">
          <stop stop-color="#f8c3a2" stop-opacity=".48" />
          <stop offset=".38" stop-color="#9f61b0" stop-opacity=".25" />
          <stop offset="1" stop-color="#392953" stop-opacity="0" />
        </radialGradient>
      </defs>

      <g v-if="(phase === 'cast' || phase === 'distortion') && !painted" :transform="`translate(${book.x} ${book.y})`">
        <g class="rewrite__book">
          <ellipse rx="186" ry="110" :fill="`url(#${id}-halo)`" />
          <ellipse rx="93" ry="41" fill="none" stroke="#f3a5bf" stroke-opacity=".53" stroke-width="1" />
          <ellipse rx="108" ry="53" fill="none" stroke="#dda877" stroke-opacity=".52" stroke-width="1.25" stroke-dasharray="2 7" />
          <path d="M-65 -24 Q-32 -36 0 -12 Q35 -35 64 -19 L59 25 Q23 19 0 44 Q-29 24 -64 28Z" fill="#211626" stroke="#c58f68" stroke-width="3" />
          <path d="M-63 -25 Q-25 -37 0 -12 L0 37 Q-26 16 -61 21Z M0 -12 Q27 -38 63 -24 L59 19 Q24 18 0 37Z"
            :fill="`url(#${id}-paper)`" stroke="#f3d9a1" stroke-width="1.15" />
          <path d="M-54 -18 Q-28 -22 -12 -9 M-50 -9 Q-30 -13 -10 1 M-49 1 Q-26 -1 -11 11 M-48 12 Q-24 10 -11 21
                   M12 -10 Q34 -22 52 -17 M12 0 Q33 -13 50 -11 M11 10 Q33 -2 48 -2 M11 20 Q31 7 47 7"
            fill="none" stroke="#5b394b" stroke-width="1.5" stroke-linecap="round" />
          <path d="M1 34 L4 54 L10 45 L15 49 L10 29" fill="#a24760" />
        </g>
      </g>

      <g v-if="phase === 'cast'">
        <path class="rewrite__stream" :d="travel" fill="none" stroke="#f6c3a9"
          stroke-width="1.2" stroke-dasharray="2 8" />
        <circle :cx="source.x" :cy="source.y" r="13" :fill="`url(#${id}-halo)`" />
        <text v-for="(glyph, index) in glyphs" :key="index" class="rewrite__glyph"
          :style="{ animationDelay: `${index * 0.095}s`, offsetPath: `path('${travel}')` }"
          :font-size="13 + index % 4" text-anchor="middle" fill="#fff1d0">{{ glyph }}</text>
      </g>

      <g v-if="phase === 'distortion'" :key="step" transform="translate(500 300)">
        <g class="rewrite__distortion" data-rewrite-shift="">
          <ellipse v-for="(radius, index) in painted ? [323, 400] : [106, 175, 244, 323, 400]" :key="radius"
            :rx="radius" :ry="radius * .55" :transform="`rotate(${(index - 2) * 11})`"
            fill="none" :stroke="`url(#${id}-ink)`" :stroke-width="index % 2 ? 3 : 1.5" />
        </g>
      </g>

      <g v-if="phase === 'wave' && !painted" :transform="`translate(${source.x} ${source.y})`">
        <g class="rewrite__wave">
          <ellipse rx="750" ry="392" :fill="`url(#${id}-halo)`" opacity=".8" />
          <ellipse rx="750" ry="392" fill="none" stroke="#ffe8b7" stroke-width="9" />
          <ellipse rx="685" ry="354" fill="none" stroke="#df81ae" stroke-width="3" />
          <ellipse rx="795" ry="418" fill="none" :stroke="`url(#${id}-ink)`" stroke-width="5" />
        </g>
      </g>
    </svg>
  </div>
</template>

<style scoped>
.rewrite {
  position: absolute;
  inset: 0;
  overflow: hidden;
  pointer-events: none;
  z-index: 6;
  isolation: isolate;
}

.rewrite__scene, .rewrite__veil {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
}

.rewrite__veil {
  background: radial-gradient(ellipse at 50% 46%, transparent 16%, #1c13387a 67%, #150c22ac);
  opacity: .8;
  animation: rewrite-in 550ms ease-out both;
}

.rewrite--distortion .rewrite__veil {
  background: radial-gradient(ellipse at 49% 46%, transparent 12%, #712d6c44 50%, #1c305d88);
  backdrop-filter: hue-rotate(26deg) saturate(1.38);
}

.rewrite--wave .rewrite__veil { display: none; }

.rewrite__book { animation: rewrite-book 950ms cubic-bezier(.12, .72, .3, 1) both; }
.rewrite__stream { opacity: .58; animation: rewrite-in 750ms 220ms ease-out both; }
.rewrite__glyph {
  font: 600 16px Georgia, serif;
  opacity: 0;
  offset-rotate: 0deg;
  offset-distance: 0%;
  animation: rewrite-glyph 1500ms linear both;
  filter: drop-shadow(0 0 3px #ef9eb7);
}
.rewrite__distortion {
  mix-blend-mode: screen;
  animation: rewrite-distortion 370ms cubic-bezier(.2, .55, .4, 1) both;
}
.rewrite__wave {
  mix-blend-mode: screen;
  animation: rewrite-wave 800ms cubic-bezier(.12, .55, .35, 1) both;
  filter: drop-shadow(0 0 13px #d977ae);
}
@keyframes rewrite-in { from { opacity: 0; } }
@keyframes rewrite-book {
  from { transform: translateY(36px) scale(.72); opacity: 0; }
}
@keyframes rewrite-glyph {
  0% { opacity: 0; offset-distance: 0%; }
  20%, 72% { opacity: 1; }
  100% { opacity: 0; offset-distance: 100%; }
}
@keyframes rewrite-distortion {
  from { transform: scale(.58) rotate(-8deg) skewX(8deg); opacity: .16; }
  32% { opacity: .8; }
  to { transform: scale(1.36) rotate(7deg); opacity: 0; }
}
@keyframes rewrite-wave {
  from { transform: scale(.06); opacity: 1; }
  55% { opacity: .88; }
  to { transform: scale(1.45); opacity: 0; }
}
.rewrite--still .rewrite__veil, .rewrite--still .rewrite__book, .rewrite--still .rewrite__stream,
.rewrite--still .rewrite__distortion, .rewrite--still .rewrite__wave { animation: none; }
.rewrite--still .rewrite__glyph { display: none; }
.rewrite--still .rewrite__distortion, .rewrite--still .rewrite__wave { opacity: .33; }
@media (prefers-reduced-motion: reduce) {
  .rewrite__veil, .rewrite__book, .rewrite__stream, .rewrite__distortion, .rewrite__wave { animation: none; }
  .rewrite__glyph { display: none; }
  .rewrite__distortion, .rewrite__wave { opacity: .33; }
}
</style>
