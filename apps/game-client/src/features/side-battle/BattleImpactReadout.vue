<script setup lang="ts">
import { computed } from 'vue';
import { criticalHitLabel, impactAffinityLabels, type ImpactFeedback, type ImpactLabel } from './battleImpactPresentation';

const props = defineProps<{
  impact: ImpactFeedback;
  actorId: string;
  source: string;
  periodic?: true;
  motion: boolean;
  x: number;
  y: number;
}>();
const vocabulary = computed(() => {
  const values = props.impact.labels.filter(label => label.kind === 'damage' || label.kind === 'heal');
  const outcomes = props.impact.labels.filter(label => ['miss', 'dodge', 'immune'].includes(label.kind));
  const guard = props.impact.labels.filter(label => label.kind === 'guard');
  const status = props.impact.labels.filter(label => label.kind === 'status');
  const lead = [...values, ...outcomes];
  // Guard is a secondary quantity except when it is the entire result.
  return { headline: lead.length ? lead : guard, notes: lead.length ? [...guard, ...status] : status };
});
const sourceLine = computed(() => props.periodic ? 'Sur la durée'
  : vocabulary.value.notes.some(note => note.kind === 'status' && note.text === props.source) && !vocabulary.value.headline.length ? '' : props.source);

function vitality(label: ImpactLabel) {
  const unit = /\s+PV$/.exec(label.text)?.[0] ?? '';
  return { figure: label.text.slice(0, label.text.length - unit.length), unit };
}
</script>

<template>
  <div class="live-impact" :class="{ 'impact-animated': motion }"
    :data-impact-target="impact.targetId" :data-impact-actor="actorId" :data-periodic="periodic"
    :data-affinity="impact.quality?.affinity" :data-critical="impact.quality?.critical || undefined"
    :style="{ '--impact-x': `${x}%`, '--impact-y': `${y}%` }" aria-hidden="true">
    <div class="impact-labels">
      <div v-if="vocabulary.headline.length" class="impact-amounts">
        <b v-for="label in vocabulary.headline" :key="label.kind + label.text" :class="label.kind">
          <template v-if="label.kind === 'damage' || label.kind === 'heal'">{{ vitality(label).figure }}<small>{{ vitality(label).unit }}</small></template>
          <template v-else>{{ label.text }}</template>
        </b>
      </div>
      <div v-if="impact.quality?.affinity || impact.quality?.critical" class="impact-quality">
        <span v-if="impact.quality?.critical" class="critical-tag"><span class="impact-star">✦</span> {{ criticalHitLabel }}</span>
        <span v-if="impact.quality?.affinity" class="affinity-tag">{{ impactAffinityLabels[impact.quality.affinity] }}</span>
      </div>
      <div v-if="vocabulary.notes.length" class="impact-notes" :class="{ 'impact-notes--primary': !vocabulary.headline.length }">
        <b v-for="note in vocabulary.notes" :key="note.kind + note.text" :class="note.kind">{{ note.text }}</b>
      </div>
    </div>
    <div v-if="sourceLine" class="impact-source">{{ sourceLine }}</div>
  </div>
</template>

<style scoped>
.live-impact {
  position:absolute; z-index:9; isolation:isolate; pointer-events:none; text-align:center;
  left:clamp(min(6rem,20%),var(--impact-x),calc(100% - min(6rem,20%)));
  top:calc(var(--impact-y) + clamp(6px,.95vh,10px));
  width:max-content; max-width:min(12rem,44%); transform:translate(-50%,-50%);
  display:grid; justify-items:center; gap:1px;
  font:500 .69rem/1.26 var(--font,system-ui,sans-serif); font-variant-numeric:tabular-nums;
  color:#fff5da; text-shadow:0 1px 2px #0e1119,0 0 4px #0e1119,0 0 8px #111621;
}
/* One feathered scrim per impact, not a row of individual badges. */
.live-impact::before {
  content:''; position:absolute; z-index:-1; pointer-events:none; inset:-10px -24px -11px;
  background:radial-gradient(ellipse closest-side at center, #05070acf 24%, #05070aa6 60%, #05070a4a 82%, transparent 100%);
}
.impact-labels { display:grid; justify-items:center; gap:2px; min-width:0; max-width:100%; }
.impact-amounts,.impact-quality,.impact-notes {
  display:flex; flex-wrap:wrap; justify-content:center; align-items:baseline; column-gap:.42rem; row-gap:1px; min-width:0; max-width:100%;
}
.impact-amounts { font:600 clamp(.91rem,1.55vw,1.24rem)/1.07 var(--font-display,Georgia,serif); letter-spacing:.015em; }
.impact-amounts b { font-weight:650; white-space:nowrap; }
.impact-amounts small { font:600 .61em/1 var(--font,system-ui,sans-serif); letter-spacing:.055em; padding-inline-start:.06em; }
.impact-amounts .damage { color:#ffe3d7; }
.impact-amounts .heal { color:#c2f5ca; }
.impact-amounts .guard { color:#ffe4a8; font-size:.86em; }
.impact-amounts :is(.miss,.immune) { color:#efdefe; font-size:.83em; font-style:italic; }
.impact-amounts .dodge { color:#caf6eb; font-size:.83em; font-style:italic; }
.live-impact[data-affinity='Weak'] .damage,.live-impact[data-critical='true'] .damage { color:#fff0c1; }
.live-impact[data-affinity='Resistant'] :is(.damage,.guard) { color:#d5e8ff; }
.impact-quality { font-size:.64rem; font-weight:600; }
.impact-quality .critical-tag { color:#ffe6a4; }
.impact-quality .affinity-tag { color:#ffc6a5; }
.live-impact[data-affinity='Resistant'] .affinity-tag { color:#cde2ff; }
.impact-star { margin-inline-end:.08rem; display:inline-block; }
.impact-notes { color:#d7efe5; overflow-wrap:anywhere; }
.impact-notes b { font-weight:550; }
.impact-notes .guard { color:#ffdfab; }
.impact-notes--primary { font-size:.78rem; color:#e7fff3; }
.impact-quality > :not(:first-child)::before,.impact-notes > :not(:first-child)::before {
  content:'·'; opacity:.8; padding-inline-end:.36rem;
}
.impact-source { color:#e3e1d4; font-size:.60rem; font-style:italic; max-width:100%; overflow-wrap:anywhere; }
.live-impact[data-periodic='true'] .impact-amounts { font-size:clamp(.86rem,1.26vw,1.04rem); }

@media (prefers-reduced-motion:no-preference) {
  .impact-animated { animation:impact-drift 380ms cubic-bezier(.15,.55,.3,1) both; }
  .impact-animated .impact-quality { animation:impact-ink 160ms ease-out 48ms both; }
  .impact-animated .impact-notes { animation:impact-ink 180ms ease-out 90ms both; }
  .impact-animated .impact-source { animation:impact-ink 180ms ease-out 125ms both; }
  .impact-animated .impact-star { animation:impact-glint 265ms ease-out 48ms both; }
}
@keyframes impact-drift { from { translate:0 4px; opacity:.78; } to { translate:0 -4px; opacity:1; } }
@keyframes impact-ink { from { opacity:0; } to { opacity:1; } }
@keyframes impact-glint { 0% { opacity:0; scale:.76; } 55% { opacity:1; scale:1.13; } 100% { opacity:1; scale:1; } }
</style>
