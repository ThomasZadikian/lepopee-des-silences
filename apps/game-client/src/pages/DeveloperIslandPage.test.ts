// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import DeveloperIslandPage from './DeveloperIslandPage.vue';
import { useEmotionalRegisterCatalog } from '../features/emotional-registers/store';

const getAvailability = vi.hoisted(() => vi.fn());
vi.mock('../features/runs/api/traversalAvailability', () => ({ getTraversalAvailability: getAvailability }));

const router = { replace: vi.fn() };
const stubs = {
  LivingWalls: true,
  SessionMenu: true,
  RouterLink: {
    props: ['to'],
    template: '<a :data-route="to.name"><slot /></a>',
  },
};
const runStore = {
  findDeveloperSandbox: vi.fn(),
  resetDeveloperSandbox: vi.fn(),
  currentRun: { id: 'sandbox-1' } as { id: string } | null,
  runActionError: null as string | null,
  error: null as string | null,
};

vi.mock('vue-router', () => ({ useRouter: () => router }));
vi.mock('../features/runs/stores/runStore', () => ({ useRunStore: () => runStore }));

describe('DeveloperIslandPage', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    getAvailability.mockResolvedValue({ enabled: true, message: null });
    runStore.currentRun = { id: 'sandbox-1' };
    runStore.runActionError = null;
    runStore.error = null;
  });

  it('does not open or reset the sandbox while traversals are suspended', async () => {
    getAvailability.mockResolvedValue({ enabled: false, message: 'Traversées suspendues.' });
    const wrapper = mount(DeveloperIslandPage, { global: { stubs } });
    await flushPromises();

    expect(wrapper.get('[role="status"]').text()).toBe('Traversées suspendues.');
    expect(wrapper.find('[data-testid="reset-sandbox"]').exists()).toBe(false);
    expect(runStore.findDeveloperSandbox).not.toHaveBeenCalled();
    expect(runStore.resetDeveloperSandbox).not.toHaveBeenCalled();
  });

  it('starts a catalog-free combat test while ordinary traversals remain suspended', async () => {
    getAvailability.mockResolvedValue({
      enabled: false, developerTrainingEnabled: true, message: 'Traversées suspendues.',
    });
    runStore.currentRun = null;
    runStore.resetDeveloperSandbox.mockImplementationOnce(async () => {
      runStore.currentRun = { id: 'formation-1' };
    });
    const wrapper = mount(DeveloperIslandPage, { global: { stubs } });
    await flushPromises();

    expect(runStore.findDeveloperSandbox).toHaveBeenCalledOnce();
    expect(wrapper.text()).toContain('sans équipement');
    expect(wrapper.get('[data-testid="reset-sandbox"]').text()).toBe('Démarrer un combat de test');
    await wrapper.get('select').setValue('ranged');
    await wrapper.get('[data-testid="reset-sandbox"]').trigger('click');
    await flushPromises();

    expect(runStore.resetDeveloperSandbox).toHaveBeenCalledWith('ranged');
    expect(router.replace).toHaveBeenCalledWith('/run/formation-1');
  });

  it('starts the Mannequin with one chosen branch and level, or only the innate at level one', async () => {
    getAvailability.mockResolvedValue({ enabled: false, developerTrainingEnabled: true });
    runStore.currentRun = null;
    const wrapper = mount(DeveloperIslandPage, { global: { stubs } });
    await flushPromises();

    await wrapper.get('select').setValue('dummy');
    expect(wrapper.find('[data-dummy-branch]').exists()).toBe(false);
    await wrapper.get('[data-testid=reset-sandbox]').trigger('click');
    await flushPromises();
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith('dummy-1');
    await wrapper.get('[data-dummy-level]').setValue('7');
    await wrapper.get('[data-dummy-branch]').setValue('deni');
    await wrapper.get('[data-testid=reset-sandbox]').trigger('click');
    await flushPromises();
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith('dummy-deni-7');
    await wrapper.get('select').setValue('dummy-epic-deni-7');
    await wrapper.get('[data-testid=reset-sandbox]').trigger('click');
    await flushPromises();
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith('dummy-epic-deni-7');
  });

  it('launches the authored boss encounter from the combat page without a level selector', async () => {
    getAvailability.mockResolvedValue({ enabled: false, developerTrainingEnabled: true });
    runStore.currentRun = null;
    runStore.resetDeveloperSandbox.mockImplementationOnce(async () => {
      runStore.currentRun = { id: 'formation-1' };
    });
    const wrapper = mount(DeveloperIslandPage, { global: { stubs } });
    await flushPromises();

    await wrapper.get('select').setValue('grand-mannequin');
    expect(wrapper.find('[data-dummy-level]').exists()).toBe(false);
    await wrapper.get('[data-testid="reset-sandbox"]').trigger('click');
    await flushPromises();
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith('grand-mannequin');
    expect(router.replace).toHaveBeenCalledWith('/run/formation-1');
  });

  it('keeps combat and talent presets on separate pages of the Carnet', async () => {
    getAvailability.mockResolvedValue({ enabled: false, developerTrainingEnabled: true });
    runStore.currentRun = null;
    const wrapper = mount(DeveloperIslandPage, { global: { stubs } });
    await flushPromises();

    expect(wrapper.find('[data-talent-node]').exists()).toBe(false);
    await wrapper.get('[data-island-page=talents]').trigger('click');
    expect(wrapper.get('h1').text()).toBe('Talents du Porteur');
    expect(wrapper.find('select').exists()).toBe(false);
    expect(wrapper.findAll('[data-talent-node]')).toHaveLength(16);
    expect(wrapper.findAll('[aria-label="Talents de la ligne 2"] [data-talent-node]').map(button => button.attributes('data-talent-node')))
      .toEqual(['talent-elan', 'talent-riposte-differee', 'talent-protection-arriere']);
    expect(wrapper.findAll('[aria-label="Talents de la ligne 3"] [data-talent-node]').map(button => button.attributes('data-talent-node')))
      .toEqual(['talent-bond', 'talent-double-riposte', 'talent-partage']);
    expect(wrapper.findAll('[aria-label="Talents de la ligne 4"] [data-talent-node]').map(button => button.attributes('data-talent-node')))
      .toEqual(['talent-hyper-attentif', 'talent-garde-collective', 'talent-garde-solidaire']);
    expect(wrapper.findAll('[aria-label="Talents de la ligne 5"] [data-talent-node]').map(button => button.attributes('data-talent-node')))
      .toEqual(['talent-bond-rang', 'talent-rafale', 'talent-dernier-rempart']);
    expect(wrapper.get('[aria-label="Talent final commun"] [data-talent-node]').attributes('data-talent-node'))
      .toBe('talent-frenesie');
    await wrapper.get('[data-talent-node=talent-designation]').trigger('click');
    expect(wrapper.get('[data-talent-node=talent-designation]').attributes('aria-pressed')).toBe('true');
    await wrapper.get('[data-testid=reset-sandbox]').trigger('click');
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith('talent-designation');

    await wrapper.get('[data-island-page=combat]').trigger('click');
    await wrapper.get('select').setValue('ranged');
    await wrapper.get('[data-testid=reset-sandbox]').trigger('click');
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith('ranged');
    await wrapper.get('[data-island-page=talents]').trigger('click');
    expect(wrapper.get('[data-talent-node=talent-designation]').attributes('aria-pressed')).toBe('true');
  });

  it('labels the three branches with their existing Catalog registers without selecting talents', async () => {
    const registers = [
      { code: 'Effroi', label: 'Effroi', color: '#674bd3' },
      { code: 'Rupture', label: 'Rupture', color: '#f14d29' },
      { code: 'Deni', label: 'Déni', color: '#97944d' },
    ];
    useEmotionalRegisterCatalog().install('test-registers', registers.map(({ code, label, color }) => ({
      code, displayName: label, color, glyph: '◇',
      incomingAffinities: registers.map(({ code: incomingRegister }) => ({ incomingRegister, multiplier: 1 })),
    })));
    getAvailability.mockResolvedValue({ enabled: false, developerTrainingEnabled: true });
    runStore.currentRun = null;
    const wrapper = mount(DeveloperIslandPage, { global: { stubs } });
    await flushPromises();
    await wrapper.get('[data-island-page=talents]').trigger('click');

    const branchLabels = wrapper.findAll('.talent-branch-register .type-badge__label');
    expect(branchLabels.map(badge => badge.text())).toEqual(['Effroi', 'Rupture', 'Déni']);
    expect(wrapper.findAll('[data-talent-node][aria-pressed=true]')).toHaveLength(0);
    expect(wrapper.find('[aria-label="Talent final commun"] .type-badge').exists()).toBe(false);
  });

  it('reveals literal talent descriptions without selecting or starting a trial', async () => {
    getAvailability.mockResolvedValue({ enabled: false, developerTrainingEnabled: true });
    runStore.currentRun = null;
    const wrapper = mount(DeveloperIslandPage, { attachTo: document.body, global: { stubs } });
    await flushPromises();
    await wrapper.get('[data-island-page=talents]').trigger('click');

    const help = wrapper.get('[data-talent-help=talent-elan]');
    const description = wrapper.get(`[id="${help.attributes('aria-controls')}"]`);
    expect(description.isVisible()).toBe(false);
    await help.trigger('click');
    expect(help.attributes('aria-expanded')).toBe('true');
    expect(description.isVisible()).toBe(true);
    expect(description.text()).toContain('il gagne 10 % de sa vitesse de base et subit 5 % de dégâts en moins');
    expect(wrapper.get('[data-talent-node=talent-elan]').attributes('aria-pressed')).toBe('false');
    expect(wrapper.get('[data-talent-preset=none]').attributes('aria-pressed')).toBe('true');
    expect(runStore.resetDeveloperSandbox).not.toHaveBeenCalled();

    expect(wrapper.get('[id="' + help.attributes('aria-controls') + '"]').text()).toContain('+10 % aux caractéristiques de base');
    const nextHelp = wrapper.get('[data-talent-help=talent-designation]');
    const nextDescription = wrapper.get(`[id="${nextHelp.attributes('aria-controls')}"]`);
    await nextHelp.trigger('click');
    expect(nextDescription.isVisible()).toBe(true);
    expect(description.isVisible()).toBe(false);
    await nextHelp.trigger('click');
    expect(nextDescription.isVisible()).toBe(false);
    wrapper.unmount();
  });

  it.each([
    ['talent-elan', 'talent-interposition'],
    ['talent-riposte-differee', 'talent-designation'],
    ['talent-protection-arriere', 'talent-repli'],
  ])('starts the %s trial with its prerequisite %s', async (scenario, prerequisite) => {
    getAvailability.mockResolvedValue({ enabled: false, developerTrainingEnabled: true });
    runStore.currentRun = null;
    const wrapper = mount(DeveloperIslandPage, { global: { stubs } });
    await flushPromises();
    await wrapper.get('[data-island-page=talents]').trigger('click');
    const second = wrapper.get(`[data-talent-node=${scenario}]`);
    const first = wrapper.get(`[data-talent-node=${prerequisite}]`);
    await second.trigger('click');
    expect(second.attributes('aria-pressed')).toBe('true');
    expect(first.attributes('aria-pressed')).toBe('true');
    expect(wrapper.get('[data-talent-preset=none]').attributes('aria-pressed')).toBe('false');
    await wrapper.get('[data-testid=reset-sandbox]').trigger('click');
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith(scenario);
  });

  it.each([
    ['talent-bond', 'talent-elan', 'talent-interposition'],
    ['talent-double-riposte', 'talent-riposte-differee', 'talent-designation'],
    ['talent-partage', 'talent-protection-arriere', 'talent-repli'],
  ])('starts the %s trial with both branch prerequisites', async (scenario, previous, first) => {
    getAvailability.mockResolvedValue({ enabled: false, developerTrainingEnabled: true });
    runStore.currentRun = null;
    const wrapper = mount(DeveloperIslandPage, { global: { stubs } });
    await flushPromises();
    await wrapper.get('[data-island-page=talents]').trigger('click');
    const third = wrapper.get(`[data-talent-node=${scenario}]`);
    await wrapper.get(`[data-talent-help=${scenario}]`).trigger('click');
    expect(third.attributes('aria-pressed')).toBe('false');
    await third.trigger('click');
    expect(wrapper.findAll('[data-talent-node][aria-pressed=true]').map(button => button.attributes('data-talent-node')))
      .toEqual([first, previous, scenario]);
    await wrapper.get('[data-testid=reset-sandbox]').trigger('click');
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith(scenario);
  });

  it.each([
    ['talent-hyper-attentif', ['talent-interposition', 'talent-elan', 'talent-bond'], 'gagne 10 points d’évasion'],
    ['talent-garde-collective', ['talent-designation', 'talent-riposte-differee', 'talent-double-riposte'], 'pendant ses deux prochaines activations'],
    ['talent-garde-solidaire', ['talent-repli', 'talent-protection-arriere', 'talent-partage'], '25 % de dégâts en moins sur les coups suivants'],
  ] as const)('starts rank four talent %s with only its own branch and accurate help', async (scenario, prerequisites, rule) => {
    getAvailability.mockResolvedValue({ enabled: false, developerTrainingEnabled: true });
    runStore.currentRun = null;
    const wrapper = mount(DeveloperIslandPage, { global: { stubs } });
    await flushPromises();
    await wrapper.get('[data-island-page=talents]').trigger('click');
    const button = wrapper.get(`[data-talent-node=${scenario}]`);
    const help = wrapper.get(`[data-talent-help=${scenario}]`);
    await help.trigger('click');
    expect(help.attributes('aria-expanded')).toBe('true');
    expect(wrapper.get(`[id="${help.attributes('aria-controls')}"]`).text()).toContain(rule);
    expect(button.attributes('aria-pressed')).toBe('false');
    await button.trigger('click');
    expect(wrapper.findAll('[data-talent-node][aria-pressed=true]').map(node => node.attributes('data-talent-node')))
      .toEqual([...prerequisites, scenario]);
    await wrapper.get('[data-testid=reset-sandbox]').trigger('click');
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith(scenario);
  });

  it.each([
    ['talent-bond-rang', ['talent-interposition', 'talent-elan', 'talent-bond', 'talent-hyper-attentif'], 'tous les ennemis vivants de ce rang'],
    ['talent-rafale', ['talent-designation', 'talent-riposte-differee', 'talent-double-riposte', 'talent-garde-collective'], '75 % des dégâts maximaux hors critique'],
    ['talent-dernier-rempart', ['talent-repli', 'talent-protection-arriere', 'talent-partage', 'talent-garde-solidaire'], 'Dure cinq tours du Porteur'],
  ] as const)('starts rank five talent %s with only its own branch and accurate help', async (scenario, prerequisites, rule) => {
    getAvailability.mockResolvedValue({ enabled: false, developerTrainingEnabled: true });
    runStore.currentRun = null;
    const wrapper = mount(DeveloperIslandPage, { global: { stubs } });
    await flushPromises();
    await wrapper.get('[data-island-page=talents]').trigger('click');
    const button = wrapper.get('[data-talent-node=' + scenario + ']');
    const help = wrapper.get('[data-talent-help=' + scenario + ']');
    await help.trigger('click');
    expect(help.attributes('aria-expanded')).toBe('true');
    const detail = wrapper.element.querySelector('[id="' + help.attributes('aria-controls') + '"]');
    expect(detail?.textContent).toContain(rule);
    expect(button.attributes('aria-pressed')).toBe('false');
    await button.trigger('click');
    expect(wrapper.findAll('[data-talent-node][aria-pressed=true]').map(node => node.attributes('data-talent-node')))
      .toEqual([...prerequisites, scenario]);
    await wrapper.get('[data-testid=reset-sandbox]').trigger('click');
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith(scenario);
  });

  it.each([
    ['talent-bond-rang', 'talent-frenesie-bond', ['talent-interposition', 'talent-elan', 'talent-bond', 'talent-hyper-attentif']],
    ['talent-rafale', 'talent-frenesie-rafale', ['talent-designation', 'talent-riposte-differee', 'talent-double-riposte', 'talent-garde-collective']],
    ['talent-dernier-rempart', 'talent-frenesie-rempart', ['talent-repli', 'talent-protection-arriere', 'talent-partage', 'talent-garde-solidaire']],
  ] as const)('adds Frénésie to only the completed %s branch', async (branch, scenario, prerequisites) => {
    getAvailability.mockResolvedValue({ enabled: false, developerTrainingEnabled: true });
    runStore.currentRun = null;
    const wrapper = mount(DeveloperIslandPage, { global: { stubs } });
    await flushPromises();
    await wrapper.get('[data-island-page=talents]').trigger('click');
    const frenzy = wrapper.get<HTMLButtonElement>('[data-talent-node=talent-frenesie]');
    const selectedNodes = () => wrapper.findAll('[data-talent-node][aria-pressed=true]')
      .map(node => node.attributes('data-talent-node'));
    await wrapper.get('[data-talent-help=talent-frenesie]').trigger('click');
    expect(wrapper.text()).toContain('Contre-garde annule entièrement le coup intercepté');
    expect(frenzy.element.disabled).toBe(true);
    expect(wrapper.find('[data-talent-preset=all]').exists()).toBe(false);
    await wrapper.get('[data-talent-node=talent-elan]').trigger('click');
    expect(frenzy.element.disabled).toBe(true);

    await wrapper.get(`[data-talent-node=${branch}]`).trigger('click');
    expect(frenzy.element.disabled).toBe(false);
    await frenzy.trigger('click');
    expect(selectedNodes()).toEqual([...prerequisites, branch, 'talent-frenesie']);
    expect(wrapper.findAll('.capstone-links .lit')).toHaveLength(1);
    await wrapper.get('[data-island-page=combat]').trigger('click');
    await wrapper.get('[data-island-page=talents]').trigger('click');
    expect(selectedNodes()).toEqual([...prerequisites, branch, 'talent-frenesie']);
    await wrapper.get('[data-testid=reset-sandbox]').trigger('click');
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith(scenario);

    await wrapper.get('[data-talent-node=talent-designation]').trigger('click');
    expect(selectedNodes()).toEqual(['talent-designation']);
    expect(wrapper.get<HTMLButtonElement>('[data-talent-node=talent-frenesie]').element.disabled).toBe(true);
  });

  it('offers to resume or reset an existing sandbox without mutating it on arrival', async () => {
    const wrapper = mount(DeveloperIslandPage, {
      global: { stubs },
    });
    await flushPromises();

    expect(runStore.findDeveloperSandbox).toHaveBeenCalledOnce();
    expect(runStore.resetDeveloperSandbox).not.toHaveBeenCalled();
    expect(router.replace).not.toHaveBeenCalled();
    expect(wrapper.text()).toContain('Reprendre');
    expect(wrapper.text()).toContain('Réinitialiser');
    expect(wrapper.get('[data-route="threshold"]').text()).toBe('Au seuil du Palais');

    await wrapper.get('[data-testid="resume-sandbox"]').trigger('click');
    expect(router.replace).toHaveBeenCalledWith('/run/sandbox-1');
  });

  it('offers to create a sandbox when none exists', async () => {
    runStore.currentRun = null;

    const wrapper = mount(DeveloperIslandPage, {
      global: { stubs },
    });
    await flushPromises();

    expect(wrapper.text()).toContain('Créer l’environnement');

    runStore.resetDeveloperSandbox.mockImplementationOnce(async () => {
      runStore.currentRun = { id: 'sandbox-2' };
    });
    await wrapper.get('[data-testid="reset-sandbox"]').trigger('click');
    await flushPromises();

    expect(router.replace).toHaveBeenCalledWith('/run/sandbox-2');
  });

  it('requires confirmation before replacing an existing sandbox', async () => {
    const wrapper = mount(DeveloperIslandPage, {
      global: { stubs },
    });
    await flushPromises();

    const reset = wrapper.get('[data-testid="reset-sandbox"]');
    await reset.trigger('click');
    expect(runStore.resetDeveloperSandbox).not.toHaveBeenCalled();
    expect(reset.text()).toContain('Confirmer');

    await reset.trigger('click');
    await flushPromises();
    expect(runStore.resetDeveloperSandbox).toHaveBeenCalledOnce();
  });

  it('keeps the entry page available when sandbox lookup fails', async () => {
    runStore.currentRun = null;
    runStore.error = 'Sandbox indisponible';

    const wrapper = mount(DeveloperIslandPage, {
      global: { stubs },
    });
    await flushPromises();

    expect(router.replace).not.toHaveBeenCalled();
    expect(wrapper.get('[role="alert"]').text()).toBe('Sandbox indisponible');
  });
});
