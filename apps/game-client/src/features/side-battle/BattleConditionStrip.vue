<script setup lang="ts">
import { computed, ref, useId } from 'vue';
import { TICKS_PER_TURN } from '../combat/constants/combatTime';
import BattleEffectCountdown from './BattleEffectCountdown.vue';
import { frenzyEffectKey, gardeDuration, hyperAttentiveEffectKey, isEndOfActivationStatus, lastBastionEffectKey, remainingEffectTurns, unleashedEffectKey } from './porteurTalentEffects';
import type { CombatantStatusEffectDto } from '../combat/types/combatContracts';

const props = defineProps<{
  effects: readonly CombatantStatusEffectDto[];
  side: 'left' | 'center' | 'right';
}>();

const tooltipPrefix = useId();
const pointer = ref<number>();
const focus = ref<number>();
const dismissed = ref(false);

function reveal(index: number, interaction: 'pointer' | 'focus') {
  (interaction === 'pointer' ? pointer : focus).value = index;
  dismissed.value = false;
}

function visible(index: number) {
  return !dismissed.value && (pointer.value ?? focus.value) === index;
}

function dismiss(event: KeyboardEvent, index: number) {
  if (!visible(index)) return;
  event.preventDefault();
  event.stopPropagation();
  dismissed.value = true;
}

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
type ColorRole = 'damage' | 'heal' | 'buff' | 'debuff' | 'state';
function condition(effect: CombatantStatusEffectDto): { tone: ColorRole; label: string; glyph: string } {
  switch (effect.kind) {
    case 'DamageOverTime': return { tone: 'damage', label: 'Dégâts continus', glyph: '◆' };
    case 'HealOverTime': return { tone: 'heal', label: 'Soins continus', glyph: '✚' };
    case 'GuardOverTime': return { tone: 'buff', label: 'Garde continue', glyph: '⬡' };
    case 'StatModifier': {
      const lowerIsBetter = ['SkillCostReductionPercent', 'FlatManaCostBonus', 'PhysicalDamageTakenPercent'].includes(effect.stat);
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
function signed(value: number) {
  return value === 0 ? '0' : `${value < 0 ? '−' : '+'}${Math.abs(value)}`;
}
function isPeriodic(effect: CombatantStatusEffectDto) {
  return effect.kind === 'DamageOverTime' || effect.kind === 'HealOverTime' || effect.kind === 'GuardOverTime';
}
function amount(effect: CombatantStatusEffectDto) {
  if (['training.boss.aura', 'training.boss.terror', 'training.boss.weakness', 'training.boss.rally'].includes(effect.key))
    return signed(effect.magnitude) + ' %';
  if (effect.key === unleashedEffectKey) return signed(effect.magnitude * effect.stacks) + ' %';
  if (effect.key === frenzyEffectKey) return '+25 %';
  if (effect.stat === 'IncomingDamageReductionPercent') return `${signed(-effect.magnitude)} %`;
  if (effect.key === hyperAttentiveEffectKey) return `${signed(effect.magnitude)} pts`;
  if (effect.kind === 'StatModifier')
    return `${signed(effect.magnitude)}${effect.isMagnitudePercentOfBaseStat || effect.stat === 'PhysicalDamageTakenPercent' ? '%' : ''}`;
  if (!isPeriodic(effect)) return effect.stacks > 1 ? `×${effect.stacks}` : '';
  const size = Math.abs(effect.signedPerTickAmount ?? effect.perTickAmount);
  return signed(effect.kind === 'DamageOverTime' ? -size : size);
}
function details(effect: CombatantStatusEffectDto) {
  if (effect.key === 'training.boss.aura') return '+10 % aux attributs de combat tant que le Grand mannequin est debout.';
  if (effect.key === 'training.boss.terror') return '+4 % de dégâts subis tant que le Grand mannequin est debout.';
  if (effect.key === 'training.boss.weakness') return '+15 % de dégâts subis. L’unité passe ses deux prochaines activations.';
  if (effect.key === 'training.boss.rally') return '+5 % de dégâts infligés tant que le Grand mannequin est debout.';
  if (effect.key === unleashedEffectKey) {
    const total = effect.magnitude * effect.stacks;
    return 'Dégâts infligés et vitesse de base : ' + signed(total) + ' % chacun (' + effect.magnitude + ' % par application).';
  }
  if (effect.key === lastBastionEffectKey)
    return 'PV maximum et défenses physique et magique de base : +25 %. Dégâts subis : −20 %.';
  if (effect.key === frenzyEffectKey)
    return 'Dégâts infligés : +25 %. Dégâts subis : +12,5 %. Contre-garde annule le coup intercepté et double sa riposte immédiate.';
  if (effect.kind === 'StatModifier') return `${statLabels[effect.stat] ?? 'Modification de statistique'} : ${amount(effect)}`;
  if (isPeriodic(effect)) return `${amount(effect)} ${effect.kind === 'GuardOverTime' ? 'garde' : 'PV'} ${cadence(effect)}`;
  return condition(effect).label;
}
function cadence(effect: CombatantStatusEffectDto) {
  if (effect.tickIntervalTurns === 1) return 'par tour';
  if (effect.tickIntervalTurns != null && effect.tickIntervalTurns > 1)
    return `tous les ${effect.tickIntervalTurns} tours`;
  return 'par application';
}
const rows = computed(() => props.effects.map(effect => {
  const endOfActivation = isEndOfActivationStatus(effect.key);
  const expiresBeforeAction = effect.key === 'training.boss.weakness' || effect.key === 'training.boss.rotation.slow';
  const ticks = expiresBeforeAction && effect.ticksRemaining != null
    ? Math.max(1, effect.ticksRemaining - TICKS_PER_TURN) : effect.ticksRemaining;
  const turns = effect.isPermanent ? undefined : remainingEffectTurns(ticks, endOfActivation);
  const duration = effect.isPermanent ? 'Jusqu’à la fin du combat'
    : turns === undefined ? undefined
    : endOfActivation ? gardeDuration(effect.ticksRemaining)
    : turns === 1 ? 'Dernier tour' : `${turns} tours restants`;
  return { effect, turns, duration };
}));

function origin(source: NonNullable<CombatantStatusEffectDto['sources']>[number]) {
  if (source.actionName && source.casterName) return `${source.actionName} · par ${source.casterName}`;
  if (source.actionName) return source.actionName;
  if (source.casterName) return `Action de ${source.casterName}`;
  return 'Origine non renseignée';
}
</script>

<template>
  <div v-if="effects.length" class="battle-conditions" :data-edge="side" aria-label="Effets actifs"
    @pointerleave="pointer = undefined">
    <span v-for="({ effect, turns, duration }, i) in rows" :key="effect.key + ':' + i" class="condition"
      :data-kind="effect.kind" :data-tone="condition(effect).tone" @pointerenter="reveal(i, 'pointer')">
      <button type="button" class="condition-badge"
        :aria-label="[effect.displayName, condition(effect).label, duration?.replace(/\.$/, '')].filter(Boolean).join(' · ')"
        :aria-describedby="visible(i) ? `${tooltipPrefix}-${i}` : undefined"
        @focus="reveal(i, 'focus')" @blur="focus = undefined" @keydown.esc="dismiss($event, i)">
        <span class="condition-value"><span aria-hidden="true">{{ condition(effect).glyph }}</span> {{ amount(effect) }}</span>
        <BattleEffectCountdown v-if="turns !== undefined" :turns="turns" />
      </button>
      <span v-if="visible(i)" :id="`${tooltipPrefix}-${i}`" class="condition-tooltip" role="tooltip">
        <b>{{ effect.displayName }}{{ effect.stacks > 1 ? ` ×${effect.stacks}` : '' }}</b>
        <span>{{ details(effect) }}</span>
        <span v-if="duration">{{ duration }}</span>
        <span v-if="effect.nextTickInTurns != null">
          {{ effect.nextTickInTurns <= 1 ? 'À la prochaine activation de la cible' : `Dans ${effect.nextTickInTurns} activations de la cible` }}
        </span>
        <template v-if="effect.sources?.length">
          <span v-for="(source, j) in effect.sources" :key="j" class="condition-source">{{ origin(source) }}</span>
        </template>
        <span v-else-if="isPeriodic(effect)" class="condition-source">Origine non renseignée</span>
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
  border:1px solid color-mix(in srgb,var(--condition-color),transparent 40%);
  border-radius:4px; background:#0b2637; color:var(--condition-color);
  font:700 10px/1 system-ui; font-variant-numeric:tabular-nums; cursor:help;
}
.condition-badge:is(:focus-visible,:hover) { outline:1px solid #fff4bc; outline-offset:1px; background:#173951 }
.condition-tooltip {
  z-index:1; position:absolute; bottom:100%; left:50%; translate:-50% 0;
  display:grid; gap:4px; min-width:152px; width:max-content; max-width:225px;
  box-sizing:border-box; padding:9px 10px; text-align:left; overflow-wrap:anywhere;
  border:1px solid #bd9a60; border-radius:6px; background:#142935; color:#fff1d4;
  font:500 11px/1.35 system-ui; box-shadow:0 6px 18px #04101aac;
}
.condition-tooltip b { color:var(--condition-color); font-weight:800 }
.condition-source { color:#e7d2ab }
[data-edge='left'] .condition-tooltip { left:0; translate:none }
[data-edge='right'] .condition-tooltip { left:auto; right:0; translate:none }
</style>
