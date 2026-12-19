<script setup lang="ts">
import { computed } from 'vue';
import portrait from '../servant/servante-portrait.webp';
import furniture from '../palace/mobilier.webp';
import type { HallBroochAction, HallBroochPlace, HallBroochStage } from './hallSpatialBrooch';

const props = defineProps<{
  place: HallBroochPlace;
  stage: HallBroochStage;
  opened: boolean;
  canRead: boolean;
  canCollect: boolean;
  disabled: boolean;
}>();
const emit = defineEmits<{ close: []; approach: []; read: []; act: [action: HallBroochAction] }>();

const lines = {
  servant: {
    unoffered: 'Je l’avais encore en dressant la console, près du grand escalier. Ma broche… Vous pourriez regarder pour moi ?',
    looking: 'La console est près du grand escalier, côté droit. C’est le dernier endroit où je l’ai vue.',
    found: 'Vous avez retrouvé quelque chose ?',
    returned: 'Vous êtes revenus… je pensais que vous l’auriez gardée.',
    declined: 'Ne vous en faites pas. Je finirai bien par la retrouver.',
  },
  console: {
    unoffered: 'La console de marbre est soigneusement dressée.',
    looking: 'Une broche en cuivre est coincée sous le rebord.',
    found: 'Le rebord est vide. Il reste à rendre la broche à la servante.',
    returned: 'La console de marbre est soigneusement dressée.',
    declined: 'La console de marbre est soigneusement dressée.',
  },
} as const;
const line = computed(() => lines[props.place][props.stage]);
</script>

<template>
  <aside class="brooch-panel" aria-labelledby="hall-brooch-title" data-orbit-controls
    :data-brooch-place="place" :data-brooch-stage="stage" @click.stop>
    <div class="brooch-heading">
      <div>
        <p>Point d’intérêt · Hall</p>
        <h2 id="hall-brooch-title">{{ place === 'servant' ? 'La servante' : 'La console' }}</h2>
      </div>
      <button type="button" class="brooch-close" @click="emit('close')">Fermer</button>
    </div>
    <div class="brooch-body">
      <div>
        <p v-if="!canRead">Approche le groupe pour {{ place === 'servant' ? 'lui parler' : 'examiner le meuble' }}.</p>
        <p v-else-if="!opened">Le groupe est à portée.</p>
        <template v-else>
          <p v-if="place === 'servant' && stage !== 'declined'" class="brooch-kicker">La broche égarée</p>
          <p class="brooch-line" aria-live="polite">{{ line }}</p>
        </template>
      </div>
      <img v-if="place === 'servant'" :src="portrait" alt="">
      <span v-else class="brooch-console" aria-hidden="true" :style="{ backgroundImage: `url(${furniture})` }" />
    </div>
    <div class="brooch-actions">
      <button v-if="!canRead" type="button" :disabled="disabled" @click="emit('approach')">S’approcher</button>
      <button v-else-if="!opened" type="button" :disabled="disabled" @click="emit('read')">
        {{ place === 'servant' ? 'Parler' : 'Examiner' }}
      </button>
      <template v-else-if="place === 'servant' && stage === 'unoffered'">
        <button type="button" :disabled="disabled" @click="emit('act', 'accept')">Je vais regarder</button>
        <button type="button" :disabled="disabled" @click="emit('act', 'decline')">Je dois continuer</button>
      </template>
      <button v-else-if="place === 'servant' && stage === 'found'" type="button"
        :disabled="disabled" @click="emit('act', 'return')">Rendre la broche</button>
      <template v-else-if="place === 'console' && stage === 'looking'">
        <button v-if="canCollect" type="button" :disabled="disabled" @click="emit('act', 'take')">Prendre la broche</button>
        <button v-else type="button" :disabled="disabled" @click="emit('approach')">S’approcher</button>
      </template>
    </div>
  </aside>
</template>

<style scoped>
.brooch-panel { position:absolute; z-index:2; top:.75rem; right:.75rem; width:min(26rem,calc(100% - 1.5rem));
  padding:.85rem; border:1px solid #97774e; border-radius:.55rem; background:radial-gradient(ellipse at 86% 22%,#33283c,#171222 74%);
  color:#f8e9d8; box-shadow:0 .55rem 1.6rem #080711a8; }
.brooch-heading { display:flex; justify-content:space-between; align-items:start; gap:.6rem; padding-bottom:.48rem; border-bottom:1px solid #97774e6e; }
.brooch-heading p,.brooch-kicker { color:#e4be8b; margin:0; font:600 .68rem system-ui; letter-spacing:.1em; text-transform:uppercase; }
.brooch-heading h2 { margin:.15rem 0 0; font:400 1.55rem/1.1 Georgia,serif; }
.brooch-body { display:grid; grid-template-columns:1fr 5rem; gap:.55rem; min-height:5rem; padding:.55rem 0; align-items:start; }
.brooch-body p { margin:.2rem 0; }
.brooch-body img { width:100%; height:6rem; object-fit:contain; object-position:top; mask-image:linear-gradient(black 74%,transparent); }
.brooch-console { width:100%; aspect-ratio:1; background-size:400% 400%; background-position:100% 0; }
.brooch-line { font:italic 1rem/1.4 Georgia,serif; }
.brooch-actions { display:flex; flex-wrap:wrap; gap:.4rem; }
button { min-height:44px; border:1px solid #927554; border-radius:.4rem; padding:.42rem .58rem; background:#282038; color:inherit; font:inherit; }
button:hover:not(:disabled),button:focus-visible { border-color:#e4be8b; }
button:disabled { opacity:.58; }
.brooch-close { padding:.28rem .48rem; color:#e4be8b; font-size:.8rem; }
</style>
