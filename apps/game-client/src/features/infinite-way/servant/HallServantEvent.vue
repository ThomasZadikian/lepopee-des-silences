<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import type { HallCrackedTrayBenefits } from '../../runs/types/runTypes';
import { getOutcomeChoices, type CurrentEventChoiceResultDto, type EventOutcomeDto } from '../../events/types/eventTypes';
import portrait from './servante-portrait.webp';
import butler from '../../../assets/enemy-portraits/majordome-figure.webp';
import { HALL_SERVANT_REPORT_ARRIVAL_MS, HALL_SERVANT_REPORT_VANISH_MS, type HallServantReportStage } from '../hallServant';

const props = defineProps<{
  outcome: Pick<EventOutcomeDto, 'description' | 'requiresPlayerChoice' | 'narrativeFragments' | 'choices'> | null;
  result: CurrentEventChoiceResultDto | null;
  benefits?: HallCrackedTrayBenefits | null;
  busy: boolean;
  motion: boolean;
  recognition?: string | null;
  error?: string | null;
  spatial?: boolean;
  showReportScene?: boolean;
  confirmedReceipts?: readonly (readonly [string, string])[];
  blocked?: boolean;
}>();
const emit = defineEmits<{ select: [choiceId: string]; close: []; continue: [relations?: boolean]; reportStage: [stage: HallServantReportStage | undefined] }>();
const dialog = ref<HTMLDialogElement>();
const continuation = ref<HTMLButtonElement>();
const stage = ref<HallServantReportStage>();
let timer: ReturnType<typeof setTimeout> | undefined;
const choiceId = computed(() => props.result?.choiceId ?? props.result?.selectedChoiceId);
const displayedChoice = computed(() => choiceId.value ?? (finished.value
  ? props.benefits?.bonusDamagePercent ? 'help'
    : props.benefits?.butlerProtectionPending ? 'watch'
    : props.benefits?.escortFavorPending ? 'report' : undefined
  : undefined));
const reporting = computed(() => !!stage.value && stage.value !== 'done');
function changeStage(value: HallServantReportStage) {
  stage.value = value;
  emit('reportStage', value);
}
function advanceReport() {
  clearTimeout(timer);
  if (!props.motion) { changeStage('done'); return; }
  changeStage('vanish');
  timer = setTimeout(() => changeStage('done'), HALL_SERVANT_REPORT_VANISH_MS);
}
watch(choiceId, id => {
  if (id !== 'report' || (props.spatial && !props.showReportScene)) return;
  if (!props.motion) { changeStage('exchange'); return; }
  changeStage('arrival');
  timer = setTimeout(() => changeStage('exchange'), HALL_SERVANT_REPORT_ARRIVAL_MS);
});
onBeforeUnmount(() => {
  clearTimeout(timer);
  emit('reportStage', undefined);
});
const finished = computed(() => !!props.result || props.outcome?.requiresPlayerChoice === false);
const choices = computed(() => props.outcome ? getOutcomeChoices(props.outcome) : []);
const lines = computed(() => props.result?.narrativeFragments ?? props.outcome?.narrativeFragments ?? []);
const recap = computed(() => {
  if (props.spatial) return props.confirmedReceipts ?? [];
  const amount = props.benefits?.deferredShards ?? 0;
  const deferred = amount > 0 ? [['Éclats réservés', `${amount} éclats du Palais · crédités à l’arrivée au Palier`]] : [];
  if (displayedChoice.value === 'help') return [
    ...deferred,
    ['Traversée en cours', `+${props.benefits?.bonusDamagePercent ?? 2} % de dégâts infligés · jusqu’à la fin de la traversée`],
    ['Mémoire du compte', 'La servante se souvient de ton aide.'],
  ];
  if (displayedChoice.value === 'watch') return [
    ...deferred,
    ['Indice sur le Majordome', '−50 % de dégâts subis de ses attaques lors du prochain affrontement contre lui. Un seul combat.'],
  ];
  if (displayedChoice.value === 'report') return [
    ['Faveur du Majordome', 'Un Porteur de Plateau passe sa première action lors du prochain affrontement avec le Majordome.'],
    ['Mémoire du compte', 'La servante se souvient du signalement.'],
  ];
  return [];
});
const description = computed(() => {
  const text = props.result?.description ?? props.result?.message ?? props.outcome?.description;
  return lines.value.some(line => line.text === text) ? undefined : text;
});

function cancel() {
  if (props.spatial && !props.busy && !reporting.value) emit('close');
}
onMounted(() => {
  const view = dialog.value;
  if (!view) return;
  if (typeof view.showModal === 'function') view.showModal();
  else view.setAttribute('open', '');
});
watch([finished, () => props.busy, stage], async ([done, busy, report]) => {
  if (done && !busy && report !== 'arrival' && report !== 'vanish') {
    await nextTick();
    continuation.value?.focus();
  }
});
</script>

<template>
  <dialog ref="dialog" class="servant-event" aria-labelledby="servant-event-title" @cancel.prevent="cancel" @keydown.stop>
    <header>
      <div>
        <p class="eyebrow">◇ &nbsp; Rencontre · Hall du Palais</p>
        <h2 id="servant-event-title">Le plateau fêlé</h2>
        <p class="speaker">{{ displayedChoice === 'report' ? 'Le Majordome et la servante' : 'La servante du Hall' }}</p>
        <p v-if="stage === 'arrival'" class="line" role="status">Le Majordome approche…</p>
        <p v-else-if="stage === 'vanish'" class="line" role="status">La silhouette de la servante se défait en particules noires.</p>
        <blockquote v-else-if="lines.length && stage !== 'done'" aria-live="polite">
          <p v-if="!finished && recognition" class="recognition">{{ recognition }}</p>
          <p v-for="(line, index) in lines" :key="index">
            <span v-if="stage === 'exchange'" class="speaker-turn">{{ line.speaker }} · </span>{{ line.text }}
          </p>
        </blockquote>
        <p v-else-if="description" class="line" aria-live="polite">{{ description }}</p>
      </div>
      <img :src="displayedChoice === 'report' ? butler : portrait" alt="" />
    </header>
    <div v-if="!finished" class="choices" aria-label="Choix de la rencontre">
      <button v-for="choice in choices" :key="choice.id" type="button" class="choice"
        :class="{ 'choice--pass': choice.id === 'pass' }" :data-servant-choice="choice.id" :disabled="busy || blocked || !choice.isEnabled" @click="emit('select', choice.id)">
        <span aria-hidden="true">{{ choice.id === 'pass' ? '·' : '◇' }}</span>
        <span><strong>{{ choice.label }}</strong><small v-if="choice.description">{{ choice.description }}</small></span>
        <span aria-hidden="true">›</span>
      </button>
      <button v-if="spatial" type="button" data-servant-close class="choice choice--pass" :disabled="busy" @click="emit('close')">
        <span aria-hidden="true">·</span><strong>Repartir sans décider</strong><span aria-hidden="true">›</span>
      </button>
    </div>
    <div v-else-if="reporting" class="choices">
      <button v-if="stage === 'exchange'" ref="continuation" type="button" class="choice" @click="advanceReport">
        <span aria-hidden="true">◇</span><strong>Continuer</strong><span aria-hidden="true">›</span>
      </button>
    </div>
    <div v-else class="choices">
      <p v-if="description && lines.length" class="result">{{ description }}</p>
      <div v-for="[label, detail] in recap" :key="label" class="receipt">
        <b>{{ label }}</b><span>{{ detail }}</span>
      </div>
      <div class="next-actions" :class="{ 'next-actions--with-relations': !spatial && (displayedChoice === 'help' || displayedChoice === 'report') }">
        <button ref="continuation" type="button" class="choice" :disabled="busy" @click="emit('continue')">
          <span aria-hidden="true">◇</span><strong>Reprendre la traversée</strong><span aria-hidden="true">›</span>
        </button>
        <button v-if="!spatial && (displayedChoice === 'help' || displayedChoice === 'report')" type="button" class="choice related"
          :disabled="busy" @click="emit('continue', true)">Journal · Relations</button>
      </div>
    </div>
    <p v-if="error" class="error" role="alert">{{ error }}</p>
    <footer v-if="!finished && !spatial">Les éclats réservés sont crédités au premier passage vers le Palier.</footer>
    <footer v-else-if="finished && !reporting">Rencontre résolue</footer>
  </dialog>
</template>

<style scoped>
.servant-event{position:fixed;inset:auto;right:clamp(.65rem,2.1vw,2rem);top:50%;transform:translateY(-50%);
  width:min(28rem, calc(100vw - 1.3rem));max-height:calc(100dvh - 7rem);overflow:auto;margin:0;
  padding:clamp(.8rem,1.22vw,1.2rem);color:#f2e7d4;background:radial-gradient(ellipse at 86% 20%,#2b2838,transparent 58%),#171420;
  border:1px solid #957746;border-radius:8px;box-shadow:0 12px 32px #080611ab;font-family:Georgia,serif}
.servant-event::backdrop{background:linear-gradient(90deg,transparent 57%,#07060d60)}
header{display:grid;grid-template-columns:1fr clamp(72px,8.5vw,120px);gap:.4rem;
  border-bottom:1px solid #826e5377;margin-bottom:.65rem;overflow:hidden;padding-bottom:.45rem}
header img{width:100%;height:100%;min-height:8.6rem;max-height:11.5rem;object-fit:contain;object-position:center top;
  mask-image:linear-gradient(black 74%,transparent);pointer-events:none}
.eyebrow{margin:0 0 .45rem;font:650 .65rem system-ui;letter-spacing:.14em;text-transform:uppercase;color:#e8c591}
h2{font-size:clamp(1.42rem,2.6vw,2.05rem);font-weight:400;line-height:1.04;margin:0 0 .45rem}
.recognition{color:#e1c49a}
.speaker-turn{font-style:normal;color:#e0bb83}
.receipt{display:grid;gap:.22rem;padding:.45rem .63rem;background:#d7ad7312;border-inline-start:2px solid #b79360;font-size:.88rem}
.receipt b{font:650 .61rem system-ui;letter-spacing:.11em;text-transform:uppercase;color:#e8c591}
.next-actions{display:grid;gap:.4rem;margin-top:.17rem}
.next-actions--with-relations{grid-template-columns:1.55fr 1fr}
.choice.related{display:block;text-align:center;padding:.5rem .3rem;font-size:.85rem}
.speaker,footer{margin:0;color:#d9bd90;font-size:.81rem}
blockquote,.line{margin:.65rem 0 .45rem;padding-left:.6rem;border-left:1px solid #a68b60;color:#f0e2d0;
  font-size:clamp(.89rem,1.45vw,1.09rem);font-style:italic;line-height:1.35}
blockquote p{margin:.25rem 0}
.choices{display:grid;gap:.45rem}
.choice{display:grid;grid-template-columns:1em 1fr 1em;align-items:center;gap:.55rem;width:100%;text-align:left;
  padding:.48rem .6rem;color:inherit;background:#262130;border:1px solid #856e4e9e;border-radius:4px;cursor:pointer}
.choice--pass{background:transparent}
.choice:hover:not(:disabled),.choice:focus-visible{outline:1px solid #e6bf82;background:#342b34}
.choice:disabled{opacity:.58;cursor:default}
.choice strong{display:block;font:400 1rem Georgia,serif}.choice small{display:block;margin-top:.16rem;color:#cbbba4;
  font:400 .72rem/1.26 system-ui}.choice>span[aria-hidden]{text-align:center;color:#e0bb83}
.result,.error{margin:.1rem 0 .45rem;font-size:.9rem}.error{color:#ffb5a8;margin-top:.7rem}
footer{margin-top:.65rem;color:#baa68c;text-align:right;font-size:.73rem}
</style>
