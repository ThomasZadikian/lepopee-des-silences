type PlanePoint = { x: number; z: number };
type ParallaxProfile = PlanePoint & { maxX: number; maxZ: number };

export function boundedPaintedParallax(
  cameraTravel: PlanePoint, profile: ParallaxProfile, follow: number, motion: boolean,
): PlanePoint {
  if (!motion || follow <= 0) return { x: 0, z: 0 };
  const strength = Math.min(1, follow);
  const clamp = (n: number, max: number) => Math.max(-max, Math.min(max, n));
  return {
    x: clamp(cameraTravel.x * profile.x, profile.maxX) * strength,
    z: clamp(cameraTravel.z * profile.z, profile.maxZ) * strength,
  };
}
