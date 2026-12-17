export const sentinelFloorHeight = .05;
export const allyFloorSpan = { far: -5.3, near: 5.85 } as const;

const profile = [
  [[0, 5], [-.8, 15], [.5, 26], [-.35, 34], [1.15, 44], [-.95, 56], [.2, 64], [-1.05, 75], [1.08, 88], [.2, 96]],
  [[-.35, 34], [-2.25, 31], [-3.2, 22]], [[1.15, 44], [2.85, 40], [4.1, 46]],
  [[-.95, 56], [-2, 65], [-3.85, 68]], [[.2, 64], [1.74, 71], [3.4, 72]],
  [[-1.05, 75], [-2.6, 81], [-3.15, 91]],
] as const;

/** The same paths feed world-space strips and the SVG projection of the fallback. */
export const sentinelFloorCrack = profile.map(branch => branch.map(([x, along]) => ({
  x: x * .23,
  z: allyFloorSpan.far + (allyFloorSpan.near - allyFloorSpan.far) * along / 100,
})));
