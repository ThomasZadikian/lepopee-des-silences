<script setup lang="ts">
import { computed } from 'vue';
import { nocturneRarityAttrs } from '../theme/nocturneRarity';
import { itemRarityMeta, type ItemRarityMeta } from '../theme/typeColors';

const props = defineProps<{ rarity: string | null | undefined | ItemRarityMeta }>();
const meta = computed(() => typeof props.rarity === 'object' && props.rarity !== null
  ? props.rarity : itemRarityMeta(props.rarity));
</script>

<template>
  <span class="nocturne-rarity-label rarity-prism-label" v-bind="nocturneRarityAttrs(meta)">
    <span v-if="meta.code" class="nocturne-rarity-label__diamond" aria-hidden="true" />
    {{ meta.code ? meta.label : 'Rareté inconnue' }}
  </span>
</template>

<style>
.nocturne-rarity-label {
  display: inline-flex;
  align-items: center;
  column-gap: .4em;
  color: var(--item-rarity-color, inherit);
  font-family: var(--font-mono, monospace);
  font-size: .73em;
  font-weight: 600;
  letter-spacing: .065em;
  line-height: 1.3;
}
.nocturne-rarity-label__diamond {
  width: .66em;
  height: .66em;
  display: block;
  flex: 0 0 auto;
  transform: rotate(45deg);
  border-radius: 1px;
  background: currentColor;
  box-shadow: 0 0 .45rem color-mix(in srgb, currentColor 50%, transparent);
}
:where(.carnet-paper) .nocturne-rarity-label[data-item-rarity] {
  /* Preserve the Catalog color even on the remaining parchment overlays. */
  background-color: #222630;
  border-radius: 3px;
  padding: .12em .36em;
}
.nocturne-rarity-label[data-item-rarity="chromatic"] .nocturne-rarity-label__diamond {
  background: var(--item-rarity-prism);
}
.nocturne-rarity-surface[data-item-rarity] {
  --nocturne-rarity-light: color-mix(in srgb, var(--item-rarity-color) 75%, transparent);
  --nocturne-rarity-edge: linear-gradient(var(--item-rarity-color), var(--item-rarity-color));
}
.nocturne-rarity-surface[data-item-rarity="chromatic"] {
  --nocturne-rarity-edge: var(--item-rarity-prism);
}
.nocturne-rarity-surface[data-item-rarity] {
  position: relative;
  box-shadow: inset .31rem 0 .63rem -.45rem var(--nocturne-rarity-light), 0 0 .55rem -.27rem var(--nocturne-rarity-light);
}
.nocturne-rarity-surface[data-item-rarity]::before {
  content: "";
  position: absolute;
  inset-block: .2rem;
  inset-inline-start: 0;
  inline-size: 2px;
  border-radius: 2px;
  background: var(--nocturne-rarity-edge);
  pointer-events: none;
}
.nocturne-rarity-surface[aria-pressed="true"], .nocturne-rarity-surface.nocturne-rarity-picked {
  /* Keep the ivory selection even while an independent keyboard outline is visible. */
  box-shadow: inset 0 0 0 1px #fff0d6, inset .31rem 0 .63rem -.45rem var(--nocturne-rarity-light, transparent);
}
.nocturne-rarity-surface:focus-visible {
  outline: 2px dashed #fff0d6;
  outline-offset: 3px;
}
.nocturne-rarity-check {
  flex: 0 0 auto;
  color: #fff0d6;
}
</style>
