// @vitest-environment jsdom
import { describe, expect, it } from 'vitest';
import { mount } from '@vue/test-utils';
import RoomDevToolsWindow from './RoomDevToolsWindow.vue';

function mountWindow(disabled = false, isLoading = false) {
  return mount(RoomDevToolsWindow, { props: { disabled, isLoading } });
}

describe('RoomDevToolsWindow', () => {
  it('emits forcePalaceState with the selected state', async () => {
    const wrapper = mountWindow();
    await wrapper.findAll('select')[0]!.setValue('Enraged');
    const btn = wrapper.findAll('button').find((b) => b.text().includes('Forcer cet état'));
    await btn!.trigger('click');
    expect(wrapper.emitted('forcePalaceState')).toEqual([['Enraged']]);
  });

  it('emits forceClimate with the selected climate', async () => {
    const wrapper = mountWindow();
    await wrapper.findAll('select')[1]!.setValue('Rain');
    const btn = wrapper.findAll('button').find((b) => b.text().includes('Forcer ce climat'));
    await btn!.trigger('click');
    expect(wrapper.emitted('forceClimate')).toEqual([['Rain']]);
  });

  it('previews a weather announcement without forcing the climate', async () => {
    const wrapper = mountWindow();
    try {
      await wrapper.findAll('select')[1]!.setValue('Brume');
      await wrapper.findAll('button').find((button) => button.text() === 'Aperçu de l’annonce')!.trigger('click');
      const dialog = document.body.querySelector('dialog.law-arrival')!;
      expect(dialog.textContent).toContain('Météo du Palais');
      expect(dialog.textContent).toContain('Brume');
      expect(dialog.textContent).toContain('sans effet en jeu');
      expect(wrapper.emitted('forceClimate')).toBeUndefined();
      dialog.dispatchEvent(new Event('cancel', { cancelable: true }));
      await wrapper.vm.$nextTick();
      expect(document.body.querySelector('dialog.law-arrival')).toBeNull();
    } finally {
      wrapper.unmount();
    }
  });

  it('shows all palace states and climates in their selectors', () => {
    const wrapper = mountWindow();
    expect(wrapper.findAll('select')[0]!.findAll('option')).toHaveLength(5);
    expect(wrapper.findAll('select')[1]!.findAll('option')).toHaveLength(10);
    expect(wrapper.findAll('select')[1]!.text()).toContain('Pluie de cendres');
  });
});
