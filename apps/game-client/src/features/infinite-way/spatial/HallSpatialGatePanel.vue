<script setup lang="ts">
import type { HallSpatialGateView } from './hallSpatialPreviewApi';

defineProps<{
  site: 'threshold';
  gate: HallSpatialGateView;
  inRange: boolean;
  canAct: boolean;
  error?: string;
}>();
const emit = defineEmits<{ close: []; approach: []; commit: [] }>();
</script>

<template>
  <aside class="gate-card" data-orbit-controls aria-labelledby="spatial-gate-site-title"
    data-spatial-gate-panel :data-site="site" :data-stage="gate.stage" :data-in-range="inRange">
    <div class="gate-heading">
      <div>
        <p>Passage vers le Palier</p>
        <h2 id="spatial-gate-site-title">Porte du Palier</h2>
      </div>
      <button type="button" class="quiet" @click="emit('close')">Fermer</button>
    </div>
    <p>Him’Lit garde le passage. Le groupe est-il prêt à l’affronter ?</p>
    <div class="gate-actions">
      <button v-if="!inRange" type="button" :disabled="!canAct" @click="emit('approach')">S’approcher</button>
      <button type="button" data-spatial-gate-commit :disabled="!inRange || !canAct" @click="emit('commit')">Affronter Him’Lit</button>
    </div>
    <p v-if="error" class="gate-error" role="alert">{{ error }}</p>
  </aside>
</template>

<style scoped>
.gate-card { position:absolute; z-index:2; top:.75rem; right:.75rem; width:min(24rem,calc(100% - 1.5rem));
  padding:.75rem .85rem; border:1px solid #97774e; border-radius:.55rem; background:radial-gradient(ellipse at 86% 22%,#33283c,#171222 74%);
  color:#f8e9d8; box-shadow:0 .55rem 1.6rem #080711a8; }
.gate-heading { display:flex; justify-content:space-between; align-items:start; gap:.6rem; padding-bottom:.48rem; border-bottom:1px solid #97774e6e; }
.gate-heading p { color:#e4be8b; margin:0; font:600 .68rem system-ui; letter-spacing:.1em; text-transform:uppercase; }
.gate-heading h2 { margin:.15rem 0 0; font:400 1.55rem/1.1 Georgia,serif; }
.gate-card > p { margin:.55rem 0; }
.gate-actions { display:flex; flex-wrap:wrap; gap:.4rem; }
button { min-height:44px; border:1px solid #927554; border-radius:.4rem; padding:.42rem .58rem; background:#282038; color:inherit; font:inherit; }
button:hover:not(:disabled),button:focus-visible { border-color:#e4be8b; }
button:disabled { opacity:.58; }
button.quiet { color:#e4be8b; font-size:.8rem; }
.gate-error { color:#f6cbaa; }
</style>
