// @vitest-environment jsdom
import { expect, it, vi } from 'vitest';
import { Texture, TextureLoader } from 'three';
import { createHallPixelActors } from './hallPixelActors';

it('loads Élise as a directional Hall sprite and reuses her sheet when rotating', () => {
  const load = vi.spyOn(TextureLoader.prototype, 'load').mockReturnValue(new Texture());
  const actors = createHallPixelActors(vi.fn(), vi.fn());
  try {
    const elise = actors.make('elise-canon', 1.146)!;
    expect(load.mock.calls[0]?.[0]).toContain('map-elise-canon');
    expect(elise.card.name).toBe('hall-pixel-elise-canon');
    const plane = elise.card.children[0]!;
    for (let sector = 0; sector < 8; sector++) {
      elise.animate(sector * Math.PI / 4, .9, false, true);
      expect(plane.scale.x).toBe(sector > 4 ? -1 : 1);
    }
    expect(load).toHaveBeenCalledTimes(1);
  } finally {
    actors.dispose();
    load.mockRestore();
  }
});
