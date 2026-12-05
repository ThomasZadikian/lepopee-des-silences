<script setup lang="ts">
import { ISLAND_PALETTE as c } from './islandDecor';
import type { HallDoorAnchor } from './hallDecor';

defineProps<{ doors: readonly HallDoorAnchor[]; side?: boolean }>();
</script>

<template>
  <svg class="island-scenery" :data-view="side ? 'battle' : 'route'" viewBox="0 0 100 100"
    preserveAspectRatio="none" aria-hidden="true">
    <path :fill="c.sky" d="M0 0H100V100H0Z" />
    <path :fill="c.haze" d="M0 15H100V38H0Z" />
    <ellipse cx="22" cy="12" rx="4" ry="8" :fill="c.gold" />
    <path fill="#67948e" d="M0 23L6 17 10 18 16 24 26 27H0ZM65 29l13-8 9 2 6-7 7 3v12Z" />
    <g v-if="!side" aria-hidden="true">
      <path d="M12.5 22l.4-8h1.1l.4 8Z" :fill="c.lightStone" />
      <path d="M12.7 18h1.5l.08 1.4h-1.66Z" fill="#b86d59" />
      <path d="M12.7 14.2h1.5v-1.35h-1.5Z" :fill="c.gold" />
      <path d="M12.5 12.9l.96-1.65.96 1.65Z" :fill="c.deep" />
    </g>
    <path :fill="c.sea" d="M0 27H100V100H0Z" />
    <path d="M4 35h13M25 29h5M89 33h11M2 41h8M91 46h8M75 41h12M16 33h7" stroke="#92b9ab"
      fill="none" stroke-width="2" vector-effect="non-scaling-stroke" />
    <template v-if="!side">
      <path :fill="c.lightStone" d="M27 39H73L100 77V100H0V77Z" />
      <path :fill="c.stone" d="M26 48H74L100 83V100H0V83Z" />
      <path fill="#447d7b" stroke="#c3a472" stroke-width="2" vector-effect="non-scaling-stroke" d="M43 48H57L70 100H30Z" />
      <path d="M28 52L11 100M33 53L20 100M72 52L89 100M67 53L80 100M23 56H77M15 66H85M7 79H93M0 94H100"
        stroke="#667d75" fill="none" opacity=".8" vector-effect="non-scaling-stroke" />
      <path :stroke="c.shadow" stroke-width="5" vector-effect="non-scaling-stroke" fill="none"
        d="M0 76L27 38M100 76L73 38M6 67V58M16 54V45M25 42V35M94 67V58M84 54V45M75 42V35" />
      <path :stroke="c.lightStone" stroke-width="3" vector-effect="non-scaling-stroke" fill="none" d="M0 69L27 34M100 69L73 34" />
      <path :fill="c.shadow" d="M26 40H74V42H26ZM25 44H75V45H25ZM24 47H76V48H24Z" opacity=".55" />
      <g v-for="(tree, index) in [[12,63],[85,65],[25,43],[76,43]]" :key="index"
        :transform="`translate(${tree[0]},${tree[1]}) scale(${index < 2 ? 1 : .65})`">
        <path :fill="c.brass" d="M-.35 0h.7v-8h-.7Z" />
        <path :fill="c.pine" d="M0-15L2.7-8H1.95L3.8-4H-3.8L-2-8H-2.7Z" />
        <path :fill="c.needle" d="M0-15L2.7-8H.45Z" />
      </g>
      <g v-for="door in doors" :key="door.id" class="island-arch" :transform="`translate(${door.x}, ${door.y})`">
        <path d="M-3.6 0v-5.3a3.6 6.1 0 0 1 7.2 0V0" fill="#326e77" :stroke="c.lightStone"
          stroke-width="4" vector-effect="non-scaling-stroke" />
        <path d="M-4.1 .2h8.2" fill="none" :stroke="c.brass" stroke-width="2" vector-effect="non-scaling-stroke" />
      </g>
      <g :fill="c.gold">
        <path d="M19 48l.5-2 .5 2-.5 2ZM81 49l.5-2 .5 2-.5 2ZM31 36l.4-1.6.4 1.6-.4 1.6ZM70 36l.4-1.6.4 1.6-.4 1.6Z" />
      </g>
    </template>
    <template v-else>
      <path :fill="c.stone" d="M0 40L100 35V100H0Z" />
      <path fill="#447d7b" stroke="#c3a472" stroke-width="2" vector-effect="non-scaling-stroke" d="M36 38l16-1 35 63H37Z" />
      <path d="M0 46L100 44M0 54L100 53M0 64L100 66M0 79L100 86M21 39l-8 61M72 37l27 63"
        stroke="#667d75" fill="none" vector-effect="non-scaling-stroke" />
      <path :stroke="c.shadow" stroke-width="6" vector-effect="non-scaling-stroke" d="M0 39L100 36M5 38V28M16 38V28M30 38V28M47 37V27M64 37V27M94 36V26" fill="none" />
      <path :stroke="c.lightStone" stroke-width="4" vector-effect="non-scaling-stroke" d="M0 28L100 26" fill="none" />
      <path d="M76 37V22a5 8 0 0 1 10 0v15" fill="#326e77" :stroke="c.lightStone" stroke-width="7" vector-effect="non-scaling-stroke" />
      <path d="M8 36V16L13 28H11L15 33H3L7 28H5ZM96 35V16L99 27H98L100 32H91L94 27H93Z" :fill="c.pine" />
      <path :fill="c.gold" d="M24 28l.7-2.5.7 2.5-.7 2.5ZM67 25l.7-2.5.7 2.5-.7 2.5Z" />
    </template>
  </svg>
</template>
