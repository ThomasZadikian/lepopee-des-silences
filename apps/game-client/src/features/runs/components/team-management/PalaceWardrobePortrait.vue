<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue';
import { battleFigureFor } from '../../../side-battle/battleArtRegistry';
import { asSvgPath, profileDesigns } from '../../../side-battle/figureProfiles';

const props = withDefaults(defineProps<{ definitionKey: string; compact?: boolean }>(), { compact: false });
const figure = computed(() => battleFigureFor(props.definitionKey, 'ally'));
const profile = computed(() => profileDesigns[figure.value] ?? profileDesigns.porteur!);
const canvas = ref<HTMLCanvasElement>();
const rendered = ref(false);
let request = 0;

async function paint() {
  const current = ++request;
  if (props.compact || !canvas.value || typeof WebGL2RenderingContext === 'undefined') return;
  const { renderWardrobeFigure } = await import('./wardrobeFigure');
  if (current !== request || !canvas.value) return;
  rendered.value = renderWardrobeFigure(canvas.value, figure.value);
}
onMounted(paint);
watch(figure, paint);
onUnmounted(() => { ++request; });
</script>

<template>
  <span class="wardrobe-portrait" :class="{ 'wardrobe-portrait--compact': compact }" aria-hidden="true">
    <svg v-if="!rendered" :viewBox="profile.viewBox.join(' ')">
      <path v-for="layer in profile.layers" :key="layer.name" :d="asSvgPath(layer)" :fill="layer.color" />
    </svg>
    <canvas v-if="!compact" v-show="rendered" ref="canvas" width="480" height="600" />
  </span>
</template>

<style scoped>
.wardrobe-portrait { display:block; position:relative; width:100%; aspect-ratio:4/5; filter: drop-shadow(0 6px 6px #000a); }
.wardrobe-portrait :is(svg,canvas) { position:absolute; inset:0; width:100%; height:100%; object-fit:contain; }
.wardrobe-portrait--compact { width:2.5rem; height:2.5rem; filter:none; }
</style>
