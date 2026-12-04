// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import HallSideBattle from './HallSideBattle.vue';

const scene = vi.hoisted(() => ({ update: vi.fn(), setFormation: vi.fn(), setUnavailable: vi.fn(), dispose: vi.fn() }));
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
    expect(view.get('.intent').text()).toContain('Le Pèlerin');
    const click = async (label: string) => {
      const button = view.findAll('button').find(candidate => candidate.text().replace(/^‹\s*/, '').replace(/^\d\s+/, '').replace(/\s*›$/, '') === label);
      expect(button).toBeDefined();
      await button!.trigger('click');
    };
    vi.useFakeTimers();
    await click('Attaquer');
    await click('Cibler : Le Veilleur');
    await click('Couvrir');
    await click('Cibler : Le Pèlerin');
    await click('Briser l’élan');
    await click('Cibler : Le Veilleur');
    expect(view.get('.turn-heading strong').text()).toBe('L’Arpenteuse');
    await click('Attendre');
    expect(view.get('.actions').text()).toContain('Le Veilleur');
    expect(view.get('.enemy-options .locked').text()).toContain('Frappe entravée');
    await vi.advanceTimersByTimeAsync(899);
    expect(view.get('.enemy-choice').text()).toContain('Le Pèlerin');
    await vi.advanceTimersByTimeAsync(1);
    expect(view.get('.log').text()).toContain('−3 PV (couvert)');
    expect(view.get('.turn-heading strong').text()).toBe('L’Éclat d’argile');
    await vi.advanceTimersByTimeAsync(900);
    expect(view.get('.turn-heading strong').text()).toBe('Le Masque creux');
    expect(view.get('.enemy-options .locked').text()).toContain('Écho creux');
    await vi.advanceTimersByTimeAsync(900);
    expect(view.get('.order').text()).toContain('Round 2');
    await click('Retour au graphe');
    expect(view.emitted('close')).toHaveLength(1);
    view.unmount();
    expect(scene.dispose).toHaveBeenCalledOnce();
  });

  it('previews cover by keyboard, anchors the warning to the actors and confirms the focused target', async () => {
    const view = mount(HallSideBattle, { props: { motion: false }, attachTo: document.body });
    await vi.dynamicImportSettled();
    setupScene.mock.calls[0]![2]({ watcher: { x: 80, y: 30, feet: 70 }, pilgrim: { x: 20, y: 45, feet: 70 } });
    await flushPromises();
    expect(view.get('.trajectory-light').attributes('d')).toMatch(/^M 78 38.*22 50$/);
    await view.get('dialog').trigger('keydown', { key: '1' });
    await view.get('[data-primary]').trigger('click');
    await view.get('dialog').trigger('keydown', { key: '2' });
    expect(view.get('.intent strong').text()).toContain('20 → 6');
    expect(view.get('.ground-ring.protected').exists()).toBe(true);
    expect(document.activeElement?.textContent?.trim()).toBe('Cibler : Le Pèlerin');
    await view.get('[data-primary]').trigger('click');
    expect(view.get('.log').text()).toContain('couvre Le Pèlerin');
    view.unmount();
  });

  it('clicks only valid fighters on the stage, previews cover and respects the motion toggle', async () => {
    const view = mount(HallSideBattle, { props: { motion: true } });
    await vi.dynamicImportSettled();
    expect(view.find('[data-stage-target]').exists()).toBe(false);
    await view.get('.turn-buttons button.strike').trigger('click');
    expect(view.findAll('[data-stage-target]').map(t => t.attributes('data-stage-target'))).toEqual(['watcher', 'clay', 'mask']);
    await view.get('[data-stage-target="mask"]').trigger('pointerenter');
    expect(view.get('.intent strong').text()).toContain('9');
    expect(view.get('.intent').text()).toContain('Le Masque creux → Le Pèlerin');
    await view.get('[data-stage-target="watcher"]').trigger('click');
    expect(view.get('.impact.strike').text()).toBe('−12');
    await view.get('.impact').trigger('animationend');
    expect(view.find('.impact').exists()).toBe(false);
    await view.get('.turn-buttons button.cover').trigger('click');
    expect(view.find('[data-stage-target="watcher"]').exists()).toBe(false);
    await view.get('[data-stage-target="guardian"]').trigger('pointerenter');
    expect(view.get('.intent strong').text()).not.toContain('→');
    await view.get('[data-stage-target="pilgrim"]').trigger('pointerenter');
    expect(view.get('.intent strong').text()).toContain('20 → 6');
    await view.get('[data-stage-target="pilgrim"]').trigger('click');
    expect(view.get('.impact.cover').text()).toBe('⬡');
    expect(view.get('.log').text()).toContain('couvre Le Pèlerin');
    await view.get('.top-controls [aria-pressed]').trigger('click');
    expect(view.find('.impact').exists()).toBe(false);
    expect(view.get('dialog').classes()).toContain('still');
    await view.get('.turn-buttons button.interrupt').trigger('click');
    await view.get('[data-stage-target="watcher"]').trigger('click');
    expect(view.find('.impact').exists()).toBe(false);
    view.unmount();
  });

  it('describes the hovered command without selecting it, and dismisses the tooltip before closing', async () => {
    const view = mount(HallSideBattle, { props: { motion: false } });
    await vi.dynamicImportSettled();
    view.get('dialog').element.setAttribute('open', '');
    const [attack, wait] = view.findAll('.command-row');
    const tip = () => attack!.get('[role="tooltip"]');
    expect((tip().element as HTMLElement).style.display).toBe('none');
    await attack!.trigger('pointerenter');
    expect((tip().element as HTMLElement).style.display).not.toBe('none');
    expect(attack!.get('button').attributes('aria-describedby')).toBe(tip().attributes('id'));
    expect(tip().text()).toContain('12 dégâts');
    expect(view.find('.targets').exists()).toBe(false);
    await view.get('dialog').trigger('cancel');
    expect((tip().element as HTMLElement).style.display).toBe('none');
    expect(view.emitted('close')).toBeUndefined();
    await attack!.trigger('pointerleave');
    await wait!.trigger('pointerenter');
    expect(wait!.get('[role="tooltip"]').text()).toContain('sans effectuer d’action');
    await wait!.get('button').trigger('click');
    expect(view.get('.turn-heading strong').text()).toBe('La Sentinelle');
    const cover = view.get('button.cover').element.parentElement!;
    expect(cover.querySelector('[role="tooltip"]')?.textContent).toContain('30 %');
    expect(view.findAll('[role="tooltip"]').every(tooltip => (tooltip.element as HTMLElement).style.display === 'none')).toBe(true);
    view.unmount();
  });

  it('moves the active indicator and lets the enemy browse then confirm without player input', async () => {
    const view = mount(HallSideBattle, { props: { motion: true } });
    await vi.dynamicImportSettled();
    expect(scene.update.mock.calls[0]?.[1]).toBe(true);
    expect(view.get('.turn-menu').attributes('style')).toContain('--actor-x');
    expect(view.findAll('.turn-light')).toHaveLength(1);
    vi.useFakeTimers();
    for (let i = 0; i < 4; i++)
      await view.get('.turn-buttons button.pass').trigger('click');
    expect(view.get('.turn-light').classes()).toContain('enemy-light');
    expect(view.get('.enemy-options .scanning').text()).toContain('Frappe sur la garde');
    expect(view.find('.enemy-options .locked').exists()).toBe(false);
    expect(view.find('.turn-menu button').exists()).toBe(false);
    await view.get('dialog').trigger('keydown', { key: '3' });
    await vi.advanceTimersByTimeAsync(499);
    expect(view.get('.enemy-options .scanning').text()).toContain('Frappe sur la garde');
    await vi.advanceTimersByTimeAsync(1);
    expect(view.get('.enemy-options .scanning').text()).toContain('Frappe entravée');
    await vi.advanceTimersByTimeAsync(500);
    expect(view.get('.enemy-options .locked').text()).toContain('Balayage');
    expect(view.get('.enemy-choice').text()).toContain('Le Pèlerin');
    await vi.advanceTimersByTimeAsync(899);
    expect(view.get('.enemy-options .locked').text()).toContain('Balayage');
    expect(view.get('.turn-heading strong').text()).toBe('Le Veilleur');
    await vi.advanceTimersByTimeAsync(1);
    expect(view.get('.turn-heading strong').text()).toBe('L’Éclat d’argile');
    expect(view.get('.log').text()).toContain('−20 PV');
    expect(view.get('.enemy-options .scanning').text()).toContain('Choc sur la garde');
    view.unmount();
  });

  it('spends a turn on a rank change and greys unavailable skins in either renderer', async () => {
    const view = mount(HallSideBattle, { props: { motion: false } });
    await vi.dynamicImportSettled();
    await view.get('dialog').trigger('keydown', { key: '4' });
    expect(view.get('.rank-menu button:disabled').text()).toContain('Avant');
    await view.findAll('.rank-menu button').find(button => button.text() === 'Arrière')!.trigger('click');
    expect(view.get('.fighter.pilgrim [data-rank]').text()).toBe('Arrière');
    expect(view.get('.turn-heading strong').text()).toBe('La Sentinelle');
    await view.get('.turn-buttons button.pass').trigger('click');
    await view.get('.turn-buttons button.strike').trigger('click');
    expect(scene.setUnavailable).toHaveBeenLastCalledWith(['watcher', 'mask']);
    expect(view.findAll('[data-stage-target]').map(t => t.attributes('data-stage-target'))).toEqual(['clay']);
    expect(view.get('.range-note').text()).toContain('hors de portée');
    setupScene.mock.calls[0]![1]();
    await flushPromises();
    expect(view.findAll('.silhouette.unreachable')).toHaveLength(2);
    await view.get('.turn-buttons button.interrupt').trigger('click');
    expect(view.findAll('.silhouette.unreachable')).toHaveLength(0);
    expect(view.findAll('[data-stage-target]')).toHaveLength(3);
    view.unmount();
  });

  it('switches the formation without replaying the turn and retains it in the fallback', async () => {
    const view = mount(HallSideBattle, { props: { motion: false } });
    await vi.dynamicImportSettled();
    await view.get('.turn-buttons button.strike').trigger('click');
    const before = view.get('[data-stage-target="watcher"]').attributes('style');
    expect(view.get('select[aria-label="Placement ennemi"]').element.value).toBe('depth');
    await view.get('select[aria-label="Placement ennemi"]').setValue('diagonal');
    expect(scene.setFormation).toHaveBeenCalledWith('diagonal');
    expect(scene.update).toHaveBeenCalledOnce();
    expect(view.get('.turn-heading strong').text()).toBe('Le Pèlerin');
    expect(view.get('[data-stage-target="watcher"]').attributes('style')).not.toBe(before);
    setupScene.mock.calls[0]![1]();
    await flushPromises();
    expect(view.find('.silhouette.watcher').exists()).toBe(true);
    await view.get('[data-stage-target="watcher"]').trigger('click');
    expect(view.get('.log').text()).toContain('−12 PV');
    view.unmount();
  });

  it('keeps combat playable after WebGL loss and cancels pending turns on unmount', async () => {
    const view = mount(HallSideBattle, { props: { motion: false } });
    await vi.dynamicImportSettled();
    setupScene.mock.calls[0]![1]();
    await flushPromises();
    expect(view.get('.stage').attributes('data-renderer')).toBe('flat');
    expect(view.findAll('.silhouette')).toHaveLength(7);
    vi.useFakeTimers();
    for (let i = 0; i < 4; i++)
      await view.findAll('button').find(b => b.text().endsWith('Attendre'))!.trigger('click');
    expect(vi.getTimerCount()).toBe(1);
    view.unmount();
    expect(vi.getTimerCount()).toBe(0);
  });
});
