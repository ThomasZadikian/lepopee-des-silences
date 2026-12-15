<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';
import type { NativeStrikeVariant } from './nativeStrikeArt';

type Point = BattleAnchors[string];
const props = defineProps<{
  variant: NativeStrikeVariant;
  phase: 'pose' | 'impact';
  point: Point;
  origin?: Point;
  target?: Point;
  duration: number;
  animated: boolean;
  contactOnTarget?: boolean;
}>();
const mechanical = computed(() => props.variant === 'bow' || props.variant === 'crossbow');
const ranged = computed(() => mechanical.value || ['staff', 'sceptre', 'grimoire', 'magic'].includes(props.variant));
const depth = (p: Point) => Math.min(1.34, Math.max(.72, p.fxScale ?? 1));
const toward = computed(() => props.target && props.origin && props.target.x < props.origin.x ? -1 : 1);
const centre = (p: Point, height = .51) => ({ x: p.x * 10, y: (p.feet + (p.y - p.feet) * height) * 6 });
const gesture = computed(() => {
  const scale = depth(props.point), { x, y } = centre(props.point, .48);
  const ahead = props.phase === 'pose' ? (props.point.width ?? 6.5) * 4 * toward.value : 0;
  return `translate(${x + ahead} ${y}) scale(${scale * toward.value} ${scale})`;
});
const flight = computed(() => {
  if (!ranged.value || !props.origin || !props.target || props.phase !== 'pose') return undefined;
  const from = centre(props.origin, .59), to = centre(props.target);
  const takeOff = (props.origin.width ?? 6) * 4.25 * toward.value;
  const launch = { x: from.x + takeOff, y: from.y - 5 };
  // No contact effect on an evasion, miss or immunity. The visible shaft
  // passes just above the announced target without implying a second hit.
  if (mechanical.value && props.contactOnTarget === false) {
    to.x += 32 * toward.value;
    to.y -= 27;
  }
  return { from: launch, to, angle: Math.atan2(to.y - launch.y, to.x - launch.x) * 180 / Math.PI };
});
const style = computed(() => ({
  '--strike-duration': `${props.duration}ms`, '--strike-direction': toward.value,
  '--origin-x': `${flight.value?.from.x ?? 0}px`, '--origin-y': `${flight.value?.from.y ?? 0}px`,
  '--shot-angle': `${flight.value?.angle ?? 0}deg`,
  '--target-x': `${flight.value?.to.x ?? 0}px`, '--target-y': `${flight.value?.to.y ?? 0}px`,
  '--origin-depth': props.origin ? depth(props.origin) : 1, '--target-depth': props.target ? depth(props.target) : 1,
}));
const chips = [
  [-37, -10], [-31, 16], [-7, -33], [14, -25], [35, -13], [32, 13], [7, 27],
] as const;
</script>

<template>
  <svg class="native-art" :class="{ 'native-art--animated': animated }" :style="style"
    :data-native-art="variant" :data-native-phase="phase" viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g v-if="phase === 'pose'" :transform="gesture">
      <g class="native-gesture">
        <g v-if="variant === 'fist'">
          <path class="weapon-shape" d="M-21 7-11-3-7-11 0-13 4-11 12-10 18-6 18 3 12 9 2 12-5 17Z" />
          <path class="weapon-edge" d="M-7-7 12-4m-13-7 8 3m-7 9 7 3M-34-4-17-7M-31 13-21 9" />
        </g>
        <g v-else-if="variant === 'claw'">
          <path class="weapon-edge" d="M-31 12Q-15-16 21-19M-28 19Q-8-7 25-8M-20 27Q-3 3 30 3" />
        </g>
        <g v-else-if="variant === 'sword'">
          <path class="weapon-shape" d="M-29 21-15 10-10 12 27-27 17-8-8 17-6 22-12 26-18 20-24 26Z" />
          <path class="weapon-edge" d="M-34 25Q-6 21 29-19M-20 30Q9 20 34-10" />
        </g>
        <g v-else-if="variant === 'bow'" data-range-gesture="bow" class="range-bow">
          <path class="range-limb" d="M1-27Q16-22 12-10Q8 0 12 10Q16 22 1 27M4-24q10 6 6 13m0 22q4 8-6 13" />
          <path class="range-string" d="M1-27-6 0 1 27" />
          <g class="range-nock"><path class="weapon-edge" d="M-19 0H19m0 0-5-3v6ZM-19 0l-3-3m3 3-3 3" /></g>
        </g>
        <g v-else-if="variant === 'crossbow'" data-range-gesture="crossbow" class="range-crossbow">
          <path class="weapon-shape" d="M-28 2-17-4 18-3 26-1 16 6-4 7-14 14-22 11-17 5Z" />
          <path class="range-limb" d="M4-14Q22-10 18 0Q20 9 4 14" />
          <path class="range-string" d="M4-14-1 0 4 14" />
          <path class="weapon-edge" d="M-12 1H22m-15 0 3-5m-2 5 5 5M24-2l5 3-5 3Z" />
        </g>
        <g v-else-if="variant === 'grimoire'">
          <path class="weapon-shape" d="M0-15Q-14-25-28-19L-25 3Q-12 0 0 11 12 0 25 3L28-19Q14-25 0-15Z" />
          <path class="weapon-edge" d="M0-15V11M-22-15q9-2 17 4m-16-1q9-2 16 3m11-6q10-6 17-4M7-10q10-6 16-4M17 7l7 7-6 4-6-7Z" />
        </g>
        <g v-else-if="variant === 'sceptre'">
          <path class="weapon-shape" d="M-19 28-14 32 6-7 3-10ZM1-10 0-20 10-33 20-20 15-10Z" />
          <path class="weapon-edge" d="M0-20H20m-10-13-3 13 3 10m-21-5 6-2m24-13 4-3m4 14 7 1" />
        </g>
        <g v-else-if="variant === 'staff'">
          <path class="weapon-shape" d="M-24 29-20 33 11-27Q16-32 19-25Q20-19 16-15l6 1q8-11-2-18-8-6-14 2Z" />
          <path class="weapon-edge" d="M4-17Q-1-24 3-30M10-7Q25-4 32-19M-4 8Q8 14 14 6" />
        </g>
        <path v-else class="weapon-shape" d="M0-18 5-5 20 0 5 5 0 18-5 5-20 0-5-5Z" />
      </g>
    </g>

    <g v-if="flight && mechanical && animated" class="range-flight" :data-range-flight="variant === 'bow' ? 'arrow' : 'bolt'">
      <g class="range-shaft">
        <path v-if="variant === 'bow'" class="weapon-edge" d="M-25 0H16M-24 0l-6-4m6 4-6 4M19 0l-8-4v8Z" />
        <path v-else class="weapon-shape" d="M-15-2H8l8 2-8 2h-23l-4-2ZM-13-3l-5-2m5 8-5 2" />
        <path class="range-streak" :d="variant === 'bow' ? 'M-29 1-59 3m31-7-15-1' : 'M-18 1-40 2m25-6-13-1'" />
      </g>
    </g>

    <g v-else-if="flight && !mechanical" class="native-shot">
      <g class="shot-shape">
        <path v-if="variant === 'grimoire'" class="weapon-shape" d="M-14-7-3-13 14-10 12 9 1 11-13 7Zm5 3 13-5m-13 10 12-5" />
        <path v-else-if="variant === 'sceptre'" class="weapon-shape" d="M-22 0-9-4 0-11 14 0 0 11-9 4ZM0-11v22" />
        <path v-else class="weapon-shape" d="M-24 0Q-5-15 15-4Q28 4 9 9Q-9 6-24 0Z" />
      </g>
    </g>

    <g v-if="phase === 'impact'" :transform="gesture">
      <g class="strike-contact">
        <path v-if="variant === 'fist'" class="contact-shape" d="M0-22 4-8 19-14 12-2 27 3 12 9 17 20 1 14-12 21-10 7-24 2-11-3-19-16-5-10Z" />
        <path v-else-if="variant === 'sword' || variant === 'claw'" class="contact-shape"
          :d="variant === 'sword' ? 'M-29 20Q-11 15 31-23Q17 7-29 20Z' : 'M-22 5Q-11-12 17-17M-19 13Q-7-7 21-8M-8 18Q4 1 25 1'" />
        <path v-else-if="variant === 'bow'" class="contact-shape range-contact"
          d="M-11 0-28-3-20 1-28 4ZM0-15-3-5m13-3 7-7m0 23 9 4M-2 7l4 14" />
        <path v-else-if="variant === 'crossbow'" class="contact-shape range-contact"
          d="M-22-3-11-3-3 0-11 3h-11Zm23 3 9-14-2 11 12 3-11 3 1 11Z" />
        <path v-else-if="variant === 'grimoire'" class="contact-shape" d="M-23 13-27-5-19-10-14 7Zm26-6 8-27 7 3-9 22Zm9 7 14-10 2 6-14 9Z" />
        <path v-else-if="variant === 'sceptre'" class="contact-shape" d="M-15 2 0-18 17 2 0 17ZM-25 0-34 1m57-1 9 1M-15 15l-5 7m35-7 6 6" />
        <path v-else class="contact-shape" d="M-29 5Q-14-16 1-13Q27-13 26 6M-23 10Q-4 18 11 13M-18 1Q0-8 15 2" />
        <path v-for="(chip,i) in chips" :key="i" class="strike-chip" :transform="`translate(${chip[0] * .7} ${chip[1] * .7})`"
          :style="{ '--chip-x': `${chip[0]}px`, '--chip-y': `${chip[1]}px` }" d="M-3 2 4-2 1 3Z" />
      </g>
    </g>
  </svg>
</template>

<style scoped>
.native-art { position:absolute; inset:0; width:100%; height:100%; z-index:8; pointer-events:none; overflow:hidden; --weapon-ink:#8f603d; --weapon-light:#ffe3b4; }
[data-native-art='sword'] { --weapon-ink:#9c978b; --weapon-light:#fff2ce; }
[data-native-art='claw'] { --weapon-ink:#a15d4a; --weapon-light:#ffc697; }
[data-native-art='staff'] { --weapon-ink:#407b8b; --weapon-light:#baf3fa; }
[data-native-art='sceptre'] { --weapon-ink:#9f773d; --weapon-light:#ffebaa; }
[data-native-art='grimoire'] { --weapon-ink:#77618d; --weapon-light:#f5dcba; }
[data-native-art='magic'] { --weapon-ink:#916dbb; --weapon-light:#f0dcff; }
[data-native-art='bow'] { --weapon-ink:#8e5133; --weapon-light:#ffe2a3; }
[data-native-art='crossbow'] { --weapon-ink:#646b6b; --weapon-light:#dcf2eb; }
.range-limb{fill:none;stroke:var(--weapon-light);stroke-width:2.1}
.range-string{fill:none;stroke:#fff8dc;stroke-width:1.15;opacity:.87}
.range-streak{fill:none;stroke:var(--weapon-light);stroke-width:1;opacity:.48}
.range-flight{display:none}
.range-contact{filter:drop-shadow(0 0 3px var(--weapon-light))}
.native-art path { stroke-linecap:round; stroke-linejoin:round; vector-effect:non-scaling-stroke; }
.weapon-shape,.contact-shape { fill:color-mix(in srgb,var(--weapon-ink) 64%,transparent); stroke:var(--weapon-light); stroke-width:1.55; }
.weapon-edge { fill:none; stroke:var(--weapon-light); stroke-width:1.35; }
[data-native-art='staff'] .contact-shape,[data-native-art='claw'] .contact-shape { fill:none; }
.strike-chip { fill:var(--weapon-light); }
.native-shot { display:none; }
@media (prefers-reduced-motion:no-preference) {
  .native-art--animated .native-gesture { animation:native-gesture var(--strike-duration) ease-out both; }
  .native-art--animated .native-shot { display:inline; animation:native-shot var(--strike-duration) ease-in both; }
  .native-art--animated[data-native-art='grimoire'] .shot-shape { animation:native-flip var(--strike-duration) linear both; }
  .native-art--animated[data-native-art='bow'] .native-gesture,
  .native-art--animated[data-native-art='crossbow'] .native-gesture {animation:ranged-gesture var(--strike-duration) ease-out both}
  .native-art--animated .range-bow .range-string {animation:bow-draw var(--strike-duration) ease-out both}
  .native-art--animated .range-nock {animation:bow-nock var(--strike-duration) ease-out both}
  .native-art--animated .range-crossbow {animation:crossbow-kick var(--strike-duration) ease-out both}
  .native-art--animated .range-flight {display:inline;animation:arrow-flight var(--strike-duration) linear both}
  .native-art--animated[data-native-art='crossbow'] .range-flight {animation-name:bolt-flight}
  .range-shaft {transform:rotate(var(--shot-angle))}
  .native-art--animated .strike-contact { animation:native-contact var(--strike-duration) ease-out both; }
  .native-art--animated .strike-chip { animation:native-chip var(--strike-duration) ease-out both; }
}
@keyframes ranged-gesture {0%{opacity:0}18%,68%{opacity:1}100%{opacity:0}}
@keyframes bow-draw {0%{scale:1 1}42%{scale:3.2 1}54%,100%{scale:1 1}}
@keyframes bow-nock {0%{opacity:1;translate:0 0}42%{opacity:1;translate:-13px 0}43%,100%{opacity:0}}
@keyframes crossbow-kick {0%,29%{translate:0 0}38%{translate:-9px -2px;rotate:-6deg}70%,100%{translate:0 0;rotate:0deg}}
@keyframes arrow-flight {
  0%,42%{opacity:0;transform:translate(var(--origin-x),var(--origin-y)) scale(var(--origin-depth))}
  43%{opacity:1;transform:translate(var(--origin-x),var(--origin-y)) scale(var(--origin-depth))}
  96%{opacity:1}100%{opacity:0;transform:translate(var(--target-x),var(--target-y)) scale(var(--target-depth))}
}
@keyframes bolt-flight {
  0%,29%{opacity:0;transform:translate(var(--origin-x),var(--origin-y)) scale(var(--origin-depth))}
  30%{opacity:1;transform:translate(var(--origin-x),var(--origin-y)) scale(var(--origin-depth))}
  96%{opacity:1}100%{opacity:0;transform:translate(var(--target-x),var(--target-y)) scale(var(--target-depth))}
}
@keyframes native-gesture { 0% { opacity:0; transform:rotate(-17deg) scale(.8); } 41%,68% { opacity:1; } 100% { opacity:0; transform:rotate(21deg) scale(1.04); } }
@keyframes native-shot {
  0%,38% { opacity:0; transform:translate(var(--origin-x),var(--origin-y)) scale(var(--origin-depth)); }
  52% { opacity:1; }
  94% { opacity:.9; }
  100% { opacity:0; transform:translate(var(--target-x),var(--target-y)) scale(var(--target-depth)); }
}
@keyframes native-flip { to { transform:rotate(calc(var(--strike-direction) * 100deg)); } }
@keyframes native-contact { 0% { opacity:0; scale:.52; } 19%,50% { opacity:1; } 100% { opacity:0; scale:1.13; } }
@keyframes native-chip { 0% { opacity:0; transform:translate(0,0) scale(.5); } 22% { opacity:1; } 100% { opacity:0; transform:translate(var(--chip-x),var(--chip-y)) scale(.72); } }
</style>
