export const HALL_ORBIT_DRAG_THRESHOLD = 6;

/** Keep keyboard activation and true pointer clicks independent of dragging. */
export function orbitGesture(host: HTMLElement, rotate: (dx: number, dy: number) => void, zoom: (factor: number) => void) {
  const points = new Map<number, { x: number; y: number; startX: number; startY: number }>();
  let dragging = false;
  let suppressUntil = 0;
  function gap() {
    const [a, b] = Array.from(points.values());
    return a && b ? Math.hypot(a.x - b.x, a.y - b.y) : 0;
  }
  function pointerDown(event: PointerEvent) {
    if (event.button !== 0) return;
    if (!points.size) {
      dragging = false;
      suppressUntil = 0;
    }
    // A real, new press on an orbit control also releases the trailing
    // click guard, without registering that control as an orbit gesture.
    if ((event.target as Element | null)?.closest('[data-orbit-controls]')) return;
    const { clientX: x, clientY: y } = event;
    points.set(event.pointerId, { x, y, startX: x, startY: y });
  }
  function pointerMove(event: PointerEvent) {
    const point = points.get(event.pointerId);
    if (!point) return;
    const dx = event.clientX - point.x, dy = event.clientY - point.y;
    const previousGap = gap();
    point.x = event.clientX; point.y = event.clientY;
    if (!dragging && points.size < 2 && Math.hypot(point.x - point.startX, point.y - point.startY) < HALL_ORBIT_DRAG_THRESHOLD) return;
    dragging = true;
    if (!host.hasPointerCapture?.(event.pointerId)) host.setPointerCapture?.(event.pointerId);
    const newGap = gap();
    if (previousGap && newGap) zoom(newGap / previousGap);
    else rotate(dx, dy);
    if (event.cancelable) event.preventDefault();
  }
  function pointerEnd(event: PointerEvent) {
    if (!points.delete(event.pointerId)) return;
    if (dragging) suppressUntil = performance.now() + 450;
    if (!points.size) dragging = false;
  }
  function click(event: MouseEvent) {
    if (event.detail === 0 || performance.now() >= suppressUntil) return;
    event.preventDefault();
    event.stopImmediatePropagation();
  }
  function wheel(event: WheelEvent) {
    if ((event.target as Element | null)?.closest('[data-orbit-controls]')) return;
    event.preventDefault();
    zoom(Math.exp(-event.deltaY * .0012));
  }
  host.addEventListener('pointerdown', pointerDown, true);
  window.addEventListener('pointermove', pointerMove, { passive: false });
  window.addEventListener('pointerup', pointerEnd);
  window.addEventListener('pointercancel', pointerEnd);
  host.addEventListener('click', click, true);
  host.addEventListener('wheel', wheel, { passive: false });
  return () => {
    host.removeEventListener('pointerdown', pointerDown, true);
    window.removeEventListener('pointermove', pointerMove);
    window.removeEventListener('pointerup', pointerEnd);
    window.removeEventListener('pointercancel', pointerEnd);
    host.removeEventListener('click', click, true);
    host.removeEventListener('wheel', wheel);
  };
}
