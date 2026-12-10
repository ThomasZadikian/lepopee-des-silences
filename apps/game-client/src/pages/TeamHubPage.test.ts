// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { mount, flushPromises } from '@vue/test-utils';
import { createPinia, setActivePinia } from 'pinia';

import TeamHubPage from './TeamHubPage.vue';
import { usePlayerStore } from '../features/party/stores/playerStore';
import { useRunStore } from '../features/runs/stores/runStore';
import { playerApi } from '../features/party/api/playerApi';
import { devToolsApi } from '../features/devtools/api/devToolsApi';
import type { RunDto, RunPartyMemberDto, RunPartyMemberSkillDto } from '../features/runs/types/runTypes';
import type { PlayerProfileView } from '../features/party/types/playerTypes';

const mockRouter = { back: vi.fn() };
vi.mock('vue-router', () => ({
  useRouter: () => mockRouter,
}));

vi.mock('../features/party/api/playerApi', () => ({
  playerApi: {
    getProfile: vi.fn(),
    equipSkill: vi.fn(),
    unequipSkill: vi.fn(),
    equipItem: vi.fn(),
    unequipItem: vi.fn(),
  },
}));

vi.mock('../features/party/api/skillsApi', () => ({
  skillsApi: {
    listActive: vi.fn().mockResolvedValue({ skills: [] }),
  },
}));

vi.mock('../features/party/api/itemsApi', () => ({
  itemsApi: {
    listActive: vi.fn().mockResolvedValue({ items: [] }),
  },
}));

vi.mock('../features/runs/api/runApi', () => ({
  runApi: {
    startRun: vi.fn(), getRun: vi.fn(), resolveCurrentEvent: vi.fn(),
    progressRun: vi.fn(), confirmRoomExit: vi.fn(),
    saveAndExitRun: vi.fn(), resumeRun: vi.fn(), exitMidRoom: vi.fn(),
    abandonRun: vi.fn(), getPermanentItemCandidates: vi.fn(), confirmPermanentItemSelection: vi.fn(),
    removePalaceLaw: vi.fn(), useCaliceInfini: vi.fn(), syncPartySkills: vi.fn(), syncPartyStats: vi.fn(),
  },
}));

vi.mock('../features/inventory/api/inventoryApi', () => ({
  inventoryApi: {
    useItem: vi.fn().mockResolvedValue({}),
  },
}));

function baseProfile(): PlayerProfileView {
  return {
    id: 'player-1',
    displayName: 'Test Player',
    characters: [
      {
        id: 'char-1',
        definitionKey: 'character.player.self',
        displayName: 'Le Porteur',
        maxEquippedSkills: 4,
        items: [],
        maxEquippedItems: 3,
        characterType: 'Standard',
        skills: [],
        stats: {
          maxVitality: 100, attackPower: 12, defense: 6, startingGuard: 0,
          speed: 10, focus: 0, mana: 0, charge: 0,
        },
      },
    ],
    progression: { palaceShardCount: 0 },
    permanentItems: [],
  };
}

describe('TeamHubPage', () => {
  beforeEach(() => {
    setActivePinia(createPinia());
    vi.clearAllMocks();
    // Rafraîchi systématiquement à l'ouverture (voir TeamHubPage.vue) — sans quoi ce mock
    // non résolu écraserait le profil préréglé par chaque test avec undefined.
    vi.mocked(playerApi.getProfile).mockResolvedValue(baseProfile());
  });

  it('shows the page title', async () => {
    usePlayerStore().profile = baseProfile();
    const wrapper = mount(TeamHubPage);
    await flushPromises();

    expect(wrapper.text()).toContain('Équipe');
  });

  it('defaults to the Équipe tab and renders the team overview', async () => {
    usePlayerStore().profile = baseProfile();
    const wrapper = mount(TeamHubPage);
    await flushPromises();

    expect(wrapper.text()).toContain('Le Porteur');
  });

  it('goes back in history when the back button is clicked', async () => {
    usePlayerStore().profile = baseProfile();
    const wrapper = mount(TeamHubPage);
    await flushPromises();

    await wrapper.find('.team-hub__back').trigger('click');
    expect(mockRouter.back).toHaveBeenCalledOnce();
  });

  it('refreshes a stale cached profile on mount, instead of leaving a just-recruited companion invisible', async () => {
    usePlayerStore().profile = baseProfile();
    const freshProfile = baseProfile();
    freshProfile.characters.push({
      ...freshProfile.characters[0],
      id: 'char-2',
      displayName: 'La Compagne',
    });
    vi.mocked(playerApi.getProfile).mockResolvedValue(freshProfile);

    const wrapper = mount(TeamHubPage);
    await flushPromises();

    expect(wrapper.text()).toContain('La Compagne');
  });

  it('shows only the selected run party instead of every playable character on the account', async () => {
    const profile = baseProfile();
    profile.characters[0].displayName = 'Personnage hors run';
    profile.characters.push(
      { ...profile.characters[0], id: 'char-2', displayName: 'Personnage sélectionné' },
      {
        ...profile.characters[0],
        id: 'companion-1',
        displayName: 'Compagne recrutée',
        characterType: 'Companion',
      },
    );
    vi.mocked(playerApi.getProfile).mockResolvedValue(profile);
    useRunStore().currentRun = {
      id: 'run-1',
      status: 'Active',
      party: {
        members: [
          { id: 'char-2', displayName: 'Personnage sélectionné' },
          { id: 'companion-1', displayName: 'Compagne recrutée' },
        ],
      },
    } as any;

    const wrapper = mount(TeamHubPage);
    await flushPromises();

    expect(wrapper.text()).not.toContain('Personnage hors run');
    expect(wrapper.text()).toContain('Personnage sélectionné');
    expect(wrapper.text()).toContain('Compagne recrutée');
  });

  it('offers the traversal roster in Equipment and preserves the selected ally in Grimoire', async () => {
    const profile = baseProfile();
    profile.characters.push({
      ...profile.characters[0], id: 'permanent', displayName: 'Mina', characterType: 'Companion',
    });
    profile.characters.push({
      ...profile.characters[0], id: 'off-team', displayName: 'Hors traversée',
    });
    vi.mocked(playerApi.getProfile).mockResolvedValue(profile);
    const member: RunPartyMemberDto = {
      id: 'rental', definitionKey: 'npc.mane', displayName: 'Mané',
      isActive: false, isDefeated: false, currentVitality: 25, maxVitality: 50,
      guard: 0, mana: 12, charge: 0,
      equipmentLoadout: [{ position: 'MainWeapon', itemId: 'item-base-mane', definitionKey: 'Lame de Mané', isProfileItem: true }],
      skills: [{
        key: 'skill.mane', displayName: 'Souffle de Mané', skillType: 'Heal', targetingMode: 'SingleAlly',
        effectType: 'Heal', manaCost: 2, chargeCost: 0, basePower: 5, temporarySlot: 'Permanent',
      }],
    };
    useRunStore().currentRun = {
      id: 'run-1', status: 'Active',
      party: { members: [
        { ...member, id: 'char-1', displayName: 'Le Porteur', isActive: true, skills: [] },
        { ...member, id: 'permanent', displayName: 'Mina', skills: [] },
        member,
      ] },
    } as RunDto;

    const wrapper = mount(TeamHubPage, { props: { initialTab: 'equipement' } });
    await flushPromises();
    const picker = wrapper.get('[aria-label="Héros du vestiaire"]');
    expect(picker.text()).not.toContain('Hors traversée');
    expect(picker.text()).toContain('Mina');
    expect(picker.text()).toContain('Mané');

    await picker.findAll('button').find(button => button.text() === 'Mina')!.trigger('click');
    expect(wrapper.get('.run-equipment').exists()).toBe(true);
    expect(wrapper.find('.imk-paper-doll').exists()).toBe(false);
    expect(wrapper.find('[aria-label="Équipement de traversée ou permanent"]').exists()).toBe(false);
    expect(wrapper.get('.run-equipment h3').text()).toBe('Tenue permanente');

    await picker.findAll('button').find(button => button.text() === 'Mané')!.trigger('click');
    expect(wrapper.find('.imk-paper-doll').exists()).toBe(false);
    expect(wrapper.get('.run-equipment').text()).toContain('Lame de Mané');

    const grimoire = wrapper.findAll('.team-hub__tab').find((button) => button.text() === 'Grimoire')!;
    await grimoire.trigger('click');
    expect((wrapper.get('.grimoire-target').element as HTMLSelectElement).value).toBe('rental');
    expect(wrapper.text()).toContain('Souffle de Mané');
    expect(wrapper.text()).not.toContain('Valider les choix');
  });

  it('selects a run-only companion and equips or reserves its granted spell without touching Player', async () => {
    const profile = baseProfile();
    vi.mocked(playerApi.getProfile).mockResolvedValue(profile);
    const spell: RunPartyMemberSkillDto = {
      key: 'skill.test', displayName: 'Sort de la compagne', skillType: 'Damage',
      targetingMode: 'SingleEnemy', effectType: 'Damage', manaCost: 0, chargeCost: 0,
      basePower: 1, temporarySlot: 'DevToolsReserve',
    };
    const member: RunPartyMemberDto = {
      id: 'companion-1', definitionKey: 'character.test-companion', displayName: 'Compagne de test',
      isActive: false, isDefeated: false, maxVitality: 30, currentVitality: 30,
      guard: 0, mana: 0, charge: 0, skills: [spell],
    };
    const run = {
      id: 'run-1', status: 'Active',
      party: { members: [
        { ...member, id: 'char-1', displayName: 'Le Porteur', isActive: true, skills: [] },
        member,
      ] },
    } as RunDto;
    useRunStore().currentRun = run;
    localStorage.setItem('leds:game-client:devtools-token', 'test-token');
    const equip = vi.spyOn(devToolsApi, 'setSkillEquipped').mockImplementation(async (_token, _runId, _memberId, _key, equipped) => ({
      message: 'Test',
      run: { ...run, party: { members: [run.party!.members[0], {
        ...member, skills: [{ ...spell, temporarySlot: equipped ? 'DevTools' : 'DevToolsReserve' }],
      }] } },
    }));
    try {
      const wrapper = mount(TeamHubPage, { props: { embedded: true, initialTab: 'grimoire', allowTestSkills: true } });
      await flushPromises();

      expect(wrapper.text()).not.toContain('Sort de la compagne');
      await wrapper.get('.grimoire-target').setValue('companion-1');
      expect(wrapper.text()).toContain('Ce compagnon n’a pas de grimoire permanent');
      expect(wrapper.text()).not.toContain('En réserve');
      const atelier = wrapper.findAll('.team-hub__scope-switch button')
        .find((button) => button.text() === 'Atelier de test')!;
      await atelier.trigger('click');
      expect(atelier.attributes('aria-pressed')).toBe('true');
      expect(wrapper.text()).not.toContain('Ce compagnon n’a pas de grimoire permanent');
      expect(wrapper.text()).toContain('En réserve');
      await wrapper.get('[aria-label="Équiper : Sort de la compagne"]').trigger('click');
      await flushPromises();
      expect(equip).toHaveBeenLastCalledWith('test-token', 'run-1', 'companion-1', 'skill.test', true);
      expect(wrapper.text()).toContain('Équipé pour le prochain combat');
      await wrapper.get('[aria-label="Déséquiper : Sort de la compagne"]').trigger('click');
      await flushPromises();
      expect(equip).toHaveBeenLastCalledWith('test-token', 'run-1', 'companion-1', 'skill.test', false);
      expect(wrapper.text()).toContain('En réserve');
      expect(playerApi.equipSkill).not.toHaveBeenCalled();
      expect(playerApi.unequipSkill).not.toHaveBeenCalled();
      const mountedWithoutDevTools = mount(TeamHubPage, { props: { initialTab: 'grimoire' } });
      await flushPromises();
      expect(mountedWithoutDevTools.text()).not.toContain('Sorts de test de la traversée');
    } finally {
      localStorage.removeItem('leds:game-client:devtools-token');
      equip.mockRestore();
    }
  });

  it('shows the combat totals, including equipment and talents, for the Porteur and another member', async () => {
    usePlayerStore().profile = baseProfile();
    useRunStore().currentRun = {
      id: 'run-stats', status: 'Active', party: { members: [
        { id: 'char-1', displayName: 'Le Porteur', combatLevel: 7,
          projectedVitality: 136, projectedMana: 96, combatStats: [
            { stat: 'MaxVitality', base: 100, equipment: 10, talents: 66, total: 176 },
            { stat: 'AttackPower', base: 12, equipment: 45, talents: 34, total: 91 },
          ] },
        { id: 'mina', displayName: 'Mina', combatLevel: 2, combatStats: [
          { stat: 'MagicDefense', base: 4, equipment: 6, talents: 1, total: 11 },
        ] },
      ] },
    } as RunDto;
    const wrapper = mount(TeamHubPage, { props: { initialTab: 'statistiques' } });
    await flushPromises();

    const attack = wrapper.get('[data-stat="AttackPower"]');
    expect(attack.text()).toContain('91');
    expect(attack.text()).toContain('+45');
    expect(attack.text()).toContain('+34');
    expect(wrapper.text()).toContain('Niveau 7');
    expect(wrapper.text()).toContain('136 PV');

    await wrapper.get('select.grimoire-target').setValue('mina');
    expect(wrapper.get('[data-stat="MagicDefense"]').text()).toContain('11');
    expect(wrapper.find('[data-stat="AttackPower"]').exists()).toBe(false);
  });

  it('switches to the Statistiques tab and shows the radar chart', async () => {
    usePlayerStore().profile = baseProfile();
    const wrapper = mount(TeamHubPage);
    await flushPromises();

    const tab = wrapper.findAll('.team-hub__tab').find((b) => b.text() === 'Statistiques');
    await tab!.trigger('click');

    expect(wrapper.find('.stat-radar').exists()).toBe(true);
  });

  it('does not show a character picker with only one character', async () => {
    usePlayerStore().profile = baseProfile();
    const wrapper = mount(TeamHubPage);
    await flushPromises();

    const tab = wrapper.findAll('.team-hub__tab').find((b) => b.text() === 'Statistiques');
    await tab!.trigger('click');

    expect(wrapper.find('.character-picker').exists()).toBe(false);
  });

  it('shows a character picker with several characters on a character-scoped tab', async () => {
    const profile = baseProfile();
    profile.characters.push({ ...profile.characters[0], id: 'char-2', displayName: 'La Compagne' });
    usePlayerStore().profile = profile;
    vi.mocked(playerApi.getProfile).mockResolvedValue(profile);

    const wrapper = mount(TeamHubPage);
    await flushPromises();

    const tab = wrapper.findAll('.team-hub__tab').find((b) => b.text() === 'Statistiques');
    await tab!.trigger('click');

    expect(wrapper.find('.character-picker').exists()).toBe(true);
  });

  it('switches to the Grimoire tab and shows the loadout controls', async () => {
    usePlayerStore().profile = baseProfile();
    const wrapper = mount(TeamHubPage);
    await flushPromises();

    const tab = wrapper.findAll('.team-hub__tab').find((b) => b.text() === 'Grimoire');
    await tab!.trigger('click');

    expect(wrapper.text()).toContain('Valider les choix');
  });

  it('switches to the Équipement tab and shows the character loadout', async () => {
    usePlayerStore().profile = baseProfile();
    const wrapper = mount(TeamHubPage);
    await flushPromises();

    const tab = wrapper.findAll('.team-hub__tab').find((b) => b.text() === 'Équipement');
    await tab!.trigger('click');

    expect(wrapper.text()).toContain("Tenue permanente");
    expect(wrapper.find('.imk-paper-doll').exists()).toBe(true);
  });

  it('switches to the Besace tab and shows the empty-run status when no run is active', async () => {
    usePlayerStore().profile = baseProfile();
    const wrapper = mount(TeamHubPage);
    await flushPromises();

    const tab = wrapper.findAll('.team-hub__tab').find((b) => b.text() === 'Besace');
    await tab!.trigger('click');

    expect(wrapper.text()).toContain('Aucune run active.');
  });

  it('opens directly on the requested tab via the initialTab prop', async () => {
    usePlayerStore().profile = baseProfile();
    const wrapper = mount(TeamHubPage, { props: { initialTab: 'grimoire' } });
    await flushPromises();

    expect(wrapper.text()).toContain('Valider les choix');
  });
});
