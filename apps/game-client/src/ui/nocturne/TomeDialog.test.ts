// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { defineComponent, ref } from 'vue';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import TomeDialog from './TomeDialog.vue';

const preferences = vi.hoisted(() => ({ allowsPalaceCinematic: vi.fn(() => true) }));
vi.mock('../../features/infinite-way/motionPreference', () => preferences);

function renderBook() {
  const close = vi.fn();
  const host = defineComponent({
    components: { TomeDialog },
    setup: () => ({ page: ref('traits'), tabs: { traits: 'Traits', gear: 'Équipement' }, close }),
    template: '<TomeDialog v-model="page" :tabs="tabs" label="Carnet" @closed="close"><p>{{page}}</p></TomeDialog>',
  });
  const wrapper = mount(host, { attachTo: document.body });
  return { wrapper, dialog: wrapper.get('dialog'), book: wrapper.getComponent(TomeDialog).vm as unknown as { show(): void }, close };
}

const frames: { cancel: ReturnType<typeof vi.fn>; onfinish: (() => void) | null }[] = [];
const animate = vi.fn(() => {
  const frame = { cancel: vi.fn(), onfinish: null as (() => void) | null };
  frames.push(frame);
  return frame;
});

beforeEach(() => {
  frames.length = 0;
  animate.mockClear();
  preferences.allowsPalaceCinematic.mockReturnValue(true);
  Object.defineProperties(HTMLDialogElement.prototype, {
    showModal: { configurable: true, value(this: HTMLDialogElement) { this.open = true; } },
    close: { configurable: true, value(this: HTMLDialogElement) {
      this.open = false;
      this.dispatchEvent(new Event('close'));
    } },
  });
  Object.defineProperty(Element.prototype, 'animate', { configurable: true, value: animate });
});
afterEach(() => {
  Reflect.deleteProperty(Element.prototype, 'animate');
  Reflect.deleteProperty(HTMLDialogElement.prototype, 'showModal');
  Reflect.deleteProperty(HTMLDialogElement.prototype, 'close');
});

it('cancels the old page flip, keeps keyboard focus, and waits for closing before disposing the dialog', async () => {
  const { wrapper, dialog, book, close } = renderBook();
  book.show();
  expect(dialog.attributes('data-motion')).toBe('open');
  book.show();
  expect(frames).toHaveLength(3);
  const old = frames[1]!;
  const tabs = dialog.get('nav').findAll('button');
  await tabs[1]!.trigger('click');
  expect(old.cancel).toHaveBeenCalledOnce();
  old.onfinish?.();
  expect(dialog.attributes('data-motion')).toBe('next');
  await tabs[1]!.trigger('keydown', { key: 'ArrowLeft' });
  expect(dialog.attributes('data-motion')).toBe('previous');
  expect(tabs[0]!.attributes('aria-current')).toBe('page');
  expect(document.activeElement).toBe(tabs[0]!.element);
  await dialog.trigger('cancel');
  expect(dialog.attributes('data-motion')).toBe('close');
  expect(dialog.attributes('open')).toBeDefined();
  await tabs[1]!.trigger('click');
  expect(tabs[0]!.attributes('aria-current')).toBe('page');
  frames.at(-2)!.onfinish?.();
  expect(dialog.attributes('open')).toBeUndefined();
  expect(dialog.attributes('data-motion')).toBeUndefined();
  expect(close).toHaveBeenCalledOnce();
  wrapper.unmount();
});

it('opens and closes without animation when reduced motion is requested', async () => {
  preferences.allowsPalaceCinematic.mockReturnValue(false);
  const { wrapper, dialog, book, close } = renderBook();
  book.show();
  expect(dialog.attributes('open')).toBeDefined();
  expect(dialog.attributes('data-motion')).toBeUndefined();
  await dialog.get('[aria-label="Fermer le carnet"]').trigger('click');
  expect(dialog.attributes('open')).toBeUndefined();
  expect(close).toHaveBeenCalledOnce();
  expect(animate).not.toHaveBeenCalled();
  wrapper.unmount();
});
