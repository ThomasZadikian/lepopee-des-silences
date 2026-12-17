import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

describe('package artistique du Palier', () => {
  it('conserve le fond V2 validé, pas celui de réserve pour les Couloirs', () => {
    const file = readFileSync(new URL('../../assets/palier/archives.webp', import.meta.url));
    expect(createHash('sha256').update(file).digest('hex'))
      .toBe('6280319a84337340ab31c3def60436faa1ec9f0f8341ad52aa236d979161a7ae');
  });
});
