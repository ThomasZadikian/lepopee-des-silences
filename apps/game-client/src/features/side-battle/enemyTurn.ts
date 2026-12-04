import { currentActor, enemyAdvanceRank, previewThreat, type Battle } from './battle';
import { rankLabels } from './ranks';

const watcherOptions = [
  { label: 'Balayage', glyph: '◈' },
  { label: 'Frappe sur la garde', glyph: '⬡' },
  { label: 'Frappe entravée', glyph: '✧' },
] as const;
const clayOptions = [
  { label: 'Percussion', glyph: '◈' },
  { label: 'Choc sur la garde', glyph: '⬡' },
  { label: 'Élan brisé', glyph: '✧' },
] as const;
const maskOptions = [
  { label: 'Écho creux', glyph: '◈' },
  { label: 'Écho amorti', glyph: '⬡' },
  { label: 'Écho affaibli', glyph: '✧' },
] as const;

export function chooseEnemyMove(battle: Battle) {
  const actor = currentActor(battle);
  if (actor?.side !== 'enemy') return null;
  const preview = previewThreat(battle, null, null, actor);
  if (!preview) {
    const rank = enemyAdvanceRank(battle, actor);
    if (!rank) return null;
    const step = { label: `Avancer · ${rankLabels[rank]}`, glyph: '↔' };
    return { index: 0, ...step, options: [step], targetId: null, damage: null };
  }
  const options = actor.id === 'clay' ? clayOptions : actor.id === 'mask' ? maskOptions : watcherOptions;
  const index = preview.weakened ? 2 : preview.protected ? 1 : 0;
  return { index, ...options[index], options, targetId: preview.target, damage: preview.damage };
}
