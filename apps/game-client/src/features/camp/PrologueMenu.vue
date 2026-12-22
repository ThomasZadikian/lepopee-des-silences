<script setup lang="ts">
import {ref} from 'vue';

const open=defineModel<boolean>('open',{default:false});
const emit=defineEmits<{leave:[]}>();
const dialog=ref<HTMLDialogElement>();

function show() {
  dialog.value?.showModal();
  open.value=dialog.value?.open ?? false;
}
function close() {
  dialog.value?.close();
  open.value=false;
}
function leave() {
  close();
  emit('leave');
}
</script>

<template>
  <div class="prologue-menu">
    <button type="button" class="prologue-menu__toggle" aria-haspopup="dialog" :aria-expanded="open" @click="show">Menu</button>
    <dialog ref="dialog" aria-label="Menu du prologue" @cancel.prevent="close" @close="open=false" @keydown.stop>
      <h2>Menu</h2>
      <p>Quitter le prologue ramène au menu de traversée. Cette exploration n’est pas sauvegardée.</p>
      <div class="prologue-menu__choices">
        <button type="button" autofocus @click="close">Reprendre</button>
        <button type="button" @click="leave">Retour au menu</button>
      </div>
    </dialog>
  </div>
</template>

<style scoped>
.prologue-menu{pointer-events:auto}
.prologue-menu__toggle{min-height:44px;padding:0 1.65rem;color:#fff0d6;background:var(--wash,#241c31) center/100% 100% no-repeat;border:0;text-shadow:0 1px 5px #090714;cursor:pointer;font:inherit}
.prologue-menu__toggle:focus-visible,dialog button:focus-visible{outline:2px solid #ffd684;outline-offset:3px}
dialog{box-sizing:border-box;width:min(410px,calc(100vw - 32px));padding:1.05rem 1.25rem;border:1px solid #bc96638c;background:#21192ded;color:#fff0d6;font:16px/1.4 var(--nv-serif,serif);box-shadow:0 12px 32px #090710a0}
dialog::backdrop{background:#0b07146b}
h2{font-size:1.25rem;font-style:italic;color:#ffda99;margin:0}
p{margin:.5rem 0 .75rem}
.prologue-menu__choices{display:flex;justify-content:flex-end;flex-wrap:wrap;gap:.45rem}
dialog button{min-height:44px;color:#ffdfaa;padding:.35rem .7rem;border:1px solid #bc96636b;background:#141022b8;cursor:pointer;font:inherit}
dialog button:hover{background:#33243f}
</style>
