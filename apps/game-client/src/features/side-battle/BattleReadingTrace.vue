<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';
import type { ReadingVariant } from './thomasReading';

const props = defineProps<{
  subject: BattleAnchors[string]; reader: BattleAnchors[string]; duration: number; animated: boolean; variant?: ReadingVariant;
}>();
const reduceMotion = typeof window !== 'undefined' && window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
const moving = computed(() => props.animated && !reduceMotion);
const vocabulary = {
  analyst: ['trace', 'mémoire', 'écho', 'signe', 'indice', 'ligne', 'note'],
  erudition: ['entrée', 'indice', 'marge', 'ligne', 'folio', 'note'],
  synthesis: ['preuve', 'mémoire', 'indice', 'lien', 'rapport', 'synthèse'],
} as const;
const mode = computed(() => props.variant ?? 'analyst');

const scene = computed(() => {
  const { subject, reader } = props;
  const direction = Math.sign(reader.x - subject.x) || 1;
  const from = { x: subject.x * 10, y: (subject.y * .67 + subject.feet * .33) * 6 };
  const to = { x: reader.x * 10 - direction * 11, y: (reader.y * .42 + reader.feet * .58) * 6 };
  const span = Math.hypot(to.x - from.x, to.y - from.y);
  const height = Math.min(93, Math.max(34, span * .21));
  const strands = vocabulary[mode.value].map((word, index) => {
    const start = { x: from.x, y: from.y + (index % 3 - 1) * 11 };
    const control = { x: (from.x + to.x) * .5, y: Math.min(from.y, to.y) - height + (index % 3 - 1) * 24 };
    const t = .16 + index * .109;
    const at = (u: number) => ({
      x: (1 - u) ** 2 * start.x + 2 * u * (1 - u) * control.x + u ** 2 * to.x,
      y: (1 - u) ** 2 * start.y + 2 * u * (1 - u) * control.y + u ** 2 * to.y,
    });
    const still = at(t);
    const size = index % 3 === 1 ? 17 : 13.5;
    const startSize = size * (subject.fxScale ?? 1);
    const endSize = size * (reader.fxScale ?? 1);
    return {
      word, still, startSize, endSize, stillSize: startSize * (1 - t) + endSize * t,
      begin: Math.round(props.duration * (index * .046 + .06)),
      travel: Math.round(props.duration * .64),
      path: `M${start.x} ${start.y}Q${control.x} ${control.y} ${to.x} ${to.y}`,
    };
  });
  return { from, to, strands };
});
</script>

<template>
  <svg class="reading-trace" :class="{ 'reading-trace--moving': moving }" data-analyst-reading :data-reading-variant="mode"
    viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true"
    :style="{ '--reading-time': `${duration}ms` }">
    <g class="reading-source" :transform="`translate(${scene.from.x} ${scene.from.y}) scale(${subject.fxScale ?? 1})`">
      <path d="M-25-15Q-7-21 17-17M-17-7Q-2-12 22-10M-22 3Q-6-2 14 0M-16 12Q0 6 23 8" />
      <path d="M28-20l1.5 3.5L33-15l-3.5 1.5L28-10l-1.5-3.5L23-15l3.5-1.5Z" />
    </g>
    <g v-if="mode === 'erudition'" class="reading-folios" :transform="`translate(${scene.from.x} ${scene.from.y}) scale(${subject.fxScale ?? 1})`">
      <path d="M-31-16h10v13h-10ZM17-12h11v14H17ZM-9-24h13v15H-9ZM-28-12h4m-4 3h4m18-11h7m-7 3h7m19 9h5m-5 3h5" />
    </g>
    <g v-else-if="mode === 'synthesis'" class="reading-fold" :transform="`translate(${scene.to.x} ${scene.to.y}) scale(${reader.fxScale ?? 1})`">
      <path d="M-36-14-26-19-20-5-30 0ZM23-16 34-13 30 3 19 0ZM-9-24H9V-8H-9Z" />
      <path d="M-31 6Q0 24 31 6M-32-3Q0-26 32-3" />
    </g>
    <g class="reading-book" :transform="`translate(${scene.to.x} ${scene.to.y}) scale(${reader.fxScale ?? 1})`">
      <path class="reading-book__aura" d="M-28 1Q0-19 28 1Q0 15-28 1Z" />
      <path class="reading-book__pages" d="M0-3Q-8-12-19-9l2 15Q-8 3 0 11Q8 3 17 6l2-15Q8-12 0-3v14" />
      <path class="reading-book__lines" d="M-15-6q5-1 10 3m-10 1q5-1 10 3M5-3q5-4 10-3M5 1q5-4 10-3" />
    </g>
    <g v-if="moving" class="reading-flight">
      <g v-for="line in scene.strands" :key="line.word" opacity="0">
        <animateMotion :path="line.path" :begin="`${line.begin}ms`" :dur="`${line.travel}ms`" fill="freeze" />
        <animate attributeName="opacity" values="0;1;1;0" keyTimes="0;.19;.78;1"
          :begin="`${line.begin}ms`" :dur="`${line.travel}ms`" fill="freeze" />
        <text :font-size="line.startSize">{{ line.word }}
          <animate attributeName="font-size" :from="line.startSize" :to="line.endSize"
            :begin="`${line.begin}ms`" :dur="`${line.travel}ms`" fill="freeze" />
        </text>
      </g>
    </g>
    <g class="reading-still">
      <text v-for="line in scene.strands" :key="line.word" :x="line.still.x" :y="line.still.y" :font-size="line.stillSize">{{ line.word }}</text>
    </g>
  </svg>
</template>

<style scoped>
.reading-trace { position:absolute; inset:0; width:100%; height:100%; pointer-events:none; overflow:hidden; }
.reading-source { fill:none; stroke:#d4ede1; stroke-width:1.55; stroke-linecap:round; opacity:.72; }
.reading-source path:last-child { fill:#fff4c4; stroke:none; }
.reading-book { opacity:.9; }
.reading-folios { fill:#33544855; stroke:#d4ede1; stroke-width:1.15; stroke-linejoin:round; }
.reading-fold { fill:#6c4a2d4d; stroke:#ffe4a3; stroke-width:1.45; }
[data-reading-variant='erudition'] text { fill:#e1fff0; }
[data-reading-variant='synthesis'] text { fill:#ffe4a3; }
.reading-book__aura { fill:#e0eeb640; filter:drop-shadow(0 0 6px #e6d994); }
.reading-book__pages { fill:#633f2c; stroke:#ffe5a7; stroke-width:1.7; stroke-linejoin:round; }
.reading-book__lines { fill:none; stroke:#e9dfbc; stroke-width:1.1; stroke-linecap:round; }
.reading-trace text {
  fill:#fff3cb; stroke:#342921; stroke-width:1.6; paint-order:stroke; text-anchor:middle;
  font-family:Georgia,serif; font-style:italic; font-weight:700; letter-spacing:.02em;
}
.reading-flight text:nth-child(odd) { text-shadow:0 0 4px #dce5b787; }
@media(prefers-reduced-motion:no-preference) {
  .reading-trace--moving .reading-still { display:none; }
  .reading-trace--moving .reading-source { animation:reading-source var(--reading-time) ease-out both; }
  .reading-trace--moving .reading-folios { animation:reading-source var(--reading-time) ease-out both; }
  .reading-trace--moving .reading-fold { animation:reading-book var(--reading-time) ease-out both; }
  .reading-trace--moving .reading-book { animation:reading-book var(--reading-time) ease-out both; }
}
@media(prefers-reduced-motion:reduce) { .reading-flight { display:none; } }
@keyframes reading-source { 0% { opacity:0; } 16%,38% { opacity:1; } 75%,100% { opacity:0; } }
@keyframes reading-book { 0% { opacity:.25; } 24% { opacity:.53; } 66%,89% { opacity:1; } 100% { opacity:.18; } }
</style>
