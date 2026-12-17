import { describe, expect, it } from 'vitest';
import { itemOriginLabel } from './itemOrigin';

describe('itemOriginLabel', () => {
  it('displays the observed room and enemy', () => {
    expect(itemOriginLabel({ kind: 'Combat', roomName: 'Hall du Palais', actorName: 'Sentinelle du seuil' }))
      .toBe('Hall du Palais · Sentinelle du seuil');
  });

  it('distinguishes merchant, mixed and unknown origins', () => {
    expect(itemOriginLabel({ kind: 'Merchant', roomName: 'Hall du Palais' })).toBe('Hall du Palais · Marchand');
    expect(itemOriginLabel({ kind: 'Mixed' })).toBe('Provenances multiples');
    expect(itemOriginLabel()).toBe('Non renseignée');
  });
});
