// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { expect, it } from 'vitest';
import PalaceJournalButton from './PalaceJournalButton.vue';

it('opens by click or plain J, but not while typing, locked, or after leaving exploration', async () => {
  const wrapper = mount(PalaceJournalButton, { props: { enabled: true }, attachTo: document.body });
  const input = document.createElement('input');
  document.body.append(input);
  const press = (target: EventTarget, options: KeyboardEventInit = {}) =>
    target.dispatchEvent(new KeyboardEvent('keydown', { key: 'j', bubbles: true, cancelable: true, ...options }));
  try {
    await wrapper.get('button').trigger('click');
    press(window);
    press(input);
    press(window, { ctrlKey: true });
    press(window, { repeat: true });
    expect(wrapper.emitted('open')).toHaveLength(2);
    await wrapper.setProps({ enabled: false });
    expect(wrapper.get('button').attributes('disabled')).toBeDefined();
    press(window);
    expect(wrapper.emitted('open')).toHaveLength(2);
    await wrapper.setProps({ enabled: true });
    wrapper.unmount();
    expect(press(window)).toBe(true);
  } finally { input.remove(); }
});
