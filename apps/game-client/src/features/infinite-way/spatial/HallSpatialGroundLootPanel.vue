<script setup lang="ts">
import ItemRarityLabel from '@/shared/components/ItemRarityLabel.vue';
import type { GroundItemDto } from '../../runs/types/runTypes';

defineProps<{
  items: readonly GroundItemDto[];
  canApproach: boolean;
  canCollect: boolean;
  busy: boolean;
  error?: string;
}>();
const emit = defineEmits<{ approach: []; collect: [groundItemId: string]; close: [] }>();
</script>

<template>
  <aside class="ground-card" aria-label="Butin du Veilleur" data-orbit-controls
    data-spatial-ground-panel :data-in-range="canCollect" @click.stop>
    <div class="ground-card__heading">
      <div>
        <p>Au sol</p>
        <h2>Butin du Veilleur</h2>
      </div>
      <button type="button" data-spatial-ground-close :disabled="busy" @click="emit('close')">Fermer</button>
    </div>
    <ul v-if="items.length">
      <li v-for="item in items" :key="item.id">
        <div>
          <strong>{{ item.displayName }}</strong>
          <small><ItemRarityLabel :rarity="item.rarity" /></small>
        </div>
        <button type="button" data-spatial-ground-collect :data-ground-item-id="item.id"
          :aria-label="`Ramasser : ${item.displayName}`" :disabled="busy || !canCollect"
          @click="emit('collect', item.id)">Ramasser</button>
      </li>
    </ul>
    <p v-else>Aucun objet ne reste au sol.</p>
    <button v-if="items.length && !canCollect" type="button" data-spatial-ground-approach
      :disabled="busy || !canApproach" @click="emit('approach')">S’approcher</button>
    <p v-if="error" class="ground-card__error" role="alert">{{ error }}</p>
  </aside>
</template>

<style scoped>
.ground-card { position:absolute; z-index:2; top:.75rem; right:.75rem; width:min(24rem,calc(100% - 1.5rem));
  padding:.85rem 1rem; border:1px solid #857051; border-radius:.72rem;
  color:#f1e4d7; background:linear-gradient(145deg,#2c2133f5,#17121deF); box-shadow:0 .7rem 2rem #1009168c; }
.ground-card__heading, li { display:flex; align-items:center; justify-content:space-between; gap:.6rem; }
.ground-card__heading p { color:#e7c186; font-weight:700; font-size:.72rem; text-transform:uppercase; letter-spacing:.12em; }
p, h2 { margin:0; }
h2 { font-size:1.45rem; line-height:1.15; }
ul { max-height:12rem; overflow:auto; margin:.6rem 0; padding:0; list-style:none; }
li { padding:.35rem 0; border-top:1px solid #6c586f; }
small { display:block; color:#d5c5d6; }
button { padding:.35rem .62rem; border:1px solid #8a725c; border-radius:.5rem; color:#f1e4d7; background:#2c2232; font:inherit; }
button:not(:disabled) { cursor:pointer; }
button:hover:not(:disabled),button:focus-visible { background:#413047; }
button:disabled { opacity:.58; }
.ground-card__error { margin-top:.4rem; color:#ffd0c7; }
</style>
