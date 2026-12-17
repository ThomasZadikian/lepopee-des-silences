import { describe, expect, it } from 'vitest';
import { actionDuration, castLeadMs, foregroundFighterIds, actionPose, combatMotionKinds, createInterposeTracker, entranceDuration, entrancePose, idlePose, motionForCue, motionCueProgress, motionCueDuration, motionTiming } from './poses';
import type { BattleAction, CombatMotion } from './battle';

describe('poses du combat de profil', () => {
  it('gives each action a readable wind-up, contact and recovery', () => {
    expect(actionDuration).toBeGreaterThanOrEqual(600);
    expect(castLeadMs / actionDuration).toBeCloseTo(.54, 2);
    expect(actionPose('strike', castLeadMs / actionDuration, 'sword').contact).toBeGreaterThan(0);
  });

  it('uses one timeline for the ordinary spell gesture, dedicated FX contact and motion-only jumps', () => {
    const ordinary = { actor: 'mane', target: 'enemy', action: 'strike', message: '', motion: 'magic',
      timing: motionTiming('magic', true) } as const;
    expect(ordinary.timing).toEqual({ durationMs: 832, contactMs: 449 });
    expect(motionCueProgress(ordinary, ordinary.timing.contactMs)).toBe(.54);
    const dedicated = { ...ordinary, timing: { durationMs: 1612, contactMs: 949 } };
    expect(motionCueProgress(dedicated, 0)).toBe(0);
    expect(motionCueProgress(dedicated, 949)).toBe(.54);
    expect(motionCueProgress(dedicated, 1612)).toBe(1);
    expect(motionCueDuration({ ...ordinary, action: 'move', motion: 'back-jump', timing: undefined })).toBe(820);
  });

  it('brings the actor, real recipient and interposing fighter forward, without lifting unrelated units', () => {
    const cue = { actor: 'enemy', target: 'porteur', message: '', action: 'enemy' as const };
    expect(foregroundFighterIds(cue)).toEqual(['porteur', 'enemy']);
    expect(foregroundFighterIds(cue, 'interceptor')).toEqual(['porteur', 'enemy', 'interceptor']);
    expect(foregroundFighterIds({ ...cue, actor: 'porteur' })).toEqual(['porteur']);
    expect(foregroundFighterIds({ ...cue, action: 'pass' })).toEqual([]);
    expect(foregroundFighterIds(null, 'porteur')).toEqual(['porteur']);
  });

  it('lets each figure settle into a distinct idle loop', () => {
    const poses = ['pilgrim', 'guardian', 'scribe', 'watcher'].map(id => {
      const before = idlePose(id, .12);
      const after = idlePose(id, .65);
      expect(after.gesture).not.toBeCloseTo(before.gesture, 3);
      expect(Math.abs(after.lean)).toBeLessThan(.02);
      return after.gesture;
    });
    expect(new Set(poses).size).toBe(4);
    expect(idlePose('other', .4)).toEqual(idlePose('pilgrim', .4));
  });
  it('walks the two formations toward their assigned slots, with a short stagger', () => {
    expect(entrancePose('ally', 0, 0).x).toBeLessThan(0);
    expect(entrancePose('enemy', 0, 0).x).toBeGreaterThan(0);
    expect(entrancePose('ally', 0, 100).x).toBeGreaterThan(entrancePose('ally', 3, 100).x);
    expect(entrancePose('enemy', 0, 300).x).toBeLessThan(entrancePose('enemy', 0, 150).x);
    expect(entrancePose('ally', 3, entranceDuration).x).toBeCloseTo(0);
    expect(entrancePose('enemy', 3, entranceDuration).lift).toBeCloseTo(0);
  });

  it('anticipates, then steps, makes contact, and settles back into guard', () => {
    for (const kind of ['strike', 'enemy'] as const) {
      expect(actionPose(kind, .18).drive).toBeLessThan(0);
      expect(actionPose(kind, .5).drive).toBeCloseTo(1);
      expect(actionPose(kind, .4).contact).toBe(0);
      expect(actionPose(kind, .62).contact).toBe(1);
      expect(actionPose(kind, .5).front).not.toBe(actionPose(kind, .5).rear);
      expect(actionPose(kind, 1)).toEqual(actionPose(kind, 0));
    }
  });
  it('gives each authored motion a distinct silhouette profile without moving bow, crossbow or grimoire users', () => {
    const poses = combatMotionKinds.map(kind => actionPose(kind === 'guard' ? 'cover' : 'strike', .54, kind));
    expect(new Set(poses.map(pose => JSON.stringify(pose))).size).toBe(combatMotionKinds.length);
    for (const kind of ['bow', 'crossbow', 'grimoire', 'guard'] as const) {
      expect(actionPose(kind === 'guard' ? 'cover' : 'strike', .54, kind).drive).toBe(0);
    }
    expect(actionPose('strike', .54, 'fist').hand).toBeGreaterThan(0);
    expect(actionPose('strike', .54, 'hammer').lift).toBeGreaterThan(0);
  });

  it('falls back to a safe motion when an older client sees an unknown wire value', () => {
    const unknown = '__proto__' as CombatMotion;
    expect(motionForCue({ action: 'strike', actor: 'a', target: 'b', message: '', motion: unknown })).toBe('generic');
    expect(actionPose('strike', .54, unknown)).toEqual(actionPose('strike', .54, 'generic'));
  });

  it('interposes before the impact, stays until riposte, then returns without teleporting', () => {
    const state = createInterposeTracker();
    const incoming = { actor: 'enemy', target: 'porteur', message: '', action: 'enemy' as const,
      interpose: { protectorId: 'porteur', protectedId: 'ally' } };
    state.update(incoming, 0, true);
    expect(state.sample(0)?.factor).toBe(0);
    expect(state.sample(castLeadMs)?.factor).toBe(1);
    expect(state.sample(700)?.factor).toBe(1);
    state.update({ ...incoming, actor: 'porteur', target: 'enemy', action: 'strike', motion: 'riposte' }, 700, true);
    expect(state.sample(700)?.factor).toBe(1);
    expect(state.sample(960)?.factor).toBe(1);
    expect(state.sample(700 + actionDuration - 40)?.factor).toBeGreaterThan(0);
    expect(state.sample(700 + actionDuration)?.factor).toBe(0);
    state.update(incoming, 1400, false);
    expect(state.sample(1450)).toBeUndefined();
  });

  it('holds interposition between both strikes and returns only once after the closing blow', () => {
    const state = createInterposeTracker();
    const incoming = { actor: 'enemy', target: 'porteur', message: '', action: 'enemy' as const,
      interpose: { protectorId: 'porteur', protectedId: 'ally' } };
    const first = { ...incoming, actor: 'porteur', target: 'enemy', action: 'strike',
      motion: 'riposte', riposteChain: 'opening' } as const;
    const second = { ...first, riposteChain: 'closing' } as const;
    state.update(incoming, 0, true);
    state.update(first, 700, true);
    expect(state.sample(700 + actionDuration)?.factor).toBe(1);
    state.update(second, 700 + actionDuration, true);
    expect(state.sample(700 + actionDuration)?.factor).toBe(1);
    expect(state.sample(700 + actionDuration + castLeadMs)?.factor).toBe(1);
    expect(state.sample(700 + 2 * actionDuration - 40)?.factor).toBeGreaterThan(0);
    expect(state.sample(700 + 2 * actionDuration)?.factor).toBe(0);
  });

  it('returns smoothly without a riposte after an intercepted shot', () => {
    const state = createInterposeTracker();
    const incoming = { actor: 'enemy', target: 'porteur', message: '', action: 'enemy' as const,
      interpose: { protectorId: 'porteur', protectedId: 'ally' } };
    state.update(incoming, 0, true);
    state.update(null, 800, true);
    expect(state.sample(800)?.factor).toBe(1);
    expect(state.sample(880)?.factor).toBeGreaterThan(0);
    expect(state.sample(880)?.factor).toBeLessThan(1);
    expect(state.sample(1050)).toBeUndefined();
  });

  it('moves accessories without sending the party forward for non-attacks', () => {
    for (const kind of ['cover', 'interrupt', 'pass'] satisfies BattleAction[]) {
      const pose = actionPose(kind, .5);
      expect(pose.drive).toBe(0);
      expect(pose.contact).toBe(0);
      expect(pose.swing).toBeGreaterThanOrEqual(0);
      expect(pose.swing === 0).toBe(kind === 'pass');
    }
  });
});
