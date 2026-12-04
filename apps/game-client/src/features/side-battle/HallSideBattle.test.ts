// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import HallSideBattle from './HallSideBattle.vue';

const scene = vi.hoisted(() => ({ update: vi.fn(), dispose: vi.fn() }));
const setupScene = vi.hoisted(() => vi.fn((_host: HTMLElement, _fallback: () => void) => scene));
vi.mock('./scene', () => ({ createSideBattleScene: setupScene }));

describe('prototype de combat du Hall', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    Object.defineProperties(HTMLDialogElement.prototype, {
      showModal: { configurable: true, value: vi.fn() },
      close: { configurable: true, value: vi.fn() },
    });
  });
  afterEach(() => {
    Reflect.deleteProperty(HTMLDialogElement.prototype, 'showModal');
    Reflect.deleteProperty(HTMLDialogElement.prototype, 'close');
    vi.useRealTimers();
  });

  it('lets the group choose targets, plays the enemy turn, then returns', async () => {
    const view = mount(HallSideBattle, { props: { motion: false } });
    await vi.dynamicImportSettled();
    expect(view.get('.stage').attributes('data-renderer')).toBe('three');
    expect(view.get('.intent').text()).toContain('La Scribe');
    const click = async (label: string) => {
      const button = view.findAll('button').find(candidate => candidate.text() === label);
      expect(button).toBeDefined();
      await button!.trigger('click');
    };
    vi.useFakeTimers();
    await click('Attaquer');
    await click('Cibler : Le Veilleur');
    await click('Couvrir');
    await click('Cibler : La Scribe');
    await click('Briser l’élan');
    await click('Cibler : Le Veilleur');
    expect(view.get('.actions').text()).toContain('Au tour de Le Veilleur');
    await vi.runAllTimersAsync();
    expect(view.get('.order').text()).toContain('Round 2');
    expect(view.get('.log').text()).toContain('−3 PV (couvert)');
    await click('Retour au graphe');
    expect(view.emitted('close')).toHaveLength(1);
    view.unmount();
    expect(scene.dispose).toHaveBeenCalledOnce();
  });

  it('keeps combat playable after WebGL loss and cancels pending turns on unmount', async () => {
    const view = mount(HallSideBattle, { props: { motion: false } });
    await vi.dynamicImportSettled();
    setupScene.mock.calls[0]![1]();
    await flushPromises();
    expect(view.get('.stage').attributes('data-renderer')).toBe('flat');
    expect(view.findAll('.silhouettes svg')).toHaveLength(4);
    vi.useFakeTimers();
    for (let i = 0; i < 3; i++)
      await view.findAll('button').find(b => b.text() === 'Attendre')!.trigger('click');
    expect(vi.getTimerCount()).toBe(1);
    view.unmount();
    expect(vi.getTimerCount()).toBe(0);
  });
});
