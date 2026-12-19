import { describe, expect, it } from 'vitest';
import { servantRelationship } from './palaceRelationships';

describe('relations du Palais', () => {
  it('retains the denunciation after helping and shows the latest attitude without a score', () => {
    const earlier = { npcKey: 'servant', choice: 'report', occurredAtUtc: '2026-12-10T12:00:00Z', runId: 'earlier' } as const;
    const later = { npcKey: 'servant', choice: 'help', occurredAtUtc: '2026-12-11T12:00:00Z', runId: 'later' } as const;
    expect(servantRelationship([later, earlier, later])).toMatchObject({
      attitude: 'Reconnaissante, mais prudente', history: [later, earlier],
    });
  });
  it('orders historical facts without assigning them a false choice date', () => {
    const historical = { npcKey: 'servant', choice: 'report', occurredAtUtc: null,
      runId: 'old', source: 'historical', sourceRunStartedAtUtc: '2026-12-10T12:00:00Z' } as const;
    const recorded = { npcKey: 'servant', choice: 'help', occurredAtUtc: '2026-12-12T15:00:00Z', runId: 'new' } as const;
    const view = servantRelationship([historical, recorded]);
    expect(view.attitude).toBe('Reconnaissante, mais prudente');
    expect(view.history[1]).toMatchObject({ runId: 'old', occurredAtUtc: null });
  });
  it('does not make the Majordome remember an act he did not witness', () => {
    expect(servantRelationship([{ npcKey: 'servant', choice: 'help', occurredAtUtc: '2026-12-11T12:00:00Z', runId: 'a' }], 'butler'))
      .toMatchObject({ attitude: 'Pas de souvenir commun', history: [] });
  });
});
