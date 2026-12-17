import { itemRarityMeta } from '../../shared/theme/typeColors';

// Enemy encounter DTOs can arrive before the item vocabulary. Keep a
// readable accent until the shared Catalog palette has loaded.
const enemyRarities = {
  common: { label: 'Commun', color: '#b8afbb' },
  uncommon: { label: 'Non commun', color: '#72d595' },
  rare: { label: 'Rare', color: '#81bae9' },
  epic: { label: 'Épique', color: '#c49ce9' },
  legendary: { label: 'Légendaire', color: '#ffb36b' },
  chromatic: { label: 'Chromatique', color: '#ead1fa' },
} as const;

export function battleEnemyRarity(rarity?: string | null) {
  const code = rarity?.trim().toLowerCase();
  if (!code || !Object.hasOwn(enemyRarities, code)) return undefined;
  const fallback = enemyRarities[code as keyof typeof enemyRarities];
  const catalog = itemRarityMeta(rarity);
  return { code, label: catalog.code ? catalog.label : fallback.label, color: catalog.code ? catalog.color : fallback.color };
}

export function enemyNameRarityAttrs(rarity?: string | null) {
  const meta = battleEnemyRarity(rarity);
  return meta && {
    'data-enemy-rarity': meta.code, style: { '--enemy-rarity-ink': meta.color },
  };
}
