<script setup lang="ts">
import { computed } from 'vue';
import { characterAtlas, spriteAtlasWidth, spriteAtlasHeight, spriteFrames, type SpriteView } from './characterSprites';
const props = defineProps<{ figure: string; direction: SpriteView }>();
const rect = computed(() => spriteFrames[props.direction].join(' ') + ' 64 64');
const atlas = computed(() => characterAtlas(props.figure));
</script>

<template>
  <svg v-if="atlas" :viewBox="rect" overflow="hidden" aria-hidden="true" :data-character-sprite="figure">
    <image :href="atlas" :width="spriteAtlasWidth" :height="spriteAtlasHeight" style="image-rendering: pixelated" />
  </svg>
</template>
