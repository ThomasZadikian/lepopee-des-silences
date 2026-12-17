// @vitest-environment jsdom
import { Texture } from 'three';
import { describe, expect, it, vi } from 'vitest';
import { createPalierTome, disposePalierTomeTextures, samplePalierTome, type PalierTomeTextures } from './palierTome';

describe('the Palier Tome visual', () => {
  it('plays supplied actions by elapsed time and returns to a stable idle on cancellation', () => {
    expect(samplePalierTome('ecrire', .925)).toEqual({ pose: 'face', writing: .5, strike: 0, leaf: null });
    expect(samplePalierTome('raturer', .27)).toEqual({ pose: 'face', writing: 1, strike: .5, leaf: null });
    expect(samplePalierTome('tourner', .69)).toEqual({ pose: 'face', writing: 0, strike: 0, leaf: .5 });
    expect(samplePalierTome('tourner', 1.38).leaf).toBeNull();
    expect(samplePalierTome('face', 600)).toEqual({ pose: 'face', writing: 0, strike: 0, leaf: null });
    expect(samplePalierTome('ferme', 600).pose).toBe('ferme');
    expect(samplePalierTome('dos', -5).pose).toBe('dos');
  });

  it('anchors the separate stand while pages and ink animate, then releases only its owned meshes', () => {
    const canvas = vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(null);
    const textures: PalierTomeTextures = {
      face: new Texture(), ferme: new Texture(), dos: new Texture(), feuillet: new Texture(), pupitre: new Texture(),
    };
    const external = vi.spyOn(textures.face, 'dispose');
    const tome = createPalierTome(textures);
    const stand = tome.stand.position.clone();
    const geometry = vi.spyOn(tome.paper.geometry, 'dispose');
    try {
      expect(tome.stand.parent).toBe(tome.root);
      expect(tome.book.parent).toBe(tome.root);
      tome.update('ecrire', .925);
      expect(tome.ink.visible).toBe(true);
      tome.update('tourner', .69);
      expect(tome.paper.visible).toBe(true);
      expect(tome.ink.visible).toBe(false);
      expect(tome.stand.position).toEqual(stand);
      tome.update('face', 0);
      expect(tome.paper.visible || tome.ink.visible).toBe(false);
      tome.dispose();
      expect(geometry).toHaveBeenCalledOnce();
      expect(external).not.toHaveBeenCalled();
      disposePalierTomeTextures(textures);
      expect(external).toHaveBeenCalledOnce();
    } finally { canvas.mockRestore(); }
  });
});
