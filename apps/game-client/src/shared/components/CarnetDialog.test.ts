// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it, vi } from 'vitest';
import CarnetDialog from './CarnetDialog.vue';

describe('CarnetDialog', () => {
  it('uses the native modal when available and restores focus on its opener', async () => {
    const opener = document.createElement('button');
    document.body.append(opener);
    opener.focus();
    const prototype = HTMLDialogElement.prototype;
    const methods = Object.getOwnPropertyDescriptors(prototype);
    const modal = vi.fn();
    const close = vi.fn();
    Object.defineProperties(prototype, {
      showModal: { configurable: true, value: modal },
      close: { configurable: true, value: close },
    });
    const view = mount(CarnetDialog, { props: { label: 'Carnet' }, attachTo: document.body });
    try {
      expect(modal).toHaveBeenCalledOnce();
      await view.get('.carnet-close').trigger('click');
      expect(view.emitted('close')).toHaveLength(1);
      view.get<HTMLButtonElement>('.carnet-close').element.focus();
    } finally {
      view.unmount();
      for (const method of ['showModal', 'close'] as const) {
        if (methods[method]) Object.defineProperty(prototype, method, methods[method]);
        else Reflect.deleteProperty(prototype, method);
      }
    }
    expect(document.activeElement).toBe(opener);
    opener.remove();
  });

  it('ignores a click inside the dialog and accepts native Escape or a click outside', async () => {
    const view = mount(CarnetDialog, { props: { label: 'Carnet' }, slots: { default: '<p>La carte reste ouverte.</p>' } });
    vi.spyOn(view.get('dialog').element, 'getBoundingClientRect').mockReturnValue(
      DOMRect.fromRect({ x: 100, y: 80, width: 580, height: 440 }),
    );
    await view.get('p').trigger('click', { clientX: 120, clientY: 100 });
    await view.get('dialog').trigger('click', { clientX: 120, clientY: 100 });
    expect(view.emitted('close')).toBeUndefined();
    await view.get('dialog').trigger('click', { clientX: 40, clientY: 40 });
    await view.get('dialog').trigger('cancel');
    expect(view.emitted('close')).toHaveLength(2);
    view.unmount();
  });
});
