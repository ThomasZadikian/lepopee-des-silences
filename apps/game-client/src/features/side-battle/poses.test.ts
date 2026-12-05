import { describe, expect, it } from 'vitest';
import { actionPose, entranceDuration, entrancePose, idlePose } from './poses';
import type { BattleAction } from './battle';

describe('poses du combat de profil', () => {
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
