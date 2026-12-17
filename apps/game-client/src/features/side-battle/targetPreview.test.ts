import { describe, expect, it } from 'vitest';
import { targetPreviewLabel } from './targetPreview';

describe('aperçu de cible en combat de profil', () => {
  it('distinguishes estimated hit, weakness, resistance, immunity and absorbed guard', () => {
    const hit = { targetId: 'target', kind: 'Damage', amount: 12 } as const;
    expect(targetPreviewLabel(hit)).toBe('≈ −12 PV');
    expect(targetPreviewLabel({ ...hit, effectiveness: 'Weak' })).toBe('≈ −12 PV · Super efficace');
    expect(targetPreviewLabel({ ...hit, effectiveness: 'Resistant' })).toBe('≈ −12 PV · Résistant');
    expect(targetPreviewLabel({ ...hit, amount: 0, effectiveness: 'Immune' })).toBe('Immunisé');
    expect(targetPreviewLabel({ ...hit, amount: 0, guardAbsorbed: 7 })).toBe('0 PV · 7 absorbés par la garde');
  });

  it('announces exposure even on an immune leap target', () => {
    const leap = { targetId: 'target', kind: 'Damage', amount: 9, isLeapingStrike: true } as const;
    expect(targetPreviewLabel(leap)).toBe('Bond · Exposé après l’attaque · ≈ −9 PV');
    expect(targetPreviewLabel({ ...leap, effectiveness: 'Immune' })).toBe('Bond · Exposé après l’attaque · Immunisé');
  });

  it('previews only the health restored, including zero on a full ally', () => {
    const heal = { targetId: 'ally', kind: 'Heal', amount: 7 } as const;
    expect(targetPreviewLabel(heal)).toBe('≈ +7 PV');
    expect(targetPreviewLabel({ ...heal, amount: 0 })).toBe('0 PV restauré');
  });
});
