import { Group, Mesh, NearestFilter, Texture, TextureLoader } from 'three';
import { describe, expect, it, vi } from 'vitest';
import { createCharacterSpriteArt, mountSpriteMiniature, refreshSpriteMiniatures } from './characterSpriteArt';

describe('Cache des atlas de la scène', () => {
  it('updates cloned miniatures when their shared nearest texture becomes ready', () => {
    const loaded: (() => void)[] = [];
    const load = vi.spyOn(TextureLoader.prototype, 'load').mockImplementation((_, onLoad) => {
      const t = new Texture();
      loaded.push(() => onLoad?.(t));
      return t;
    });
    try {
      const hall = new Group();
      const art = createCharacterSpriteArt(() => refreshSpriteMiniatures(hall, art));
      const first = mountSpriteMiniature(art, new Group(), 'majordome', .95, 'SW').root;
      const clone = first.clone(true);
      hall.add(clone);
      expect(clone.children[0]?.visible).toBe(true);
      expect(clone.children[1]?.visible).toBe(false);
      const sameAtlas = art.make('majordome', 2, 'W');
      expect(sameAtlas?.ready()).toBe(false);
      expect(load).toHaveBeenCalledTimes(1);
      expect(art.make('untitled', 1, 'W')).toBeUndefined();
      loaded[0]?.();
      expect(clone.children[0]?.visible).toBe(false);
      expect(clone.children[1]?.visible).toBe(true);
      const material = (sameAtlas?.card.children[0] as Mesh).material;
      expect(material).toHaveProperty('map.minFilter', NearestFilter);
      art.dispose();
      expect(art.ready('majordome')).toBe(false);
    } finally { load.mockRestore(); }
  });
});
