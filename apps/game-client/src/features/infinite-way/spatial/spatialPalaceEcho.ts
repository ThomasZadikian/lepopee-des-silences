import type { PalaceView } from '../palace/palaceLife';
import type { HallSpatialCell } from './hallSpatialPreviewApi';

export type SpatialPalaceLandmark = 'First' | 'Second';
export type SpatialPalaceSite = Readonly<{
  landmark: SpatialPalaceLandmark;
  cell: HallSpatialCell;
  range: number;
  discovered: boolean;
}>;
export type SpatialPalaceView = Readonly<{
  runRevision: number;
  sites: readonly SpatialPalaceSite[];
  ambience: PalaceView;
}>;

export const palaceLandmarkLabels: Readonly<Record<SpatialPalaceLandmark, string>> = { First: 'Repère I', Second: 'Repère II' };

export function isSpatialPalaceLandmark(value: unknown): value is SpatialPalaceLandmark {
  return value === 'First' || value === 'Second';
}
