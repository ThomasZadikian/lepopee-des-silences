type GroundRange = {far:number;near:number};

export const paintedActorRanges = {
  camp: {far:300,near:855},
  temple: {far:475,near:850},
  palace: {far:-10,near:10}, // Base room space, before the Hall/Palier layout scale.
} as const;

export function paintedActorScale(footDepth:number, range:GroundRange, follow:number) {
  // Perspective follows the foot on the painted floor, not the camera or the art's top.
  if (follow >= 1) return 1;
  const depth = Math.max(0,Math.min(1,(footDepth-range.far)/(range.near-range.far)));
  return 1 + (-.20 + .30*depth) * (1-Math.max(0,follow));
}
