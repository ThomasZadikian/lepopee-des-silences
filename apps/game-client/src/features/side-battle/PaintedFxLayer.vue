<script setup lang="ts">
import LastGateFloor from './LastGateFloor.vue';
import PalaceInk from './PalaceInk.vue';
import type { InkStroke } from './palaceInk';
import { atlasClock } from './paintedMotion';
import { computed, onBeforeUnmount, shallowRef, watch } from 'vue';
import type { BattleAnchors } from './formation';
import { minaEchoPlacement, minaEchoSample } from './minaEchoChoreography';
import PaintedManeFlow from './PaintedManeFlow.vue';
import PaintedMinaState from './PaintedMinaState.vue';
import { paintedFrame, paintedModule, paintedUrl } from './paintedFxCatalog';
import { paintedPlacement, type PaintedTrack } from './paintedFxTracks';

const props = defineProps<{
  tracks: readonly PaintedTrack[];
  points: BattleAnchors;
  width: number;
  height: number;
  motion: boolean;
  front?: boolean;
  ink?: readonly InkStroke[];
}>();
const time = shallowRef(0);
let raf = 0;
function frame(now: number) {
  raf = 0;
  time.value = now;
  if (props.motion && (props.tracks.some(track => track.loop || now < track.start + track.duration)
    || props.ink?.some(stroke => now < stroke.start + stroke.duration)))
    raf = requestAnimationFrame(frame);
}
watch(() => [props.tracks, props.motion, props.ink], () => {
  if (typeof requestAnimationFrame === 'undefined') return;
  if (raf) cancelAnimationFrame(raf);
  frame(performance.now());
}, { immediate: true });
onBeforeUnmount(() => { if (raf) cancelAnimationFrame(raf); });

function sprite(track: PaintedTrack) {
  const m = paintedModule(track.module);
  if (!m) return;
  if (props.motion && time.value < track.start) return;
  const elapsed = Math.max(0, time.value - track.start);
  if (!track.loop && elapsed > track.duration) return;
  const clock = atlasClock(track, elapsed, m.frames, m.fps, m.contactFrame, props.motion);
  const sample = track.minaEcho ? minaEchoSample(track.minaEcho, elapsed, track.duration, !props.motion) : undefined;
  const image = sample?.frame ?? paintedFrame(track.module, clock, !props.motion || track.module === 'still',
    { loop: track.loop, contact: track.contact, approach: track.approach });
  if (image < 0 || (sample && sample.opacity <= .015)) return;
  const from = props.points[track.source], to = props.points[track.target];
  const position = sample
    ? from && to && minaEchoPlacement(sample, from, to, props.width, props.height, m.widthInHeights)
    : paintedPlacement(track, m, props.points, props.width, props.height,
      props.motion ? track.loop ? 1 : Math.min(1, elapsed / track.duration) : .65, props.motion);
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
    '--fx-light': props.motion && !track.loop && !track.readingPacket && !track.minaEcho?.trail
      && (m.anchor === 'path' || (track.contact && m.anchor === 'target')) ? m.color : undefined,
  };
}
const gates = computed(() => props.tracks.filter(track => track.gate));
const rendered = computed(() => props.tracks.flatMap(track => {
  if (track.gate) return [];
  const style = sprite(track);
  return style ? [{ track, style }] : [];
}));
</script>

<template>
  <div v-if="tracks.length || ink?.length" class="painted-atlases" :class="{ 'painted-front': front }" aria-hidden="true">
    <template v-for="track in gates" :key="track.id">
      <LastGateFloor v-if="track.gate && (track.loop || time < track.start + track.duration)"
        :gate="track.gate" :data-painted-rank="track.rank" :data-painted-fx="track.module"
        :age="motion ? Math.max(0, time - track.start) : track.loop ? 560 : track.duration * .45" :duration="track.duration" :breaking="!track.loop" />
    </template>
    <template v-for="{track, style} in rendered" :key="track.id">
      <PaintedManeFlow v-if="track.module === 'wave' || track.maneFlow"
        :track="track" :points="points" :progress="Math.min(1, Math.max(0, (time - track.start) / track.duration))" :motion="motion" />
      <PaintedMinaState v-if="track.minaState" :state="track.minaState" :placement="style"
        :progress="Math.min(1, Math.max(0, (time - track.start) / track.duration))" :motion="motion" />
      <i :style="style"
        :data-painted-fx="track.module" :data-painted-phase="track.phase"
        :data-painted-target="track.target" :data-painted-source="track.source"
        :data-painted-rank="track.rank" :data-reading-glyph="track.readingPacket?.sign"
        :data-painted-echo-trail="track.minaEcho?.trail || undefined" :data-painted-mina-state="track.minaState" />
    </template>
    <PalaceInk v-if="motion && ink?.length" :strokes="ink" :points="points" :width="width" :height="height" :now="time" />
  </div>
</template>

<style scoped>
.painted-atlases { position:absolute; inset:0; pointer-events:none; }
.painted-front { z-index:8; }
.painted-atlases i { position:absolute; display:block; pointer-events:none; background-repeat:no-repeat; }
.painted-atlases i::before {
  content: ""; position:absolute; inset:-12%; pointer-events:none;
  background:radial-gradient(ellipse, var(--fx-light, transparent), transparent 67%);
  opacity:.16; mix-blend-mode:screen;
}
.painted-atlases i[data-painted-fx="tray"] { filter:drop-shadow(0 1px 3px #ffd78b99); }
.painted-atlases i[data-reading-glyph]::after {
  content:attr(data-reading-glyph); position:absolute; inset:0; display:grid; place-items:center;
  font:700 clamp(14px,1.36vw,22px)/1 Georgia,serif; color:#ecfff3;
  text-shadow:0 1px 2px #122e31,0 0 6px #8df9d6cc,0 0 12px #42c8beaa;
}
</style>
