// Adapt only the WebGL buffer. CSS layout, hit testing and overlay text stay at native resolution.
export function dioramaResolution(deviceRatio: number) {
  const max = Math.min(deviceRatio || 1, 1.5)
  let current = max, slow = 0, fast = 0
  return (ms: number) => {
    slow = ms > 45 && ms < 1000 ? slow + 1 : 0
    fast = ms > 0 && ms < 21 ? fast + 1 : 0
    const next = slow >= 12 ? Math.min(max, Math.max(.65, current - .25))
      : fast >= 180 ? Math.min(max, current + .125) : current
    if (next === current) return
    slow = fast = 0
    current = next
    return next
  }
}
