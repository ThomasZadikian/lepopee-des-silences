<script setup lang="ts">
import { hallCacheCreditPending, type HallSpatialCache } from './hallSpatialCaches';

defineProps<{
  cache: HallSpatialCache;
  inRange: boolean;
  canAct: boolean;
  error?: string;
}>();
const emit = defineEmits<{ close: []; approach: []; collect: [] }>();
</script>

<template>
  <aside class="cache-card" data-orbit-controls aria-labelledby="spatial-cache-title"
    data-spatial-cache-panel :data-cache-id="cache.anchorId" :data-state="cache.state" :data-in-range="inRange" @click.stop>
    <div class="cache-heading">
      <div>
        <p>Trésor facultatif</p>
        <h2 id="spatial-cache-title">Éclats du Palais</h2>
      </div>
      <button type="button" class="quiet" @click="emit('close')">Fermer</button>
    </div>
    <p v-if="cache.state === 'Collected'">{{ hallCacheCreditPending }}</p>
    <p v-else>{{ cache.amount }} éclats reposent au sol. Tu peux les ramasser ou poursuivre ton chemin.</p>
    <div v-if="cache.state === 'Available'" class="cache-actions">
      <button v-if="!inRange" type="button" :disabled="!canAct" @click="emit('approach')">S’approcher</button>
      <button type="button" data-spatial-cache-collect :disabled="!inRange || !canAct"
        @click="emit('collect')">Ramasser les éclats</button>
    </div>
    <p v-if="error" class="cache-error" role="alert">{{ error }}</p>
  </aside>
</template>

<style scoped>
.cache-card { position:absolute; z-index:2; top:.75rem; right:.75rem; width:min(24rem,calc(100% - 1.5rem));
  padding:.75rem .85rem; border:1px solid #97774e; border-radius:.55rem; background:radial-gradient(ellipse at 86% 22%,#33283c,#171222 74%);
  color:#f8e9d8; box-shadow:0 .55rem 1.6rem #080611ab; }
.cache-heading { display:flex; justify-content:space-between; align-items:start; gap:.6rem; padding-bottom:.48rem; border-bottom:1px solid #97774e6e; }
.cache-heading p { color:#e4be8b; margin:0; font:600 .68rem system-ui; letter-spacing:.1em; text-transform:uppercase; }
.cache-heading h2 { margin:.15rem 0 0; font:400 1.55rem/1.1 Georgia,serif; }
.cache-card > p { margin:.55rem 0; }
.cache-actions { display:flex; flex-wrap:wrap; gap:.4rem; }
button { min-height:44px; border:1px solid #927554; border-radius:.4rem; padding:.42rem .58rem; background:#282038; color:inherit; font:inherit; }
button:hover:not(:disabled),button:focus-visible { border-color:#e4be8b; }
button:disabled { opacity:.58; }
button.quiet { color:#e4be8b; font-size:.8rem; }
.cache-error { color:#f6cbaa; }
</style>
