import { Mesh, NearestFilter, Texture, TextureLoader } from 'three';
import { describe, expect, it, vi } from 'vitest';
import { createCharacterSpriteArt } from './characterSpriteArt';

describe('Cache des atlas de la scène', () => {
  it('shares one texture across actors and refreshes the map after it loads', () => {
    const loaded: (() => void)[] = [];
    const load = vi.spyOn(TextureLoader.prototype, 'load').mockImplementation((_, onLoad) => {
      const t = new Texture();
      loaded.push(() => onLoad?.(t));
      return t;
    });
    try {
      const refresh = vi.fn();
      const art = createCharacterSpriteArt(refresh);
      const first = art.make('majordome', .95, 'SW');
      const sameAtlas = art.make('majordome', 2, 'W');
      expect(sameAtlas?.ready()).toBe(false);
      expect(load).toHaveBeenCalledTimes(1);
      expect(art.make('untitled', 1, 'W')).toBeUndefined();
      loaded[0]?.();
      expect(first?.ready()).toBe(true);
      expect(sameAtlas?.ready()).toBe(true);
      expect(refresh).toHaveBeenCalledOnce();
      const material = (sameAtlas?.card.children[0] as Mesh).material;
      expect(material).toHaveProperty('map.minFilter', NearestFilter);
      art.dispose();
      expect(art.ready('majordome')).toBe(false);
    } finally { load.mockRestore(); }
  });
});
