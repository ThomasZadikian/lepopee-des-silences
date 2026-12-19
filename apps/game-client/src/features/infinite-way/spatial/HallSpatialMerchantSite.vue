<script setup lang="ts">
import type { HallSpatialMerchantView } from './hallSpatialMerchant';

defineProps<{ view: HallSpatialMerchantView; inRange: boolean; canApproach: boolean; busy: boolean; error?: string }>();
const emit = defineEmits<{ close: []; approach: []; open: [] }>();
</script>

<template>
  <aside class="counter-site" data-spatial-merchant-panel :data-in-range="inRange" :data-state="view.state" aria-label="Le Comptoir du Hall">
    <strong>Le Comptoir du Hall</strong>
    <p v-if="view.state === 'traded'">L’échange de cette salle a été effectué. Le Comptoir reste consultable.</p>
    <p v-else-if="view.state === 'pending'">Un échange attend la confirmation du serveur.</p>
    <p v-else>La marchande propose un échange par traversée du Hall.</p>
    <p v-if="error" role="alert">{{ error }}</p>
    <div>
      <button v-if="!inRange" type="button" :disabled="!canApproach" @click="emit('approach')">S’approcher</button>
      <button v-else type="button" data-spatial-merchant-open :disabled="busy" @click="emit('open')">
        {{ view.state === 'available' ? 'Ouvrir le Comptoir' : 'Consulter le Comptoir' }}
      </button>
      <button type="button" :disabled="busy" @click="emit('close')">Fermer</button>
    </div>
  </aside>
</template>

<style scoped>
.counter-site { position:absolute; z-index:2; left:.7rem; bottom:.7rem; max-width:min(23rem,calc(100% - 1.4rem)); color:#f8e9d8;
  padding:.65rem .85rem; border:1px solid #97774e; border-radius:.6rem; background:#21192ce8; box-shadow:0 .35rem 1rem #0008; }
p { margin:.3rem 0 .45rem; color:#d5c6e1; }
div { display:flex; flex-wrap:wrap; gap:.45rem; }
button { min-height:44px; padding:.35rem .65rem; border:1px solid #705d83; border-radius:.45rem; background:#221831; color:inherit; }
button:focus-visible { outline:2px solid #efc88d; }
button:disabled { opacity:.58; }
</style>
