import type { GroundItemDto, RunDto } from '../../runs/types/runTypes';
import type { HallSpatialCell } from './hallSpatialPreviewApi';

export type HallSpatialGroundLootView = Readonly<{
  siteId: 'butin-du-veilleur';
  approachCell: HallSpatialCell;
  range: number;
  canInteract: boolean;
  runRevision: number;
  items: readonly GroundItemDto[];
}>;

export type HallSpatialGroundLootResult = Readonly<{
  status: 'Applied' | 'Replayed';
  view: HallSpatialGroundLootView;
  run: RunDto;
}>;

export function isHallSpatialGroundLootView(
  view: HallSpatialGroundLootView | undefined,
  walkableCell: (point: HallSpatialCell) => boolean,
  validGuid: (id: string) => boolean,
): view is HallSpatialGroundLootView {
  if (view?.siteId !== 'butin-du-veilleur' || !view.approachCell || !walkableCell(view.approachCell)
    || !Number.isFinite(view.range) || view.range <= 0 || !Number.isSafeInteger(view.runRevision)
    || view.runRevision < 0 || typeof view.canInteract !== 'boolean' || !Array.isArray(view.items)
    || (view.canInteract && !view.items.length)) return false;
  const ids = new Set<string>();
  for (const item of view.items) {
    if (!item || typeof item.id !== 'string' || !validGuid(item.id) || ids.has(item.id)
      || typeof item.definitionKey !== 'string' || !item.definitionKey
      || typeof item.displayName !== 'string' || !item.displayName.trim() || typeof item.rarity !== 'string'
      || !Number.isSafeInteger(item.quantity) || item.quantity <= 0) return false;
    ids.add(item.id);
  }
  return true;
}
