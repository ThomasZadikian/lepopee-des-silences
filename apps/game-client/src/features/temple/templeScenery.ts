// Normalized to the original canvas. Each lintel support has its own ground anchor.
export const templeDoorSupports = [
  { id: 'west-jamb', foot: 512, clipPath: 'polygon(36.3% 57%,36.3% 55%,37% 54%,37% 28%,35.9% 26%,35.9% 21%,41.1% 21%,41.1% 26%,40.1% 28%,40.1% 54%,40.7% 55%,40.7% 57%)' },
  { id: 'east-jamb', foot: 512, clipPath: 'polygon(57% 57%,57% 55%,57.6% 54%,57.6% 28%,56.8% 26%,56.8% 21%,62.5% 21%,62.5% 26%,61.3% 28%,61.3% 54%,61.8% 55%,61.8% 57%)' },
] as const;
