<script setup lang="ts">
import { computed, onBeforeUnmount, shallowRef, watch } from 'vue';
import type { BattleAnchors } from './formation';
import { paintedFrame, paintedModule, paintedUrl } from './paintedFxCatalog';
import { paintedPlacement, type PaintedTrack } from './paintedFxTracks';

const props = defineProps<{
  tracks: readonly PaintedTrack[];
  points: BattleAnchors;
  width: number;
  height: number;
  motion: boolean;
  front?: boolean;
}>();
const time = shallowRef(0);
let raf = 0;
function frame(now: number) {
  raf = 0;
  time.value = now;
  if (props.tracks.some(track => props.motion && (track.loop || now < track.start + track.duration)))
    raf = requestAnimationFrame(frame);
}
watch(() => [props.tracks, props.motion], () => {
  if (typeof requestAnimationFrame === 'undefined') return;
  if (raf) cancelAnimationFrame(raf);
  frame(performance.now());
}, { immediate: true });
onBeforeUnmount(() => { if (raf) cancelAnimationFrame(raf); });

function sprite(track: PaintedTrack) {
  const m = paintedModule(track.module);
  if (!m) return;
  const elapsed = Math.max(0, time.value - track.start);
  if (!track.loop && elapsed > track.duration) return;
  const clip = (m.frames - (track.contact ? m.contactFrame ?? 0 : 0)) * 1000 / m.fps;
  let clock = track.loop ? elapsed : elapsed * Math.min(1, (clip - 1) / Math.max(1, track.duration));
  if (track.contactAt != null && m.contactFrame != null && track.contactAt < track.duration && props.motion) {
    const contactClock = m.contactFrame * 1000 / m.fps;
    clock = elapsed <= track.contactAt ? elapsed / Math.max(1,track.contactAt) * contactClock
      : contactClock + (elapsed - track.contactAt) / Math.max(1,track.duration - track.contactAt) * Math.max(0,clip - contactClock - 1);
  }
  const image = paintedFrame(track.module, clock, !props.motion || track.module === 'still',
    { loop: track.loop, contact: track.contact, approach: track.approach });
  if (image < 0) return;
  const position = paintedPlacement(track, m, props.points, props.width, props.height,
    props.motion ? track.loop ? 1 : Math.min(1, elapsed / track.duration) : .65);
  if (!position) return;
  const rows = Math.ceil(m.frames / m.columns);
  const x = image % m.columns, y = Math.floor(image / m.columns);
  return {
    left: `${position.x}px`, top: `${position.y}px`,
    width: `${position.w}px`, height: `${position.h}px`,
    transformOrigin: `${100 * m.pivot[0]}% ${100 * m.pivot[1]}%`,
    transform: `translate(${-100 * m.pivot[0]}%,${-100 * m.pivot[1]}%) rotate(${position.rotation}rad) scaleX(${position.flip ? -1 : 1})`,
    backgroundImage: `url("${paintedUrl(track.module)}")`,
    backgroundSize: `${m.columns * 100}% ${rows * 100}%`,
    backgroundPosition: `${m.columns > 1 ? 100 * x / (m.columns - 1) : 0}% ${rows > 1 ? 100 * y / (rows - 1) : 0}%`,
    opacity: position.opacity,
  };
}
const rendered = computed(() => props.tracks.flatMap(track => {
  const style = sprite(track);
  return style ? [{ track, style }] : [];
}));
</script>

<template>
  <div v-if="tracks.length" class="painted-atlases" :class="{ 'painted-front': front }" aria-hidden="true">
    <template v-for="{track, style} in rendered" :key="track.id">
      <i :style="style"
        :data-painted-fx="track.module" :data-painted-phase="track.phase"
        :data-painted-target="track.target" :data-painted-source="track.source"
        :data-painted-rank="track.rank" />
    </template>
  </div>
</template>

<style scoped>
.painted-atlases { position:absolute; inset:0; pointer-events:none; }
.painted-front { z-index:8; }
.painted-atlases i { position:absolute; display:block; pointer-events:none; background-repeat:no-repeat; }
</style>
