export type Point = { x: number; z: number }
export const themes = ['deuil', 'fete', 'melancolique', 'hostile', 'assoupi', 'curieux', 'bienveillant', 'oublie']
export const tones = ['#d4dfef','#ffbe65','#83befa','#ed7767','#cab3fa','#6cd5cc','#ffdf94','#c8b9a2']
export type Route = { x: number; start: number; end: number }

// Only contiguous empty strips qualify. Test the entire path, including the endpoints.
export function routeFor(reserved: readonly Point[], side: number, palier: boolean, scale = 1): Route | null {
  let best: Route | null = null
  for (const distance of (palier ? [8.9,8.35,7.8,7.25] : [9.25,8.6,8,7.4])) {
    const x = side * distance * scale
    const half = Math.floor(22 * scale)
    let start = -half / 4
    for (let i = 0; i <= 2 * half + 1; i++) {
      const z = (i - half) * .25
      if (i <= 2 * half && !reserved.some(r => Math.hypot(x - r.x, z - r.z) < 1.94)) continue
      const end = z - .25
      if (end - start >= 3 && (!best || end - start > best.end - best.start)) best = { x, start, end }
      start = z + .25
    }
  }
  if (!best) return null
  const trim = Math.max(0, best.end - best.start - 7 * scale) / 2
  return {x:best.x, start:best.start + trim, end:best.end - trim}
}

export function encounter(route: Route, seconds: number, subdued = false) {
  const phase = seconds % 23
  const smooth = (v: number) => v * v * (3 - 2 * v)
  const advance = phase < 5 ? smooth(phase / 5) : phase < 10 ? 1 : phase < 15 ? smooth((15 - phase) / 5) : 0
  const gap = Math.min(1.46, (route.end - route.start) * .46)
  const distance = (route.end - route.start - gap) / 2
  const z = route.start + distance * advance
  const partner = route.end - distance * advance
  const amount = smooth(Math.max(0,Math.min(1,(phase - 6.4) / 1.55)))
  return {
    phase, z, partner, direction: phase >= 10 && phase < 17 ? -1 : 1,
    walking: (phase > 0 && phase < 5) || (phase >= 10 && phase < 15),
    gesture: phase >= 5 && phase < 10, transfer: !subdued && phase > 5.55 && phase < 9,
    objectZ: z + (partner-z) * (.2 + .6*amount), height: .93 + .22 * Math.sin(Math.PI * amount),
    step: Math.floor(distance * advance * 7) % 4,
  }
}

export function frameFor(yaw: number, direction: number, step: number) {
  const angle = Math.atan2(Math.sin(yaw) * direction, Math.cos(yaw) * direction)
  const a = Math.abs(angle)
  return { row: a < .46 ? 4 : a < 1.18 ? 1 : a < 1.97 ? 0 : a < 2.73 ? 2 : 3,
    mirror: angle > 0, col: step }
}
