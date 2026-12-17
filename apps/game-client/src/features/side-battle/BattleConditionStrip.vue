<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue';
import { TICKS_PER_TURN } from '../combat/constants/combatTime';
import { sentinelPendingEffectKey } from './battleImpactPresentation';
import BattleEffectCountdown from './BattleEffectCountdown.vue';
import { useBattleStatusTooltipOwner } from './battleStatusTooltipOwner';
import { frenzyEffectKey, frenzyCounterGuardDescription, guardResolveEffectKey, gardeDuration, hyperAttentiveEffectKey, isEndOfActivationStatus, lastBastionEffectKey, remainingEffectTurns, unleashedEffectKey } from './porteurTalentEffects';
import type { CombatantStatusEffectDto } from '../combat/types/combatContracts';

const props = defineProps<{
  effects: readonly CombatantStatusEffectDto[];
  side: 'left' | 'center' | 'right';
}>();

const tooltipPrefix = useId();
const { ownsTooltip, claimTooltip } = useBattleStatusTooltipOwner(tooltipPrefix);
const strip = ref<HTMLElement>();
const pointer = ref<string>();
const focus = ref<string>();
const pinned = ref<string>();
const dismissed = ref<string>();
const activeKey = computed(() => {
  if (!ownsTooltip.value) return;
  const key = pinned.value ?? pointer.value ?? focus.value;
  return key !== dismissed.value ? key : undefined;
});
const below = ref(false);
const tooltipHeight = ref<number>();
watch(ownsTooltip, owns => {
  if (!owns) pinned.value = pointer.value = focus.value = dismissed.value = undefined;
});

function reveal(key: string, interaction: 'pointer' | 'focus') {
  claimTooltip();
  (interaction === 'pointer' ? pointer : focus).value = key;
  if (dismissed.value === key) dismissed.value = undefined;
}
function leave(key: string, interaction: 'pointer' | 'focus', event: FocusEvent | PointerEvent) {
  const row = event.currentTarget;
  if (row instanceof HTMLElement && event.relatedTarget instanceof Node && row.contains(event.relatedTarget)) return;
  const state = interaction === 'pointer' ? pointer : focus;
  if (state.value === key) state.value = undefined;
}
function toggle(key: string) {
  claimTooltip();
  if (pinned.value === key) {
    pinned.value = undefined;
    dismissed.value = key;
  } else {
    dismissed.value = undefined;
    pinned.value = key;
  }
}
function dismiss(event: KeyboardEvent, key: string) {
  if (activeKey.value !== key) return;
  event.preventDefault();
  event.stopPropagation();
  if (event.currentTarget instanceof HTMLElement) {
    const button = event.currentTarget.querySelector<HTMLButtonElement>('.condition-badge');
    if (button && event.target !== button) button.focus();
  }
  pinned.value = undefined;
  dismissed.value = key;
}

// The click/tap detail closes when the user chooses another target or art element.
watch(pinned, (key, _, onCleanup) => {
  if (!key) return;
  function closeOutside(event: PointerEvent) {
    if (event.target instanceof Node && strip.value?.contains(event.target)) return;
    pinned.value = pointer.value = focus.value = undefined;
  }
  document.addEventListener('pointerdown', closeOutside);
  onCleanup(() => document.removeEventListener('pointerdown', closeOutside));
}, { flush: 'sync' });

function placeTooltip() {
  const tooltip = strip.value?.querySelector<HTMLElement>('.condition-tooltip');
  const row = tooltip?.closest('.condition')?.getBoundingClientRect();
  if (!row || !tooltip) return;
  const stage = strip.value?.closest('.stage')?.getBoundingClientRect();
  const top = Math.max(0, stage?.top ?? 0);
  const bottom = Math.min(window.innerHeight, stage?.bottom ?? window.innerHeight);
  const above = Math.max(0, row.top - top - 8);
  const under = Math.max(0, bottom - row.bottom - 8);
  below.value = above < Math.min(tooltip.scrollHeight, 278) && under > above;
  tooltipHeight.value = below.value ? under : above;
}
watch(activeKey, (key, _, onCleanup) => {
  if (!key) return;
  placeTooltip();
  window.addEventListener('resize', placeTooltip);
  onCleanup(() => window.removeEventListener('resize', placeTooltip));
}, { flush: 'post' });

const statLabels: Record<string, string> = {
  AttackPower: 'Attaque', Defense: 'Défense', Speed: 'Vitesse', Movement: 'Déplacement',
  Focus: 'Focus', Evasion: 'Évasion', MagicAttack: 'Attaque magique', MagicDefense: 'Défense magique',
  MagicDamageBonus: 'Dégâts magiques', MagicDamageReduction: 'Réduction des dégâts magiques',
  CriticalChanceBonus: 'Chance de critique', DotDurationReduction: 'Réduction de durée des dégâts continus',
  DotDamageBonus: 'Dégâts continus infligés', DotDamageReduction: 'Réduction des dégâts continus reçus',
  HealingBonus: 'Soins prodigués', PhysicalDamageBonus: 'Dégâts physiques',
  PhysicalDamageTakenPercent: 'Dégâts physiques subis', IncomingDamageReductionPercent: 'Dégâts subis',
  FireDamageBonus: 'Dégâts de feu', SkillCostReductionPercent: 'Coût des sorts', FlatManaCostBonus: 'Coût en mana',
};

const legacyBossEffects = new Set(['training.boss.aura', 'training.boss.terror', 'training.boss.weakness', 'training.boss.rally']);
function isUnlabelledMarker(effect: CombatantStatusEffectDto) {
  return effect.kind === 'StatModifier' && effect.stat === 'None' && !effect.modifiers?.length
    && !legacyBossEffects.has(effect.key) && effect.key !== frenzyEffectKey;
}
type ColorRole = 'damage' | 'heal' | 'buff' | 'debuff' | 'state';
function condition(effect: CombatantStatusEffectDto): { tone: ColorRole; label: string; glyph: string } {
  if (effect.polarity === 'Buff') return { tone: 'buff', label: 'Renforcement', glyph: '↑' };
  if (effect.polarity === 'Debuff') return { tone: 'debuff', label: 'Affaiblissement', glyph: '↓' };
  if (effect.polarity === 'Mixed') return { tone: 'state', label: 'Effet mixte', glyph: '↕' };
  switch (effect.kind) {
    case 'DamageOverTime': return { tone: 'damage', label: 'Dégâts continus', glyph: '◆' };
    case 'HealOverTime': return { tone: 'heal', label: 'Soins continus', glyph: '✚' };
    case 'GuardOverTime': return { tone: 'buff', label: 'Garde continue', glyph: '⬡' };
    case 'StatModifier': {
      if (isUnlabelledMarker(effect)) return { tone: 'state', label: 'État actif', glyph: '•' };
      const lowerIsBetter = ['FlatManaCostBonus', 'PhysicalDamageTakenPercent'].includes(effect.stat)
        || effect.key === 'training.boss.terror' || effect.key === 'training.boss.weakness';
      const beneficial = lowerIsBetter ? effect.magnitude < 0 : effect.magnitude >= 0;
      return beneficial ? { tone: 'buff', label: 'Renforcement', glyph: '↑' }
        : { tone: 'debuff', label: 'Affaiblissement', glyph: '↓' };
    }
    case 'Stun': return { tone: 'debuff', label: 'Étourdissement', glyph: '✦' };
    case 'Silence': return { tone: 'debuff', label: 'Silence', glyph: '⊘' };
    case 'SkillGrant': return { tone: 'buff', label: 'Sort temporaire', glyph: '◇' };
    default: return { tone: 'state', label: 'Effet actif', glyph: '•' };
  }
}
const numberFormatter = new Intl.NumberFormat('fr-FR', { maximumFractionDigits: 2 });
function signed(value: number) {
  return value === 0 ? '0' : `${value < 0 ? '−' : '+'}${numberFormatter.format(Math.abs(value))}`;
}
function modifierValue(modifier: NonNullable<CombatantStatusEffectDto['modifiers']>[number]) {
  const unit = modifier.unit === 'Percent' ? ' %' : modifier.unit === 'PercentagePoints' ? ' pts' : '';
  return signed(modifier.value) + unit;
}
function isPeriodic(effect: CombatantStatusEffectDto) {
  return effect.kind === 'DamageOverTime' || effect.kind === 'HealOverTime' || effect.kind === 'GuardOverTime';
}
function amount(effect: CombatantStatusEffectDto) {
  if (effect.modifiers != null) {
    const [main] = effect.modifiers;
    return main ? modifierValue(main) : effect.stacks > 1 ? `×${effect.stacks}` : '';
  }
  if (legacyBossEffects.has(effect.key))
    return signed(effect.magnitude) + ' %';
  if (effect.key === unleashedEffectKey) return signed(effect.magnitude * effect.stacks) + ' %';
  if (effect.key === frenzyEffectKey) return '+25 %';
  if (isUnlabelledMarker(effect)) return '';
  if (effect.stat === 'IncomingDamageReductionPercent' || effect.stat === 'SkillCostReductionPercent') return `${signed(-effect.magnitude)} %`;
  if (effect.key === hyperAttentiveEffectKey) return `${signed(effect.magnitude)} pts`;
  if (effect.kind === 'StatModifier')
    return `${signed(effect.magnitude)}${effect.isMagnitudePercentOfBaseStat || effect.stat === 'PhysicalDamageTakenPercent' ? '%' : ''}`;
  if (!isPeriodic(effect)) return effect.stacks > 1 ? `×${effect.stacks}` : '';
  const size = Math.abs(effect.signedPerTickAmount ?? effect.perTickAmount);
  return signed(effect.kind === 'DamageOverTime' ? -size : size);
}
function legacyDetails(effect: CombatantStatusEffectDto) {
  if (effect.key === 'training.boss.aura') return '+10 % aux attributs de combat tant que le Grand mannequin est debout.';
  if (effect.key === 'training.boss.terror') return '+4 % de dégâts subis tant que le Grand mannequin est debout.';
  if (effect.key === 'training.boss.weakness') return '+15 % de dégâts subis. L’unité passe ses deux prochains tours.';
  if (effect.key === 'training.boss.rally') return '+5 % de dégâts infligés tant que le Grand mannequin est debout.';
  if (effect.key === unleashedEffectKey) {
    const total = effect.magnitude * effect.stacks;
    return 'Dégâts infligés et vitesse de base : ' + signed(total) + ' % chacun (' + effect.magnitude + ' % par application).';
  }
  if (effect.key === lastBastionEffectKey)
    return 'PV maximum et défenses physique et magique de base : +25 %. Dégâts subis : −20 %.';
  if (effect.key === frenzyEffectKey)
    return `Dégâts infligés : +25 %. Dégâts subis : +12,5 %. ${frenzyCounterGuardDescription}`;
  if (isUnlabelledMarker(effect)) return 'État actif';
  if (effect.kind === 'StatModifier') return `${statLabels[effect.stat] ?? 'Modification de statistique'} : ${amount(effect)}`;
  if (isPeriodic(effect)) return `${amount(effect)} ${effect.kind === 'GuardOverTime' ? 'garde' : 'PV'} ${cadence(effect)}`;
  if (effect.kind === 'Stun') return 'Empêche d’agir pendant les tours concernés.';
  if (effect.kind === 'Silence') return 'Empêche de lancer des sorts.';
  return condition(effect).label;
}
function cadence(effect: CombatantStatusEffectDto) {
  if (effect.tickIntervalTurns === 1) return 'par tour';
  if (effect.tickIntervalTurns != null && effect.tickIntervalTurns > 1)
    return `tous les ${effect.tickIntervalTurns} tours`;
  return 'par application';
}
function makeRow(effect: CombatantStatusEffectDto, id: string) {
  const endOfActivation = isEndOfActivationStatus(effect.key);
  const expiresBeforeAction = effect.key === 'training.boss.weakness' || effect.key === 'training.boss.rotation.slow';
  const ticks = expiresBeforeAction && effect.ticksRemaining != null
    ? Math.max(1, effect.ticksRemaining - TICKS_PER_TURN) : effect.ticksRemaining;
  const turns = effect.isPermanent ? undefined : remainingEffectTurns(ticks, endOfActivation);
  const duration = effect.key === guardResolveEffectKey ? 'Jusqu’à consommation ou fin du combat'
    : effect.key === hyperAttentiveEffectKey ? 'Jusqu’à son prochain tour'
    : effect.isPermanent ? 'Jusqu’à la fin du combat'
    : turns === undefined ? undefined
    : endOfActivation ? gardeDuration(effect.ticksRemaining)
    : turns === 1 ? 'Dernier tour' : `${turns} tours restants`;
  return { effect, turns, duration, id };
}

type Row = ReturnType<typeof makeRow>;
const badges = computed(() => {
  const groups = new Map<string, Row[]>();
  const seen = new Map<string, number>();
  for (const effect of props.effects) {
    if (effect.key === sentinelPendingEffectKey) continue;
    const count = (seen.get(effect.key) ?? 0) + 1;
    seen.set(effect.key, count);
    const id = `effect:${effect.key}:${count}`;
    const group = effect.kind === 'DamageOverTime' ? 'dot' : effect.kind === 'HealOverTime' ? 'hot' : id;
    const row = makeRow(effect, id);
    const previous = groups.get(group);
    if (previous) previous.push(row);
    else groups.set(group, [row]);
  }
  return [...groups].flatMap(([key, rows]) => {
    const first = rows[0];
    if (!first) return [];
    const appearance = condition(first.effect);
    const grouped = rows.length > 1;
    return [{
      key, rows, grouped, ...appearance, kind: first.effect.kind,
      display: grouped ? `×${rows.length}` : amount(first.effect),
      turns: grouped ? undefined : first.turns,
      title: grouped ? `${appearance.label} · ${rows.length} effets actifs` : first.effect.displayName,
      aria: grouped ? `${appearance.label} · ${rows.length} effets actifs`
        : [first.effect.displayName, appearance.label, first.duration?.replace(/\.$/, '')].filter(Boolean).join(' · '),
    }];
  });
});
watch(badges, current => {
  const valid = new Set(current.map(badge => badge.key));
  for (const value of [pointer, focus, pinned, dismissed]) {
    if (value.value && !valid.has(value.value)) value.value = undefined;
  }
});

function origin(source: NonNullable<CombatantStatusEffectDto['sources']>[number]) {
  if (source.actionName && source.casterName) return `${source.actionName} · par ${source.casterName}`;
  if (source.actionName) return source.actionName;
  if (source.casterName) return `Action de ${source.casterName}`;
  return 'Origine non renseignée';
}
</script>

<template>
  <div v-if="badges.length" ref="strip" class="battle-conditions" :data-edge="side" aria-label="Effets actifs"
    @pointerleave="pointer = undefined">
    <span v-for="(badge, i) in badges" :key="badge.key" class="condition"
      :data-kind="badge.kind" :data-tone="badge.tone" :data-grouped="badge.grouped || undefined"
      @pointerenter="reveal(badge.key, 'pointer')" @pointerleave="leave(badge.key, 'pointer', $event)"
      @focusin="reveal(badge.key, 'focus')" @focusout="leave(badge.key, 'focus', $event)"
      @keydown.esc="dismiss($event, badge.key)">
      <button type="button" class="condition-badge" :aria-label="badge.aria"
        :aria-describedby="activeKey === badge.key ? `${tooltipPrefix}-${i}` : undefined"
        @focus="reveal(badge.key, 'focus')" @click="toggle(badge.key)">
        <span class="condition-value"><span aria-hidden="true">{{ badge.glyph }}</span> {{ badge.display }}</span>
        <BattleEffectCountdown v-if="badge.turns !== undefined" :turns="badge.turns" />
      </button>
      <span v-if="activeKey === badge.key" :id="`${tooltipPrefix}-${i}`" class="condition-tooltip" role="tooltip"
        :data-below="below || undefined" :data-grouped="badge.grouped || undefined"
        :style="{ '--tooltip-height': tooltipHeight ? tooltipHeight + 'px' : undefined }"
        :tabindex="badge.grouped ? 0 : undefined">
        <b v-if="badge.grouped" class="condition-group-title">{{ badge.title }}</b>
        <span v-for="{ effect, duration, id } in badge.rows" :key="id" class="condition-detail">
          <b>{{ effect.displayName }}{{ effect.stacks > 1 ? ` ×${effect.stacks}` : '' }}</b>
          <template v-if="effect.modifiers != null || effect.detail">
            <span v-for="modifier in effect.modifiers" :key="modifier.label">
              {{ modifier.label }} : <strong>{{ modifierValue(modifier) }}</strong>
            </span>
            <span v-if="effect.detail">{{ effect.detail }}</span>
          </template>
          <span v-else>{{ legacyDetails(effect) }}</span>
          <span v-if="duration">{{ duration }}</span>
          <span v-if="effect.nextTickInTurns != null">
            {{ effect.nextTickInTurns <= 1 ? 'Au prochain tour de la cible' : `Dans ${effect.nextTickInTurns} tours de la cible` }}
          </span>
          <template v-if="effect.sources?.length">
            <span v-for="(source, j) in effect.sources" :key="j" class="condition-source">{{ origin(source) }}</span>
          </template>
          <span v-else-if="isPeriodic(effect)" class="condition-source">Origine non renseignée</span>
        </span>
      </span>
    </span>
  </div>
</template>

<style scoped>
.battle-conditions { display:flex; flex-wrap:wrap; justify-content:center; gap:3px; margin-block-start:2px; pointer-events:auto }
.condition { --condition-color:#ffd0a1; position:relative }
.condition[data-tone='heal'] { --condition-color:#cbf4c8 }
.condition[data-tone='buff'] { --condition-color:#ffdfa1 }
.condition[data-tone='debuff'] { --condition-color:#e4caff }
.condition[data-tone='state'] { --condition-color:#cbe1eb }
.condition-badge {
  display:flex; align-items:center; gap:3px; padding:2px 4px; min-height:19px;
  border:1px solid transparent;
  border-block-end-color:color-mix(in srgb,var(--condition-color),transparent 64%);
  border-radius:2px; background:transparent; color:var(--condition-color);
  font:700 10px/1 system-ui; font-variant-numeric:tabular-nums; cursor:pointer; white-space:nowrap;
}
.condition-badge:is(:focus-visible,:hover) { outline:1px solid #fff4bc; outline-offset:1px; background:#173951 }
.condition-tooltip {
  z-index:1; position:absolute; bottom:100%; left:50%; translate:-50% 0;
  display:grid; gap:4px; min-width:152px; width:max-content; max-width:min(245px, calc(100vw - 20px));
  box-sizing:border-box; padding:9px 10px; max-height:min(278px, var(--tooltip-height, 278px));
  overflow:auto; overscroll-behavior:contain; text-align:left; overflow-wrap:anywhere;
  border:1px solid #bd9a60; border-radius:6px; background:#142935; color:#fff1d4;
  font:500 11px/1.35 system-ui; box-shadow:0 6px 18px #04101aac;
}
.condition-tooltip[data-below='true'] { top:100%; bottom:auto }
.condition-tooltip[data-grouped='true'] { min-width:min(186px, calc(100vw - 20px)) }
.condition-detail { display:grid; gap:3px; align-content:start }
.condition-group-title + .condition-detail, .condition-detail + .condition-detail {
  margin-block-start:2px; padding-block-start:5px; border-top:1px solid #e7d2ab30;
}
.condition-tooltip b { color:var(--condition-color); font-weight:800 }
.condition-source { color:#e7d2ab }
[data-edge='left'] .condition-tooltip { left:0; translate:none }
[data-edge='right'] .condition-tooltip { left:auto; right:0; translate:none }
</style>
