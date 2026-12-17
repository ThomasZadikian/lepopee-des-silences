import { describe, expect, it } from 'vitest';
import type { ReflectionCueDto, TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import { orderedReflectionImpacts } from './reflectionEffects';
import { impactTalentEffects } from './talentStageEffects';
import { journalEvent } from './battleJournal';

const target = (id: string, reflectionCues?: ReflectionCueDto[], vitalityDelta = 0): TacticalImpactDto =>
  ({ combatantId: id, reflectionCues, vitalityDelta, defeated: false, missed: false });
const incoming = (impacts: TacticalImpactDto[]): TacticalCombatEventDto =>
  ({ kind: 'Skill', actorId: 'attacker', actorName: 'Attaquant', skillKey: 'skill.hall.sentinel.wave',
    skillName: 'Onde d’arrêt', targetId: 'center', visual: 'magic', impacts });

describe('confirmed reflections', () => {
  it('only uses structured cues and does not infer a shield from a lost mark or damage on the actor', () => {
    expect(impactTalentEffects(incoming([target('mina'), target('attacker', undefined, 7)]))
      .filter(cue => cue.kind === 'reflection-signature')).toEqual([]);
  });

  it('shows Gold cancellation without a fictional returning hit', () => {
    const event = incoming([target('mina', [{ kind: 'gold', phase: 'shield', otherId: 'attacker' }])]);
    expect(impactTalentEffects(event)).toEqual([
      { kind: 'reflection-signature', variant: 'gold', phase: 'shield', anchorId: 'mina', sourceId: 'attacker' },
    ]);
    expect(journalEvent(event, [], 'Onde').results[0]?.effects).toEqual([{ text: 'Sillage d’or : coup annulé', tone: 'note' }]);
  });

  it('plays the shielded recipient and other hits before the returned damage, without a second Onde contact on the caster', () => {
    const returnToAttacker = target('attacker', [{ kind: 'watcher', phase: 'return', otherId: 'escort' }], 4);
    const escort = target('escort', [{ kind: 'watcher', phase: 'shield', otherId: 'attacker' }], 10);
    const ally = target('other', undefined, 11);
    const event = incoming([returnToAttacker, escort, ally]);
    expect(orderedReflectionImpacts(event.impacts).map(x => x.combatantId)).toEqual(['escort', 'other', 'attacker']);
    expect(impactTalentEffects(event).filter(cue => cue.anchorId === 'attacker')).toEqual([
      { kind: 'reflection-signature', variant: 'watcher', phase: 'return', anchorId: 'attacker', sourceId: 'escort' },
    ]);
    expect(journalEvent(event, [], 'Onde').results.at(-1)?.effects).toEqual([
      { text: 'Renvoi du bouclier réflecteur', tone: 'note' }, { text: '−4 PV', tone: 'damage' },
    ]);
  });
});
