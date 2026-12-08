// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import DeveloperIslandPage from './DeveloperIslandPage.vue';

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

  it('keeps combat and talent presets on separate pages of the Carnet', async () => {
    getAvailability.mockResolvedValue({ enabled: false, developerTrainingEnabled: true });
    runStore.currentRun = null;
    const wrapper = mount(DeveloperIslandPage, { global: { stubs } });
    await flushPromises();

    expect(wrapper.find('[data-talent-node]').exists()).toBe(false);
    await wrapper.get('[data-island-page=talents]').trigger('click');
    expect(wrapper.get('h1').text()).toBe('Talents du Porteur');
    expect(wrapper.find('select').exists()).toBe(false);
    expect(wrapper.findAll('[data-talent-node]')).toHaveLength(3);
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
