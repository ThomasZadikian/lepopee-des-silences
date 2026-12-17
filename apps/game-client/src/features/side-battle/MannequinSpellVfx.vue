<script setup lang="ts">
import type { BattleAnchors } from './formation';
import type { MannequinSpellArt } from './mannequinSpellArt';

type Point = BattleAnchors[string];
const props = defineProps<{
  variant: MannequinSpellArt['variant'];
  beat: 0 | 1 | 2;
  point: Point;
  phase: 'pose' | 'impact';
  duration: number;
  animated: boolean;
}>();
const anchor = (height: number) => {
  const scale = Math.min(1.34, Math.max(.72, props.point.fxScale ?? 1));
  return `translate(${props.point.groundX * 10} ${(props.point.feet - (props.point.feet - props.point.y) * height) * 6}) scale(${scale})`;
};
const storm = [
  'M-76-5Q-71-31-16-37 47-42 73-16Q33-33-17-24-61-18-76-5Z',
  'M-77 8Q-45 32 10 30 55 27 77 9Q56 38 3 39-55 38-77 8Z',
  'M-78-11Q-57-30-10-28 45-27 79-2Q73-35 1-41-57-44-78-11Z',
] as const;
const strikeChips = [
  [-11, -42, -35], [16, -24, 37], [-32, -19, 25], [31, -15, 58], [-47, -8, 31],
  [48, -2, -23], [-27, -31, -65], [34, -26, 19], [6, -47, -30],
] as const;
const chipStyle = (item: typeof strikeChips[number]) => ({
  '--wood-x': `${item[0]}px`, '--wood-y': `${item[1]}px`, '--wood-angle': `${item[2]}deg`,
});
</script>

<template>
  <svg class="mannequin-art" :class="{ 'mannequin-art--animated': animated }" :style="{ '--wood-duration': `${duration}ms` }"
    :data-mannequin-art="variant" :data-mannequin-phase="phase" :data-mannequin-beat="variant === 'rotation' ? beat + 1 : undefined"
    viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g v-if="phase === 'pose'" :transform="anchor(variant === 'wood-sweep' ? .19 : .48)">
      <g v-if="variant === 'rotation'" class="wood-rotation">
        <ellipse rx="68" ry="25" class="rotation-depth" />
        <path :d="storm[beat]" class="rotation-arc" />
        <path v-if="beat === 2" d="M-83 8Q-48 38 17 38 67 34 85 12M-63 7l-21 1m10 3-12 9" class="rotation-tail" />
        <path v-else d="M-65 14Q-41 24 6 24 44 24 66 12" class="rotation-tail" />
        <path class="wood-vein" :d="beat === 1 ? 'M34 30Q53 25 62 22M4 35l12-1' : 'M-54-21Q-35-29-12-29M-3-31l15 1'" />
      </g>
      <g v-else-if="variant === 'wood-strike'" class="wood-tell">
        <path d="M27-44Q4-55-39-21Q-62-4-62 22Q-42-10-25-20Q2-38 27-44Z" class="hammer-arc" />
        <path d="M28-50Q-8-61-48-21M-49-33l-7 12m69-29 9-1" class="wood-vein" />
      </g>
      <g v-else-if="variant === 'wood-sweep'" class="wood-tell">
        <path d="M62-7Q13 19-64 8Q-18 25 45 11L62-7Z" class="hammer-arc" />
        <path d="M-55 15Q-8 26 45 16" class="wood-vein" />
      </g>
    </g>

    <g v-if="phase === 'impact' && variant !== 'rotation-slow'" :transform="anchor(0)">
      <g class="wood-dust">
        <ellipse :rx="variant === 'wood-strike' ? 37 : 48" :ry="variant === 'wood-strike' ? 14 : 9" />
        <path v-if="variant === 'wood-strike'" d="M0 0-13 5-23 3-32 10M0 0 14 2 24-4 35-2M0 0 3 7l-2 9M-14 5l-4 5m33-8 8 4" />
        <path v-else d="M-45 2Q-22-9 10-7M-18 7Q5 9 42 1M-29 7l-12 9M32 6l12 5" />
      </g>
    </g>
    <g v-if="phase === 'impact'" :transform="anchor(variant === 'rotation-slow' ? .09 : .3)">
      <g v-if="variant === 'rotation-slow'" class="slow-brakes">
        <path d="M-29-12q-19 6-14 17 6 9 29 13m28 0q23-4 29-13 5-11-14-17M-32 1l8 7 9-2m49-5-8 7-9-2" />
        <path d="M-9-13l9 8 9-8M-9-4l9 8 9-8" />
      </g>
      <g v-else class="wood-chip-burst">
        <path v-if="variant === 'wood-strike'" d="M-32 6-13-5-21-19-4-12 4-24 13-7 31-13 20 2 32 14 5 10 1 19-11 11Z" class="wood-core" />
        <path v-else :d="storm[variant === 'rotation' ? beat : 1]" class="wood-contact-edge" transform="scale(.68)" />
        <g v-for="(chip, i) in strikeChips.slice(0, variant === 'wood-strike' ? 9 : 6)" :key="i"
          class="wood-chip" :style="chipStyle(chip)" :transform="`translate(${chip[0] * .6} ${chip[1] * .6}) rotate(${chip[2]})`">
          <path :d="i % 3 === 0 ? 'M-6 2 5-3 9-2 0 2Z' : 'M-3 3 2-6 5-3 1 4Z'" />
          <path d="M0 1 3-3" class="wood-chip-vein" />
        </g>
      </g>
    </g>
  </svg>
</template>

<style scoped>
.mannequin-art { position:absolute; inset:0; width:100%; height:100%; overflow:hidden; pointer-events:none; z-index:8; }
.mannequin-art :is(path,ellipse) { stroke-linejoin:round; stroke-linecap:round; vector-effect:non-scaling-stroke; }
.rotation-depth { fill:#3b254c2b; stroke:#8b59ba; stroke-width:1.55; stroke-dasharray:13 5; }
.rotation-arc { fill:#8e55bf93; stroke:#e3c9f8; stroke-width:2.6; }
.rotation-tail { fill:none; stroke:#a870d5; stroke-width:2; }
.hammer-arc { fill:#b571464f; stroke:#e7ad7d; stroke-width:2.6; }
.wood-vein { fill:none; stroke:#ebc398; stroke-width:1.35; }
.wood-dust ellipse { fill:#94604733; stroke:#bc825b; stroke-width:2; }
.wood-dust path { fill:none; stroke:#c99b73; stroke-width:1.55; }
.wood-core { fill:#bd80528c; stroke:#ffe2b7; stroke-width:2.1; }
.wood-contact-edge { fill:#82548b76; stroke:#e1b8df; stroke-width:2.2; }
.wood-chip path { fill:#b8845f; stroke:#f5c2a0; stroke-width:.85; }
.wood-chip .wood-chip-vein { fill:none; stroke:#874928; stroke-width:.9; }
.slow-brakes path { fill:none; stroke:#e3bdfb; stroke-width:2; }
@media (prefers-reduced-motion:no-preference) {
  .mannequin-art--animated .wood-rotation { animation:wood-rotation var(--wood-duration) ease-in-out both; }
  .mannequin-art--animated .wood-tell { animation:wood-tell var(--wood-duration) cubic-bezier(.49,.03,.18,1) both; }
  .mannequin-art--animated :is(.wood-dust,.wood-chip-burst,.slow-brakes) { animation:wood-contact var(--wood-duration) ease-out both; }
  .mannequin-art--animated .wood-chip { animation:wood-chip var(--wood-duration) ease-out both; }
}
@keyframes wood-rotation { 0% { opacity:0; transform:rotate(-18deg) scale(.74); } 31%,73% { opacity:.9; } 100% { opacity:0; transform:rotate(22deg) scale(1.07); } }
@keyframes wood-tell { 0% { opacity:0; transform:rotate(18deg) scale(.7); } 49%,74% { opacity:.82; transform:rotate(0) scale(1); } 100% { opacity:0; transform:rotate(-18deg) scale(1.13); } }
@keyframes wood-contact { 0% { opacity:0; } 16%,40% { opacity:1; } 100% { opacity:0; } }
@keyframes wood-chip { 0% { opacity:0; transform:translate(0,0) rotate(0) scale(.45); } 23% { opacity:1; } 100% { opacity:0; transform:translate(var(--wood-x),var(--wood-y)) rotate(var(--wood-angle)) scale(.82); } }
</style>
