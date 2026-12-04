import { currentActor, previewThreat, type Battle } from './battle';

export const enemyOptions = [
  { label: 'Balayage', glyph: '◈' },
  { label: 'Frappe sur la garde', glyph: '⬡' },
  { label: 'Frappe entravée', glyph: '✧' },
] as const;

export function chooseEnemyMove(battle: Battle) {
  if (currentActor(battle)?.side !== 'enemy') return null;
  const preview = previewThreat(battle);
  if (!preview) return null;
  // These are presentations of the existing hit, not additional enemy powers.
  const index = preview.weakened ? 2 : preview.protected ? 1 : 0;
  return { index, ...enemyOptions[index], targetId: preview.target, damage: preview.damage };
}
