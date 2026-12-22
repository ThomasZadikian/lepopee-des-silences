<script setup lang="ts">
import { ref } from 'vue';
import TeamHub from '../../pages/TeamHubPage.vue';
import NvIcon from '../../ui/nocturne/NvIcon.vue';

const open=defineModel<boolean>('open',{default:false});
const dialog=ref<HTMLDialogElement>();

function reveal() {
  dialog.value?.showModal();
  open.value=dialog.value?.open ?? false;
}
function close() {
  dialog.value?.close();
  open.value=false;
}
</script>

<template>
  <div class="explorer-notebook">
    <button type="button" class="explorer-notebook__toggle" aria-label="Carnet des explorateurs"
      aria-haspopup="dialog" :aria-expanded="open" @click="reveal">
      <NvIcon name="book"/> Carnet
    </button>
    <dialog ref="dialog" class="explorer-notebook__book" aria-label="Carnet des explorateurs"
      @cancel.prevent="close" @close="open=false" @keydown.stop>
      <div class="explorer-notebook__header">
        <h2>Carnet des explorateurs</h2>
        <button type="button" aria-label="Fermer le carnet" autofocus @click="close"><NvIcon name="close"/></button>
      </div>
      <p class="explorer-notebook__context">Statistiques du profil, hors traversée.</p>
      <TeamHub v-if="open" embedded profile-only initial-tab="statistiques"/>
    </dialog>
  </div>
</template>

<style scoped>
.explorer-notebook{pointer-events:auto}
.explorer-notebook__toggle{display:inline-flex;align-items:center;gap:.45rem;min-height:44px;padding:0 1.15rem;border:0;
  color:#fff0d6;background:var(--wash,#241c31) center/100% 100% no-repeat;text-shadow:0 1px 5px #090714;cursor:pointer;font:inherit}
.explorer-notebook__toggle svg{width:1.05rem;height:1.05rem;color:#ffda99}
.explorer-notebook__book{box-sizing:border-box;width:min(64rem,calc(100vw - 32px));max-height:calc(100dvh - 32px);
  padding:clamp(.85rem,2.4vw,2rem);border:1px solid #bc96638c;border-radius:5px;color:#fff0d6;background:#1a1626 var(--wash,none) center/100% 100%;box-shadow:0 14px 40px #090710a0}
.explorer-notebook__book::backdrop{background:#0b07148c}
.explorer-notebook__header{display:flex;align-items:center;justify-content:space-between;gap:1rem}
.explorer-notebook__header h2{margin:0;color:#ffda99;font:italic 1.35rem var(--nv-serif,Georgia,serif)}
.explorer-notebook__header button{display:grid;place-items:center;min-height:44px;min-width:44px;color:#ffda99;border:1px solid #bc96636b;background:#141022b8;cursor:pointer}
.explorer-notebook__toggle:focus-visible,.explorer-notebook__header button:focus-visible{outline:2px solid #ffd684;outline-offset:3px}
.explorer-notebook__context{margin:0 0 .65rem;color:#dbc7a8;font-size:.85rem}
.explorer-notebook__book :deep(.team-hub__title){display:none}
.explorer-notebook__book :deep(.team-hub__tabs){flex-wrap:wrap}
</style>
