import type { PaintedTrack } from './paintedFxTracks';

// Distance along the shot, lift and local tangent in screen coordinates.
// The point of arrival and its time always belong to the replay.
export function flight(module: string, t: number, figure: number, dx: number, dy: number) {
  const arc = Math.sin(Math.PI * t);
  const slope = Math.PI * Math.cos(Math.PI * t);
  const flutter = Math.sin(2 * Math.PI * t);
  const flutterSlope = 2 * Math.PI * Math.cos(2 * Math.PI * t);
  let speed = .28, rise = .09, drift = 0;
  switch (module) {
    case 'arrow': speed = .14; break;
    case 'bolt': speed = .46; rise = 0; break;
    case 'fire': speed = .42; rise = .19; break;
    case 'quill': rise = .26; drift = .11; break;
    case 'paper': speed = .12; rise = .34; drift = .20; break;
    case 'prism': speed = .35; rise = .16; drift = -.08; break;
    default: return;
  }
  const p = t * (1 - speed + speed * t);
  const dp = 1 - speed + 2 * speed * t;
  const scale = Math.min(figure, Math.hypot(dx, dy) * .36);
  const lift = scale * arc * (rise + drift * flutter);
  const tangent = scale * (slope * (rise + drift * flutter) + arc * drift * flutterSlope);
  return { p, lift, angle: Math.atan2(dy * dp - tangent, Math.max(1, Math.abs(dx) * dp)) };
}

// Only retain already displayed contacts during the same multi-target action.
// Never feed the afterimages back to the fallback or the gameplay event selectors.
export function finishContacts(current: readonly PaintedTrack[], previous: readonly PaintedTrack[],
  beatId: number, now: number) {
  const ids = new Set(current.map(t => t.id));
  const tails = previous.filter(t => t.phase === 'impact' && !t.loop && t.id.startsWith(beatId + ':')
    && !ids.has(t.id) && t.start <= now && now < t.start + t.duration);
  return [...tails, ...current];
}

// Sample the entire available range even when the replay shortens a cast.
// Contact-only tracks already add the frame offset in paintedFrame.
export function atlasClock(track: PaintedTrack, elapsed: number, frames: number, fps: number,
  contact: number | null, motion: boolean) {
  const count = frames - (track.contact ? contact ?? 0 : 0);
  const end = count * 1000 / fps - 1;
  if (track.loop) return elapsed;
  if (track.contactAt != null && contact != null && track.contactAt < track.duration && motion) {
    const strike = contact * 1000 / fps;
    return elapsed < track.contactAt
      ? elapsed / Math.max(1, track.contactAt) * strike
      : strike + (elapsed - track.contactAt) / Math.max(1, track.duration - track.contactAt) * Math.max(0, end - strike);
  }
  return elapsed * end / Math.max(1, track.duration);
}
