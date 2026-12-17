import { itemRarityMeta, type ItemRarityMeta } from './typeColors';

/** Binds the existing Catalog palette; the appearance never infers a tier from an ordinal. */
export function nocturneRarityAttrs(rarity: string | null | undefined | ItemRarityMeta) {
  const meta = typeof rarity === 'object' && rarity !== null ? rarity : itemRarityMeta(rarity);
  return meta.code ? {
    'data-item-rarity': meta.code,
    style: { '--item-rarity-color': meta.color },
  } : {};
}
