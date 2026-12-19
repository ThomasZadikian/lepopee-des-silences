<script setup lang="ts">
import type { HallSpatialRestSite } from './hallSpatialPreviewApi';

defineProps<{
  site: HallSpatialRestSite;
  inRange: boolean;
  canAct: boolean;
  error?: string;
}>();
const emit = defineEmits<{ close: []; approach: []; rest: [] }>();
</script>

<template>
  <aside class="camp-card" data-orbit-controls aria-labelledby="hall-spatial-camp-title"
    data-spatial-rest-panel :data-used="site.used" :data-in-range="inRange" @click.stop>
    <div class="camp-heading">
      <div>
        <p>Halte facultative</p>
        <h2 id="hall-spatial-camp-title">Feu de camp</h2>
      </div>
      <button type="button" class="quiet" @click="emit('close')">Fermer</button>
    </div>
    <p v-if="site.used">Il ne reste que des braises. Ce feu a déjà servi pendant cette traversée du Hall.</p>
    <p v-else>Une seule halte ici : jusqu’à {{ site.recoveryPercent }} % des PV et du mana maximum, pour les héros encore debout.</p>
    <div class="camp-choices">
      <button v-if="!site.used && !inRange" type="button" :disabled="!canAct" @click="emit('approach')">S’approcher</button>
      <button type="button" :disabled="!canAct || !inRange || site.used" @click="emit('rest')">Se reposer</button>
    </div>
    <p v-if="error" class="camp-error" role="alert">{{ error }}</p>
  </aside>
</template>

<style scoped>
.camp-card { position:absolute; z-index:2; top:.75rem; right:.75rem; width:min(23rem,calc(100% - 1.5rem));
  padding:.75rem .85rem; border:1px solid #97774e; border-radius:.55rem; background:radial-gradient(ellipse at 86% 22%,#33283c,#171222 74%);
  color:#f8e9d8; box-shadow:0 .55rem 1.6rem #080711a8; }
.camp-heading { display:flex; justify-content:space-between; align-items:start; gap:.6rem; padding-bottom:.48rem; border-bottom:1px solid #97774e6e; }
.camp-heading p { color:#e4be8b; margin:0; font:600 .68rem system-ui; letter-spacing:.1em; text-transform:uppercase; }
.camp-heading h2 { margin:.15rem 0 0; font:400 1.55rem/1.1 Georgia,serif; }
.camp-card > p { margin:.55rem 0; }
.camp-choices { display:flex; flex-wrap:wrap; gap:.4rem; }
button { min-height:44px; border:1px solid #927554; border-radius:.4rem; padding:.42rem .58rem; background:#282038; color:inherit; font:inherit; }
button:hover:not(:disabled),button:focus-visible { border-color:#e4be8b; }
button:disabled { opacity:.58; }
button.quiet { color:#e4be8b; font-size:.8rem; }
.camp-error { color:#f6cbaa; }
</style>
