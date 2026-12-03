import { afterEach, describe, expect, it, vi } from 'vitest';

import { useCombatPlayback } from './useCombatPlayback';

async function waitForMicrotasks(predicate: () => boolean): Promise<void> {
  for (let attempt = 0; attempt < 20; attempt += 1) {
    if (predicate()) return;
    await Promise.resolve();
  }

  throw new Error('La séquence asynchrone attendue ne s’est pas produite.');
}

afterEach(() => {
  vi.useRealTimers();
});

describe('combat camera sequencing', () => {
  it('finishes camera framing and the spell before spawning impacts', async () => {
    vi.useFakeTimers();

    const playback = useCombatPlayback();
    const actorId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa';
    const targetId = 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb';
    const order: string[] = [];
    let finishSort: (() => void) | null = null;

    playback.setCameraAnimator(async (cue) => {
      order.push(`camera:${cue.kind}`);
    });
    playback.setSortAnimator(async () => {
      order.push('sort');
      await new Promise<void>((resolve) => { finishSort = resolve; });
      order.push('sort-finished');
    });

    const running = playback.play(
      [{
        kind: 'Skill',
        actorId,
        actorName: 'Allié',
        path: [],
        skillKey: 'canon.skill.fondations-de-thomas',
        skillName: 'Fondations',
        targetX: 5,
        targetY: 4,
        telegraphCells: null,
        impacts: [{
          combatantId: targetId,
          x: 5,
          y: 4,
          vitalityDelta: 12,
          defeated: false,
          missed: false,
        }],
      }],
      {
        allies: [{
          x: 2,
          y: 2,
          combatant: { id: actorId, currentVitality: 100 },
        }],
        enemies: [{
          x: 5,
          y: 4,
          combatant: { id: targetId, currentVitality: 88 },
        }],
      } as never,
      () => 0,
    );

    // Attend l'étape observable plutôt qu'un nombre fragile de microtâches : chaque nouvelle
    // barrière caméra peut légitimement ajouter un await sans modifier le contrat fonctionnel.
    await waitForMicrotasks(() => order.includes('sort'));

    expect(order).toEqual(['camera:action', 'sort']);
    expect(playback.impacts.value).toHaveLength(0);

    finishSort!();
    await waitForMicrotasks(() => playback.impacts.value.length === 1);

    expect(order).toEqual([
      'camera:action',
      'sort',
      'sort-finished',
    ]);
    expect(playback.impacts.value).toHaveLength(1);

    await vi.runAllTimersAsync();
    await running;
  });
});

describe('enemy camera cue', () => {
  it('passes the authoritative area and awaits a single action framing before the telegraph', async () => {
    vi.useFakeTimers();
    const playback = useCombatPlayback();
    let releaseCamera: (() => void) | null = null;
    const animator = vi.fn(async () => new Promise<void>(resolve => { releaseCamera = resolve; }));
    playback.setCameraAnimator(animator);

    const actorId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa';
    const area = [{ x: 4, y: 2 }, { x: 5, y: 2 }];
    const impactCell = { x: 4, y: 1 };
    const running = playback.play(
      [{
        kind: 'Skill',
        actorId,
        actorName: 'Adversaire',
        path: [],
        skillKey: 'canon.skill.fondations-de-thomas',
        skillName: 'Fondations',
        targetX: 4,
        targetY: 2,
        telegraphCells: area,
        impacts: [
          { combatantId: actorId, ...area[1]!, vitalityDelta: 0, defeated: false, missed: false },
          { combatantId: actorId, ...impactCell, vitalityDelta: 0, defeated: false, missed: false },
        ],
      }],
      {
        allies: [],
        enemies: [{ x: 1, y: 1, combatant: { id: actorId, currentVitality: 100 } }],
      } as never,
      () => 0,
    );

    await waitForMicrotasks(() => animator.mock.calls.length > 0);
    expect(animator).toHaveBeenCalledExactlyOnceWith({
      kind: 'action', actorId, actorX: 1, actorY: 1, targetX: 4, targetY: 2,
      skillKey: 'canon.skill.fondations-de-thomas', area: [...area, impactCell],
    });
    expect(playback.telegraph.value).toBeNull();
    releaseCamera!();
    await vi.runAllTimersAsync();
    await running;
  });
});

describe('camera continuity across one actor sequence', () => {
  it('does not recenter the same actor between Move and Skill', async () => {
    vi.useFakeTimers();

    const playback = useCombatPlayback();
    const actorId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa';
    const cues: string[] = [];

    playback.setCameraAnimator(async (cue) => {
      cues.push(cue.kind);
    });
    playback.setSortAnimator(async () => {});

    const running = playback.play(
      [
        {
          kind: 'Move',
          actorId,
          actorName: 'Allié',
          path: [{ x: 3, y: 2 }],
          skillKey: null,
          skillName: null,
          targetX: null,
          targetY: null,
          telegraphCells: null,
          impacts: [],
        },
        {
          kind: 'Skill',
          actorId,
          actorName: 'Allié',
          path: [],
          skillKey: 'canon.skill.fondations-de-thomas',
          skillName: 'Fondations',
          targetX: 4,
          targetY: 2,
          telegraphCells: null,
          impacts: [],
        },
      ],
      {
        allies: [{ x: 3, y: 2, combatant: { id: actorId, currentVitality: 100 } }],
        enemies: [],
      } as never,
      () => 0,
    );

    await vi.runAllTimersAsync();
    await running;

    expect(cues).toEqual(['actor', 'action']);
  });
});
