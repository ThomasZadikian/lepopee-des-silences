<script setup lang="ts">
import type { HallSpatialTrayView } from './hallSpatialTray';

defineProps<{
  view: HallSpatialTrayView;
  inRange: boolean;
  canAct: boolean;
}>();
const emit = defineEmits<{ close: []; approach: []; open: [] }>();
</script>

<template>
  <aside class="tray-card" data-orbit-controls aria-labelledby="spatial-tray-name" data-spatial-tray-panel
    :data-state="view.state" :data-in-range="inRange" @click.stop>
    <div class="tray-heading">
      <div>
        <p>Rencontre facultative</p>
        <h2 id="spatial-tray-name">{{ view.encounter.title }}</h2>
      </div>
      <button type="button" class="quiet" @click="emit('close')">Fermer</button>
    </div>
    <p v-if="view.state === 'Resolved'">La rencontre est déjà résolue. Tu peux relire ce qui s’est passé.</p>
    <p v-else-if="view.state === 'Busy'">La rencontre n’est pas disponible pour l’instant.</p>
    <p v-else>La servante a fait tomber son plateau. Tu peux lui parler ou continuer ton chemin.</p>
    <div class="tray-actions">
      <button v-if="!inRange" type="button" :disabled="!canAct" @click="emit('approach')">S’approcher</button>
      <button type="button" data-spatial-tray-open :disabled="!canAct || !inRange || view.state === 'Busy'" @click="emit('open')">
        {{ view.state === 'Resolved' ? 'Relire le résultat' : 'Parler à la servante' }}
      </button>
    </div>
  </aside>
</template>

<style scoped>
.tray-card { position:absolute; z-index:2; top:.75rem; right:.75rem; width:min(24rem,calc(100% - 1.5rem));
  padding:.75rem .85rem; border:1px solid #97774e; border-radius:.55rem; background:radial-gradient(ellipse at 86% 22%,#33283c,#171222 74%);
  color:#f8e9d8; box-shadow:0 .55rem 1.6rem #080711a8; }
.tray-heading { display:flex; justify-content:space-between; align-items:start; gap:.6rem; padding-bottom:.48rem; border-bottom:1px solid #97774e6e; }
.tray-heading p { color:#e4be8b; margin:0; font:600 .68rem system-ui; letter-spacing:.1em; text-transform:uppercase; }
.tray-heading h2 { margin:.15rem 0 0; font:400 1.55rem/1.1 Georgia,serif; }
.tray-card > p { margin:.55rem 0; }
.tray-actions { display:flex; flex-wrap:wrap; gap:.4rem; }
button { min-height:44px; border:1px solid #927554; border-radius:.4rem; padding:.42rem .58rem; background:#282038; color:inherit; font:inherit; }
button:hover:not(:disabled),button:focus-visible { border-color:#e4be8b; }
button:disabled { opacity:.58; }
button.quiet { color:#e4be8b; font-size:.8rem; }
</style>
