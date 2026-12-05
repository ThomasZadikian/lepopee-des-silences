// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { expect, it, vi } from 'vitest';
import DevToolsLauncher from './DevToolsLauncher.vue';

vi.mock('./DevToolsPanel.vue', () => ({ __esModule: true, default: { template: '<div />' } }));

it('opens a native dialog, stops combat keyboard shortcuts and returns focus on close', async () => {
  const wrapper = mount(DevToolsLauncher, {
    attachTo: document.body,
    props: { runId: 'sandbox-1' },
    global: { stubs: { DevToolsPanel: true } },
  });
  const control = wrapper.get('button');
  const dialog = wrapper.get('dialog');
  const showModal = vi.fn(() => dialog.element.setAttribute('open', ''));
  Object.defineProperty(dialog.element, 'showModal', { value: showModal });
  const bubbled = vi.fn();
  wrapper.element.addEventListener('keydown', bubbled);
  expect(control.attributes('aria-controls')).toBe(dialog.element.id);
  await control.trigger('click');
  await vi.dynamicImportSettled();
  expect(showModal).toHaveBeenCalledOnce();
  expect(control.attributes('aria-expanded')).toBe('true');
  await dialog.trigger('keydown', { key: '1' });
  expect(bubbled).not.toHaveBeenCalled();
  await dialog.trigger('close');
  expect(control.attributes('aria-expanded')).toBe('false');
  expect(document.activeElement).toBe(control.element);
  wrapper.unmount();
});
