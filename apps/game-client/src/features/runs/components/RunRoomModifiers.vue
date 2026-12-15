<script setup lang="ts">
import type { PalaceMemoryDto } from '../types/runTypes';

defineProps<{ enemyBonusPercent: number; memory?: PalaceMemoryDto | null }>();
</script>

<template>
  <aside class="room-modifiers" aria-label="Modificateurs">
    <strong class="room-modifiers__heading">Modificateurs</strong>
    <dl>
      <div>
        <dt>Progression des salles</dt>
        <dd><strong>+{{ enemyBonusPercent }}&nbsp;%</strong></dd>
      </div>
    </dl>
    <small>Caractéristiques de base des ennemis</small>
    <details v-if="memory" class="palace-memory" aria-label="Mémoire du Palais">
      <summary>
        <span class="palace-memory__label" aria-live="polite">
          <small class="palace-memory__kicker">Mémoire du Palais</small>
          <strong>{{ memory.label }}</strong>
        </span>
      </summary>
      <p class="palace-memory__detail">{{ memory.description }}</p>
    </details>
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
.palace-memory {
  position: relative;
  margin-top: .44rem;
  padding-top: .36rem;
  border-top: 1px solid #759e9a80;
}
.palace-memory summary { cursor: pointer; color: #ffda99; }
.palace-memory summary:focus-visible { outline: 1px solid #ffda99; outline-offset: 3px; }
.palace-memory__label { display: inline-flex; gap: .3rem; align-items: baseline; flex-wrap: wrap; }
.palace-memory__kicker { color: #ffda99; }
.palace-memory strong { color: #f5f0e2; }
.palace-memory__detail {
  position: absolute;
  z-index: 4;
  inset: calc(100% + .45rem) 0 auto auto;
  width: max-content;
  max-width: 27ch;
  padding: .5rem .65rem;
  margin: 0;
  border: 1px solid #759e9a;
  border-radius: 8px;
  background: #102338;
  color: #f5f0e2;
  box-shadow: 0 5px 16px #0005;
}
</style>
