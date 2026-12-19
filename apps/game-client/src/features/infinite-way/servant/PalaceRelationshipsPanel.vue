<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import type { PalaceRelationshipFact } from '../../party/types/playerTypes';
import maid from './servante-portrait.webp';
import butler from '../../../assets/enemy-portraits/majordome-figure.webp';
import butlerFace from '../../../assets/enemy-portraits/majordome-face.webp';
import { servantRelationship, type PalaceRelationshipPerson } from './palaceRelationships';

const props = defineProps<{ facts: readonly PalaceRelationshipFact[]; loading?: boolean; error?: string | null }>();
const selected = ref<PalaceRelationshipPerson>('servant');
const inhabitants = {
  servant: { name: 'La servante', face: maid, portrait: maid },
  butler: { name: 'Le Majordome', face: butlerFace, portrait: butler },
};
const relationship = computed(() => servantRelationship(props.facts, selected.value));
const known = computed<PalaceRelationshipPerson[]>(() => props.facts.length
  ? relationship.value.hasReport ? ['servant', 'butler'] : ['servant'] : []);
const linked = computed(() => selected.value === 'butler' ? 'servant' : 'butler');
watch(known, choices => { if (!choices.includes(selected.value)) selected.value = 'servant'; });
function describe(fact: PalaceRelationshipFact) {
  if (selected.value === 'butler') return 'Tu lui as signalé l’incident du plateau.';
  return fact.choice === 'help' ? 'Tu l’as aidée à ramasser sans révéler l’enveloppe.'
    : 'Tu as signalé l’incident au Majordome.';
}
const dateFormat = new Intl.DateTimeFormat('fr-FR', { dateStyle: 'medium' });
function dateLabel(value: string | null) {
  if (!value) return '';
  const date = new Date(value);
  return Number.isNaN(date.valueOf()) ? '' : dateFormat.format(date);
}
</script>

<template>
  <section class="relationships" aria-label="Relations du Palais">
    <p v-if="error" role="alert" class="empty">{{ error }}</p>
    <p v-if="!known.length" class="empty" role="status">{{ loading ? 'Les souvenirs du Palais remontent…'
      : error ? 'Les souvenirs du compte ne sont pas disponibles pour le moment.'
      : 'Aucun souvenir partagé pour l’instant. Les rencontres qui marquent le Palais laisseront ici leur trace.' }}</p>
    <template v-else>
      <aside class="known">
        <p class="eyebrow">Visages connus</p>
        <button v-for="person in known" :key="person" type="button" class="person" :class="{ 'person--servant': person === 'servant' }"
          :aria-pressed="selected === person" @click="selected = person">
          <img :src="inhabitants[person].face" alt="">
          <span>{{ inhabitants[person].name }}<small>Hall du Palais</small></span>
        </button>
      </aside>
      <div class="figure"><img :src="inhabitants[selected].portrait" alt=""></div>
      <article class="record" aria-live="polite">
        <p class="eyebrow">Mémoire du compte</p>
        <h3>{{ inhabitants[selected].name }}</h3>
        <p class="attitude">{{ relationship.attitude }}</p>
        <h4>Ce dont le Palais se souvient</h4>
        <ol>
          <li v-for="fact in relationship.history" :key="`${fact.runId}:${fact.choice}`">
            {{ describe(fact) }}<small>Hall du Palais<span v-if="fact.source === 'historical'"> · Ancienne traversée</span><span v-else-if="dateLabel(fact.occurredAtUtc)"> · {{ dateLabel(fact.occurredAtUtc) }}</span></small>
          </li>
        </ol>
        <template v-if="relationship.hasReport">
          <h4>Liens connus</h4>
          <button type="button" class="link" @click="selected = linked">{{ inhabitants[linked].name }} · Service du Hall</button>
        </template>
        <p class="hint">Les attitudes changent ; les faits vécus restent dans le journal.</p>
      </article>
    </template>
  </section>
</template>

<style scoped>
.relationships{display:grid;grid-template-columns:minmax(155px, .7fr) minmax(100px,.85fr) minmax(0,2fr);
  gap:clamp(.65rem,2vw,1.8rem);min-height:min(53vh,28rem);padding:clamp(.8rem,2vw,1.4rem);color:#f3e7d2}
.empty{grid-column:1/-1;color:#dac6a8;margin:0;padding:1rem}
.known{display:grid;align-content:start;gap:.55rem;border-inline-end:1px solid #9a7c5155;padding-inline-end:.8rem}
.eyebrow{margin:0 0 .45rem;font:650 .65rem system-ui;letter-spacing:.14em;text-transform:uppercase;color:#e8c591}
button{color:inherit;font:inherit;cursor:pointer}
.person{display:grid;grid-template-columns:2.55rem 1fr;align-items:center;gap:.55rem;text-align:left;padding:.4rem;
  background:#272130;border:1px solid #826e5377;border-radius:4px}
.person[aria-pressed=true]{border-color:#b79461;background:#3a2d38}
.person:focus-visible,.link:focus-visible{outline:2px solid #e8c591;outline-offset:2px}
.person img{width:2.5rem;height:2.5rem;object-fit:cover;border:1px solid #946f4a;border-radius:50%}
.person--servant img{object-fit:cover;object-position:50% 10%;width:2.5rem;height:2.5rem;background:#3b3038}
.person small,.record small{display:block;color:#ccb79c;font:440 .73rem system-ui;margin-top:.17rem}
.figure{position:relative;min-height:17rem;background:radial-gradient(ellipse at 50% 54%,#b8935323,transparent 65%)}
.figure img{position:absolute;inset:0;width:100%;height:100%;object-fit:contain;object-position:center bottom;mask-image:linear-gradient(black 80%,transparent)}
.record h3{margin:0;font:400 clamp(1.6rem,3vw,2.4rem)/1.07 Georgia,serif}
.record h4{margin:.85rem 0 .35rem;font:400 1.08rem Georgia,serif;color:#f0d7ae}
.attitude{display:inline-block;margin:.6rem 0 .25rem;padding:.28rem .58rem;color:#f1ddbd;background:#352938;border:1px solid #9c7d565e;border-radius:4px}
.record ol{list-style:none;padding-inline-start:.55rem;margin:0;border-inline-start:1px solid #a68b605c}
.record li{padding:.37rem .55rem .44rem;border-bottom:1px solid #7d684528}
.link{background:#211b28;border:1px solid #826e5377;padding:.45rem .62rem;border-radius:4px}
.hint{font:440 .75rem system-ui;color:#c5af97;margin:.65rem 0 0}
@media(max-width:780px){.relationships{grid-template-columns:minmax(125px, .7fr) minmax(0,2fr)}.figure{display:none}}
</style>
