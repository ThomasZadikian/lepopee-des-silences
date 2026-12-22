import { describe, expect, it } from 'vitest';
import { getOutcomeChoices } from './eventTypes';

describe('event choice normalization', () => {
  it('returns no choices when the outcome payload is not an array', () => {
    expect(getOutcomeChoices({ choices: undefined } as any)).toEqual([]);
    expect(getOutcomeChoices({ choices: 'invalid' } as any)).toEqual([]);
  });

  it('filters invalid entries and exercises every id and label fallback', () => {
    const choices = getOutcomeChoices({
      choices: [
        null,
        'invalid',
        {},
        { id: 'id-a', label: 'Label A', description: 'Description A', isEnabled: false },
        { choiceId: 'id-b', title: 'Title B' },
        { key: 'id-c' },
        { id: 'id-d' },
      ],
    } as any);

    expect(choices).toEqual([
      { id: 'id-a', label: 'Label A', description: 'Description A', isEnabled: false },
      {
        id: 'id-b',
        label: 'Title B',
        description: 'Aucune description disponible pour ce choix.',
        isEnabled: true,
      },
      {
        id: 'id-c',
        label: 'id-c',
        description: 'Aucune description disponible pour ce choix.',
        isEnabled: true,
      },
      {
        id: 'id-d',
        label: 'Choix sans nom',
        description: 'Aucune description disponible pour ce choix.',
        isEnabled: true,
      },
    ]);
  });
});
