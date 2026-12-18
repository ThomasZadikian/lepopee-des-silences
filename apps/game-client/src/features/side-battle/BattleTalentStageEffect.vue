<script setup lang="ts">
import { computed, useId } from 'vue';
import HallReactionFx from './HallReactionFx.vue';
import MinaTimeSuspension from './MinaTimeSuspension.vue';
import SentinelWindupFx from './SentinelWindupFx.vue';
import type { BattleAnchors } from './formation';
import { talentStageDuration, talentStageLead, type TalentStageCue } from './talentStageEffects';

const props = defineProps<{
  cue: TalentStageCue;
  point: BattleAnchors[string];
  animated: boolean;
  row?: BattleAnchors[string][];
  trailFrom?: BattleAnchors[string];
}>();
const gradientId = useId();
const style = computed(() => ({ '--fx-duration': `${talentStageDuration(props.cue)}ms` }));
const oathArc = computed(() => {
  const anchors = (props.row?.length ? props.row : [props.point]).slice().sort((a, b) => b.feet - a.feet);
  const a = anchors[0], b = anchors.at(-1)!;
  const x = a.groundX * 10, y = (a.y + a.feet) * 3;
  const x2 = b.groundX * 10, y2 = (b.y + b.feet) * 3;
  const floor = a.feet * 6, farFloor = b.feet * 6;
  const near = a.fxScale ?? 1, far = b.fxScale ?? 1;
  const left = x - 83 * near, right = x2 + 95 * far;
  return {
    blade: `M${left} ${y + 42 * near} Q${x + 35 * near} ${y + 29 * near} ${right} ${y2 - 53 * far} Q${x2 + 42 * far} ${y2 + 11 * far} ${left} ${y + 42 * near}Z`,
    trail: `M${left - 10 * near} ${y + 50 * near} Q${x + 60 * near} ${y + 31 * near} ${right + 10 * far} ${y2 - 50 * far}`,
    reflection: `M${left} ${floor + 4 * near} Q${x + 40 * near} ${floor + 25 * near} ${right} ${farFloor - 12 * far} Q${x + 38 * near} ${floor + 12 * near} ${left} ${floor + 4 * near}Z`,
  };
});

</script>

<template>
  <div class="talent-stage-fx" :class="{ animated }" :style="style" :data-talent-fx="cue.kind"
    :data-fx-anchor="cue.anchorId" :data-fx-variant="'variant' in cue ? cue.variant : undefined" aria-hidden="true">
    <template v-if="cue.kind === 'last-oath'">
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
        <path class="oath-reflection" :d="oathArc.reflection" :fill="`url(#${gradientId})`" />
        <path class="oath-trail" :d="oathArc.trail" pathLength="100" />
        <path class="oath-blade" :d="oathArc.blade" :fill="`url(#${gradientId})`" />

      </svg>
    </template>

    <MinaTimeSuspension v-else-if="cue.kind === 'the-world'" :point="point" :contact-ms="talentStageLead(cue)"
      :duration="talentStageDuration(cue)" :animated="animated" />
    <HallReactionFx v-else-if="cue.kind === 'butler-entourage'" variant="butler-entourage" :target="point"
      :strengthened="cue.strengthened" :duration="talentStageDuration(cue)" :animated="animated" />
    <SentinelWindupFx v-else-if="cue.kind === 'sentinel-windup' && trailFrom" :variant="cue.variant"
      :source="trailFrom" :target="point" :contacted="cue.contacted" :lead="talentStageLead(cue)" :animated="animated" />
  </div>
</template>

<style scoped>
.talent-stage-fx { position:absolute; inset:0; z-index:8; pointer-events:none; }
.oath-vignette { position:absolute; inset:0; background:radial-gradient(ellipse at 60% 55%, #190e1622 10%, #130b16a3 67%, #0c0811db 100%); opacity:.65; }
.oath-blade { stroke:#ffe9a7; stroke-width:1.9; filter:drop-shadow(0 0 5px #ff8e4e); }
.oath-trail { fill:none; stroke:#d9593d; stroke-width:2.5; opacity:.8; }
.oath-reflection { opacity:.48; }
.animated .oath-vignette { animation:oath-dim var(--fx-duration) ease-in-out both; }
/* The 52% sweep beat matches the 750/1430 ms contact fraction. */
.animated .oath-blade { animation:oath-edge var(--fx-duration) ease-out both; }
.animated .oath-reflection { animation:oath-reflection var(--fx-duration) ease-out both; }
@keyframes oath-reflection { 0%,47%,100% { opacity:0; } 54%,68% { opacity:.52; } }
.animated .oath-trail { stroke-dasharray:100; animation:oath-trail var(--fx-duration) ease-out both; }
@keyframes oath-dim { 0%,100% { opacity:0; } 23%,64% { opacity:.9; } }
@keyframes oath-edge { 0%,47%,100% { opacity:0; } 52%,65% { opacity:1; } }
@keyframes oath-trail { 0%,47% { stroke-dashoffset:100; opacity:0; } 58% { stroke-dashoffset:0; opacity:1; } 100% { stroke-dashoffset:0; opacity:0; } }
.room-geometry { position:absolute; inset:0; width:100%; height:100%; overflow:hidden; }
@media (prefers-reduced-motion: reduce) {
  .talent-stage-fx.animated * { animation:none; }
}
</style>
