<script setup lang="ts">
import type { Fighter } from './battle';
import type { BattleAnchors, BattleRankZone } from './formation';
import { rankFadeInMs, rankFadeOutMs } from './rankBoard';
import { rankLabels, type CombatRank } from './ranks';

defineProps<{
  zones: readonly BattleRankZone[]; visible: boolean; motion: boolean; drawFloor: boolean;
  active?: Fighter | null; legal: readonly CombatRank[]; hovered?: CombatRank | null;
  previews: Record<string, BattleAnchors[string]>;
  shift?: readonly { id: string; from: BattleAnchors[string]; to: BattleAnchors[string] }[];
  sealed: ReadonlySet<CombatRank>; safe: ReadonlySet<CombatRank>;
}>();
defineEmits<{ preview: [rank: CombatRank | null]; choose: [rank: CombatRank] }>();
</script>

<template>
  <div class="rank-guides" :data-visible="visible ? 'yes' : 'no'" :data-still="!motion || undefined"
    :style="{ '--ranks-out': rankFadeOutMs + 'ms', '--ranks-in': rankFadeInMs + 'ms' }"
    :inert="!visible" :aria-hidden="!visible ? 'true' : undefined">
    <svg viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
      <g v-for="zone in zones" :key="zone.side + zone.rank" :data-side="zone.side" :data-rank="zone.rank"
        :data-active="zone.side === active?.side && zone.rank === active.rank || undefined"
        :data-legal="zone.side === 'ally' && legal.includes(zone.rank) || undefined"
        :data-hover="zone.side === 'ally' && hovered === zone.rank || undefined"
        :data-sealed="zone.side === 'ally' && sealed.has(zone.rank) || undefined"
        :data-safe="zone.side === 'ally' && safe.has(zone.rank) || undefined">
        <polygon v-if="drawFloor" :points="zone.corners.map(p => p.x + ',' + p.y).join(' ')" vector-effect="non-scaling-stroke" />
      </g>
      <g v-if="shift?.length" class="rank-preview-paths">
        <line v-for="{ id, from, to } in shift" :key="id" :x1="from.groundX" :y1="from.feet"
          :x2="to.groundX" :y2="to.feet" vector-effect="non-scaling-stroke" />
      </g>
    </svg>
    <template v-for="zone in zones" :key="zone.side + zone.rank">
      <span class="rank-diamond" :data-side="zone.side" :data-active="zone.side === active?.side && zone.rank === active.rank || undefined"
        :style="{ left: zone.diamond.x + '%', top: zone.diamond.y + '%' }" aria-hidden="true">◆</span>
      <button v-if="zone.side === 'ally' && legal.includes(zone.rank)" type="button" class="rank-band"
        :data-rank-destination="zone.rank" :aria-label="'Aller au rang ' + rankLabels[zone.rank]"
        :style="{ left: zone.label.x + '%', top: zone.label.y + '%' }"
        @pointerenter="$emit('preview', zone.rank)" @pointerleave="$emit('preview', null)"
        @focus="$emit('preview', zone.rank)" @blur="$emit('preview', null)" @click="$emit('choose', zone.rank)">
        {{ rankLabels[zone.rank] }}
      </button>
      <span v-else class="rank-band" :data-side="zone.side" :data-rank="zone.rank"
        :data-active="zone.side === active?.side && zone.rank === active.rank || undefined"
        :style="{ left: zone.label.x + '%', top: zone.label.y + '%' }" aria-hidden="true">
        <template v-if="zone.side === active?.side && zone.rank === active.rank">◆ </template>{{ rankLabels[zone.rank] }}
      </span>
    </template>
    <button v-for="(point, rank) in previews" :key="rank" type="button" class="rank-spot"
      :data-rank-spot="rank" :aria-label="'Confirmer le déplacement : ' + rankLabels[rank as CombatRank]"
      :style="{ left: point.groundX + '%', top: point.feet + '%' }"
      @pointerenter="$emit('preview', rank as CombatRank)" @pointerleave="$emit('preview', null)"
      @focus="$emit('preview', rank as CombatRank)" @blur="$emit('preview', null)" @click="$emit('choose', rank as CombatRank)">+</button>
    <span v-for="{ id, to } in shift ?? []" :key="id" class="rank-ghost"
      :style="{ left: to.groundX + '%', top: to.feet + '%' }" aria-hidden="true" />
  </div>
</template>

<style scoped>
.rank-guides { position:absolute; inset:0; z-index:1; pointer-events:none; opacity:1;
  transition:opacity var(--ranks-in) ease, visibility 0s; }
.rank-guides[data-visible='no'] { opacity:0; visibility:hidden;
  transition:opacity var(--ranks-out) ease, visibility 0s var(--ranks-out); }
.rank-guides[data-still] { transition:none; }
.rank-guides svg { position:absolute; inset:0; width:100%; height:100%; overflow:visible; }
[data-side='ally'] { --rank-ink:#9ed0e6; }
[data-side='enemy'] { --rank-ink:#f2ad98; }
[data-side][data-safe] { --rank-ink:#8bffd9; }
[data-side][data-sealed] { --rank-ink:#dd7cee; }
[data-active],[data-legal] { --rank-ink:#ffcf76; }
polygon { stroke:var(--rank-ink); stroke-width:1; stroke-opacity:.43;
  fill:var(--rank-ink); fill-opacity:.033; }
[data-active] polygon { stroke-width:1.55; stroke-opacity:.82; fill-opacity:.113; }
[data-legal] polygon { stroke-width:1.55; stroke-opacity:.86; fill-opacity:.15; }
[data-hover] polygon { fill-opacity:.22; }
.rank-band,.rank-diamond,.rank-spot,.rank-ghost { position:absolute; translate:-50% -50%; }
.rank-band { width:clamp(62px,11vw,184px); min-height:24px; padding:5px 1px; border-block:1px solid #e8c28634;
  color:var(--rank-ink); text-align:center; text-transform:uppercase; font:750 clamp(9px,1vw,15px)/1.1 system-ui;
  letter-spacing:.14em; text-shadow:0 1px 3px #000; background:linear-gradient(90deg,transparent,#100d1dec 23% 77%,transparent); }
.rank-band[data-active] { background:linear-gradient(90deg,transparent,#52361fe6 21% 79%,transparent); }
.rank-diamond { color:var(--rank-ink); font-size:clamp(8px,1vw,14px); }
button.rank-band,.rank-spot { pointer-events:auto; border:1px solid #f5d490; color:#ffe4a3;
  background:#211929f5; box-shadow:0 0 16px #fbc86b50; cursor:pointer; }
.rank-spot { display:grid; place-items:center; width:clamp(28px,3vw,49px); aspect-ratio:1; border-radius:50%; font:25px/1 Georgia; z-index:3; }
:is(button.rank-band,.rank-spot):is(:hover,:focus-visible) { background:#382941; color:#ffe3a2; text-shadow:none; }
.rank-guides[inert] button { pointer-events:none; }
.rank-preview-paths line { stroke:#f6cb77; stroke-width:1.5; stroke-dasharray:3 4; opacity:.72; }
.rank-ghost { width:25px; height:10px; border:1px dashed #ffe0a6; border-radius:50%; }
</style>
