<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue';
import { getOutcomeChoices, type CurrentEventChoiceResultDto, type EventOutcomeDto } from '../../events/types/eventTypes';
import portrait from './servante-portrait.webp';

const props = defineProps<{
  outcome: EventOutcomeDto | null;
  result: CurrentEventChoiceResultDto | null;
  busy: boolean;
  error?: string | null;
}>();
const emit = defineEmits<{ select: [choiceId: string]; continue: [] }>();
const dialog = ref<HTMLDialogElement>();
const continuation = ref<HTMLButtonElement>();
const finished = computed(() => !!props.result || props.outcome?.requiresPlayerChoice === false);
const choices = computed(() => props.outcome ? getOutcomeChoices(props.outcome) : []);
const lines = computed(() => props.result?.narrativeFragments ?? props.outcome?.narrativeFragments ?? []);
const description = computed(() => {
  const text = props.result?.description ?? props.result?.message ?? props.outcome?.description;
  return lines.value.some(line => line.text === text) ? undefined : text;
});

onMounted(() => dialog.value?.showModal());
watch([finished, () => props.busy], async ([done, busy]) => {
  if (done && !busy) {
    await nextTick();
    continuation.value?.focus();
  }
});
</script>

<template>
  <dialog ref="dialog" class="servant-event" aria-labelledby="servant-event-title" @cancel.prevent @keydown.stop>
    <header>
      <div>
        <p class="eyebrow">◇ &nbsp; Rencontre · Hall du Palais</p>
        <h2 id="servant-event-title">Le plateau fêlé</h2>
        <p class="speaker">La servante du Hall</p>
        <blockquote v-if="lines.length" aria-live="polite">
          <p v-for="(line, index) in lines" :key="index">{{ line.text }}</p>
        </blockquote>
        <p v-else-if="description" class="line" aria-live="polite">{{ description }}</p>
      </div>
      <img :src="portrait" alt="" />
    </header>
    <div v-if="!finished" class="choices" aria-label="Choix de la rencontre">
      <button v-for="choice in choices" :key="choice.id" type="button" class="choice"
        :class="{ 'choice--pass': choice.id === 'pass' }" :disabled="busy || !choice.isEnabled" @click="emit('select', choice.id)">
        <span aria-hidden="true">{{ choice.id === 'pass' ? '·' : '◇' }}</span>
        <span><strong>{{ choice.label }}</strong><small v-if="choice.description">{{ choice.description }}</small></span>
        <span aria-hidden="true">›</span>
      </button>
    </div>
    <div v-else class="choices" aria-live="polite">
      <p v-if="description && lines.length" class="result">{{ description }}</p>
      <button ref="continuation" type="button" class="choice" :disabled="busy" @click="emit('continue')">
        <span aria-hidden="true">◇</span><strong>Reprendre la traversée</strong><span aria-hidden="true">›</span>
      </button>
    </div>
    <p v-if="error" class="error" role="alert">{{ error }}</p>
    <footer>{{ finished ? 'Rencontre résolue' : 'Aucun combat · Aucun coût' }} · Dialogue provisoire</footer>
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
