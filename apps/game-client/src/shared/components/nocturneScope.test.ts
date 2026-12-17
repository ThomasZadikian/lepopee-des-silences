// @vitest-environment jsdom
import { nextTick } from 'vue';
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import DecisionDiptych from './DecisionDiptych.vue';
import NodeOverlay from './NodeOverlay.vue';
import PalaceMenuScreen from './PalaceMenuScreen.vue';

const callSafeDialogMethods = {
  showModal: { configurable: true, value(this: HTMLDialogElement) { this.setAttribute('open', ''); } },
  close: { configurable: true, value(this: HTMLDialogElement) { this.removeAttribute('open'); } },
};

describe('Nocturne in-run menu theme', () => {
  it('lets an opt-in reach independently mounted dialogue, reward and merchant overlays', async () => {
    for (const size of ['dialogue', 'wide', 'merchant'] as const) {
      const view = mount(NodeOverlay, { props: { size, motion: false, nocturne: true } });
      expect(view.classes()).toContain('nocturne-ui');
      view.unmount();
    }
    const legacy = mount(NodeOverlay, { props: { motion: false } });
    await nextTick();
    expect(legacy.classes()).not.toContain('nocturne-ui');
    expect(legacy.get('.node-overlay__stage').classes()).toContain('carnet-paper');
    legacy.unmount();
  });

  it('opts player sheets and their confirmation in without changing other clients of the same components', () => {
    Object.defineProperties(HTMLDialogElement.prototype, callSafeDialogMethods);
    const sheet = mount(PalaceMenuScreen, { props: { title: 'Équipe', subtitle: 'Le Hall', mode: 'menu', nocturne: true } });
    const enemy = mount(PalaceMenuScreen, { props: { title: 'Ennemi', subtitle: 'Le Hall', mode: 'enemy', nocturne: true } });
    const confirmation = mount(DecisionDiptych, {
      props: { modelValue: true, title: 'Abandonner la traversée ?', nocturne: true },
      global: { stubs: { teleport: true } },
    });
    expect(sheet.classes()).toContain('nocturne-ui');
    expect(enemy.classes()).not.toContain('nocturne-ui');
    expect(confirmation.get('.diptych').classes()).toContain('nocturne-ui');
    for (const view of [sheet, enemy, confirmation]) view.unmount();
  });
});
