export const hallSpiralCoverMs = 600;
export const hallSpiralRevealMs = 540;
export const returnCoverMs = 440;
export const returnRevealMs = 960;

// The store and the GPU can finish in either order. Never reveal a stale room.
export function returnGate(room: string, reveal: () => void) {
  let confirmed = false, presented = false, closed = false;
  function check() {
    if (!closed && confirmed && presented) {
      closed = true;
      reveal();
    }
  }
  return {
    confirm() { confirmed = true; check(); },
    present(id: string) { if (id === room) presented = true; check(); },
    cancel() { closed = true; },
  };
}
