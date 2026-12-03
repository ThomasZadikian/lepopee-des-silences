<script setup lang="ts">
import { ref, watchEffect } from 'vue';
import {
  PROP_GROUND_ANCHOR_RATIO, useTerrainSprites, type PropKind,
} from '../../palace-map/composables/useTerrainSprites';
import type { MapTheme } from './mapDraft';

const props = defineProps<{ theme: MapTheme; prop: string }>();
const canvas = ref<HTMLCanvasElement>();
const { getSprite, propAspectRatio } = useTerrainSprites();

watchEffect(() => {
  const panel = canvas.value;
  if (!panel) return;
  const ctx = panel.getContext('2d');
  if (!ctx) return;
  const sprite = getSprite({ kind: 'prop', theme: props.theme, prop: props.prop as PropKind });
  const width = 52;
  const height = width / propAspectRatio;
  ctx.clearRect(0, 0, panel.width, panel.height);
  ctx.drawImage(sprite, (panel.width - width) / 2, 52 - height * PROP_GROUND_ANCHOR_RATIO, width, height);
}, { flush: 'post' });
</script>

<template>
  <span aria-hidden="true" inert>
    <canvas ref="canvas" class="atelier-decor-preview" width="64" height="62" />
  </span>
</template>

<style scoped>
.atelier-decor-preview {
  width: 4rem;
  height: 3.875rem;
  border: 1px solid #665871;
  border-radius: .3rem;
  background: #19161e;
}
</style>
