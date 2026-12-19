<script setup lang="ts">
import { palaceLandmarkLabels, type SpatialPalaceSite } from './spatialPalaceEcho';

defineProps<{
  site: SpatialPalaceSite;
  inRange: boolean;
  canAct: boolean;
  error?: string;
}>();
const emit = defineEmits<{ close: []; approach: []; inspect: [] }>();
</script>

<template>
  <aside class="landmark-card" data-orbit-controls aria-labelledby="spatial-echo-landmark-title"
    data-spatial-echo-panel :data-site="site.landmark" :data-discovered="site.discovered" :data-in-range="inRange" @click.stop>
    <div class="landmark-heading">
      <div>
        <p>Écho du Palais</p>
        <h2 id="spatial-echo-landmark-title">{{ palaceLandmarkLabels[site.landmark] }}</h2>
      </div>
      <button type="button" class="quiet" @click="emit('close')">Fermer</button>
    </div>
    <div class="landmark-actions">
      <button v-if="!inRange" type="button" :disabled="!canAct" @click="emit('approach')">S’approcher</button>
      <button type="button" data-spatial-echo-inspect :disabled="!inRange || !canAct"
        @click="emit('inspect')">{{ site.discovered ? 'Relire l’Écho' : 'Examiner' }}</button>
    </div>
    <p v-if="error" class="landmark-error" role="alert">{{ error }}</p>
  </aside>
</template>

<style scoped>
.landmark-card { position:absolute; z-index:2; top:.75rem; right:.75rem; width:min(24rem,calc(100% - 1.5rem));
  padding:.75rem .85rem; border:1px solid #97774e; border-radius:.55rem; background:radial-gradient(ellipse at 86% 22%,#33283c,#171222 74%);
  color:#f8e9d8; box-shadow:0 12px 32px #080611ab; }
.landmark-heading { display:flex; justify-content:space-between; align-items:start; gap:.6rem; padding-bottom:.48rem; border-bottom:1px solid #97774e6e; }
.landmark-heading p { color:#e4be8b; margin:0; font:600 .68rem system-ui; letter-spacing:.1em; text-transform:uppercase; }
.landmark-heading h2 { margin:.15rem 0 0; font:400 1.55rem/1.1 Georgia,serif; }
.landmark-actions { display:flex; flex-wrap:wrap; gap:.4rem; margin-top:.52rem; }
button { min-height:44px; border:1px solid #927554; border-radius:.4rem; padding:.42rem .58rem; background:#282038; color:inherit; font:inherit; }
button:hover:not(:disabled),button:focus-visible { border-color:#e4be8b; }
button:disabled { opacity:.58; }
button.quiet { color:#e4be8b; font-size:.8rem; }
.landmark-error { color:#f6cbaa; }
</style>
