// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { reactive } from 'vue';

import DeveloperIslandPage from './DeveloperIslandPage.vue';
import { useEmotionalRegisterCatalog } from '../features/emotional-registers/store';

const getAvailability = vi.hoisted(() => vi.fn());
vi.mock('../features/runs/api/traversalAvailability', () => ({ getTraversalAvailability: getAvailability }));

vi.mock('../features/devtools/utils/isDevToolsEnabled', () => ({ isDevToolsEnabled: () => true }));
vi.mock('../features/account/authSession', () => ({ getAccessToken: () => 'developer-session' }));
vi.mock('../shared/api/playerApi', () => ({ playerApi: { getAccount: async () => ({ role: 'Developer' }) } }));
const router = { replace: vi.fn() };
const stubs = {
  LivingWalls: true,
  SessionMenu: true,
  RouterLink: {
    props: ['to'],
    template: '<a :data-route="to.name"><slot /></a>',
  },
};
const runStore = reactive({
  findDeveloperSandbox: vi.fn(),
  resetDeveloperSandbox: vi.fn(),
  startHallTraining: vi.fn(),
  currentRun: { id: 'sandbox-1' } as { id: string } | null,
  runActionError: null as string | null,
  error: null as string | null,
});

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

  it('selects enemies without replacing the Hall hero build', async () => {
    getAvailability.mockResolvedValue({ enabled: true, developerTrainingEnabled: true });
    const hall = {
      id: 'my-hall', mode: 'Normal', status: 'Active',
      currentRoom: { catalogRoomKey: 'room.halldentree', state: 'Active' },
      party: { members: [{ isDefeated: false }] },
    };
    runStore.currentRun = hall;
    runStore.startHallTraining.mockResolvedValue('training-attempt');
    const wrapper = mount(DeveloperIslandPage, { props: { sourceRunId: 'my-hall' }, global: { stubs } });
    await flushPromises();

    expect(runStore.findDeveloperSandbox).not.toHaveBeenCalled();
    expect(wrapper.find('[data-talent-node]').exists()).toBe(false);
    expect(wrapper.text()).toContain('Retour au Hall');
    await wrapper.get('[data-testid=reset-sandbox]').trigger('click');
    await flushPromises();
    expect(runStore.startHallTraining).toHaveBeenCalledWith('my-hall', {
      heroTalent: null, reinforcedParty: false, enemies: [{ kind: 'dummy', level: 1, rarity: 'Common' }],
    });
    expect(router.replace).toHaveBeenCalledWith({ name: 'run', params: { runId: 'training-attempt' } });
    expect(runStore.resetDeveloperSandbox).not.toHaveBeenCalled();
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

  it.each([false, true])('launches its isolated custom fight when campaign enabled=%s', async (enabled) => {
    getAvailability.mockResolvedValue({ enabled, developerTrainingEnabled: true });
    runStore.currentRun = null;
    runStore.resetDeveloperSandbox.mockImplementationOnce(async () => {
      runStore.currentRun = { id: 'formation-1' };
    });
    const wrapper = mount(DeveloperIslandPage, { global: { stubs } });
    await flushPromises();

    expect(wrapper.find('[data-island-page]').exists()).toBe(false);
    await wrapper.get('[data-talent-node=talent-designation]').trigger('click');
    await wrapper.get('[data-enemy-count]').setValue('2');
    const slots = wrapper.findAll('[data-enemy-slot]');
    expect(slots).toHaveLength(2);
    await slots[0]!.get('[data-enemy-level]').setValue('4');
    await slots[0]!.get('[data-enemy-rarity]').setValue('Rare');
    await slots[0]!.get('[data-enemy-branch]').setValue('deni');
    await slots[1]!.get('[data-enemy-kind]').setValue('boss');
    await slots[1]!.get('[data-enemy-level]').setValue('7');
    await slots[1]!.get('[data-enemy-rarity]').setValue('Epic');
    expect(slots[0]!.get('[data-enemy-kind] option[value=boss]').attributes('disabled')).toBeDefined();
    await wrapper.get('[data-testid=reset-sandbox]').trigger('click');
    await flushPromises();

    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith({
      heroTalent: 'talent-designation', reinforcedParty: false,
      enemies: [
        { kind: 'dummy', level: 4, rarity: 'Rare', branch: 'deni' },
        { kind: 'boss', level: 7, rarity: 'Epic' },
      ],
    });
    expect(router.replace).toHaveBeenCalledWith('/run/formation-1');
  });

  it('keeps the active fight and the configured form available if replacement is refused', async () => {
    getAvailability.mockResolvedValue({ enabled: false, developerTrainingEnabled: true });
    runStore.resetDeveloperSandbox.mockImplementationOnce(async () => { runStore.error = 'Configuration refusée.'; });
    const wrapper = mount(DeveloperIslandPage, { global: { stubs } });
    await flushPromises();

    await wrapper.get('[data-enemy-count]').setValue('2');
    const reset = wrapper.get('[data-testid=reset-sandbox]');
    await reset.trigger('click');
    expect(runStore.resetDeveloperSandbox).not.toHaveBeenCalled();
    await reset.trigger('click');
    await flushPromises();
    expect(router.replace).not.toHaveBeenCalled();
    expect(wrapper.get('[role=alert]').text()).toBe('Configuration refusée.');
    expect(wrapper.findAll('[data-enemy-slot]')).toHaveLength(2);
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

    wrapper.get<HTMLDetailsElement>('.workshop-talents').element.open = true;
    const help = wrapper.get('[data-talent-help=talent-elan]');
    const description = wrapper.get(`[id="${help.attributes('aria-controls')}"]`);
    expect(description.isVisible()).toBe(false);
    await help.trigger('click');
    expect(help.attributes('aria-expanded')).toBe('true');
    expect(description.isVisible()).toBe(true);
    expect(description.text()).toContain('+10 % de vitesse de base et −5 % de dégâts subis');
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
    const second = wrapper.get(`[data-talent-node=${scenario}]`);
    const first = wrapper.get(`[data-talent-node=${prerequisite}]`);
    await second.trigger('click');
    expect(second.attributes('aria-pressed')).toBe('true');
    expect(first.attributes('aria-pressed')).toBe('true');
    expect(wrapper.get('[data-talent-preset=none]').attributes('aria-pressed')).toBe('false');
    await wrapper.get('[data-testid=reset-sandbox]').trigger('click');
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith(expect.objectContaining({ heroTalent: scenario }));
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
    const third = wrapper.get(`[data-talent-node=${scenario}]`);
    await wrapper.get(`[data-talent-help=${scenario}]`).trigger('click');
    expect(third.attributes('aria-pressed')).toBe('false');
    await third.trigger('click');
    expect(wrapper.findAll('[data-talent-node][aria-pressed=true]').map(button => button.attributes('data-talent-node')))
      .toEqual([first, previous, scenario]);
    await wrapper.get('[data-testid=reset-sandbox]').trigger('click');
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith(expect.objectContaining({ heroTalent: scenario }));
  });

  it.each([
    ['talent-hyper-attentif', ['talent-interposition', 'talent-elan', 'talent-bond'], '+10 points d’évasion'],
    ['talent-garde-collective', ['talent-designation', 'talent-riposte-differee', 'talent-double-riposte'], 'pendant leurs 2 prochaines activations'],
    ['talent-garde-solidaire', ['talent-repli', 'talent-protection-arriere', 'talent-partage'], '−25 % de dégâts subis pour ses 2 prochaines activations'],
  ] as const)('starts rank four talent %s with only its own branch and accurate help', async (scenario, prerequisites, rule) => {
    getAvailability.mockResolvedValue({ enabled: false, developerTrainingEnabled: true });
    runStore.currentRun = null;
    const wrapper = mount(DeveloperIslandPage, { global: { stubs } });
    await flushPromises();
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
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith(expect.objectContaining({ heroTalent: scenario }));
  });

  it.each([
    ['talent-bond-rang', ['talent-interposition', 'talent-elan', 'talent-bond', 'talent-hyper-attentif'], 'chaque ennemi vivant de ce rang'],
    ['talent-rafale', ['talent-designation', 'talent-riposte-differee', 'talent-double-riposte', 'talent-garde-collective'], '75 % des dégâts maximaux hors critique'],
    ['talent-dernier-rempart', ['talent-repli', 'talent-protection-arriere', 'talent-partage', 'talent-garde-solidaire'], 'Pendant 5 tours du Porteur'],
  ] as const)('starts rank five talent %s with only its own branch and accurate help', async (scenario, prerequisites, rule) => {
    getAvailability.mockResolvedValue({ enabled: false, developerTrainingEnabled: true });
    runStore.currentRun = null;
    const wrapper = mount(DeveloperIslandPage, { global: { stubs } });
    await flushPromises();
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
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith(expect.objectContaining({ heroTalent: scenario }));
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
    const frenzy = wrapper.get<HTMLButtonElement>('[data-talent-node=talent-frenesie]');
    const selectedNodes = () => wrapper.findAll('[data-talent-node][aria-pressed=true]')
      .map(node => node.attributes('data-talent-node'));
    await wrapper.get('[data-talent-help=talent-frenesie]').trigger('click');
    expect(wrapper.text()).toContain('Contre-garde annule le coup physique intercepté');
    expect(frenzy.element.disabled).toBe(true);
    expect(wrapper.find('[data-talent-preset=all]').exists()).toBe(false);
    await wrapper.get('[data-talent-node=talent-elan]').trigger('click');
    expect(frenzy.element.disabled).toBe(true);

    await wrapper.get(`[data-talent-node=${branch}]`).trigger('click');
    expect(frenzy.element.disabled).toBe(false);
    await frenzy.trigger('click');
    expect(selectedNodes()).toEqual([...prerequisites, branch, 'talent-frenesie']);
    expect(wrapper.findAll('.capstone-links .lit')).toHaveLength(1);
    wrapper.get<HTMLDetailsElement>('.workshop-talents').element.open = false;
    expect(selectedNodes()).toEqual([...prerequisites, branch, 'talent-frenesie']);
    await wrapper.get('[data-testid=reset-sandbox]').trigger('click');
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith(expect.objectContaining({ heroTalent: scenario }));

    await wrapper.get('[data-talent-node=talent-designation]').trigger('click');
    expect(selectedNodes()).toEqual(['talent-designation']);
    expect(wrapper.get<HTMLButtonElement>('[data-talent-node=talent-frenesie]').element.disabled).toBe(true);
  });

  it('adds Dernier serment after Frénésie without equipping a second branch', async () => {
    getAvailability.mockResolvedValue({ enabled: false, developerTrainingEnabled: true });
    runStore.currentRun = null;
    const wrapper = mount(DeveloperIslandPage, { global: { stubs } });
    await flushPromises();
    const heroic = wrapper.get<HTMLButtonElement>('[data-talent-node=heroic]');
    expect(heroic.element.disabled).toBe(true);
    await wrapper.get('[data-talent-node=talent-rafale]').trigger('click');
    expect(heroic.element.disabled).toBe(true);
    await wrapper.get('[data-talent-node=talent-frenesie]').trigger('click');
    await heroic.trigger('click');
    expect(heroic.attributes('aria-pressed')).toBe('true');
    expect(wrapper.findAll('.capstone-links .lit')).toHaveLength(1);
    await wrapper.get('[data-testid=reset-sandbox]').trigger('click');
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith(expect.objectContaining({ heroTalent: 'talent-serment-rafale' }));
    await wrapper.get('.heroic-rank-select select').setValue('10');
    expect(wrapper.text()).toContain('niveau 17');
    expect(wrapper.text()).toContain('Chaque rang héroïque ajoute +10 % aux caractéristiques de base.');
    await wrapper.get('[data-testid=reset-sandbox]').trigger('click');
    expect(runStore.resetDeveloperSandbox).toHaveBeenLastCalledWith(expect.objectContaining({ heroTalent: 'talent-serment-rafale', heroicRank: 10 }));
    await wrapper.get('[data-talent-node=talent-frenesie]').trigger('click');
    expect(heroic.element.disabled).toBe(true);
    expect(heroic.attributes('aria-pressed')).toBe('false');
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
