<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue';
import { battleFigureFor } from '../../../side-battle/battleArtRegistry';
import { asSvgPath, profileDesigns } from '../../../side-battle/figureProfiles';
import { amberPorteurVolumeEnabled } from '../../../side-battle/porteurStudy';

const props = withDefaults(defineProps<{ definitionKey: string; compact?: boolean; bust?: boolean }>(), { compact: false, bust: false });
const figure = computed(() => battleFigureFor(props.definitionKey, 'ally'));
const profile = computed(() => profileDesigns[figure.value] ?? profileDesigns.porteur!);
const framing = computed(() => {
  const box = profile.value.viewBox;
  if (!props.bust) return box.join(' ');
  // The authored profiles share vertical ground framing; zoom only the upper figure here.
  const height = box[3] * .61;
  const width = Math.min(box[2], height * 1.28);
  return [-width * .53, box[1], width, height].join(' ');
});
const renderInWebGl = computed(() => !props.compact && (!props.bust || (amberPorteurVolumeEnabled && figure.value === 'porteur')));
const canvas = ref<HTMLCanvasElement>();
const rendered = ref(false);
let request = 0;

async function paint() {
  const current = ++request;
  if (!renderInWebGl.value || !canvas.value || typeof WebGL2RenderingContext === 'undefined') {
    rendered.value = false;
    return;
  }
  const { renderWardrobeFigure } = await import('./wardrobeFigure');
  if (current !== request || !canvas.value) return;
  rendered.value = renderWardrobeFigure(canvas.value, figure.value, props.bust);
}
onMounted(paint);
watch([figure, renderInWebGl], paint, { flush: 'post' });
onUnmounted(() => { ++request; });
</script>

<template>
  <span class="wardrobe-portrait" :class="{ 'wardrobe-portrait--compact': compact }" aria-hidden="true">
    <svg v-if="!rendered" :viewBox="framing">
      <path v-for="layer in profile.layers" :key="layer.name" :d="asSvgPath(layer)" :fill="layer.color" />
    </svg>
    <canvas v-if="renderInWebGl" v-show="rendered" ref="canvas" width="480" :height="bust ? 360 : 600" />
  </span>
</template>

<style scoped>
.wardrobe-portrait { display:block; position:relative; width:100%; aspect-ratio:4/5; filter: drop-shadow(0 6px 6px #000a); }
.wardrobe-portrait :is(svg,canvas) { position:absolute; inset:0; width:100%; height:100%; object-fit:contain; }
.wardrobe-portrait--compact { width:2.5rem; height:2.5rem; filter:none; }
</style>
