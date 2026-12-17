// @vitest-environment jsdom
import { expect, it, vi } from 'vitest';
import { orbitGesture } from './hallDioramaInput';

it('does not turn a drag from an actionable node into a click, but preserves keyboard activation', () => {
  const host = document.createElement('div'), node = document.createElement('button');
  host.append(node); document.body.append(host);
  const rotate = vi.fn(), zoom = vi.fn(), click = vi.fn();
  node.addEventListener('click', click);
  const off = orbitGesture(host, rotate, zoom);
  function pointer(target: EventTarget, name: string, x: number, y: number) {
    const event = Object.assign(new Event(name, { bubbles: true, cancelable: true }),
      { pointerId: 1, button: 0, clientX: x, clientY: y });
    target.dispatchEvent(event);
  }
  function activate(detail: number) { node.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, detail })); }
  try {
    pointer(node, 'pointerdown', 10, 10);
    pointer(window, 'pointermove', 13, 12);
    pointer(window, 'pointerup', 13, 12);
    activate(1);
    expect(rotate).not.toHaveBeenCalled();
    expect(click).toHaveBeenCalledTimes(1);

    pointer(node, 'pointerdown', 10, 10);
    pointer(window, 'pointermove', 91, 20);
    pointer(window, 'pointerup', 91, 20);
    activate(1);
    expect(rotate).toHaveBeenCalledTimes(1);
    expect(click).toHaveBeenCalledTimes(1);
    activate(0);
    expect(click).toHaveBeenCalledTimes(2);
  } finally { off(); host.remove(); }
});
