import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import { impactTalentEffects, talentStageDuration } from './talentStageEffects';

const mark = (key: string) => [{ key, name: key, kind: 'StatModifier' }];
const impact = (combatantId: string, changes: Partial<TacticalImpactDto> = {}): TacticalImpactDto => ({
  combatantId, vitalityDelta: 0, defeated: false, missed: false, ...changes,
});
const cast = (key: string, impacts: TacticalImpactDto[]): TacticalCombatEventDto => ({
  kind: 'Skill', actorId: 'watcher', actorName: 'Le Veilleur',
  skillKey: `skill.hall.watcher.${key}`, skillName: key, targetId: 'chosen', impacts,
});
const cue = (variant: string, anchorId: string, sourceId?: string) =>
  ({ kind: 'watcher-signature', variant, anchorId, ...(sourceId && { sourceId }) });

describe('Veilleur signatures follow the recorded technique results', () => {
  it('links the real recipient and does not show mirror facets before the mirror is actually applied', () => {
    const effects = impactTalentEffects(cast('ward', [
      impact('receives-ward', { appliedEffects: mark('hall.watcher.ward') }),
      impact('receives-mirror', { appliedEffects: [...mark('hall.watcher.ward'), ...mark('hall.watcher.mirror')] }),
      impact('old-recipient'), impact('watcher'),
    ]));
    expect(effects).toEqual([cue('ward', 'receives-ward', 'watcher'), cue('ward-mirror', 'receives-mirror', 'watcher')]);
    expect(effects.map(talentStageDuration)).toEqual([949, 949]);
  });

  it('accentuates permanent Sentence only on the impact that applies it; dodges/immunity are not hits', () => {
    expect(impactTalentEffects(cast('inquisition', [
      impact('guard', { guardAbsorbed: 6 }),
      impact('sentence', { vitalityDelta: 8, appliedEffects: mark('hall.watcher.sentence') }),
      impact('dodged', { dodged: true }),
      impact('immune', { effectiveness: 'Immune' }),
    ]))).toEqual([cue('inquisition', 'guard'), cue('sentence', 'sentence')]);
  });

  it('reads only a recorded clairvoyance mark; a later move or burn tick cannot replay a cast', () => {
    const sight = cast('sight', [impact('scanned', { appliedEffects: mark('hall.watcher.sight') }), impact('not-scanned')]);
    expect(impactTalentEffects(sight)).toEqual([cue('sight', 'scanned', 'watcher')]);
    expect(impactTalentEffects({ ...sight, kind: 'Move' })).toEqual([]);
    expect(impactTalentEffects({ ...sight, kind: 'Tick' })).toEqual([]);
  });

  it('exposes only the caster, then shows the inherited protection only on surviving recorded recipients', () => {
    expect(impactTalentEffects(cast('vigil', [
      impact('watcher', { appliedEffects: mark('hall.watcher.vigil') }), impact('other'),
    ]))).toEqual([cue('vigil', 'watcher')]);
    expect(impactTalentEffects({ ...cast('attack', [
      impact('watcher', { vitalityDelta: 19, defeated: true }),
      impact('warded', { appliedEffects: mark('hall.watcher.grace') }),
      impact('fallen', { defeated: true, appliedEffects: mark('hall.watcher.grace') }),
    ]), actorId: 'hero', skillKey: 'action.basic.attack' })).toEqual([cue('grace', 'warded')]);
  });

  it('does not alter the dedicated lantern path', () => {
    expect(impactTalentEffects(cast('lantern', [impact('target', { vitalityDelta: 19 })]))).toEqual([]);
  });
});
