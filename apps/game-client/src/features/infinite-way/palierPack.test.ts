import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

describe('package artistique du Palier', () => {
  it('conserve les Archives en clair-obscur du Palier', () => {
    const file = readFileSync(new URL('../../assets/palier/archives.webp', import.meta.url));
    expect(createHash('sha256').update(file).digest('hex'))
      .toBe('4751d5c54acab4012f6cf6afd100c5c4fee57f7b4fb12103dbea55d413c0a201');
  });
});
