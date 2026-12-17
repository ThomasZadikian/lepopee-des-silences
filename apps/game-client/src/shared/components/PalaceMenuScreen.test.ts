// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it, vi } from 'vitest';
import PalaceMenuScreen from './PalaceMenuScreen.vue';

describe('PalaceMenuScreen', () => {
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
    const view = mount(PalaceMenuScreen, { props: { mode: 'menu', title: 'Besace', subtitle: 'Le Palais', screenKey: 'besace' }, attachTo: document.body });
    try {
      expect(modal).toHaveBeenCalledOnce();
      await view.get('button[autofocus]').trigger('click');
      expect(view.emitted('close')).toHaveLength(1);
      view.get<HTMLButtonElement>('button[autofocus]').element.focus();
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

  it('keeps content usable during a single decorative transition and handles Escape once', async () => {
    const view = mount(PalaceMenuScreen, {
      props: { mode: 'menu', title: 'Besace', subtitle: 'Le Palais', screenKey: 'besace', motion: true },
      slots: { default: '<button data-test="content">Lire l’objet</button>' },
    });
    const first = view.get('[data-menu-reveal="besace"]').element;
    expect(first.getAttribute('aria-hidden')).toBe('true');
    const content = view.get('[data-test="content"]').element;
    await view.setProps({ title: 'Lois', screenKey: 'laws' });
    expect(view.get('[data-menu-reveal="laws"]').element).not.toBe(first);
    expect(view.get('[data-test="content"]').element).toBe(content);
    await view.setProps({ motion: false });
    expect(view.find('[data-menu-reveal]').exists()).toBe(false);
    await view.get('dialog').trigger('keydown', { key: 'Escape', repeat: true });
    expect(view.emitted('close')).toBeUndefined();
    await view.get('dialog').trigger('keydown', { key: 'Escape' });
    expect(view.emitted('close')).toHaveLength(1);
    view.unmount();
  });
});
