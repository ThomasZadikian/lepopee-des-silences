// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import HallSideBattle from './HallSideBattle.vue';

const scene = vi.hoisted(() => ({ update: vi.fn(), dispose: vi.fn() }));
const setupScene = vi.hoisted(() => vi.fn((_host: HTMLElement, _fallback: () => void, _project: (p: Record<string, { x: number; y: number; feet: number }>) => void) => scene));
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
      const button = view.findAll('button').find(candidate => candidate.text().replace(/^‹\s*/, '').replace(/^\d\s+/, '') === label);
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
    expect(view.get('.actions').text()).toContain('Tour : Le Veilleur');
    await vi.runAllTimersAsync();
    expect(view.get('.order').text()).toContain('Round 2');
    expect(view.get('.log').text()).toContain('−3 PV (couvert)');
    await click('Retour au graphe');
    expect(view.emitted('close')).toHaveLength(1);
    view.unmount();
    expect(scene.dispose).toHaveBeenCalledOnce();
  });

  it('previews cover by keyboard, anchors the warning to the actors and confirms the focused target', async () => {
    const view = mount(HallSideBattle, { props: { motion: false }, attachTo: document.body });
    await vi.dynamicImportSettled();
    setupScene.mock.calls[0]![2]({ watcher: { x: 80, y: 30, feet: 70 }, scribe: { x: 20, y: 45, feet: 70 } });
    await flushPromises();
    expect(view.get('.trajectory-light').attributes('d')).toMatch(/^M 78 38.*22 50$/);
    await view.get('dialog').trigger('keydown', { key: '1' });
    await view.get('[data-primary]').trigger('click');
    await view.get('dialog').trigger('keydown', { key: '2' });
    expect(view.get('.intent strong').text()).toContain('20 → 6');
    expect(view.get('.ground-ring.protected').exists()).toBe(true);
    expect(document.activeElement?.textContent?.trim()).toBe('Cibler : La Scribe');
    await view.get('[data-primary]').trigger('click');
    expect(view.get('.log').text()).toContain('couvre La Scribe');
    view.unmount();
  });

  it('keeps combat playable after WebGL loss and cancels pending turns on unmount', async () => {
    const view = mount(HallSideBattle, { props: { motion: false } });
    await vi.dynamicImportSettled();
    setupScene.mock.calls[0]![1]();
    await flushPromises();
    expect(view.get('.stage').attributes('data-renderer')).toBe('flat');
    expect(view.findAll('.silhouette')).toHaveLength(4);
    vi.useFakeTimers();
    for (let i = 0; i < 3; i++)
      await view.findAll('button').find(b => b.text().endsWith('Attendre'))!.trigger('click');
    expect(vi.getTimerCount()).toBe(1);
    view.unmount();
    expect(vi.getTimerCount()).toBe(0);
  });
});
