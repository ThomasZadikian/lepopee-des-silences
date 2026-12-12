<script setup lang="ts">
import { computed } from 'vue';

const props = defineProps<{ enemyBonusPercent: number }>();
const format = new Intl.NumberFormat('fr-FR', { maximumFractionDigits: 2 });
const multiplier = computed(() => format.format(1 + props.enemyBonusPercent / 100));
</script>

<template>
  <aside class="room-modifiers" aria-label="Modificateurs">
    <strong class="room-modifiers__heading">Modificateurs</strong>
    <dl>
      <div>
        <dt>Progression des salles</dt>
        <dd><strong>×{{ multiplier }}</strong> <span>(+{{ enemyBonusPercent }}&nbsp;%)</span></dd>
      </div>
    </dl>
    <small>Caractéristiques de base des ennemis</small>
  </aside>
</template>

<style scoped>
.room-modifiers {
  min-width: 13rem;
  padding: .38rem .65rem;
  text-align: left;
  border: 1px solid #759e9a;
  border-radius: 8px;
  background: #102338f5;
  color: #f5f0e2;
  font: .78rem/1.3 system-ui, sans-serif;
}
.room-modifiers__heading {
  color: #ffda99;
  font-size: .64rem;
  letter-spacing: .12em;
  text-transform: uppercase;
}
dl { margin: .15rem 0 0; }
dl div { display: flex; flex-wrap: wrap; align-items: baseline; gap: .1rem .75rem; justify-content: space-between; }
dd { margin: 0; color: #c6ffeb; white-space: nowrap; font-variant-numeric: tabular-nums; }
small { color: #c2cbd8; }
</style>
