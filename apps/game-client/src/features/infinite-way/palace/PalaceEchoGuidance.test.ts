// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import PalaceEcho from './PalaceEcho.vue';
import PalaceVision from './PalaceVision.vue';
import type { PalaceView } from './palaceLife';

const view: PalaceView = {
  version: 2, theme: 'deuil', name: 'Deuil', nuance: 'Lys du seuil', intensity: 3,
  notice: 'Cortège', activity: 'Le domestique attend', history: ['Premier souvenir', 'Dernier souvenir  /  Et sa suite'],
  traces: ['butler', 'lily', 'anomaly'],
  offers: [
    { id: 'start', title: 'Les fleurs', hint: 'Confier le ruban', choices: [{ id: 'accept', label: 'Aider' }] },
    { id: 'witness', title: 'Le témoin', choices: [{ id: 'look', label: 'Écouter' }] },
  ],
};

describe('L’Écho du Palais', () => {
  beforeEach(() => {
    localStorage.clear();
    sessionStorage.clear();
    Object.defineProperties(HTMLDialogElement.prototype, {
      showModal: { configurable: true, value(this: HTMLDialogElement) { this.setAttribute('open', ''); } },
      close: { configurable: true, writable: true, value(this: HTMLDialogElement) {
        this.removeAttribute('open');
        this.dispatchEvent(new Event('close'));
      } },
    });
  });
  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it('updates guidance in the open encounter after the server confirms the choice', async () => {
    const wrapper = mount(PalaceEcho, { props: {
      view, instance: 'hall', traversal: 'run-1', revision: 1,
      members: [{ displayName: 'Mané', isDefeated: false }, { displayName: 'Thomas', isDefeated: true }],
      motion: false, loading: false, blocked: false,
    }, global: { stubs: { teleport: true } } });
    try {
      const close = vi.spyOn(HTMLDialogElement.prototype, 'close');
      await wrapper.get('.echo-trigger').trigger('click');
      expect(wrapper.get('.echo-trigger').attributes('aria-label')).toContain('2 interactions disponibles');
      expect(wrapper.findAll('.hero')).toHaveLength(1);
      expect(wrapper.text()).toContain('Un domestique ramasse le tissu');
      expect(wrapper.text()).toContain('Un lys témoigne');
      expect(wrapper.get('.vision').classes()).toContain('deuil');
      expect(wrapper.findAll('ol li')[0]!.text()).toBe('Dernier souvenirEt sa suite');
      expect(wrapper.findAll('section .echo-offer-hint').map(e => e.text())).toEqual(['Confier le ruban']);
      expect(wrapper.find('.echo-next-step').exists()).toBe(false);
      const scroll = vi.fn();
      Object.defineProperty(HTMLElement.prototype, 'scrollIntoView', { configurable: true, value: scroll });
      await wrapper.findAll('section button')[0]!.trigger('click');
      expect(wrapper.emitted('decide')).toEqual([['start', 'accept', expect.any(String)]]);
      await wrapper.setProps({ loading: true });
      expect(wrapper.get('section').attributes('aria-busy')).toBe('true');
      await wrapper.setProps({
        loading: false, revision: 2,
        view: { ...view, offers: [], nextStep: 'Déposer le ruban au feu.', lastInteraction: 'Le ruban a été confié.' },
      });
      expect(wrapper.get('.echo-next-step').text()).toContain('Déposer le ruban au feu.');
      expect(wrapper.get('.echo-last-interaction').text()).toContain('Le ruban a été confié.');
      expect(scroll).toHaveBeenCalledOnce();
      await wrapper.setProps({ blocked: true });
      expect(close).toHaveBeenCalledOnce();
      expect(wrapper.get('.echo-trigger').attributes('aria-expanded')).toBe('false');
      expect(wrapper.get('.echo-trigger').attributes('disabled')).toBeDefined();
    } finally { wrapper.unmount(); }
  });

  it('poses the visible companions only with motion enabled, and stores the quiet preference', async () => {
    vi.useFakeTimers();
    vi.stubGlobal('matchMedia', vi.fn(() => ({ matches: false })));
    vi.spyOn(document, 'hidden', 'get').mockReturnValue(false);
    const wrapper = mount(PalaceEcho, { props: {
      view: { ...view, theme: 'fete', nuance: null, offers: [], traces: [], history: [] },
      instance: 'palier', revision: 1, members: [{ displayName: 'Le Porteur', isDefeated: false }],
      motion: true, loading: false, blocked: false,
    }, global: { stubs: { teleport: true } } });
    try {
      await wrapper.get('.echo-trigger').trigger('click');
      expect((wrapper.get('.hero').element as HTMLElement).style.backgroundPosition).toBe('0% 0%');
      await vi.advanceTimersByTimeAsync(750);
      expect((wrapper.get('.hero').element as HTMLElement).style.backgroundPosition).not.toBe('0% 0%');
      await wrapper.setProps({ motion: false });
      expect((wrapper.get('.hero').element as HTMLElement).style.backgroundPosition).toBe('0% 0%');
      await wrapper.get('input[type=checkbox]').setValue(true);
      expect(localStorage.getItem('iw.palace.quiet')).toBe('true');
      await wrapper.get('header button').trigger('click');
      await wrapper.get('.echo-trigger').trigger('click');
      expect((wrapper.get('input[type=checkbox]').element as HTMLInputElement).checked).toBe(true);
    } finally { wrapper.unmount(); }
  });
});

describe('visuels des états du Palais', () => {
  it.each([
    ['ordinaire', 1, 0], ['deuil', 5, 4], ['fete', 3, 0], ['melancolique', 2, 0],
    ['hostile', 1, 0], ['assoupi', 1, 0], ['curieux', 1, 0], ['bienveillant', 1, 0], ['oublie', 1, 0],
  ] as const)('uses the artwork composed for %s rather than generic residents', (theme, figures, seated) => {
    const wrapper = mount(PalaceVision, { props: { theme, motion: false } });
    expect(wrapper.findAll('i')).toHaveLength(figures);
    expect(wrapper.findAll('.seat')).toHaveLength(seated);
    expect(wrapper.attributes('aria-hidden')).toBe('true');
    expect(wrapper.classes()).not.toContain('playing');
  });
});
