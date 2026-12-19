import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';

export type PaintedEnemySignal = Readonly<{
  kind: 'cast' | 'impact' | 'status' | 'spawn' | 'ground' | 'release';
  /** Keys applied/refreshed on this result, or the originating effect key of a real Tick. */
  effectKeys?: readonly string[];
  /** A controller-confirmed subphase or result. Never derive from animation frames. */
  cue?: string;
  targetIndex?: number;
  targetCount?: number;
  /** Includes dodge and immunity. Casts may still travel; false hits never produce contacts. */
  missed?: boolean;
  absorbed?: number;
  lethal?: boolean;
  visual?: string;
}>;

const watcher = 'skill.hall.watcher.';
const plateau = 'skill.hall.plateau.';
const sentinel = 'skill.hall.sentinel.';
const butler = 'skill.hall.butler.';
const dummy = 'skill.training.dummy.';
const boss = 'skill.training.boss.';

type PhaseTable = Readonly<Partial<Record<PaintedEnemySignal['kind'], string>>>;

/** Defaults for techniques with an unambiguous variant per presentation phase.
 * An impact signal is sent by the impact publisher, not the action launch. */
const phaseDefaults: ReadonlyMap<string, PhaseTable> = new Map([
  [watcher + 'attack', { impact: 'strike' }],
  [plateau + 'service', { cast: 'throw', impact: 'throw' }],
  [plateau + 'step', { ground: 'step' }],
  [sentinel + 'lintel', { cast: 'windup', impact: 'drop' }],
  [butler + 'call', { cast: 'call', spawn: 'spawn' }],
  ['canon.skill.lecture-des-silences', { cast: 'silence', impact: 'silence' }],
  ['canon.skill.plume-seche', { impact: 'cut' }],
  ['canon.skill.phrase-inachevee', { impact: 'strike' }],
  ['canon.skill.formule-creuse', { cast: 'strike', impact: 'strike' }],
  [dummy + 'strike', { impact: 'strike' }],
  [dummy + 'creak', { cast: 'creak', impact: 'creak' }],
  [boss + 'entrance', { ground: 'enter' }],
  [boss + 'strike', { impact: 'smash' }],
  [boss + 'tremor', { ground: 'wave', impact: 'contact' }],
  [boss + 'reinforcement', { spawn: 'arrival' }],
  ['skill.training.instructor', { impact: 'sword' }],
  ['skill.training.bow', { cast: 'shot', impact: 'shot' }],
  ['skill.training.staff', { impact: 'staff' }],
  ['skill.training.rank-1', { impact: 'strike' }],
  ['skill.training.rank-2', { impact: 'strike' }],
  ['skill.training.rank-3', { impact: 'strike' }],
  ['skill.training.sweep', { ground: 'row', impact: 'contact' }],
  ['skill.training.sword', { impact: 'strike' }],
  ['skill.training.claw', { impact: 'strike' }],
  ['skill.training.fist', { impact: 'strike' }],
]);

/** Selects a variant present in the supplied atlas manifest, never a game action.
 * A caller may publish more than one phase on the same recorded recipient (e.g. heal + buff).
 * Ground preparation/release is published per confirmed rank, and spawn per real SpawnedId. */
export function paintedEnemyVariant(skillKey: string, signal: PaintedEnemySignal): string | undefined {
  const { kind, cue, visual, missed } = signal;
  if (missed && (kind === 'impact' || kind === 'status')) return;
  const has = (key: string) => signal.effectKeys?.includes(key) === true;
  switch (skillKey) {
    // Hall: marks and reactions are separate from physical contacts.
    case watcher + 'ward':
      if (kind === 'impact' && cue === 'reflect-return') return 'reflect';
      if (kind === 'cast' || kind === 'status' && (has('hall.watcher.ward') || has('hall.watcher.mirror'))) return 'share';
      return;
    case watcher + 'inquisition':
      if (kind === 'impact') return 'strike';
      return kind === 'status' && has('hall.watcher.sentence') ? 'sentence' : undefined;
    case watcher + 'vigil':
      return kind === 'status' ? has('hall.watcher.grace') ? 'grace'
        : has('hall.watcher.vigil') ? 'expose' : undefined : undefined;
    case watcher + 'sight':
      if ((kind === 'release' || kind === 'cast') && cue === 'watcher-pull') return 'pull';
      return kind === 'status' && has('hall.watcher.sight') ? 'mark' : undefined;
    case watcher + 'lantern':
      if (kind === 'impact' && cue === 'tick') return has('hall.watcher.blue-fire') ? 'tick' : undefined;
      return kind === 'cast' || kind === 'impact' ? 'cast' : undefined;
    case plateau + 'revers':
      if ((kind === 'impact' || kind === 'status') && cue === 'guard-break') return 'break';
      return kind === 'impact' ? 'melee' : undefined;
    case plateau + 'renverse':
      if (kind === 'ground' || kind === 'cast') return 'row';
      if (kind === 'impact') return 'contact';
      return kind === 'status' && has('hall.plateau.delay') ? 'delay' : undefined;
    case plateau + 'grand-service':
      if (kind !== 'cast' && kind !== 'impact') return;
      if (cue === 'rebounce') return 'bounce';
      // Another recorded result can be a protector, reflection etc., not an actual bounce.
      return kind === 'cast' || cue === 'primary' || (signal.targetIndex ?? 0) === 0 ? 'primary' : undefined;
    case sentinel + 'seal':
    case sentinel + 'gate':
      return kind === 'ground' && (cue === 'mark' || cue === 'wait') ? cue : undefined;
    case sentinel + 'seal.release':
    case sentinel + 'gate.release':
      if ((kind === 'ground' || kind === 'release') && cue === 'release')
        return skillKey === sentinel + 'seal.release' ? 'break' : 'release';
      return kind === 'impact' ? 'contact' : undefined;
    case sentinel + 'assise':
      return (kind === 'status' || kind === 'impact') && cue === 'guard-granted' ? 'brace' : undefined;
    case sentinel + 'wave':
      if (kind === 'cast') return 'send';
      return kind === 'status' && has('hall.sentinel.slow') ? 'slow' : undefined;
    case butler + 'bow':
    case butler + 'bow-fear':
      if (kind === 'cast') return skillKey === butler + 'bow-fear' && cue === 'wave' ? 'wave' : 'bow';
      if (kind === 'status' && has('hall.butler.inspired')) return 'buff';
      if (kind === 'impact' && cue === 'healed') return 'heal';
      return kind === 'impact' && cue === 'hurt' && skillKey === butler + 'bow-fear' ? 'fear' : undefined;
    case butler + 'tea':
      if (kind === 'cast') return 'pour';
      if (kind === 'impact') return cue === 'healed' ? 'heal' : cue === 'hurt' ? 'burn' : undefined;
      return kind === 'status' && has('hall.butler.tea-exposure') ? 'expose' : undefined;
    case 'hall.butler.loss':
      if (kind !== 'status' || !has('hall.butler.loss')) return;
      return has('hall.butler.loss-physical') || has('hall.butler.loss-magic') ? 'strong' : 'loss';
    case 'skill.hall.himlit.rewrite':
      if (kind === 'cast' && (cue === 'rise' || cue === 'summon')) return cue;
      if (kind === 'impact' && cue === 'distort') return 'distort';
      if (kind === 'status' && cue === 'dialogue') return 'dialogue';
      if (kind === 'release' && cue === 'final') return 'final';
      return kind === 'release' && cue === 'complete' ? 'release' : undefined;

    // Palier: use the observed ordinary Catalog status keys, not localized labels.
    case 'canon.skill.dictee':
      return kind === 'cast' || kind === 'status' && has(skillKey + ':StatModifier') ? 'dictate' : undefined;
    case 'canon.skill.sursaut-memoriel':
      if (kind === 'impact' && cue === 'tick') return has(skillKey + ':DamageOverTime') ? 'tick' : undefined;
      return kind === 'cast' || kind === 'impact' ? 'strike' : undefined;
    case 'canon.skill.silence':
      return kind === 'status' && has(skillKey + ':Silence') ? 'silence' : undefined;
    case 'canon.skill.marge-blanche':
      return kind === 'status' && has(skillKey + ':StatModifier') ? 'weaken' : undefined;
    case 'canon.skill.repli-de-papier':
      if (kind === 'impact' && (signal.absorbed ?? 0) > 0) return 'catch';
      return (kind === 'status' || kind === 'impact') && cue === 'guard-granted' ? 'guard' : undefined;
    case 'canon.skill.brume':
      if (kind === 'cast') return 'mist';
      return kind === 'status' && has(skillKey + ':StatModifier') ? 'contact' : undefined;
    case 'canon.skill.courbette-inversee':
      return kind === 'status' && signal.effectKeys?.some(key => key.startsWith(skillKey + ':')) ? 'guard' : undefined;
    case 'canon.skill.se-taire':
      if (kind === 'cast') return 'wave';
      return kind === 'status' && has(skillKey + ':Silence') ? 'silence' : undefined;

    // Developer rooms: one beat per confirmed Engine action, not one chain per name.
    case dummy + 'sweep':
      if (kind === 'cast' || kind === 'ground') return 'sweep';
      if (kind === 'impact') return 'contact';
      return kind === 'status' && has(dummy + 'crack') ? 'break' : undefined;
    case dummy + 'brace':
      return (kind === 'status' || kind === 'impact') && cue === 'guard-granted' ? 'brace' : undefined;
    case dummy + 'spring':
      if ((kind === 'status' || kind === 'impact') && cue === 'guard-granted') return 'denial';
      if (kind === 'status' && has(dummy + 'hesitation')) return 'slow';
      if (kind !== 'impact') return;
      return cue === 'effroi' || visual === 'staff' ? 'effroi' : cue === 'rupture' || visual === 'fist' ? 'rupture' : undefined;
    case boss + 'sweep':
      if (kind === 'release' && cue === 'retreat') return 'retreat';
      if (kind === 'cast' || kind === 'ground') return 'sweep';
      return kind === 'impact' ? 'contact' : undefined;
    case boss + 'rotation':
      if (kind === 'impact') return 'contact';
      if (kind !== 'cast') return;
      return visual === 'spin' ? 'start' : visual === 'spin-hit' ? 'continue' : visual === 'spin-last' ? 'end' : undefined;
    case boss + 'rotation.slow':
      return kind === 'status' && has('training.boss.rotation.slow') ? 'slow' : undefined;
  }
  return phaseDefaults.get(skillKey)?.[kind];
}

type StatusChange = Readonly<{ key: string; magnitude: number; stacks?: number }>;
type EffectEvidence = {
  appliedEffects?: ReadonlyArray<{ key: string }> | null;
  nonVitalityEffectsBefore?: readonly StatusChange[] | null;
  nonVitalityEffectsAfter?: readonly StatusChange[] | null;
  periodicEffectsBefore?: readonly StatusChange[] | null;
  periodicEffectsAfter?: readonly StatusChange[] | null;
};

/** Snapshots supplement explicit applications only if their previous state is also recorded. */
export function paintedEnemyEffectKeys(impact: EffectEvidence): string[] {
  const keys = new Set(impact.appliedEffects?.map(effect => effect.key));
  const compare = (before: EffectEvidence['nonVitalityEffectsBefore'], after: EffectEvidence['nonVitalityEffectsAfter']) => {
    if (!before || !after) return;
    for (const effect of after) {
      const previous = before.find(value => value.key === effect.key);
      if (!previous || previous.magnitude !== effect.magnitude || previous.stacks !== effect.stacks) keys.add(effect.key);
    }
  };
  compare(impact.nonVitalityEffectsBefore, impact.nonVitalityEffectsAfter);
  compare(impact.periodicEffectsBefore, impact.periodicEffectsAfter);
  return [...keys];
}

/** No rebound without results for both intended targets. The engine resolves the
 * secondary independently, so a recorded miss still supplies the first waypoint,
 * while never letting a missed recipient display a successful contact. */
export function paintedEnemyGrandServiceSecondary(
  event: Pick<TacticalCombatEventDto, 'skillKey' | 'actorId' | 'targetId' | 'threatenedTargetIds' | 'impacts'>,
): string | undefined {
  if (event.skillKey !== plateau + 'grand-service' || !event.targetId || event.targetId === event.actorId) return;
  const resolvedIntended = (impact: TacticalImpactDto) => !impact.vitalityCapacityOnly
    && !impact.sharedProtectionFor?.length && !impact.reflectionCues?.some(cue => cue.phase === 'return')
    && (impact.missed || impact.dodged || impact.effectiveness === 'Immune'
      || impact.vitalityDelta > 0 || (impact.guardAbsorbed ?? 0) > 0);
  if (!event.impacts.some(impact => impact.combatantId === event.targetId && resolvedIntended(impact))) return;
  return event.threatenedTargetIds?.find(id => id !== event.targetId && id !== event.actorId
    && event.impacts.some(impact => impact.combatantId === id && resolvedIntended(impact)));
}
