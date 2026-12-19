// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import type { PalaceRelationshipFact } from '../../party/types/playerTypes';
import PalaceRelationshipsPanel from './PalaceRelationshipsPanel.vue';

const help = {
  npcKey: 'servant', choice: 'help', occurredAtUtc: '2026-12-10T12:00:00Z', runId: 'later',
} satisfies PalaceRelationshipFact;
const report = {
  npcKey: 'servant', choice: 'report', occurredAtUtc: null, runId: 'earlier',
  source: 'historical', sourceRunStartedAtUtc: '2026-12-09T12:00:00Z',
} satisfies PalaceRelationshipFact;

describe('Journal · Relations', () => {
  it('distinguishes loading, unreadable history and never having met a person', async () => {
    const view = mount(PalaceRelationshipsPanel, { props: { facts: [], loading: true } });
    expect(view.get('[role=status]').text()).toContain('remontent');
    expect(view.find('button').exists()).toBe(false);
    await view.setProps({ loading: false, error: 'Le compte ne répond pas.' });
    expect(view.get('[role=alert]').text()).toBe('Le compte ne répond pas.');
    expect(view.get('[role=status]').text()).toContain('ne sont pas disponibles');
    await view.setProps({ error: null });
    expect(view.get('[role=status]').text()).toContain('Aucun souvenir partagé');
  });

  it('keeps facts distinct from attitude and lets the player follow a bidirectional relation', async () => {
    const view = mount(PalaceRelationshipsPanel, { props: { facts: [report, help] } });
    expect(view.get('h3').text()).toBe('La servante');
    expect(view.get('.attitude').text()).toBe('Reconnaissante, mais prudente');
    expect(view.findAll('li').map(li => li.text())).toEqual([
      'Tu l’as aidée à ramasser sans révéler l’enveloppe.Hall du Palais · 10 déc. 2026',
      'Tu as signalé l’incident au Majordome.Hall du Palais · Ancienne traversée',
    ]);
    await view.get('.link').trigger('click');
    expect(view.get('h3').text()).toBe('Le Majordome');
    expect(view.get('[aria-pressed=true]').text()).toContain('Le Majordome');
    expect(view.findAll('li').map(li => li.text())).toEqual(['Tu lui as signalé l’incident du plateau.Hall du Palais · Ancienne traversée']);
    await view.get('.link').trigger('click');
    expect(view.get('h3').text()).toBe('La servante');
    await view.findAll('.person')[1]!.trigger('click');
    await view.setProps({ facts: [help] });
    expect(view.get('h3').text()).toBe('La servante');
    expect(view.find('.link').exists()).toBe(false);
  });

  it('can show an undated recorded fact without inventing a date', () => {
    const view = mount(PalaceRelationshipsPanel, {
      props: { facts: [{ ...help, occurredAtUtc: null }, { ...help, runId: 'broken-date', occurredAtUtc: 'invalid' }] },
    });
    expect(view.findAll('li small').map(li => li.text())).toEqual(['Hall du Palais', 'Hall du Palais']);
  });
});
