import { companionName } from '../../shared/config/palaceHeroNames';
import { animationEvent } from './combatAnimationKey';
import type { PaintedBeat } from './paintedFxTracks';
import { planTrayRebound, type TrayRebound } from './paintedTrayFlight';
import { combatHudLeadMs, combatHudTailMs } from './combatHudTiming';
import { hallReactionEffects, watcherPull } from './hallReactionEffects';
import { computed, nextTick, onScopeDispose, shallowRef, watch } from 'vue';
import {
  useTacticalCombatStore, type SidePlaybackBatch,
} from '../combat/stores/useTacticalCombatStore';
import type {
  CombatantSkillRuntimeDto,
  CombatantStatusEffectDto,
  TacticalCombatantRuntimeDto,
  SideCombatRank,
  TacticalCombatEventDto,
  TacticalCombatRuntimeDto,
  TacticalTargetPreviewDto,
} from '../combat/types/combatContracts';
import { rankAreaLabel } from '../combat/rankArea';
import type { RunDto } from '../runs/types/runTypes';
import { useRunStore } from '../runs/stores/runStore';
import type { PalaceDialogueLine } from '../dialogue/palaceDialogue';
import { battleEnemyFigureFor, battleFigureFor, battleFigureIsBoss } from './battleArtRegistry';
import type { Battle, BattleAction, Fighter, StandProudVariant } from './battle';
import { asCombatRank, rankDistance, rankLabels } from './ranks';
import { collectiveGuardEffectKey, counterGuardDescription, firmGuardDescription, frenzyCounterGuardDescription, guardResolveEffectKey, lastOathSkillKey, lastOathRiposteKey, secondOpeningDescription, frenzyEffectKey, porteurAdvancedSkillDetails, rafaleSkillKey, counterGuardRiposteKey, secondRiposteKey, delayedRiposteKey } from './porteurTalentEffects';
import { actionDuration, defeatDuration, castLeadMs, motionTiming, motionContactMs, sentinelFractureMs } from './poses';
import { openingPlan, faceoffDuration, type OpeningPhase } from './battleEntrance';
import { TOME_FIGURE } from './palierCombatArt';
import { basicSignature, nativeStrikeArt } from './nativeStrikeArt';
import { mannequinSpellArt } from './mannequinSpellArt';
import { plateauArtFor } from './plateauSignature';
import { porteurMotionArt } from './porteurSpellArt';
import { spellCastFootprint } from './spellFootprint';
import { guardSignatureEffects, type GuardSignatureCue } from './guardSignature';
import { hitQuality, sentinelPendingEffectKey, type ImpactFeedback, type ImpactLabel, type ImpactQuality } from './battleImpactPresentation';
import { journalEvent, journalFighterName, type JournalEntry } from './battleJournal';
import { isWatcherLanternCast } from './watcherLantern';
import { isReadingTechnique } from './thomasReading';
import { castTalentEffect, heroicGlyphs, impactTalentEffects, talentStageDuration, talentStageImpactHold,
  talentStageLead, type TalentStageCue } from './talentStageEffects';

export const basicAttackKey = 'action.basic.attack';
export const basicGuardKey = 'action.basic.guard';
import { hallHimlitKey, hallHimlitRewriteLabel, hallHimlitAnalysisLine, hallHimlitClosingLine, rewriteCrossMs, type HimlitDuelPose } from './himlitDuel';
import { orderedReflectionImpacts, reflectionLabel } from './reflectionEffects';
import { commandVitalityCost } from './targetPreview';

const basicMotionSkills = new Set([basicAttackKey, basicGuardKey, 'skill.basic.strike', 'skill.basic.guard']);
const basicAttackDetail = (category?: string) => category === 'Magic'
  ? 'Attaque magique gratuite. Les dégâts bruts suivent l’attaque magique effective ; la garde et les protections peuvent les absorber ou les détourner.'
  : 'Attaque physique gratuite. Les dégâts bruts suivent l’attaque physique effective ; la garde et les protections peuvent les absorber ou les détourner.';

export type LiveCommand = {
  key: string;
  label: string;
  description: string;
  action: BattleAction;
  targetIds: string[];
  needsTarget: boolean;
  unavailableTargetIds: string[];
  targetPreviews?: TacticalTargetPreviewDto[] | null;
  disabled: boolean;
  unavailableReason?: string;
  manaCost?: number;
  manaRange?: readonly [number, number];
  chargeCost?: number;
  quantity?: number;
  register?: string | null;
  spellKind?: string;
  registerChoices?: string[] | null;
  moveRanks?: readonly SideCombatRank[];
  formationChoices?: Array<'front' | 'middle' | 'back'>;
  cooldown?: { remaining: number; total: number };
  requiresVitalityConfirmation?: boolean;
  vitalitySacrifice?: number;
};

type Terminal = 'Completed' | 'Failed' | 'Escaped' | 'ScriptedDefeat';
type Snapshot = { fighters: Fighter[]; cursor: number; round: number };
type EnemyPhase = 'menu' | 'browse' | 'locked' | 'cast' | 'impact';
type Announcement = {
  actorId: string;
  label: string;
  phase: EnemyPhase;
  category: 'Attaque' | 'Garde' | 'Compétences' | 'Objets' | 'Déplacement';
  skillKey?: string | null;
  targetId?: string;
  options: string[];
  availableOptions?: string[];
  optionCooldowns?: TacticalCombatEventDto['optionCooldowns'];
  cursor?: number;
};

const impactReadMs = 1400;
export const multiTargetReadMs = (animated: boolean) => animated ? 900 : 620;
const enemyMenuMs = 600;
const enemyBrowseMs = 650;
const enemyLockedMs = 900;
const impactGapMs = 160;
const rapidFeedbackMs = 450;
const counterGuardKey = 'skill.porteur.counter-guard';

const allUnits = (combat: TacticalCombatRuntimeDto) => [...combat.allies, ...combat.enemies];
const activeUnit = (combat: TacticalCombatRuntimeDto) =>
  allUnits(combat).find(unit => unit.combatant.id === combat.activeCombatantId);

function targetSide(targeting: string) {
  return targeting === 'SingleEnemy' || targeting === 'AllEnemies' ? 'Enemy' : 'Player';
}

function inferredTargets(combat: TacticalCombatRuntimeDto, targeting: string, active: TacticalCombatantRuntimeDto) {
  if (targeting === 'Self') return [active.combatant.id];
  return allUnits(combat).filter(unit => (targeting === 'AllyOrEnemy' || unit.combatant.side === targetSide(targeting))
    && (targeting === 'DefeatedAlly' ? unit.combatant.status === 'Defeated' : unit.combatant.status !== 'Defeated'))
    .map(unit => unit.combatant.id);
}

const skillEffects: Record<CombatantSkillRuntimeDto['skillType'], string> = {
  Damage: 'Inflige des dégâts', Guard: 'Confère de la garde', Heal: 'Restaure de la vitalité',
  Buff: 'Renforce la cible', Debuff: 'Affaiblit la cible', Status: 'Applique un effet',
  CopySkills: 'Copie les compétences', ExtendDotDuration: 'Prolonge les dégâts continus',
  Weaken: 'Affaiblit la cible', Disrupt: 'Perturbe la cible',
};

function catalogDescription(combat: TacticalCombatRuntimeDto, key: string) {
  const knownKey = key.toLowerCase();
  return porteurAdvancedSkillDetails[knownKey] || combat.skillDescriptions?.[knownKey]?.trim() || undefined;
}

function describeSkill(skill: CombatantSkillRuntimeDto, authored?: string, manaCost = skill.manaCost, remainingCooldown = 0) {
  const kind = skill.targetingType === 'AllyOrEnemy'
    ? (authored ? '' : 'Effet selon la cible')
    : skillEffects[skill.skillType];
  const mechanical = [
    kind,
    skill.skillType === 'Damage' ? skill.category === 'Physical' ? 'Physique' : 'Magique' : '',
    skill.basePower > 0 && !porteurAdvancedSkillDetails[skill.key] ? `Puissance de base : ${skill.basePower}` : '',
    skill.tacticalAreaShape !== 'Single' ? rankAreaLabel(skill.tacticalAreaShape) : '',
    manaCost > 0 ? `${manaCost} mana` : '',
    skill.chargeCost > 0 ? `${skill.chargeCost} charge` : '',
    remainingCooldown > 0 ? `Recharge : ${remainingCooldown} ${remainingCooldown === 1 ? 'tour' : 'tours'}` : '',
  ].filter(Boolean).join(' · ');
  return [authored, mechanical].filter(Boolean).join('\n') || undefined;
}

function eventSkillDescription(event: TacticalCombatEventDto, batch: SidePlaybackBatch) {
  if (event.kind !== 'Skill' || !event.skillKey) return undefined;
  const key = event.skillKey;
  if (key === basicAttackKey && event.visual !== 'leap') {
    const actor = allUnits(batch.before ?? batch.after).find(unit => unit.combatant.id === event.actorId);
    return basicAttackDetail(actor?.basicAttack?.category);
  }
  if (key === basicGuardKey) return 'Prend une posture défensive et gagne de la garde. Ne coûte pas de mana.';
  if (key === counterGuardKey) return counterGuardDescription;
  if (porteurAdvancedSkillDetails[key]) return porteurAdvancedSkillDetails[key];
  if (event.skillKey === 'skill.training.boss.rotation') return 'Trois coups sur le rang du milieu, à 25 % des dégâts chacun. Ralentit le rang avant : −15 % de Vitesse pendant un tour. Coût : 20 mana. Recharge : 4 tours.';
  if (event.skillKey === 'skill.training.boss.tremor') return 'Toutes les unités perdent 2 % de leurs PV maximum. Ignore la garde.';
  if (event.visual === 'leap') return 'Bond : 75 % des dégâts normaux. Le Porteur devient Exposé (+10 % de dégâts physiques subis) jusqu’à la fin de son prochain tour.';
  if (key === secondRiposteKey) return 'Après une riposte, le Porteur frappe une seconde fois la même cible à 25 % des dégâts normaux si elle est encore en vie.';
  if (key === delayedRiposteKey) return secondOpeningDescription;
  if (key === counterGuardRiposteKey) return 'Après l’interception d’un coup physique de mêlée, le Porteur frappe immédiatement l’attaquant.';
  const authored = catalogDescription(batch.after, key) || (batch.before ? catalogDescription(batch.before, key) : undefined);
  const findSkill = (combat: TacticalCombatRuntimeDto) => allUnits(combat)
    .find(unit => unit.combatant.id === event.actorId)?.combatant.skills
    .find(skill => skill.key.toLowerCase() === key.toLowerCase());
  // Prefer pre-action rules/costs, falling back to the final snapshot if the skill was copied during the batch.
  const skill = (batch.before && findSkill(batch.before)) || findSkill(batch.after);
  return authored ?? (skill ? describeSkill(skill, undefined, skill.effectiveManaCost ?? skill.manaCost) : undefined);
}

function skillCommand(combat: TacticalCombatRuntimeDto, actor: TacticalCombatantRuntimeDto, skill: CombatantSkillRuntimeDto): LiveCommand {
  const candidates = inferredTargets(combat, skill.targetingType, actor);
  // Real combat publishes legal unit IDs. Never fall back to raw X/Y distance for an attack.
  const mapWide = skill.tacticalAreaShape === 'Map';
  const needsTarget = skill.targetingType !== 'Self' && !mapWide;
  const targetIds = skill.legalTargetIds ?? (!needsTarget ? [actor.combatant.id] : []);
  const manaCost = skill.effectiveManaCost ?? skill.manaCost;
  const cooldown = actor.skillCooldowns[skill.key] ?? 0;
  const vitalitySacrifice = Math.max(0, manaCost - actor.combatant.mana) * 2;
  const targetManaCosts = (skill.targetPreviews ?? []).flatMap(target =>
    target.effectiveManaCost == null ? [] : [target.effectiveManaCost]);
  const minMana = targetManaCosts.length ? Math.min(...targetManaCosts) : manaCost;
  const maxMana = targetManaCosts.length ? Math.max(...targetManaCosts) : manaCost;
  const damage = skill.skillType === 'Damage';
  const authored = catalogDescription(combat, skill.key);
  const description = skill.key === basicGuardKey
    ? `Gagne ${skill.basePower} points de garde. Utilise l’action du tour, sans dépenser de mana.`
    : porteurAdvancedSkillDetails[skill.key] && cooldown === 0 && manaCost === 0 && skill.chargeCost === 0
      ? authored : describeSkill(skill, authored, manaCost, cooldown);
  const unavailableReason = skill.unavailableReason ?? undefined;
  return {
    key: `skill:${skill.key}`, label: skill.displayName, description: description ?? skill.displayName,
    register: skill.key === 'skill.basic.strike' ? actor.combatant.effectiveAttackRegister : skill.emotionalRegister,
    action: skill.skillType === 'Guard' || skill.skillType === 'Heal' || skill.skillType === 'Buff' ? 'cover'
      : damage ? 'strike' : 'interrupt',
    needsTarget, targetIds, targetPreviews: skill.targetPreviews, registerChoices: skill.registerChoices,
    unavailableTargetIds: needsTarget && !unavailableReason ? candidates.filter(id => !targetIds.includes(id)) : [],
    unavailableReason,
    disabled: Boolean(unavailableReason) || actor.hasActed || cooldown > 0 || combat.usedOnceSkillKeys.includes(skill.key)
      || actor.combatant.charge < skill.chargeCost || (!needsTarget && !targetIds.length),
    manaCost: minMana, ...(maxMana > minMana ? { manaRange: [minMana, maxMana] as const } : {}), chargeCost: skill.chargeCost,
    ...(cooldown > 0 && { cooldown: { remaining: cooldown, total: Math.max(skill.cooldown, cooldown) } }),
    requiresVitalityConfirmation: vitalitySacrifice > 0, vitalitySacrifice,
  };
}

function basicAttackCommand(combat: TacticalCombatRuntimeDto, actor: TacticalCombatantRuntimeDto): LiveCommand | undefined {
  const attack = actor.basicAttack;
  if (!attack) return undefined;
  const { legalTargetIds: targetIds, targetPreviews } = attack;
  const reason = attack.unavailableReason ?? (targetIds.length === 0 && !actor.hasActed
    ? 'Aucun ennemi à portée depuis ce rang.' : undefined);
  return {
    key: basicAttackKey, label: 'Attaque', description: `${attack.damage} dégâts bruts. ${basicAttackDetail(attack.category)}`,
    action: 'strike', needsTarget: true, targetIds, targetPreviews,
    unavailableTargetIds: inferredTargets(combat, 'SingleEnemy', actor).filter(id => !targetIds.includes(id)),
    disabled: actor.hasActed || Boolean(reason) || targetIds.length === 0,
    unavailableReason: reason,
  };
}

export function liveCommands(combat: TacticalCombatRuntimeDto): LiveCommand[] {
  const actor = activeUnit(combat);
  if (!actor || actor.combatant.side !== 'Player' || actor.combatant.status === 'Defeated'
    || actor.combatant.currentVitality <= 0 || combat.status !== 'Active') return [];
  const basic = basicAttackCommand(combat, actor);
  const guardAction = actor.basicGuard ? skillCommand(combat, actor, actor.basicGuard) : undefined;
  const skills = actor.combatant.skills
    .filter(skill => !basic || skill.key.toLowerCase() !== 'skill.basic.strike')
    .filter(skill => !guardAction || skill.key.toLowerCase() !== 'skill.basic.guard')
    .map(skill => skillCommand(combat, actor, skill));
  const items = combat.usableBattleItems.map((item): LiveCommand => {
    const candidates = inferredTargets(combat, item.targetingType, actor);
    const targetIds = item.legalTargetIds ?? [];
    const effect = item.effectType === 'Heal'
      ? `Restaure ${item.effectAmount} PV`
      : item.effectType === 'HealPercent'
        ? `Restaure ${item.effectAmount} % des PV max.`
        : item.targetingType === 'AllAllies' && item.effectType === 'HealAndManaRestorePercent'
          ? `Restaure ${item.effectAmount} % des PV et du mana max de chaque allié vivant.` : item.displayName;
    return {
      key: `item:${item.itemId}`, label: item.displayName,
      description: [effect, `Stock : ${item.quantity}`].join(' · '),
      action: targetSide(item.targetingType) === 'Enemy' ? 'strike' : 'cover',
      needsTarget: item.targetingType !== 'Self' && item.targetingType !== 'AllAllies', targetIds, targetPreviews: item.targetPreviews,
      unavailableTargetIds: candidates.filter(id => id !== actor.combatant.id && !targetIds.includes(id)),
      unavailableReason: item.unavailableReason ?? undefined,
      disabled: actor.hasActed || item.quantity <= 0 || !targetIds.length || Boolean(item.unavailableReason),
      quantity: item.quantity,
    };
  });
  const moveRanks = (actor.legalMoveRanks ?? []).flatMap(rank => {
    const parsed = asCombatRank(rank);
    return parsed && parsed !== actor.rank ? [parsed] : [];
  });
  const commands: LiveCommand[] = [
    ...(basic ? [basic] : []), ...(guardAction ? [guardAction] : []), ...skills, ...items,
    { key: 'move', label: 'Se déplacer', description: 'Choisis un autre rang. Le déplacement utilise toute l’action du tour.',
      action: 'move', targetIds: [], unavailableTargetIds: [], needsTarget: true, moveRanks,
      disabled: actor.hasActed || !moveRanks.length,
      unavailableReason: moveRanks.length ? undefined : 'Aucun autre rang accessible.' },
    { key: 'pass', label: 'Attendre', description: 'Passe le tour de ce personnage sans effectuer d’action.',
      action: 'pass', targetIds: [], unavailableTargetIds: [], needsTarget: false, disabled: false },
  ];
  const guard = combat.counterGuard;
  if (guard?.porteurId === actor.combatant.id) {
    const formationChoices = guard.mobileRanks?.flatMap(rank => {
      const parsed = asCombatRank(rank);
      return parsed ? [parsed] : [];
    });
    const description = [
      counterGuardDescription,
      formationChoices?.length && 'Garde mobile : tu peux changer de rang dans la même action.',
      guard.firmGuard && firmGuardDescription,
      actor.combatant.statusEffects?.some(effect => effect.key === frenzyEffectKey) && frenzyCounterGuardDescription,
      guard.interposition && 'Interposition : le Porteur prend le rang de l’allié protégé.',
      guard.retreat && 'Repli couvert : l’allié protégé recule d’un rang après l’impact.',
      guard.elan && 'Après un changement de rang : +10 % de vitesse de base et −5 % de dégâts subis jusqu’à la fin du prochain tour du Porteur.',
      guard.delayedRiposte && secondOpeningDescription,
      guard.rearProtection && 'Les alliés derrière le Porteur subissent 10 % de dégâts en moins.',
    ].filter(Boolean).join(' ');
    commands.push({
      key: 'counter-guard', label: 'Contre-garde', description, spellKind: 'Protection réactive',
      action: 'cover', targetIds: [], unavailableTargetIds: [], needsTarget: false, formationChoices,
      disabled: !guard.available || actor.hasActed,
      unavailableReason: guard.unavailableReason ?? undefined,
    });
  }

  if (combat.canFlee) commands.push({
    key: 'flee', label: 'Fuir', description: 'L’équipe quitte le combat sans récupérer de récompense.',
    action: 'pass', targetIds: [], unavailableTargetIds: [], needsTarget: false, disabled: actor.hasActed,
  });
  return commands;
}

function isVitalityEffect(effect: { kind: string }) {
  return effect.kind === 'DamageOverTime' || effect.kind === 'HealOverTime';
}
function periodicEffects(effects: readonly CombatantStatusEffectDto[] | undefined) {
  return effects?.filter(isVitalityEffect) ?? [];
}
function otherEffects(effects: readonly CombatantStatusEffectDto[] | undefined) {
  return effects?.filter(effect => !isVitalityEffect(effect)) ?? [];
}

function projectCombat(combat: TacticalCombatRuntimeDto): Snapshot {
  const order = new Map(combat.initiativeOrder.map((id, i) => [id, i]));
  const guard = combat.status === 'Active' ? combat.counterGuard : undefined;
  const openingReady = guard?.delayedRiposteTargets?.some(mark => mark.protectedId === guard.porteurId);
  const fighters = ([['ally', combat.allies], ['enemy', combat.enemies]] as const).flatMap(([side, units]) =>
    units.map((unit): Fighter => {
      const entity = unit.combatant;
      const figure = side === 'enemy'
        ? battleEnemyFigureFor(entity.sourceKey, entity.sourceDefinitionKey, entity.skills)
        : battleFigureFor(entity.sourceKey, side, entity.sourceDefinitionKey);
      return {
        id: entity.id, name: companionName(entity.sourceKey, entity.displayName), side, figure, sourceKey: entity.sourceKey,
        obscuredDossier: side === 'enemy' && entity.sourceDefinitionKey === hallHimlitKey || undefined,
        isBoss: side === 'enemy' && battleFigureIsBoss(figure, entity.archetype),
        inInitiative: order.has(entity.id),
        rarity: entity.rarity,
        rarityStatBonusPercent: entity.rarityStatBonusPercent,
        level: unit.level,
        rank: unit.rank,
        isRearProtected: unit.isRearProtected,
        counterGuardPrimed: guard?.active && guard.porteurId === entity.id || undefined,
        counterGuardFirm: guard?.firmGuard && guard.porteurId === entity.id || undefined,
        secondOpeningReady: openingReady && guard?.porteurId === entity.id || undefined,
        slot: unit.slot, maxHp: entity.maxVitality,
        hp: entity.status === 'Defeated' ? 0 : entity.currentVitality,
        mana: entity.mana, maxMana: entity.maxMana, charge: entity.charge, guard: entity.guard,
        attackRegister: entity.effectiveAttackRegister ?? entity.naturalEmotionalRegister,
        spellRegisters: Object.fromEntries(entity.skills
          .filter(skill => skill.key !== 'skill.basic.strike')
          .map(skill => [skill.key, skill.emotionalRegister])),
        spellRegistersByName: Object.fromEntries(entity.skills
          .map(skill => [skill.displayName, skill.key === 'skill.basic.strike' ? entity.effectiveAttackRegister : skill.emotionalRegister])),
        enemyTalentSkillNames: entity.enemyTalents
          ? [...entity.skills].sort((a, b) => Number(a.isUltimate) - Number(b.isUltimate))
            .map(skill => skill.displayName)
          : undefined,
        periodicEffects: periodicEffects(entity.statusEffects),
        otherEffects: otherEffects(entity.statusEffects),
      };
    }),
  ).sort((a, b) => (order.get(a.id) ?? order.size) - (order.get(b.id) ?? order.size));
  return { fighters, cursor: fighters.findIndex(f => f.id === combat.activeCombatantId), round: combat.roundNumber };
}

function eventTarget(event: TacticalCombatEventDto): string | undefined {
  if (event.kind === 'Move') return undefined;
  // Le centre choisi prime sur un éventuel impact collatéral.
  return event.allyRedirects?.find(redirect => redirect.protectedId === event.targetId)?.protectorId
    ?? event.targetId ?? event.impacts[0]?.combatantId;
}

function standProudVariant(event: TacticalCombatEventDto, target: Fighter | undefined, actor: Fighter): StandProudVariant | undefined {
  if (event.kind !== 'Skill') return undefined;
  const friendly = target?.side === actor.side;
  switch (event.skillKey) {
    case 'skill.mina.stand-proud': return friendly ? 'heal' : 'strike';
    case 'skill.mina.restoration': return 'restoration';
    case 'skill.mina.gold-experience': {
      const protectsMina = event.impacts.some(impact => impact.combatantId === actor.id
        && (impact.appliedEffects?.some(effect => effect.key === 'mina.gold.guard')
          || impact.nonVitalityEffectsAfter?.some(effect => effect.key === 'mina.gold.guard')));
      return protectsMina ? 'gold-guard' : friendly ? 'gold-heal' : 'gold-strike';
    }
  }
}

// The server reports actual HP lost (after guard, resistance, etc.), not the
// attack's estimated power. Keep separate effects when a single beat hits several
// units or it resolves a mix of periodic healing and damage.
function describeImpacts(event: TacticalCombatEventDto): ImpactFeedback[] {
  type TargetFeedback = {
    damage: number; heal: number; guard: number; guardGranted: number; missed: boolean; dodged: boolean; immune: boolean;
    statuses: Map<string, string>;
    quality?: ImpactQuality;
  };
  const targets = new Map<string, TargetFeedback>();
  function feedbackFor(targetId: string) {
    const current = targets.get(targetId);
    if (current) return current;
    const entry: TargetFeedback = {
      damage: 0, heal: 0, guard: 0, guardGranted: 0, missed: false, dodged: false, immune: false, statuses: new Map<string, string>(),
    };
    targets.set(targetId, entry);
    return entry;
  }
  for (const impact of orderedReflectionImpacts(event.impacts)) {
    const entry = feedbackFor(impact.combatantId);
    if (!impact.vitalityCapacityOnly) {
      entry.damage += Math.max(0, impact.vitalityDelta);
      entry.heal += Math.max(0, -impact.vitalityDelta);
    }
    entry.guard += impact.guardAbsorbed ?? 0;
    entry.guardGranted += impact.guardGranted ?? 0;
    entry.missed ||= impact.missed;
    entry.dodged ||= impact.dodged === true;
    entry.immune ||= impact.effectiveness === 'Immune';
    const quality = hitQuality(impact);
    if (quality) entry.quality = {
      critical: Boolean(entry.quality?.critical || quality.critical),
      affinity: entry.quality?.affinity ?? quality.affinity,
    };
    for (const cue of impact.reflectionCues ?? [])
      entry.statuses.set(`reflection:${cue.kind}:${cue.phase}`, reflectionLabel(cue));
    for (const status of impact.appliedEffects ?? []) {
      if (status.key === sentinelPendingEffectKey) continue;
      const label = status.kind === 'DamageOverTime' ? 'Dégâts sur la durée'
        : status.kind === 'HealOverTime' ? 'Soin sur la durée' : status.name;
      entry.statuses.set(status.key, label);
    }
  }
  for (const cue of event.heroicCues ?? []) {
    const entry = Object.hasOwn(heroicGlyphs, cue.key) ? heroicGlyphs[cue.key as keyof typeof heroicGlyphs] : undefined;
    if (entry && cue.key !== 'HeroicMobile') feedbackFor(cue.targetId).statuses.set(cue.key, entry.label);
  }
  for (const redirect of event.allyRedirects ?? []) {
    if (redirect.kind === 'BossShield') feedbackFor(redirect.protectedId).statuses.set('boss-shield', 'Bouclier forcé');
    if (redirect.isDamageCancelled) feedbackFor(redirect.protectorId).statuses.set('counter-guard-cancelled', 'Coup annulé');
    for (const change of redirect.rankChanges ?? []) {
      feedbackFor(change.combatantId).statuses.set('counter-guard-rank',
        change.combatantId === redirect.protectedId ? `Repli : ${rankLabels[change.rank]}` : `Rang : ${rankLabels[change.rank]}`);
    }
  }
  // The escort's outcome is read before the Majordome's resulting posture.
  const entourage = hallReactionEffects(event).filter(effect => effect.kind === 'butler-entourage');
  for (const effect of entourage) {
    const feedback = feedbackFor(effect.anchorId);
    feedback.statuses.set('butler-entourage', effect.strengthened ? 'Entourage · exposé et renforcé' : 'Entourage · exposé');
    targets.delete(effect.anchorId);
    targets.set(effect.anchorId, feedback);
  }
  const counterProtectors = new Set(event.allyRedirects?.filter(redirect => redirect.kind === 'CounterGuard')
    .map(redirect => redirect.protectorId));
  return [...targets].flatMap(([targetId, entry]) => {
    const labels: ImpactLabel[] = [];
    if (counterProtectors.has(targetId)) labels.push({ kind: 'status', text: 'Interception' });
    if (entry.damage) labels.push({ kind: 'damage', text: `−${entry.damage} PV` });
    if (entry.heal) labels.push({ kind: 'heal', text: `+${entry.heal} PV` });
    if (entry.guard) labels.push({ kind: 'guard', text: `${entry.guard} absorbés` });
    if (entry.guardGranted) labels.push({ kind: 'guard', text: `+${entry.guardGranted} garde` });
    if (entry.missed) labels.push({ kind: 'miss', text: 'Raté' });
    if (entry.dodged) labels.push({ kind: 'dodge', text: 'Esquivé' });
    if (entry.immune) labels.push({ kind: 'immune', text: 'Immunisé' });
    for (const status of new Set(entry.statuses.values())) labels.push({ kind: 'status', text: status });
    return labels.length ? [{ targetId, labels, ...(entry.quality && { quality: entry.quality }) }] : [];
  });
}

function redirectRank(event: TacticalCombatEventDto, id: string) {
  return event.rankChanges?.find(change => change.combatantId === id)
    ?? event.allyRedirects?.flatMap(redirect => redirect.rankChanges ?? [])
    .find(change => change.combatantId === id);
}

// During playback, apply the server's aura policy to the replayed ranks and HP,
// not the final turn's positions while an earlier movement is still animating.
function withReplayedRearProtection(fighters: Fighter[], combat: TacticalCombatRuntimeDto) {
  const porteur = combat.counterGuard?.rearProtection
    ? fighters.find(unit => unit.id === combat.counterGuard?.porteurId) : undefined;
  const position = asCombatRank(porteur?.rank);
  return fighters.map(unit => {
    const rank = asCombatRank(unit.rank);
    const collective = unit.otherEffects?.some(effect => effect.key === collectiveGuardEffectKey);
    const behind = Boolean(porteur && porteur.hp > 0) && position !== undefined && rank !== undefined
      && rankDistance(rank) > rankDistance(position);
    const protectedNow = unit.side === 'ally' && unit.hp > 0 && (collective === true || behind);
    return protectedNow === Boolean(unit.isRearProtected) ? unit : { ...unit, isRearProtected: protectedNow };
  });
}

/** Apply only effects whose event has finished. The last server snapshot supplies expirations not associated with an impact. */
function withReplayedAllyProtection(fighters: Fighter[], event: TacticalCombatEventDto, state: TacticalCombatRuntimeDto) {
  const counterGuardId = state.counterGuard?.porteurId;
  const porteur = fighters.find(unit => unit.id === counterGuardId);
  const armed = event.kind === 'Skill' && (event.skillKey === counterGuardKey || event.skillKey === lastOathSkillKey);
  const counterGuardConsumed = event.allyRedirects?.some(redirect => redirect.kind === 'CounterGuard');
  return fighters.map(unit => {
    if (unit.side !== 'ally') return unit;
    let { counterGuardPrimed, secondOpeningReady } = unit;
    if (unit.id === counterGuardId) {
      if (counterGuardConsumed || event.counterGuardExpired || !porteur?.hp) counterGuardPrimed = undefined;
      if (armed && porteur?.hp) counterGuardPrimed = true;
      if (porteur?.hp && event.allyRedirects?.some(redirect => redirect.kind === 'CounterGuard'
        && redirect.protectorId === unit.id && redirect.delayedRiposteTriggerRound != null)) {
        secondOpeningReady = true;
      }
      const resolveGained = event.kind === 'Tick' && event.impacts.some(impact => impact.combatantId === unit.id
        && (impact.nonVitalityEffectsAfter?.find(effect => effect.key === guardResolveEffectKey)?.magnitude ?? 0)
          > (impact.nonVitalityEffectsBefore?.find(effect => effect.key === guardResolveEffectKey)?.magnitude ?? 0));
      if ((event.actorId === unit.id && (event.skillKey === delayedRiposteKey || event.secondOpeningExpired))
        || resolveGained || !porteur?.hp) secondOpeningReady = undefined;
    }
    if (!unit.hp) {
      counterGuardPrimed = undefined;
      secondOpeningReady = undefined;
    }
    return counterGuardPrimed === unit.counterGuardPrimed && secondOpeningReady === unit.secondOpeningReady
      ? unit : { ...unit, counterGuardPrimed, secondOpeningReady };
  });
}

export function openingSnapshot(batch: SidePlaybackBatch): Snapshot {
  if (batch.before) return projectCombat(batch.before);
  const end = projectCombat(batch.after);
  const fighters = rewindFighters(end.fighters, batch.events)
    .filter(unit => !batch.events.some(event => event.spawnedId === unit.id));
  return { ...end, fighters: withReplayedRearProtection(fighters, batch.after), round: 1 };
}

function rewindFighters(lineup: Fighter[], events: readonly TacticalCombatEventDto[]): Fighter[] {
  return events.reduceRight((lineup, event) => lineup.map(unit => {
      const matching = event.impacts.filter(impact => impact.combatantId === unit.id);
      const reversed = matching.reduceRight(({ hp, maxHp }, impact) => {
        const previousMax = impact.maxVitalityBefore ?? maxHp;
        return { hp: Math.min(previousMax, Math.max(0, hp + impact.vitalityDelta)), maxHp: previousMax };
      }, { hp: unit.hp, maxHp: unit.maxHp });
      const guard = matching.reduceRight((before, impact) =>
        Math.max(0, before - (impact.guardGranted ?? 0) + (impact.guardAbsorbed ?? 0)), unit.guard ?? 0);
      const oldRank = event.kind === 'Move' && unit.id === event.actorId ? event.previousRank : redirectRank(event, unit.id)?.previousRank;
      const oldConditions = matching.find(impact => impact.periodicEffectsBefore != null)?.periodicEffectsBefore;
      const oldOthers = matching.find(impact => impact.nonVitalityEffectsBefore != null)?.nonVitalityEffectsBefore;
      const newEffectKeys = new Set(matching.flatMap(impact => impact.appliedEffects?.map(effect => effect.key) ?? []));
      const conditions = oldConditions == null
        ? unit.periodicEffects?.filter(effect => !newEffectKeys.has(effect.key))
        : periodicEffects(oldConditions);
      return { ...unit, ...reversed, rank: oldRank ?? unit.rank, guard, periodicEffects: conditions,
        otherEffects: oldOthers ?? unit.otherEffects?.filter(effect => !newEffectKeys.has(effect.key)) };
    }), lineup);
}

export function settleEvent(snapshot: Snapshot, event: TacticalCombatEventDto, state: TacticalCombatRuntimeDto,
  following: readonly TacticalCombatEventDto[] = []): Snapshot {
  const summoned = event.spawnedId && !snapshot.fighters.some(unit => unit.id === event.spawnedId)
    ? projectCombat(state).fighters.filter(unit => unit.id === event.spawnedId) : [];
  const fighters = [...snapshot.fighters, ...rewindFighters(summoned, following)].map(unit => {
    const matching = event.impacts.filter(impact => impact.combatantId === unit.id);
    const { hp, maxHp } = matching.reduce((current, impact) => {
      const currentMax = impact.maxVitalityAfter ?? current.maxHp;
      return { hp: Math.min(currentMax, Math.max(0, current.hp - impact.vitalityDelta)), maxHp: currentMax };
    }, { hp: unit.hp, maxHp: unit.maxHp });
    const guard = matching.reduce((current, impact) =>
      Math.max(0, current + (impact.guardGranted ?? 0) - (impact.guardAbsorbed ?? 0)), unit.guard ?? 0);
    const rank = event.kind === 'Move' && unit.id === event.actorId
      ? event.rank : redirectRank(event, unit.id)?.rank;
    matching.reverse();
    const updatedConditions = matching.find(impact => impact.periodicEffectsAfter != null)?.periodicEffectsAfter;
    const updatedOthers = matching.find(impact => impact.nonVitalityEffectsAfter != null)?.nonVitalityEffectsAfter;
    if (hp === unit.hp && maxHp === unit.maxHp && guard === (unit.guard ?? 0) && !rank && updatedConditions == null && updatedOthers == null) return unit;
    return { ...unit, hp, maxHp, rank: rank ?? unit.rank, guard,
      periodicEffects: updatedConditions == null ? unit.periodicEffects : periodicEffects(updatedConditions),
      otherEffects: updatedOthers ?? unit.otherEffects };
  });
  // This is a playback cursor, never a gameplay actor used to decide legality.
  const cursor = fighters.findIndex(unit => unit.id === event.actorId);
  return { fighters: withReplayedAllyProtection(withReplayedRearProtection(fighters, state), event, state), cursor, round: Math.min(snapshot.round || 1, state.roundNumber) };
}

const butlerDefinitionKey = 'canon.enemy.majordome';
const butlerCallKey = 'skill.hall.butler.call';
const butlerLines = {
  welcoming: 'Bienvenu chez moi !',
  calling: 'Venez m’aider, mes amis !',
} as const;

function isButler(unit: TacticalCombatantRuntimeDto) {
  return unit.combatant.sourceDefinitionKey === butlerDefinitionKey;
}

function isButlerCall(event: TacticalCombatEventDto | undefined, butlerId: string | undefined) {
  return butlerId !== undefined && event?.actorId === butlerId
    && event.kind === 'Skill' && event.skillKey === butlerCallKey;
}

type BattleDialogue = { line: PalaceDialogueLine; previous?: PalaceDialogueLine };

const empty: Battle = { fighters: [], cursor: -1, round: 1, outcome: 'active', last: null };

export const turnPresentationMs = 2000;

export type LiveBattleTransport = Pick<ReturnType<typeof useTacticalCombatStore>,
  'combat' | 'sidePlaybackBatch' | 'isExecuting' | 'error' | 'takeEntrance' | 'endTurn'
  | 'moveToRank' | 'flee' | 'armCounterGuard' | 'useSkill' | 'useItem'> & {
  currentRun: () => RunDto | null;
  supports?: (command: LiveCommand) => boolean;
};

export function useLiveSideBattle(runId: () => string | undefined, motionEnabled: () => boolean, announceTurns = false, animateHud = () => false,
  prepareAnimation?: (event: TacticalCombatEventDto) => Promise<void> | undefined,
  prepareOpening?: () => Promise<void> | undefined, transport?: LiveBattleTransport) {
  const store = transport ?? useTacticalCombatStore();
  const runs = transport ? null : useRunStore();
  const replay = shallowRef<Snapshot | null>(null);
  const entranceStartedAt = shallowRef<number | null>(null);
  const openingPhase = shallowRef<OpeningPhase | null>(null);
  const presenting = computed(() => openingPhase.value !== null);
  let stopEntrance: (() => void) | undefined;
  const skipPresentation = () => stopEntrance?.();
  const turnPresentation = shallowRef<Fighter | null>(null);
  let stopTurn: (() => void) | undefined;
  let shownAllyTurn = '';
  const skipTurnPresentation = () => stopTurn?.();
  function presentTurn(actor: Fighter) {
    if (!announceTurns || !motionEnabled() || actor.hp <= 0) return;
    skipTurnPresentation();
    turnPresentation.value = actor;
    return new Promise<void>(resolve => {
      const finish = () => {
        globalThis.clearTimeout(timer);
        stopTurn = undefined;
        turnPresentation.value = null;
        resolve();
      };
      const timer = globalThis.setTimeout(finish, turnPresentationMs);
      stopTurn = finish;
    });
  }
  onScopeDispose(skipTurnPresentation);
  watch(motionEnabled, enabled => {
    if (enabled) return;
    entranceStartedAt.value = null;
    skipTurnPresentation();
  });
  type Seals = NonNullable<TacticalCombatRuntimeDto['sentinelSeals']>;
  const replayedSeals = shallowRef<Seals | null>(null);
  const replayedSconces = shallowRef<boolean | null>(null);
  const sentinelFracture = shallowRef<{ id: number; ranks: SideCombatRank[] } | null>(null);
  let fractureId = 0;
  const talentStageCues = shallowRef<TalentStageCue[]>([]);
  // Keep the stage roster stable through every ordered impact, including rebounds.
  // HP, journals, targeting and victory still come from the authoritative replay.
  const heldEnemies = shallowRef<readonly Fighter[]>([]);
  const paintedBeat = shallowRef<PaintedBeat | null>(null);
  let paintedId = 0;
  let talentStageId = 0;
  const enemyPreview = shallowRef<Announcement | null>(null);
  const enemyThreats = shallowRef<{ actorId: string; targetIds: string[] } | null>(null);
  const summonCue = shallowRef<string | null>(null);
  const battleDialogue = shallowRef<BattleDialogue | null>(null);
  let previousDialogue: PalaceDialogueLine | undefined;
  let finishDialogue: (() => void) | undefined;
  let greetingSpeakerId: string | undefined;
  const rewriteEffect = shallowRef<{ phase: 'cast' | 'distortion' | 'wave'; actorId: string; step: number } | null>(null);
  const paintedRewrite = shallowRef<{phase:'cast' | 'distortion' | 'dialogue' | 'wave' | 'release'; actorId:string;step:number} | null>(null);
  const rewritePosition = shallowRef<{ actorId: string; pose: HimlitDuelPose } | null>(null);
  let rewriteStep = 0;
  function showButlerDialogue(expression: keyof typeof butlerLines, speakerName: string) {
    return showDialogue({ speakerId: 'majordome', speakerName, text: butlerLines[expression], expression });
  }
  function showDialogue(line: PalaceDialogueLine) {
    return new Promise<void>(resolve => {
      finishDialogue = () => {
        finishDialogue = undefined;
        battleDialogue.value = null;
        resolve();
      };
      battleDialogue.value = { line, ...(previousDialogue && { previous: previousDialogue }) };
      previousDialogue = line;
    });
  }
  function continueDialogue(speech: BattleDialogue) {
    if (speech === battleDialogue.value) finishDialogue?.();
  }
  const poseCue = shallowRef<NonNullable<Battle['last']> | null>(null);
  const impactFeedback = shallowRef<{ id: number; actorId: string; label: string; periodic?: true; targets: ImpactFeedback[] } | null>(null);
  let impactId = 0;
  const last = shallowRef<Battle['last']>(null);
  const journal = shallowRef<JournalEntry[]>([]);
  let journalId = 0;
  let journalEncounter = '';
  function record(entry: Omit<JournalEntry, 'id'>) {
    journal.value = [...journal.value, { ...entry, id: ++journalId }];
  }
  const live = computed(() => runId() ? store.combat : null);
  const resolvingAction = shallowRef(false);
  const processing = computed(() => Boolean(live.value && (store.isExecuting || replay.value || battleDialogue.value)));
  const busy = computed(() => processing.value || turnPresentation.value !== null);
  const terminal = computed<Terminal | null>(() =>
    !busy.value && live.value && live.value.status !== 'Active' ? live.value.status : null);
  const error = computed(() => store.error);
  const commands = computed(() => live.value ? liveCommands(live.value).filter(command => !transport?.supports || transport.supports(command)) : []);
  const battle = computed<Battle>(() => {
    const state = live.value;
    if (!state) return empty;
    const projected = replay.value ?? projectCombat(state);
    return {
      ...projected,
      fighters: projected.fighters.map(fighter => fighter.id === rewritePosition.value?.actorId
        ? { ...fighter, himlitDuelPose: rewritePosition.value.pose }
        : fighter.obscuredDossier && terminal.value === 'ScriptedDefeat'
          ? { ...fighter, himlitDuelPose: { phase: 'cross' } } : fighter),
      outcome: terminal.value === 'Completed' ? 'victory' : terminal.value ? 'defeat' : 'active',
      last: last.value,
    };
  });

  const stageBattle = computed<Battle>(() => {
    const current = battle.value;
    if (!heldEnemies.value.length) return current;
    return { ...current, fighters: current.fighters.map(unit => unit.hp > 0 ? unit
      : heldEnemies.value.find(held => held.id === unit.id) ?? unit) };
  });

  watch([() => store.sidePlaybackBatch, runId, () => live.value?.id], ([batch, activeRun], _previous, onCleanup) => {
    let cancelled = false;
    let cancelWait: (() => void) | undefined;
    const wait = (ms: number) => new Promise<void>(resolve => {
      const timer = globalThis.setTimeout(resolve, ms);
      cancelWait = () => { globalThis.clearTimeout(timer); resolve(); };
    });
    const waitForHud = async (ms: number) => {
      await nextTick();
      if (!cancelled && animateHud()) await wait(ms);
    };
    const beginResolution = () => {
      if (resolvingAction.value) return;
      resolvingAction.value = true;
      if (animateHud()) return waitForHud(combatHudLeadMs);
    };
    onCleanup(() => { cancelled = true; cancelWait?.(); finishDialogue?.(); skipTurnPresentation(); });
    enemyThreats.value = null;
    resolvingAction.value = false;
    replay.value = enemyPreview.value = impactFeedback.value = poseCue.value = summonCue.value = null;
    entranceStartedAt.value = null;
    openingPhase.value = null;
    replayedSeals.value = sentinelFracture.value = battleDialogue.value = replayedSconces.value = null;
    talentStageCues.value = [];
    heldEnemies.value = [];
    paintedBeat.value = null;
    rewriteEffect.value = rewritePosition.value = null;
    paintedRewrite.value = null;
    stopEntrance = undefined;
    const encounter = activeRun && live.value ? `${activeRun}:${live.value.id}` : '';
    if (encounter !== journalEncounter) {
      journalEncounter = encounter;
      previousDialogue = undefined;
      greetingSpeakerId = undefined;
      shownAllyTurn = '';
      journal.value = [];
      last.value = null;
    }
    if (!activeRun || !batch) {
      greetingSpeakerId = undefined;
      last.value = null;
      return;
    }
    const before = openingSnapshot(batch);
    const firstEntry = store.takeEntrance(batch.after.id);
    const butlerId = (batch.before ?? batch.after).enemies.find(isButler)?.combatant.id;
    const butler = before.fighters.find(fighter => fighter.id === butlerId && fighter.hp > 0);
    const enemyIds = new Set(batch.after.enemies.map(({ combatant }) => combatant.id));
    const knownFighterIds = new Set(before.fighters.map(fighter => fighter.id));
    // Mark one cue per cast, only if a new fighter is confirmed. A cast can
    // contain a primary event and several automatic arrival events.
    const butlerInvocations = new Set<number>();
    let invocationIndex: number | undefined;
    for (const [index, event] of batch.events.entries()) {
      if (!isButlerCall(event, butlerId)) invocationIndex = undefined;
      else if (!event.automatic || invocationIndex === undefined) invocationIndex = index;
      if (!event.spawnedId || knownFighterIds.has(event.spawnedId)) continue;
      knownFighterIds.add(event.spawnedId);
      if (invocationIndex !== undefined && enemyIds.has(event.spawnedId)) butlerInvocations.add(invocationIndex);
    }
    if (firstEntry) shownAllyTurn = '';
    // Replay the announced terrain, not the server's already resolved end
    // state, so a Sceau appears on its cast and fractures only on release.
    replayedSeals.value = batch.before?.sentinelSeals ?? [];
    // Opening batches have no prior snapshot. Only a confirmed cue rewinds
    // an already-dark room; resume without playback keeps the saved state.
    replayedSconces.value = batch.before?.hallSconcesExtinguished
      ?? (batch.events.some(event => event.hallSconcesExtinguishedBy) ? false : batch.after.hallSconcesExtinguished ?? null);
    const outgoing = before.fighters.find(unit => unit.id === batch.before?.activeCombatantId);
    if (batch.passed && outgoing) record({
      actor: journalFighterName(before.fighters, outgoing.id) ?? outgoing.name,
      side: outgoing.side, action: 'Passe son tour', results: [],
    });
    void (async () => {
      if (firstEntry && before.fighters.some(fighter => fighter.hp > 0 && fighter.side === 'enemy')) {
        replay.value = before;
        const frame = prepareOpening?.();
        if (frame) {
          await frame;
          if (cancelled) return;
        }
        openingPhase.value = 'faceoff';
        greetingSpeakerId = butler?.id;
        const motion = motionEnabled();
        entranceStartedAt.value = motion ? performance.now() : null;
        let skipped = false;
        const plan = openingPlan(before.fighters, motion);
        const interrupt = () => { skipped = true; cancelWait?.(); };
        stopEntrance = interrupt;
        await wait(faceoffDuration(motion));
        if (cancelled) return;
        entranceStartedAt.value = null;
        if (!skipped && plan.extra) {
          openingPhase.value = 'rarity';
          await wait(plan.extra);
          if (cancelled) return;
        }
        stopEntrance = undefined;
        openingPhase.value = null;
      }
      if (batch.events.length === 0) {
        const note = batch.logEntries?.at(-1)?.message;
        if (outgoing && batch.after.status === 'Escaped') record({
          actor: journalFighterName(before.fighters, outgoing.id) ?? outgoing.name,
          side: outgoing.side, action: 'Le groupe bat en retraite', results: [],
        });
        if (outgoing && note) last.value = { actor: outgoing.id, target: outgoing.id, action: 'pass', message: note };
        replay.value = replayedSeals.value = replayedSconces.value = null;
        return;
      }
      replay.value = before;
      let interposed: NonNullable<Battle['last']>['interpose'];
      // Normalize only the presentation copy. The server log remains untouched.
      const presentation = batch.events.map(animationEvent);
      for (const [index, event] of presentation.entries()) {
        const previous: Snapshot = replay.value ?? before;
        const actor = previous.fighters.find(unit => unit.id === event.actorId);
        if (!actor) continue;
        if (event.kind === 'HimlitAnalysisObscured') {
          await showDialogue({ speakerId: 'himlit', speakerName: actor.name, text: hallHimlitAnalysisLine, expression: 'neutral' });
          if (cancelled) return;
          continue;
        }
        if (event.kind === 'HimlitRewriteStart' || event.kind === 'HimlitRewriteDistortion'
          || event.kind === 'HimlitRewriteDialogue' || event.kind === 'HimlitRewriteWave'
          || event.kind === 'HimlitRewriteComplete') {
          if (!resolvingAction.value) await beginResolution();
          if (event.kind === 'HimlitRewriteStart') {
            const pending = prepareAnimation?.(event);
            if (pending && motionEnabled()) await pending;
          }
          if (cancelled) return;
          const showEffect = (phase: 'cast' | 'distortion' | 'wave') => {
            rewriteEffect.value = { phase, actorId: actor.id, step: ++rewriteStep };
            paintedRewrite.value = rewriteEffect.value;
          };
          const pause = async (ms: number) => {
            await nextTick();
            if (!cancelled && motionEnabled()) await wait(ms);
          };
          const showLosses = () => {
            // Each forced displacement and its loss are one simultaneous scripted beat.
            const impacts = describeImpacts(event);
            replay.value = settleEvent(previous, event, batch.after);
            if (impacts.length) {
              impactFeedback.value = { id: ++impactId, actorId: actor.id, label: hallHimlitRewriteLabel, targets: impacts };
              record(journalEvent(event, previous.fighters, hallHimlitRewriteLabel));
            }
          };
          if (event.kind === 'HimlitRewriteStart') {
            rewritePosition.value = { actorId: actor.id, pose: { phase: 'levitate', startedAt: motionEnabled() ? performance.now() : undefined } };
            impactFeedback.value = poseCue.value = null;
            showEffect('cast');
            await pause(2500);
          } else if (event.kind === 'HimlitRewriteDistortion') {
            showEffect('distortion');
            showLosses();
            await pause(420);
          } else if (event.kind === 'HimlitRewriteDialogue') {
            rewriteEffect.value = impactFeedback.value = null;
            rewritePosition.value = { actorId: actor.id, pose: { phase: 'cross', startedAt: motionEnabled() ? performance.now() : undefined } };
            await pause(rewriteCrossMs);
            if (cancelled) return;
            paintedRewrite.value = { phase:'dialogue', actorId:actor.id, step:rewriteStep*10+1 };
            await showDialogue({ speakerId: 'himlit', speakerName: actor.name, text: hallHimlitClosingLine, expression: 'neutral' });
            paintedRewrite.value = null;
          } else if (event.kind === 'HimlitRewriteWave') {
            showEffect('wave');
            await pause(330);
            if (cancelled) return;
            showLosses();
            await pause(900);
          } else {
            rewriteEffect.value = impactFeedback.value = null;
            paintedRewrite.value = {phase:'release', actorId:actor.id, step:rewriteStep*10+2};
          }
          if (cancelled) return;
          continue;
        }
        if (event.kind === 'Turn') {
          // Explicit engine boundaries are the only enemy introductions:
          // damage over time, ripostes, and automatic boss mechanics are not turns.
          if (actor.side === 'enemy') {
            replay.value = { ...previous, cursor: previous.fighters.indexOf(actor) };
            const banner = presentTurn(actor);
            if (banner) await banner;
            if (cancelled) return;
            // The welcome belongs to his own first engine turn, not to the
            // face-off, the rarity warning or another actor's portrait.
            if (greetingSpeakerId === actor.id && actor.hp > 0) {
              greetingSpeakerId = undefined;
              await showButlerDialogue('welcoming', actor.name);
              if (cancelled) return;
            }
          }
          continue;
        }
        if (event.kind === 'Skill' || event.kind === 'Item' || event.kind === 'Tick' || event.kind === 'Move') {
          const pending = prepareAnimation?.(event);
          // Reduced motion still draws the same art, but never waits on the camera or FX.
          if (pending && motionEnabled()) await pending;
          if (cancelled) return;
        }
        const redirect = event.allyRedirects?.find(item => item.kind === 'CounterGuard');
        const isFirstRiposte = event.skillKey === counterGuardRiposteKey || event.skillKey === delayedRiposteKey || event.skillKey === lastOathRiposteKey;
        const isRiposte = isFirstRiposte || event.skillKey === secondRiposteKey;
        const nextEvent = presentation[index + 1];
        const butlerCall = isButlerCall(event, butlerId);
        const spinning = event.visual === 'spin' || event.visual === 'spin-hit' || event.visual === 'spin-last';
        const spinFollows = spinning && nextEvent?.skillKey === event.skillKey && nextEvent.actorId === actor.id;
        const targetId = eventTarget(event);
        const forcedPull = watcherPull(event);
        const rapid = event.skillKey === rafaleSkillKey;
        const previousEvent = presentation[index - 1];
        const rapidContinues = rapid && previousEvent?.skillKey === event.skillKey && previousEvent.actorId === actor.id
          && eventTarget(previousEvent) === targetId;
        const rapidFollows = rapid && nextEvent?.skillKey === rafaleSkillKey && nextEvent.actorId === actor.id
          && eventTarget(nextEvent) === targetId;
        const chained = isFirstRiposte && nextEvent?.skillKey === secondRiposteKey
          && nextEvent.actorId === actor.id && eventTarget(nextEvent) === targetId;
        const closing = event.skillKey === secondRiposteKey && poseCue.value?.riposteChain === 'opening'
          && poseCue.value.actor === actor.id && poseCue.value.target === targetId;
        const interpose = redirect ? { protectorId: redirect.protectorId, protectedId: redirect.protectedId,
          protectedRank: previous.fighters.find(fighter => fighter.id === redirect.protectedId)?.rank }
          : isRiposte && interposed?.protectorId === actor.id ? interposed : undefined;
        interposed = undefined;
        const impacts = describeImpacts(event);
        const talentCast = castTalentEffect(event);
        const talentImpacts = impactTalentEffects(event);
        if (event.counterGuardExpired)
          record(journalEvent({ ...event, impacts: [] }, previous.fighters, ''));
        // Full-health regeneration and expiry still update the badge, but are
        // not an attack beat or a separate zero-impact line in the journal.
        if (event.kind === 'Tick' && !impacts.length && !talentImpacts.length && !event.hallSconcesExtinguishedBy) {
          replay.value = settleEvent(previous, event, batch.after);
          continue;
        }
        const rank = event.rank;
        const label = forcedPull ? 'Attiré à l’avant' : event.skillKey === delayedRiposteKey ? 'Seconde ouverture'
          : event.kind === 'Move' ? rank ? `Se déplace : ${rankLabels[rank]}` : 'Se déplace'
          : event.skillName || (event.kind === 'Tick' ? 'Effet en cours' : event.kind === 'Item' ? 'Utilise un objet' : 'Attaque');
        const selectedTarget = targetId ?? actor.id;
        const standProud = standProudVariant(event, previous.fighters.find(unit => unit.id === selectedTarget), actor);
        const target = standProud === 'gold-guard' ? actor.id : selectedTarget;
        const action: BattleAction = event.kind === 'Move' ? 'move' : event.kind === 'Tick' ? 'interrupt'
          : standProud === 'gold-strike' ? 'interrupt'
          : standProud === 'heal' || standProud === 'gold-heal' || standProud === 'gold-guard' ? 'cover'
          : standProud === 'strike' || standProud === 'restoration' || event.skillKey === basicAttackKey || spinning || rapid || isRiposte || redirect?.isDamageCancelled || event.visual === 'leap' || event.impacts.some(impact => impact.vitalityDelta > 0 || impact.missed || impact.dodged
            || (impact.guardAbsorbed ?? 0) > 0 || impact.effectiveness === 'Immune')
          ? actor.side === 'enemy' ? 'enemy' : 'strike' : 'cover';
        const targetName = previous.fighters.find(unit => unit.id === target)?.name;
        const actionText = target !== actor.id && targetName ? `${actor.name} · ${label} → ${targetName}` : `${actor.name} · ${label}`;
        // Publish this identity once to start the pose, then keep it through impact.
        // A new identity would look like a second swing to the renderer.
        const reading = event.kind === 'Skill' && isReadingTechnique(event.skillKey);
        const motion = reading ? 'grimoire' : standProud === 'strike' || standProud === 'restoration' ? 'fist' : standProud === 'gold-guard' ? 'guard'
          : standProud === 'heal' || standProud === 'gold-heal' ? 'staff' : standProud === 'gold-strike' ? 'magic'
          : rapid ? 'flurry' : isRiposte ? 'riposte' : event.visual ?? undefined;
        const animatedMotion = motionEnabled();
        const isSpell = event.kind === 'Skill' && !!event.skillKey && !basicMotionSkills.has(event.skillKey);
        const spellNature = isSpell ? allUnits(batch.before ?? batch.after)
          .find(unit => unit.combatant.id === actor.id)?.combatant.skills.find(skill => skill.key === event.skillKey) : undefined;
        const spellFootprint = isSpell && !reading && talentCast?.kind !== 'sentinel-windup' ? spellCastFootprint(event, spellNature,
          previous.fighters.find(fighter => fighter.id === selectedTarget)?.side === actor.side) : undefined;
        const timing = talentCast
          ? { durationMs: talentStageDuration(talentCast), contactMs: talentStageLead(talentCast) }
          : motionTiming(motion, isSpell, animatedMotion && event.kind === 'Skill');
        const leadMs = animatedMotion ? timing.contactMs : rapid ? motionContactMs(motion) : castLeadMs;
        const flurryChain = rapidFollows ? rapidContinues ? 'middle' : 'opening' : rapidContinues ? 'closing' : undefined;
        const firstRapid = presentation[index - 2];
        const porteurArt = porteurMotionArt(event, !rapidContinues ? 0
          : firstRapid?.skillKey === rafaleSkillKey && firstRapid.actorId === actor.id
            && eventTarget(firstRapid) === targetId ? 2 : 1);
        const plateauArt = plateauArtFor(event, targetId);
        const mannequinArt = mannequinSpellArt(event);
        const turnsTomeLeaf = actor.figure === TOME_FIGURE && event.kind === 'Skill' && event.skillKey === basicAttackKey;
        const nativeArt = turnsTomeLeaf ? undefined : nativeStrikeArt(event);
        const played: NonNullable<Battle['last']> = {
          actor: actor.id, target, action, message: actionText, timing,
          ...(actor.side === 'ally' && actor.figure === 'porteur' && event.kind === 'Skill'
            && (event.skillKey === basicAttackKey || event.skillKey === 'skill.basic.strike')
            && motion !== 'leap' && motion !== 'bow' && motion !== 'crossbow' && { lanternStrike: true as const }),
          ...(spellFootprint && { spellFootprint }),
          ...(porteurArt && { porteurArt }),
          ...(plateauArt && { plateauArt }),
          ...(mannequinArt && { mannequinArt }),
          basicSignature: basicSignature(event, actor),
          ...(nativeArt && { nativeStrikeArt: nativeArt }),
          // The existing ordinary attack can turn a leaf; no Tome-specific rule
          // is inferred from a skill name, raw damage, or combat-room identity.
          ...(turnsTomeLeaf && { tomeAction: 'tourner' as const }),
          ...(reading && { reading: true }),
          ...(forcedPull && { watcherPull: true }),
          ...(isWatcherLanternCast(event, targetId) && { watcherLantern: true }),
          ...(flurryChain && { flurryChain }),
          ...(motion && { motion }), ...(interpose && { interpose }), ...(standProud && { standProud }),
          ...(event.previousRank && { previousRank: event.previousRank }),
          ...(chained ? { riposteChain: 'opening' } : closing ? { riposteChain: 'closing' } : {}),
        };
        let painting: PaintedBeat | undefined;
        function paintUpdate(patch?: Partial<PaintedBeat>) {
          painting = { ...(painting ?? { id: ++paintedId, event, pose: played, start: performance.now() }), ...patch };
          paintedBeat.value = painting;
        }
        const beginPose = () => {
          paintUpdate();
          last.value = poseCue.value = played;
          if (talentCast) talentStageCues.value = [{ ...talentCast, id: ++talentStageId }];
        };
        const showSummon = () => {
          if (butlerCall) return;
          if (!event.spawnedId) return;
          const summoner = actor.figure === 'grand-mannequin' ? 'Le mannequin' : actor.name;
          summonCue.value = `${summoner} invoque un allié`;
        };
        const enemyActing = actor.side === 'enemy' && event.kind !== 'Tick' && !event.automatic;
        const showThreats = () => {
          if (actor.side !== 'enemy' || event.kind !== 'Skill') return;
          const targetIds = [...new Set(event.threatenedTargetIds)].filter(id =>
            previous.fighters.some(fighter => fighter.id === id && fighter.hp > 0));
          if (targetIds.length) enemyThreats.value = { actorId: actor.id, targetIds };
        };
        const alternatives = event.kind === 'Skill'
          ? [...new Set((event.options ?? []).filter(option => option && option !== label))]
          : [];
        const options = event.kind === 'Skill' ? [...alternatives.slice(0, 2), label] : [];
        const availableOptions = event.kind === 'Skill' ? [...alternatives, label] : undefined;
        const selectedIndex = options.length ? options.length - 1 : undefined;
        if (enemyActing) {
          replay.value = { ...previous, cursor: previous.fighters.indexOf(actor) };
          const category = event.skillKey === basicAttackKey ? 'Attaque' : event.skillKey === basicGuardKey ? 'Garde'
            : event.kind === 'Skill' ? 'Compétences' : event.kind === 'Item' ? 'Objets' : 'Déplacement';
          const cue = (phase: EnemyPhase, cursor?: number, announcedTarget?: string) => {
            enemyPreview.value = { actorId: actor.id, label, phase, category, options, availableOptions, cursor,
              targetId: announcedTarget, skillKey: event.skillKey, optionCooldowns: event.optionCooldowns };
          };

          if (options.length) {
            cue('menu');
            await wait(enemyMenuMs);
            if (cancelled) return;

            // Even a single legal spell has a browse and a confirm beat. Reduced motion
            // keeps both reading steps, without moving the highlight over other options.
            if (motionEnabled()) {
              for (let cursor = 0; cursor < options.length - 1; cursor++) {
                if (!motionEnabled()) break;
                cue('browse', cursor);
                await wait(enemyBrowseMs);
                if (cancelled) return;
              }
            }
            cue('browse', selectedIndex);
            await wait(enemyBrowseMs);
            if (cancelled) return;
          }
          const intendedTargetId = event.targetId ?? targetId;
          cue('locked', selectedIndex, intendedTargetId);
          showThreats();
          await wait(enemyLockedMs);
          if (cancelled) return;
          const fade = beginResolution();
          if (fade) await fade;
          if (cancelled) return;
          if (butlerInvocations.has(index)) await showButlerDialogue('calling', actor.name);
          if (cancelled) return;
          showSummon();
          cue('cast', selectedIndex, intendedTargetId);
          if (event.kind !== 'Move') beginPose();
          await wait(leadMs);
          if (cancelled) return;
        } else {
          // Even without motion, keep the focus on the successive result labels.
          const fade = beginResolution();
          if (fade) await fade;
          if (cancelled) return;
          if (butlerInvocations.has(index)) await showButlerDialogue('calling', actor.name);
          if (cancelled) return;
          showSummon();
          if (event.kind === 'Skill' || event.kind === 'Item') {
            showThreats();
            beginPose();
            await wait(leadMs);
            if (cancelled) return;
          }
        }
        enemyThreats.value = null;
        const journalTarget = standProud === 'gold-guard' ? target : event.targetId ?? targetId;
        const publishJournal = () => {
          record(journalEvent(event, previous.fighters, label, journalTarget, eventSkillDescription(event, batch)));
          const summary = impacts.map(({ targetId, labels }) => {
            const name = previous.fighters.find(unit => unit.id === targetId)?.name;
            return [name, labels.map(effect => effect.text).join(', ')].filter(Boolean).join(' : ');
          }).join(' · ');
          if (summary) played.message = `${actionText} · ${summary}`;
          last.value = played;
        };
        // Apply the server event exactly once. Intermediate frames only reveal each target's
        // final state; they never recompute damage, status rules or a follow-up action.
        const impactStart: Snapshot = replay.value ?? previous;
        const settled = settleEvent(impactStart, event, batch.after,
          event.spawnedId ? batch.events.slice(index + 1) : []);
        const defeated = animatedMotion ? impactStart.fighters.filter(unit => unit.side === 'enemy' && unit.hp > 0
          && settled.fighters.some(after => after.id === unit.id && after.hp <= 0)) : [];
        if (defeated.length) heldEnemies.value = defeated;
        const sequential = impacts.length > 1;
        if (!sequential) {
          publishJournal();
          replay.value = settled;
        }
        if (event.kind === 'Move' && (event.visual === 'back-jump' || forcedPull)) poseCue.value = played;
        const groundRelease = event.skillKey === 'skill.hall.sentinel.seal.release'
          || event.skillKey === 'skill.hall.sentinel.gate.release';
        if (groundRelease && event.groundRanks?.length)
          sentinelFracture.value = { id: ++fractureId, ranks: [...event.groundRanks] };
        const syncSeals = (atContact: boolean) => {
          const marked = replayedSeals.value ?? [];
          const seals = marked.filter(seal =>
            (!atContact || !groundRelease || seal.casterId !== event.actorId)
            && (!atContact || !event.sentinelSeal || seal.casterId !== event.sentinelSeal.casterId)
            && replay.value?.fighters.some(unit => unit.id === seal.casterId && unit.hp > 0));
          if (atContact && event.sentinelSeal) seals.push(event.sentinelSeal);
          if ((atContact && event.sentinelSeal) || seals.length !== marked.length) replayedSeals.value = seals;
        };
        syncSeals(true);
        paintUpdate({ settled: performance.now() });

        const guardAccents = guardSignatureEffects(event);
        const castCues = talentStageCues.value;
        const publishCues = (effects: typeof talentImpacts, guard: GuardSignatureCue[]) => {
          if (talentImpacts.length || guardAccents.length)
            talentStageCues.value = [...castCues, ...[...effects, ...guard].map(effect => ({ ...effect, id: ++talentStageId }))];
        };
        const sconcesCue = event.hallSconcesExtinguishedBy;
        if (sconcesCue && !impacts.some(impact => impact.targetId === sconcesCue))
          replayedSconces.value = true; // authoritative transition, even without separately displayed damage
        const revealImpact = (impact: ImpactFeedback, step: number, rebound?: (at: number) => TrayRebound | undefined) => {
          const at = performance.now();
          const trayRebound = rebound?.(at);
          paintUpdate({ impact: { targetId: impact.targetId, step, at }, ...(trayRebound && { trayRebound }) });
          if (sconcesCue === impact.targetId) replayedSconces.value = true;
          impactFeedback.value = {
            id: ++impactId, actorId: actor.id, label, targets: [impact],
            ...(event.kind === 'Tick' && { periodic: true }),
          };
          if (enemyPreview.value)
            enemyPreview.value = { ...enemyPreview.value, phase: 'impact', targetId: impact.targetId };
        };
        let lastEffects = talentImpacts;
        if (sequential) {
          const revealed = new Set<string>();
          const sequence = impacts.map(impact => impact.targetId);
          const allTargets = new Set(sequence);
          const effectsAt = (step: number) => talentImpacts.filter(effect => effect.anchorId === sequence[step]
            || (step === 0 && !allTargets.has(effect.anchorId)));
          const readHold = (effects: typeof talentImpacts, animateTarget: boolean) => Math.max(multiTargetReadMs(animateTarget),
            ...effects.map(effect => Math.min(1150, talentStageImpactHold(effect, animateTarget))));
          const finalById = new Map(settled.fighters.map(unit => [unit.id, unit]));
          for (const [step, impact] of impacts.entries()) {
            const lastTarget = step === impacts.length - 1;
            revealed.add(impact.targetId);
            replay.value = lastTarget ? settled : {
              ...impactStart,
              cursor: settled.cursor,
              fighters: impactStart.fighters.map(unit => revealed.has(unit.id) ? finalById.get(unit.id) ?? unit : unit),
            };
            syncSeals(false);
            lastEffects = effectsAt(step);
            // Decorative guard marks follow this exact recipient without adding a hold.
            publishCues(lastEffects, guardAccents.filter(effect => effect.anchorId === impact.targetId
              || (step === 0 && !allTargets.has(effect.anchorId))));
            revealImpact(impact, step, plateauArt?.variant === 'grand' && motionEnabled()
              ? at => planTrayRebound(event, sequence, step, at, i => readHold(effectsAt(i), true)) : undefined);
            if (lastTarget) {
              publishJournal();
            } else {
              const animateTarget = motionEnabled();
              const hold = readHold(lastEffects, animateTarget);
              await nextTick();
              if (cancelled) return;
              await wait(hold);
              if (cancelled) return;
            }
          }
        } else {
          publishCues(talentImpacts, guardAccents);
          if (impacts[0]) revealImpact(impacts[0], 0);
        }
        // Never fast-forward past an enemy event or a resource change when animations
        // are disabled. The next actor cannot open its menu before this hit has read.
        const incomingCounter = (nextEvent?.skillKey === counterGuardRiposteKey || nextEvent?.skillKey === lastOathRiposteKey)
          && nextEvent.actorId === interpose?.protectorId;
        const keepAttackPose = Boolean(incomingCounter || chained || spinFollows || rapidFollows);
        const reactionFollows = keepAttackPose || nextEvent?.skillKey === delayedRiposteKey;
        const dwellMs = rapidFollows || spinFollows ? animatedMotion ? timing.durationMs - leadMs : rapidFeedbackMs
          : chained && animatedMotion ? timing.durationMs - leadMs
          : (event.visual === 'back-jump' || forcedPull) && animatedMotion ? timing.durationMs
          : event.kind === 'Ally' || event.spawnedId ? 1000 : impacts.length ? (reactionFollows ? 700 : impactReadMs)
          : enemyActing || animatedMotion ? actionDuration : 0;
        const visualDwellMs = Math.max(dwellMs, defeated.length ? 900 : 0,
          animatedMotion && !reactionFollows ? timing.durationMs - leadMs : 0, sentinelFracture.value ? animatedMotion ? sentinelFractureMs : 640 : 0,
          talentCast ? animatedMotion ? talentStageDuration(talentCast) - leadMs : 420 : 0,
          ...lastEffects.map(effect => talentStageImpactHold(effect, animatedMotion)));
        if (visualDwellMs) {
          // Wait from the DOM update, not merely from receipt of the API response.
          await nextTick();
          if (cancelled) return;
          await wait(visualDwellMs);
          if (cancelled) return;
        }
        enemyPreview.value = impactFeedback.value = summonCue.value = sentinelFracture.value = null;
        talentStageCues.value = [];
        paintedBeat.value = null;
        if (defeated.length) {
          // No live pose without its atlas, even for one frame during the fade.
          // Otherwise the SVG fallback replays a second cast over a defeated unit.
          poseCue.value = null;
          if (motionEnabled()) {
            const defeatAt = performance.now();
            heldEnemies.value = defeated.map(unit => ({ ...unit, defeatAt }));
            await nextTick();
            if (cancelled) return;
            await wait(defeatDuration);
            if (cancelled) return;
          }
          heldEnemies.value = [];
        }
        if (keepAttackPose) interposed = interpose;
        else poseCue.value = null;
        if (!reactionFollows) {
          if (animateHud()) {
            await waitForHud(combatHudTailMs);
            if (cancelled) return;
          }
          resolvingAction.value = false;
        }
        if (impacts.length && !reactionFollows && index + 1 < batch.events.length) {
          // One empty beat before opening the next cast, even on the same target.
          await nextTick();
          if (cancelled) return;
          await wait(impactGapMs);
          if (cancelled) return;
        }
      }
      resolvingAction.value = false;
      replay.value = replayedSeals.value = replayedSconces.value = null;
    })();
  }, { immediate: true });

  if (announceTurns) watch([live, processing], ([combat, playing]) => {
    if (!combat || playing || combat.status !== 'Active') return;
    const slot = activeUnit(combat);
    if (slot?.combatant.side !== 'Player' || slot.combatant.status === 'Defeated' || slot.combatant.currentVitality <= 0) return;
    const key = `${runId()}:${combat.id}:${combat.roundNumber}:${slot.combatant.id}`;
    if (shownAllyTurn === key) return;
    shownAllyTurn = key;
    const actor = battle.value.fighters.find(unit => unit.id === slot.combatant.id);
    if (actor) void presentTurn(actor);
  }, { immediate: true });

  async function apply(key: string, targetIdOrRank?: string, confirmVitalitySacrifice = false, chosenRegister?: string) {
    const id = runId();
    const combat = live.value;
    if (!id || !combat || busy.value || terminal.value) return;
    const actor = activeUnit(combat);
    const command = commands.value.find(entry => entry.key === key);
    if (!actor || !command || command.disabled || (commandVitalityCost(command, targetIdOrRank) > 0 && !confirmVitalitySacrifice)) return;
    if (command.registerChoices?.length && (!chosenRegister || !command.registerChoices.includes(chosenRegister))) return;
    if (key === 'pass') return store.endTurn(id, actor.combatant.id);
    if (key === 'move') {
      const rank = asCombatRank(targetIdOrRank);
      if (rank && command.moveRanks?.includes(rank)) await store.moveToRank(id, rank, actor.combatant.id);
      return;
    }
    if (key === 'flee') return store.flee(id, actor.combatant.id);
    if (key === 'counter-guard') {
      const proposed = asCombatRank(targetIdOrRank);
      if (proposed && command.formationChoices?.includes(proposed) && proposed !== actor.rank)
        return store.armCounterGuard(id, actor.combatant.id, proposed);
      return store.armCounterGuard(id, actor.combatant.id);
    }
    const targetId = command.needsTarget ? targetIdOrRank : command.targetIds[0];
    const target = allUnits(combat).find(unit => unit.combatant.id === targetId && command.targetIds.includes(unit.combatant.id));
    if (!target) return;
    if (key === basicAttackKey) await store.useSkill(id, basicAttackKey, target.combatant.id, false, actor.combatant.id);
    else if (key.startsWith('skill:')) await store.useSkill(id, key.slice('skill:'.length), target.combatant.id, confirmVitalitySacrifice, actor.combatant.id,
      ...(chosenRegister ? [chosenRegister] as const : []));
    else if (key.startsWith('item:')) await store.useItem(id, key.slice('item:'.length), target.combatant.id, actor.combatant.id);
  }

  // Legacy saves may point at a KO ally. Do not treat it as an actor; offer
  // only the server's handoff, which can resolve the invalid initiative slot.
  const koHandoff = computed(() => {
    const combat = live.value;
    const slot = combat?.status === 'Active' ? activeUnit(combat) : undefined;
    return slot?.combatant.side === 'Player'
      && (slot.combatant.status === 'Defeated' || slot.combatant.currentVitality <= 0)
      ? slot.combatant : null;
  });
  async function skipKnockedOut() {
    const id = runId();
    const slot = koHandoff.value;
    if (id && slot && !busy.value) await store.endTurn(id, slot.id);
  }

  const activeCounterGuard = computed(() => battle.value.fighters.find(fighter => fighter.hp > 0 && fighter.counterGuardPrimed)?.id ?? null);
  const enemyRoster = computed(() => live.value?.enemies ?? []);
  const damageMeter = computed(() => live.value?.damageMeter ?? null);
  const damageMeterContext = computed(() => {
    const combat = live.value;
    if (!combat) return null;
    const sourceRun = transport?.currentRun() ?? runs?.currentRun;
    const run = sourceRun?.id === runId() ? sourceRun : null;
    const climate = run?.currentRoom.activeClimate ?? run?.currentRoom.climate;
    return {
      combatId: combat.id,
      status: combat.status,
      mode: run?.mode,
      roomKey: run?.currentRoom.catalogRoomKey,
      roomNumber: run?.currentRoomNumber,
      enemyRoomStatBonusPercent: run?.enemyRoomStatBonusPercent,
      climate: typeof climate === 'string' ? climate : climate?.key ?? climate?.type,
      laws: run?.activePalaceLaws.map(law => law.key),
      party: run?.party?.members.map(member => ({
        displayName: member.displayName,
        definitionKey: member.definitionKey,
        level: member.combatLevel,
        talentKeys: member.talentKeys,
        equippedItemKeys: member.equippedItemKeys,
        combatStats: member.combatStats,
      })),
      enemies: combat.enemies.map(enemy => ({
        sourceId: enemy.combatant.id,
        displayName: enemy.combatant.displayName,
        definitionKey: enemy.combatant.sourceDefinitionKey ?? enemy.combatant.sourceKey,
        level: enemy.level,
        rarity: enemy.combatant.rarity,
        branch: (enemy.canInspect || run?.mode === 'DeveloperCombatTraining')
          ? enemy.combatant.enemyTalents?.branchName : undefined,
      })),
    };
  });
  const hallSconcesExtinguished = computed(() => replayedSconces.value ?? live.value?.hallSconcesExtinguished);
  const sentinelSeals = computed(() => replayedSeals.value ?? live.value?.sentinelSeals ?? []);
  const spellDescriptions = computed(() => live.value?.skillDescriptions ?? null);
  return { battle, stageBattle, commands, busy, resolvingAction, talentStageCues, paintedBeat, entranceStartedAt, openingPhase, presenting, skipPresentation, turnPresentation, skipTurnPresentation, error, journal, enemyPreview, enemyThreats, impactFeedback, poseCue, terminal,
    enemyRoster, spellDescriptions, damageMeter, damageMeterContext, hallSconcesExtinguished, sentinelSeals, sentinelFracture, summonCue, battleDialogue, continueDialogue, rewriteEffect, paintedRewrite, activeCounterGuard, koHandoff, skipKnockedOut, apply };
}
