<script setup lang="ts">
import type { HallSpatialEncounterPreview } from './hallSpatialPreviewApi';

defineProps<{
  encounter: HallSpatialEncounterPreview;
  inRange: boolean;
  canApproach: boolean;
  canFight?: boolean;
}>();
const emit = defineEmits<{ close: []; approach: []; fight: [] }>();
</script>

<template>
  <aside class="threat-card" data-orbit-controls aria-labelledby="hall-spatial-threat-name"
    :data-spatial-threat-preview="encounter.id" :data-in-range="inRange" @click.stop>
    <div class="threat-heading">
      <div>
        <p>Rencontre facultative</p>
        <h2 id="hall-spatial-threat-name">{{ encounter.displayName }}</h2>
      </div>
      <button type="button" class="quiet" @click="emit('close')">Fermer</button>
    </div>
    <p>{{ inRange ? 'Le groupe est à portée. C’est à toi de choisir.' : 'Tu peux t’approcher de ce Veilleur ou continuer ton chemin.' }}</p>
    <div class="threat-choices">
      <button v-if="!inRange" type="button" :disabled="!canApproach" @click="emit('approach')">S’approcher</button>
      <button type="button" :disabled="!canFight"
        :aria-describedby="!encounter.enabled ? 'hall-spatial-fight-disabled' : undefined"
        @click="emit('fight')">Affronter</button>
    </div>
    <p v-if="!encounter.enabled" id="hall-spatial-fight-disabled" class="threat-note">Le combat n’est pas encore disponible dans cet aperçu.</p>
  </aside>
</template>

<style scoped>
.threat-card { position:absolute; z-index:2; top:.75rem; right:.75rem; width:min(23rem,calc(100% - 1.5rem));
  padding:.75rem .85rem; border:1px solid #97774e; border-radius:.55rem; background:radial-gradient(ellipse at 86% 22%,#33283c,#171222 74%);
  color:#f8e9d8; box-shadow:0 .55rem 1.6rem #080711a8; }
.threat-heading { display:flex; justify-content:space-between; align-items:start; gap:.6rem; padding-bottom:.48rem; border-bottom:1px solid #97774e6e; }
.threat-heading p { color:#e4be8b; margin:0; font:600 .68rem system-ui; letter-spacing:.1em; text-transform:uppercase; }
.threat-heading h2 { margin:.15rem 0 0; font:400 1.55rem/1.1 Georgia,serif; }
.threat-card > p { margin:.55rem 0; }
.threat-card > .threat-note { margin:.35rem 0 0; color:#d5c6e1; font-size:.8rem; }
.threat-choices { display:flex; flex-wrap:wrap; gap:.4rem; }
button { min-height:44px; border:1px solid #927554; border-radius:.4rem; padding:.42rem .58rem; background:#282038; color:inherit; font:inherit; }
button:hover:not(:disabled),button:focus-visible { border-color:#e4be8b; }
button:disabled { opacity:.58; }
button.quiet { color:#e4be8b; font-size:.8rem; }
</style>
