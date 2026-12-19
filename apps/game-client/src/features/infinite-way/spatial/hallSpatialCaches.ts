import type { HallSpatialCell } from './hallSpatialPreviewApi';

export type HallSpatialCache = Readonly<{
  anchorId: string;
  cell: HallSpatialCell;
  range: number;
  amount: number;
  state: 'Available' | 'Collected';
}>;
export type HallSpatialCachesView = Readonly<{
  runRevision: number;
  caches: readonly HallSpatialCache[];
}>;

export const hallCacheCreditPending = 'Ramassé. Crédit en attente de confirmation.';
