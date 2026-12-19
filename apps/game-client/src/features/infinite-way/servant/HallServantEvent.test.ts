// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { EventOutcomeDto } from '../../events/types/eventTypes';
import { HALL_SERVANT_REPORT_ARRIVAL_MS, HALL_SERVANT_REPORT_VANISH_MS } from '../hallServant';
import HallServantEvent from './HallServantEvent.vue';

const line = (speaker: string, text: string) => ({ speaker, text });
const offer = {
  description: 'Un plateau vient de se fendre.',
  requiresPlayerChoice: true,
  narrativeFragments: [line('La servante', 'Une enveloppe ?')],
  choices: [
    { id: 'help', label: 'L’aider discrètement', description: 'Ramasser le plateau' },
    { id: 'watch', label: 'Se taire', isEnabled: false },
    { id: 'pass', label: 'Ignorer la rencontre' },
  ],
} as EventOutcomeDto;

function scene(options: Partial<InstanceType<typeof HallServantEvent>['$props']> = {}) {
  Object.defineProperty(HTMLDialogElement.prototype, 'showModal', {
    configurable: true,
    value(this: HTMLDialogElement) { this.setAttribute('open', ''); },
  });
  return mount(HallServantEvent, {
    attachTo: document.body,
    props: { outcome: offer, result: null, busy: false, motion: true, ...options },
  });
}

afterEach(() => {
  vi.useRealTimers();
  vi.restoreAllMocks();
  document.body.replaceChildren();
});

describe('Le plateau fêlé', () => {
  it('shows remembered recognition and emits only enabled choices', async () => {
    const view = scene({ recognition: 'Cette fois, je le tiens à deux mains.' });
    expect(view.get('dialog').attributes('open')).toBeDefined();
    expect(view.get('blockquote').text()).toContain('Cette fois, je le tiens à deux mains.');
    expect(view.get('footer').text()).toContain('crédités au premier passage');
    await view.findAll('button')[1]!.trigger('click');
    await view.findAll('button')[0]!.trigger('click');
    await view.get('.choice--pass').trigger('click');
    expect(view.emitted('select')).toEqual([['help'], ['pass']]);
    await view.setProps({ busy: true, error: 'Le choix n’a pas été enregistré.' });
    expect(view.findAll('button').every(b => b.attributes('disabled') !== undefined)).toBe(true);
    expect(view.get('[role=alert]').text()).toBe('Le choix n’a pas été enregistré.');
    view.unmount();
  });

  it('resumes a result with account and reserved-run benefits kept separate', async () => {
    const view = scene();
    await view.setProps({
      result: { selectedChoiceId: 'help', message: 'Merci pour le plateau.', narrativeFragments: [line('La servante', 'Merci pour le plateau.')] },
      benefits: { deferredShards: 50, bonusDamagePercent: 2, butlerProtectionPending: false, escortFavorPending: false },
    });
    expect(view.get('blockquote').text()).toBe('Merci pour le plateau.');
    expect(view.find('.result').exists()).toBe(false);
    expect(view.get('footer').text()).toBe('Rencontre résolue');
    expect(view.findAll('.receipt').map(r => r.text())).toEqual([
      'Éclats réservés50 éclats du Palais · crédités à l’arrivée au Palier',
      'Traversée en cours+2 % de dégâts infligés · jusqu’à la fin de la traversée',
      'Mémoire du compteLa servante se souvient de ton aide.',
    ]);
    await view.get('.related').trigger('click');
    await view.get('.next-actions button').trigger('click');
    expect(view.emitted('continue')).toEqual([[true], []]);
    view.unmount();
  });

  it.each([
    [{ deferredShards: 25, bonusDamagePercent: 0, butlerProtectionPending: true, escortFavorPending: false }, 'Indice sur le Majordome'],
    [{ deferredShards: 50, bonusDamagePercent: 2, butlerProtectionPending: false, escortFavorPending: false }, 'Traversée en cours'],
    [{ deferredShards: 0, bonusDamagePercent: 0, butlerProtectionPending: false, escortFavorPending: true }, 'Faveur du Majordome'],
  ])('restores a resolved encounter recap without replaying the animation', (benefits, receipt) => {
    const view = scene({
      outcome: { ...offer, requiresPlayerChoice: false, narrativeFragments: [] },
      benefits,
    });
    expect(view.get('header .line').text()).toBe('Un plateau vient de se fendre.');
    expect(view.findAll('.receipt').map(r => r.get('b').text())).toContain(receipt);
    expect(view.get('footer').text()).toBe('Rencontre résolue');
    expect(view.emitted('reportStage')).toBeUndefined();
    view.unmount();
  });

  it('displays the exact scope of the Majordome clue and does not add a relationship entry', () => {
    const view = scene({ result: { choiceId: 'watch', description: 'Un indice dérobé.', narrativeFragments: [line('La servante', 'Il suffit de rendre ses politesses.')] } });
    expect(view.get('.receipt').text()).toContain('−50 % de dégâts subis de ses attaques lors du prochain affrontement contre lui. Un seul combat.');
    expect(view.get('.result').text()).toBe('Un indice dérobé.');
    expect(view.find('.related').exists()).toBe(false);
    view.unmount();
  });

  it('closes an ignored event without displaying benefits or creating history', () => {
    const view = scene({ result: { choiceId: 'pass' }, outcome: null });
    expect(view.find('.receipt').exists()).toBe(false);
    expect(view.find('.related').exists()).toBe(false);
    expect(view.find('blockquote').exists()).toBe(false);
    view.unmount();
  });

  it('runs the report arrival, dialogue and vanish before releasing the player', async () => {
    vi.useFakeTimers();
    const view = scene();
    await view.setProps({
      result: { choiceId: 'report', narrativeFragments: [line('Le Majordome', 'Que se passe-t-il ?'), line('La servante', 'Rien.')] },
    });
    expect(view.get('[role=status]').text()).toBe('Le Majordome approche…');
    expect(view.find('button').exists()).toBe(false);
    await vi.advanceTimersByTimeAsync(HALL_SERVANT_REPORT_ARRIVAL_MS);
    expect(view.get('blockquote').text()).toContain('Le Majordome · Que se passe-t-il ?');
    await view.get('button').trigger('click');
    expect(view.get('[role=status]').text()).toContain('particules noires');
    expect(view.find('button').exists()).toBe(false);
    await vi.advanceTimersByTimeAsync(HALL_SERVANT_REPORT_VANISH_MS);
    expect(view.get('.speaker').text()).toBe('Le Majordome et la servante');
    expect(view.get('.related').text()).toBe('Journal · Relations');
    expect(view.emitted('reportStage')).toEqual([['arrival'], ['exchange'], ['vanish'], ['done']]);
    view.unmount();
    expect(view.emitted('reportStage')?.at(-1)).toEqual([undefined]);
  });

  it('skips movement but still plays the exchange in reduced-motion mode', async () => {
    vi.useFakeTimers();
    const view = scene({ motion: false });
    await view.setProps({ result: { choiceId: 'report', narrativeFragments: [line('Le Majordome', 'Suivez-moi.')] } });
    expect(view.get('blockquote').text()).toContain('Suivez-moi.');
    await view.get('button').trigger('click');
    expect(view.get('footer').text()).toBe('Rencontre résolue');
    expect(view.emitted('reportStage')).toEqual([['exchange'], ['done']]);
    view.unmount();
  });

  it('cancels the queued report when the player leaves during its arrival', async () => {
    vi.useFakeTimers();
    const view = scene();
    await view.setProps({ result: { choiceId: 'report' } });
    expect(view.emitted('reportStage')).toEqual([['arrival']]);
    view.unmount();
    await vi.advanceTimersByTimeAsync(HALL_SERVANT_REPORT_ARRIVAL_MS);
    expect(view.emitted('reportStage')).toEqual([[undefined]]);
  });
});
