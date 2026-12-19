import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

describe('package artistique du Palier', () => {
  it('conserve le fond V2 harmonisé par ASTRA, pas la réserve des Couloirs', () => {
    const file = readFileSync(new URL('../../assets/palier/archives.webp', import.meta.url));
    expect(createHash('sha256').update(file).digest('hex'))
      .toBe('43944818167ff6173f59219e83390d8f224552e9bdb568dcc8cca283127c6a32');
  });
});
