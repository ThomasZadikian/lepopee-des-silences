<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';
import type { TrainingSignature } from './trainingSignatures';

const props = defineProps<{
  variant: TrainingSignature;
  target: BattleAnchors[string];
  duration: number;
  animated: boolean;
}>();

const isGuard = computed(() => props.variant === 'brace' || props.variant === 'spring-guard');
const isCreak = computed(() => props.variant === 'creak' || props.variant === 'spring-fear');
const isSpring = computed(() => props.variant.startsWith('spring-'));
const scale = computed(() => Math.max(.74, Math.min(1.3, props.target.fxScale ?? 1)));
const floor = computed(() => `translate(${props.target.groundX * 10} ${props.target.feet * 6}) scale(${scale.value})`);
const center = computed(() => `translate(${props.target.groundX * 10} ${(props.target.y * .37 + props.target.feet * .63) * 6}) scale(${scale.value})`);
const flecks = [-66, -47, -26, 20, 43, 61].map((x, i) => ({
  x, y: -7 - ((i * 13) % 31), turn: i * 22 - 60,
  drift: x * .45, lift: -17 - ((i * 7) % 16), delay: i * 19,
}));
</script>

<template>
  <svg class="wood-fx" :class="{ 'wood-fx--animated': animated }" :style="{ '--wood-duration': `${duration}ms` }"
    :data-training-signature="variant" aria-hidden="true" viewBox="0 0 1000 600" preserveAspectRatio="none">
    <g class="wood-envelope">
      <g :transform="floor">
        <ellipse class="wood-shadow" rx="68" ry="12" />
        <path v-if="isSpring" class="wood-coil" d="M-80 2q8-11 20 0t20 0 20 0 20 0 20 0 20 0 20 0 20 0" />
      </g>
      <g v-if="isGuard" :transform="floor" class="wood-guard">
        <g class="wood-brace wood-brace--left">
          <path d="M-62 1-30-59-18-57-47 1Z" />
          <path class="wood-grain" d="M-53-5l24-47m-26 39q6-10 10-11m1-5q3-10 8-14" />
          <circle cx="-49" cy="-7" r="2.4" /><circle cx="-28" cy="-49" r="2.4" />
        </g>
        <g transform="scale(-1 1)">
          <g class="wood-brace wood-brace--right">
            <path d="M-62 1-30-59-18-57-47 1Z" />
            <path class="wood-grain" d="M-53-5l24-47m-26 39q6-10 10-11m1-5q3-10 8-14" />
            <circle cx="-49" cy="-7" r="2.4" /><circle cx="-28" cy="-49" r="2.4" />
          </g>
        </g>
        <path v-if="isSpring" class="wood-lintel" d="M-29-58Q0-79 29-58l-5 8Q0-66-24-50Z" />
      </g>
      <g v-else :transform="center">
        <g v-if="isCreak" class="wood-creak">
          <path class="wood-creak__wave" d="M-82-9l16 5 11-22 8 38 12-51 12 62 12-28 12 14 12-45 10 54 12-41 11 28 9-11 28 6" />
          <path class="wood-creak__echo" d="M-74 10l20 9 10-22 19 24L-7-8l13 27 9-26 21 29 18-21 16 6M-63-31l19-7 12 11 15-17 13 4m15-3 15-7 12 21 11-5 16 9" />
          <ellipse v-if="isSpring" class="wood-creak__crown" rx="58" ry="40" transform="rotate(-13)" />
        </g>
        <g v-else class="wood-shear">
          <path v-if="variant === 'strike'" d="M-52 15Q-22 1 43-34L34-17Q-5 14-52 15Z" />
          <path v-else-if="variant === 'sweep'" d="M-82 6Q-25-37 72-20L79-10Q-4-25-82 15Z" />
          <path v-else d="M-76 9Q-14-23 74-30L65-17Q-3-7-76 17ZM-39 24-19 8-22-3 2-17-2 0 14 1 26-9 22 5-9 23Z" />
        </g>
        <g v-for="fleck in flecks" :key="fleck.x" :transform="`translate(${fleck.x} ${fleck.y}) rotate(${fleck.turn})`">
          <path class="wood-splinter" d="M-3 1-1-8 3-11 1 1Z"
            :style="{ '--chip-x': `${fleck.drift}px`, '--chip-y': `${fleck.lift}px`, '--chip-delay': `${fleck.delay}ms` }" />
        </g>
      </g>
    </g>
  </svg>
</template>

<style scoped>
.wood-fx{position:absolute;inset:0;width:100%;height:100%;pointer-events:none;overflow:visible}
.wood-shadow{fill:#f4a54d;opacity:.14}.wood-coil{fill:none;stroke:#e6a054;stroke-width:1.75;opacity:.72}
.wood-brace path,.wood-lintel{fill:#9d5834;stroke:#efbd76;stroke-width:1.5;stroke-linejoin:round}
.wood-brace path.wood-grain{fill:none;stroke:#eeb77b;stroke-width:.7;opacity:.82}
.wood-brace circle{fill:#fff0b3}.wood-shear path{fill:#ffd9a8;stroke:#d37743;stroke-width:1.4;stroke-linejoin:round}
.wood-creak path,.wood-creak__crown{fill:none;stroke:#ffccae;stroke-width:2.4;stroke-linejoin:round;stroke-linecap:round;
  filter:drop-shadow(0 0 4px #a84b73)}
.wood-creak path.wood-creak__echo,.wood-creak__crown{opacity:.55;stroke:#db8db1;stroke-width:1.55}
.wood-splinter{fill:#f2bb79}
.wood-fx--animated .wood-envelope{animation:wood-envelope var(--wood-duration) ease-out both}
.wood-fx--animated .wood-brace{animation:wood-lock calc(var(--wood-duration) * .69) cubic-bezier(.27,.53,.45,1.3) both}
.wood-fx--animated .wood-brace--right{animation-delay:42ms}
.wood-fx--animated .wood-creak{animation:wood-rattle calc(var(--wood-duration) * .47) ease-out both}
.wood-fx--animated .wood-splinter{animation:wood-chip calc(var(--wood-duration) * .76) ease-out var(--chip-delay) both}
@keyframes wood-envelope{0%{opacity:.22}16%,52%{opacity:1}100%{opacity:0}}
@keyframes wood-lock{0%{transform:translate(-23px,9px) rotate(13deg);opacity:0}57%{transform:translate(1px,-1px) rotate(-1deg);opacity:1}100%{transform:none;opacity:1}}
@keyframes wood-rattle{0%{transform:scaleX(.42)}28%{transform:translate(4px,-2px) scaleX(.77)}53%{transform:translate(-4px,1px) scaleX(.95)}73%{transform:translate(3px,-1px)}100%{transform:none}}
@keyframes wood-chip{0%{opacity:0;transform:scale(.62)}25%{opacity:1}100%{opacity:0;transform:translate(var(--chip-x),var(--chip-y)) scale(.5)}}
@media (prefers-reduced-motion: reduce){
  .wood-fx--animated .wood-envelope,.wood-fx--animated .wood-brace,
  .wood-fx--animated .wood-creak,.wood-fx--animated .wood-splinter{animation:none}
}
</style>
