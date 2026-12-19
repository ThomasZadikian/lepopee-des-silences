// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { expect, it } from 'vitest';
import MapDisclosure from './MapDisclosure.vue';

it('keeps controls available, folds them only for the diorama and closes on Escape or an outside press', async () => {
  const view = mount(MapDisclosure, {
    attachTo: document.body, props: { active: false },
    slots: { label: 'Menu', default: '<button>Historique</button>' },
  });
  try {
    expect(view.find('summary').exists()).toBe(false);
    expect(view.get('button').text()).toBe('Historique');
    await view.setProps({ active: true });
    const details = view.get('details');
    const summary = view.get('summary');
    details.element.open = true;
    await details.trigger('toggle');
    await view.get('button').trigger('pointerdown');
    expect(details.element.open).toBe(true);
    await view.get('button').trigger('keydown', { key: 'Escape' });
    expect(details.element.open).toBe(false);
    expect(document.activeElement).toBe(summary.element);
    details.element.open = true;
    await details.trigger('toggle');
    document.body.dispatchEvent(new Event('pointerdown'));
    expect(details.element.open).toBe(false);
    await view.setProps({ active: false });
    expect(view.get('button').text()).toBe('Historique');
  } finally { view.unmount(); }
});
