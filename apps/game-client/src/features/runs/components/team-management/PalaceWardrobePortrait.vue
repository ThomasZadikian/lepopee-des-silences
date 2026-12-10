<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue';
import { battleFigureFor, knownAllyFigure } from '../../../side-battle/battleArtRegistry';
import { heroPortrait } from '../../../side-battle/heroPortraits';
import { asSvgPath, profileDesigns } from '../../../side-battle/figureProfiles';

const props = withDefaults(defineProps<{ definitionKey: string; compact?: boolean; bust?: boolean }>(), { compact: false, bust: false });
const figure = computed(() => battleFigureFor(props.definitionKey, 'ally'));
const portrait = computed(() => heroPortrait(knownAllyFigure(props.definitionKey)));
const portraitSrc = computed(() => {
  const art = portrait.value;
  return props.compact ? art?.face : props.bust ? art?.bust ?? art?.face : art?.figure;
});
const failedSrc = ref<string>();
const illustrated = computed(() => portraitSrc.value && portraitSrc.value !== failedSrc.value);
const profile = computed(() => profileDesigns[figure.value] ?? profileDesigns.porteur!);
const framing = computed(() => {
  const box = profile.value.viewBox;
  if (!props.bust) return box.join(' ');
  // The authored profiles share vertical ground framing; zoom only the upper figure here.
  const height = box[3] * .61;
  const width = Math.min(box[2], height * 1.28);
  return [-width * .53, box[1], width, height].join(' ');
});
const canvas = ref<HTMLCanvasElement>();
const rendered = ref(false);
let request = 0;

async function paint() {
  const current = ++request;
  rendered.value = false;
  if (illustrated.value || props.compact || props.bust || !canvas.value || typeof WebGL2RenderingContext === 'undefined') return;
  const { renderWardrobeFigure } = await import('./wardrobeFigure');
  if (current !== request || !canvas.value) return;
  rendered.value = renderWardrobeFigure(canvas.value, figure.value);
}
onMounted(paint);
watch([figure, illustrated, () => props.compact, () => props.bust], paint, { flush: 'post' });
onUnmounted(() => { ++request; });
</script>

<template>
  <span class="wardrobe-portrait" :class="{ 'wardrobe-portrait--compact': compact }" aria-hidden="true">
    <img v-if="illustrated" :key="portraitSrc" :src="portraitSrc" class="wardrobe-illustration"
      :class="{ 'wardrobe-illustration--close': bust || compact }" alt="" decoding="async" @error="failedSrc = portraitSrc" />
    <svg v-else-if="!rendered" :viewBox="framing">
      <path v-for="layer in profile.layers" :key="layer.name" :d="asSvgPath(layer)" :fill="layer.color" />
    </svg>
    <canvas v-if="!illustrated && !compact && !bust" v-show="rendered" ref="canvas" width="480" height="600" />
  </span>
</template>

<style scoped>
.wardrobe-portrait { display:block; position:relative; width:100%; aspect-ratio:4/5; filter: drop-shadow(0 6px 6px #000a); }
.wardrobe-portrait :is(svg,canvas,img) { position:absolute; inset:0; width:100%; height:100%; object-fit:contain; }
.wardrobe-illustration { border-radius:6%; }
.wardrobe-portrait .wardrobe-illustration--close { object-fit:cover; object-position:center 30%; border-radius:8%; }
.wardrobe-portrait--compact { width:2.5rem; height:2.5rem; filter:none; }
</style>
