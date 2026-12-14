<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';
import type { PorteurMotionArt } from './porteurSpellArt';

type Point = BattleAnchors[string];
const props = defineProps<{
  variant: PorteurMotionArt['variant'] | 'bastion' | 'frenzy';
  source?: Point;
  point: Point;
  contacts?: Point[];
  impactOnly?: boolean;
  beat?: 0 | 1 | 2;
  duration: number;
  contact?: number;
  animated: boolean;
}>();
const leaps = computed(() => props.variant === 'bond' || props.variant === 'rank-bond');
const style = computed(() => {
  const wait = props.contact ?? 0;
  return { '--prep': `${Math.max(1, wait)}ms`, '--wait': `${wait}ms`,
    '--release': `${Math.max(80, props.duration - wait)}ms` };
});
const ground = (p: Point) => ({ x: p.groundX * 10, y: p.feet * 6 });
const pose = (p: Point, height = .46) => ({ x: p.x * 10, y: (p.feet + (p.y - p.feet) * height) * 6 });
const anchor = (p: Point, feet = false) => {
  const { x, y } = feet ? ground(p) : pose(p);
  return `translate(${x} ${y}) scale(${p.fxScale ?? 1})`;
};
const arc = computed(() => {
  if (!props.source) return;
  const a = pose(props.source, .36), b = pose(props.point, .36);
  const span = Math.min(115, 36 + Math.abs(a.x - b.x) * .17);
  return `M${a.x} ${a.y} Q${(a.x + b.x) / 2} ${Math.min(a.y, b.y) - span} ${b.x} ${b.y}`;
});
const cut = [
  'M-48 24Q4 14 48-30Q22 21-48 24Z',
  'M-48-26Q2-16 51 24Q4 7-48-26Z',
  'M-52 15Q-10-11 60-7Q13 11-52 15Z',
] as const;
const sparkPoints = Array.from({ length: 8 }, (_, i) => {
  const a = i * Math.PI / 4 + .24, r = 30 + (i * 13) % 25;
  return { x: Math.cos(a) * r, y: Math.sin(a) * r };
});
const sparks = (rise = false) => sparkPoints.map(p => ({ '--dx': `${p.x}px`, '--dy': `${p.y - (rise ? 38 : 0)}px` }));
</script>

<template>
  <svg class="porteur-art" :class="{ 'porteur-art--motion': animated }" :style="style"
    :data-porteur-art="variant" :data-porteur-phase="impactOnly ? 'impact' : 'pose'" :data-porteur-beat="variant === 'rafale' ? (beat ?? 0) + 1 : undefined"
    viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <template v-if="leaps && !impactOnly">
      <g v-if="source" :transform="anchor(source, true)">
        <path class="launch" d="M-36 7Q-34-4-16-5M-31 13Q-18 17 10 14M-23 20l-5 5M3 19l11 1" />
      </g>
      <g v-if="arc" class="vault">
        <path :d="arc" class="vault-wash" pathLength="100" />
        <path :d="arc" class="vault-filament" pathLength="100" />
      </g>
      <g :transform="anchor(point, true)">
        <g class="landing">
          <ellipse rx="37" ry="12" />
          <path d="M-30-5-45-18m80 11 15-13M-24 7-42 17M28 6l14 13M3 9l2 14" />
        </g>
      </g>
    </template>

    <g v-if="leaps || variant === 'rafale'">
      <g v-for="(mark, i) in contacts" :key="i" :transform="anchor(mark)" data-porteur-contact>
        <g class="collision">
          <path class="blade-fill" :d="cut[variant === 'rafale' ? beat ?? 0 : variant === 'rank-bond' ? 2 : 0]" />
          <path class="blade-trail" :d="variant === 'rafale' && beat === 1
            ? 'M-52-30Q-3-7 54 28' : 'M-50 30Q3 14 53-34'" pathLength="100" />
          <circle v-for="(spark, j) in sparks()" :key="j" class="spark contact-spark" :style="spark" :r="j % 3 === 0 ? 2.2 : 1.4" />
        </g>
      </g>
    </g>

    <g v-else :transform="anchor(point)">
      <g v-if="variant === 'bastion'" class="bastion-shell">
        <path class="bastion-wash" d="M0-57 43-34 40 22Q27 46 0 54-27 46-40 22L-43-34Z" />
        <path class="bastion-band" d="M-56 12Q-61-9-53-33M-42-50 0-68 42-50M53-33Q61-9 56 12M45 31Q26 53 0 63-26 53-45 31" />
        <path class="bastion-keystone" d="M0-44 24-31 21 12Q13 25 0 32-13 25-21 12L-24-31ZM-13-5l9 9 15-19" />
        <path class="bastion-seam" d="M-43-34-24-31M43-34 24-31M0 54V33M-40 21l18-9M40 21l-18-9" />
      </g>
      <g v-else class="frenzy-shell">
        <path class="frenzy-halo" d="M-43 30Q-63 7-38-30L-30-10Q-16-36-16-51L-3-21 17-57 23-26 39-41Q58-11 45 26Q25 37 0 40-28 39-43 30Z" />
        <path class="frenzy-letter" d="M-42 18Q-36-9-24-15M-34 28Q-20 1-13-8M-10 33Q4 15 7-14M10 31Q32 17 36-9M25 35Q45 24 48 10" />
      </g>
      <circle v-for="(spark, i) in sparks(true)" :key="i" class="spark aura-spark" :style="spark" :r="i % 3 === 0 ? 2.2 : 1.2" />
    </g>
  </svg>
</template>

<style scoped>
.porteur-art { position:absolute; inset:0; width:100%; height:100%; overflow:hidden; pointer-events:none; z-index:8; }
.porteur-art path,.porteur-art ellipse { vector-effect:non-scaling-stroke; stroke-linecap:round; stroke-linejoin:round; }
.launch,.landing,.vault-filament,.blade-trail,.bastion-band,.bastion-keystone,.bastion-seam,.frenzy-letter { fill:none; }
.launch,.landing { stroke:#bf9665; stroke-width:1.55; }
.landing ellipse { fill:#e6b05d22; }
.vault-wash,.vault-filament { fill:none; stroke:#dca363; stroke-width:8; }
.vault-filament { stroke:#fff0ce; stroke-width:1.5; }
.vault-wash { opacity:.23; }
.blade-fill { fill:#c6a9ff78; stroke:#e7d6ff; stroke-width:1.6; }
.blade-trail { stroke:#f5dcff; stroke-width:1.25; opacity:.72; }
[data-porteur-art^='bond'] .blade-fill,[data-porteur-art='rank-bond'] .blade-fill { fill:#edbd6c80; stroke:#ffe4ae; }
.bastion-wash { fill:#ddb46232; stroke:#ffe3a1; stroke-width:2.5; }
.bastion-band { stroke:#ca9d52; stroke-width:4; }
.bastion-keystone { stroke:#fff2cb; stroke-width:2; }
.bastion-seam { stroke:#ddb66d; stroke-width:1.1; }
.frenzy-halo { fill:#d9564d39; stroke:#ef8067; stroke-width:2.6; }
.frenzy-letter { stroke:#ffc09b; stroke-width:2.1; }
.spark { fill:#ffd69c; }
[data-porteur-art='rafale'] .spark { fill:#e8caff; }
[data-porteur-art='frenzy'] .spark { fill:#ff9975; }
@media (prefers-reduced-motion:no-preference) {
  .porteur-art--motion .launch { animation:porteur-dust var(--prep) ease-out both; }
  .porteur-art--motion .vault path { stroke-dasharray:100; animation:porteur-vault var(--prep) ease-in-out both; }
  .porteur-art--motion .landing { animation:porteur-dust var(--release) ease-out var(--wait) both; }
  .porteur-art--motion :is(.collision,.bastion-shell,.frenzy-shell) { animation:porteur-shape var(--release) ease-out var(--wait) both; }
  .porteur-art--motion .spark { animation:porteur-spark var(--release) ease-out var(--wait) both; }
}
@keyframes porteur-vault { 0% { opacity:0; stroke-dashoffset:100; } 25% { opacity:.9; } 72% { opacity:.75; stroke-dashoffset:0; } 100% { opacity:0; stroke-dashoffset:0; } }
@keyframes porteur-dust { 0% { opacity:0; } 18% { opacity:.9; } 100% { opacity:0; } }
@keyframes porteur-shape { 0% { opacity:0; } 16%,56% { opacity:1; } 100% { opacity:0; } }
@keyframes porteur-spark { 0% { opacity:0; transform:translate(0,0); } 25% { opacity:1; } 100% { opacity:0; transform:translate(var(--dx),var(--dy)); } }
</style>
