<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import type { RoomDto } from '../../runs/types/runTypes';
import { useGridCells } from '../../palace-map/composables/useGridCells';
import { useRoomBackdropTheme } from '../../palace-map/composables/useRoomBackdropTheme';
import { buildDrawPlan, isoUnit } from '../../palace-map/composables/useTerrainDrawPlan';
import { useHospitalScenery } from '../../palace-map/procedural/useHospitalScenery';
import { getCombatantSprite } from '../../palace-map/composables/bestiaire';
import {
  drawBackdrop, GROUND_ANCHOR_RATIO, PROP_GROUND_ANCHOR_RATIO,
  TERRAIN_SPRITE_CONSTANTS, useTerrainSprites,
} from '../../palace-map/composables/useTerrainSprites';

const props = defineProps<{ room: RoomDto }>();
const room = computed(() => props.room);
const grid = computed(() => room.value.grid ?? null);
const { cells, isFloor, obstacleCells, doorCells, surfaceOverrides, decorPlacements } = useGridCells(room, grid);
const { paintedTheme } = useRoomBackdropTheme(room);
const canvas = ref<HTMLCanvasElement>();
const { getSprite, spriteAspectRatio, propAspectRatio, usesPropRect } = useTerrainSprites();
const getScenery = useHospitalScenery(paintedTheme, paint);
let observer: ResizeObserver | undefined;

function paint() {
  const view = canvas.value;
  const terrain = grid.value;
  if (!view || !terrain || !view.clientWidth || !view.clientHeight) return;
  const scale = Math.min(window.devicePixelRatio || 1, 2);
  const width = Math.round(view.clientWidth * scale);
  const height = Math.round(view.clientHeight * scale);
  if (view.width !== width) view.width = width;
  if (view.height !== height) view.height = height;
  const ctx = view.getContext('2d');
  if (!ctx) return;
  ctx.clearRect(0, 0, width, height);
  drawBackdrop(ctx, width, height, paintedTheme.value, 0, room.value.id);
  const projection = {
    gridWidth: terrain.width, gridHeight: terrain.height, canvasWidth: width, canvasHeight: height,
  };
  const plan = buildDrawPlan({
    ...projection, roomId: room.value.id, cells: cells.value, ambientDecor: [],
    ambientTint: 'neutral', theme: paintedTheme.value, elevation: terrain.elevation,
    obstacleCells: obstacleCells.value, doorCells: doorCells.value, isFloor,
    surfaceOverrides: surfaceOverrides.value, decorPlacements: decorPlacements.value,
    nodesByCell: new Map(), nodeTintFor: () => 'neutral',
    party: { x: terrain.partyX, y: terrain.partyY },
  });
  const w = isoUnit(projection).isoUnitX * 2.05;
  for (const entry of plan) {
    const key = entry.spriteKey;
    const figure = key.kind === 'party';
    const tall = figure || usesPropRect(key);
    const h = w / (tall ? propAspectRatio : spriteAspectRatio);
    const lifted = figure || key.kind === 'prop';
    const lift = lifted
      ? entry.elevation * TERRAIN_SPRITE_CONSTANTS.BASE_STEP_PX * (w / spriteAspectRatio)
        / TERRAIN_SPRITE_CONSTANTS.SPRITE_H
      : 0;
    const sprite = figure
      ? (getScenery({ kind: 'actor', theme: paintedTheme.value, elevation: entry.elevation, figureId: 'porteur', variant: 0 })
        ?? getCombatantSprite('porteur', 0))
      : (getScenery.ground?.(key) ?? getScenery(key) ?? getSprite(key));
    ctx.drawImage(sprite, entry.screenX - w / 2,
      entry.screenY - h * (tall ? PROP_GROUND_ANCHOR_RATIO : GROUND_ANCHOR_RATIO) - lift, w, h);
  }
}

watch(room, paint, { flush: 'post' });
onMounted(() => {
  if (canvas.value && typeof ResizeObserver !== 'undefined') {
    observer = new ResizeObserver(paint);
    observer.observe(canvas.value);
  }
  paint();
});
onBeforeUnmount(() => observer?.disconnect());
</script>

<template>
  <canvas ref="canvas" class="arena-preview" role="img" aria-label="Aperçu isométrique du terrain de combat" />
</template>

<style scoped>
.arena-preview { display: block; width: 100%; aspect-ratio: 4 / 3; min-height: 15rem; }
</style>
