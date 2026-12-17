// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { defineComponent, h } from 'vue';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { CombatantSkillRuntimeDto, TacticalCombatantRuntimeDto } from '../combat/types/combatContracts';
import { useEmotionalRegisterCatalog } from '../emotional-registers/store';
import EnemyBattleDossier from './EnemyBattleDossier.vue';

const codes = ['neutral', 'silence', 'memoire', 'rupture'] as const;
const displayNames = { neutral: 'Neutre', silence: 'Silence', memoire: 'Mémoire', rupture: 'Rupture' };
const technique: CombatantSkillRuntimeDto = {
  key: 'PRIVATE.TECHNIQUE',
  displayName: 'Éclat fendu',
  skillType: 'Damage',
  effectType: 'Damage',
  targetingType: 'SingleEnemy',
  category: 'Magic',
  chargeCost: 1,
  manaCost: 5,
  effectiveManaCost: 3,
  basePower: 12,
  tags: [],
  emotionalRegister: 'memoire',
  tacticalAreaShape: 'Cross',
  isUltimate: true,
  cooldown: 0,
};

function enemy(): TacticalCombatantRuntimeDto {
  return {
    combatant: {
      id: 'enemy-runtime-id', sourceKey: 'secret.enemy.source.key', displayName: 'Sentinelle du seuil',
      side: 'Enemy', archetype: 'guard', status: 'Active',
      currentVitality: 42, maxVitality: 64, guard: 0, mana: 5, maxMana: 8, charge: 1,
      attackPower: 11, defense: 7, magicAttack: 14, speed: 9,
      naturalEmotionalRegister: 'silence', effectiveAttackRegister: 'memoire',
      incomingAffinities: [
        { incomingRegister: 'memoire', outcome: 'Weak', baseMultiplier: 1.25, effectiveMultiplier: 1.5, modifierPercent: 20, modifiers: [] },
        { incomingRegister: 'rupture', outcome: 'Immune', baseMultiplier: 1, effectiveMultiplier: 0, modifierPercent: 100, modifiers: [] },
      ],
      skills: [technique],
    },
    rank: 'middle', slot: 1, hasActed: false, skillCooldowns: {},
  };
}

describe('EnemyBattleDossier', () => {
  beforeEach(() => {
    useEmotionalRegisterCatalog().install('dossier-test-1', codes.map((code) => ({
      code, displayName: displayNames[code], glyph: '◈', color: '#b7dec7',
      incomingAffinities: codes.map((incomingRegister) => ({ incomingRegister, outcome: 'Neutral', multiplier: 1 })),
    })));
  });

  it('shows the specific unit’s rarity on the name and keeps its stats, register and technique details', () => {
    const view = mount(EnemyBattleDossier, {
      props: {
        enemy: enemy(), rarity: 'Rare',
        skillDescriptions: { 'private.technique': 'Attaque de la sentinelle sur le même rang.' },
      },
    });
    const text = view.text();
    expect(view.get('aside').attributes('aria-labelledby')).toBe(view.get('h2').attributes('id'));
    expect(view.get('h2').text()).toBe('Sentinelle du seuil');
    expect(view.get('h2').attributes('data-enemy-rarity')).toBe('rare');
    expect(text).not.toContain('Rang Milieu');
    expect(text).not.toContain('Position 2');
    expect(view.get('.dossier-resources').text()).toContain('42 / 64');
    expect(view.get('.dossier-resources').text()).toContain('Garde0');
    expect(view.get('.dossier-stats').text()).toContain('Attaque11');
    expect(view.get('.dossier-stats').text()).toContain('Att. magique14');
    expect(view.get('.dossier-stats').text()).not.toContain('Déf. magique');
    expect(text).toContain('Registre naturel : Silence');
    expect(text).toContain('Registre d’attaque : Mémoire');
    expect(view.get('.dossier-abilities').text())
      .toContain('Éclat fenduUltimeMagie · Mémoire · Même rang · 3 mana · 1 charge');
    expect(text).toContain('Attaque de la sentinelle sur le même rang.');
    expect(text).not.toContain('PRIVATE.TECHNIQUE');
    expect(text).not.toContain('secret.enemy.source.key');
    expect(text).not.toContain('Niveau');
  });

  it('never discloses the Hall Him’Lit’s numbers or techniques after Analysis', () => {
    const unit = enemy();
    unit.level = 21;
    unit.canInspect = true;
    unit.combatant.sourceDefinitionKey = 'canon.enemy.himlit.weakened';
    unit.combatant.attackPower = 9999;
    unit.combatant.displayName = 'Him’Lit';
    const view = mount(EnemyBattleDossier, { props: { enemy: unit, rarity: 'Legendary' } });
    expect(view.get('[data-himlit-obscured]').text()).toContain('Attaque???');
    expect(view.text()).toContain('Niveau 21');
    expect(view.text()).not.toContain('42 / 64');
    expect(view.text()).not.toContain('Éclat fendu');
    expect(view.text()).not.toMatch(/9999|9\s999/);
    view.unmount();
  });

  it('shows only identity-matched artwork and handles a broken face', async () => {
    const dto = enemy();
    const view = mount(EnemyBattleDossier, { props: { enemy: dto } });
    expect(view.find('img').exists()).toBe(false);
    const watcher = { ...dto.combatant, sourceDefinitionKey: 'canon.enemy.veilleur-tapis',
      skills: [{ ...technique, key: 'skill.hall.watcher.lantern' }] };
    await view.setProps({ enemy: { ...dto, combatant: watcher } });
    expect(view.get('.dossier-portrait').attributes('src')).toContain('veilleur-lanterne-face');
    await view.get('.dossier-portrait').trigger('error');
    expect(view.find('img').exists()).toBe(false);
    expect(view.get('h2').text()).toBe(dto.combatant.displayName);
    view.unmount();
  });

  it('opens the actual enemy loadout in a dedicated constellation without exposing unused talents', async () => {
    const dto = enemy();
    const innate = { name: 'Frappe de bois', kind: 'Innate', detail: 'Attaque physique innée.' } as const;
    dto.combatant.rarity = 'Rare';
    dto.combatant.rarityStatBonusPercent = 75;
    dto.talentStatBonusPercent = 10;
    dto.combatant.enemyTalents = { level: 2, branchName: 'Déni', branchRank: 1, branchSize: 5,
      talents: [innate, { name: 'Arc-bouté', kind: 'Branch', detail: 'Donne 6 points de garde.' }] };
    const view = mount(EnemyBattleDossier, { props: { enemy: dto } });
    expect(view.get('.dossier-meta').text()).toContain('Niveau 2');
    expect(view.get('.dossier-talents').text()).toContain('Branche : Déni');
    expect(view.get('.dossier-talents').text()).toContain('1/5 talents');
    expect(view.get('.dossier-talents').text()).toContain('Talents : +10 % aux caractéristiques de base');
    expect(view.get('h2').attributes('data-enemy-rarity')).toBe('rare');
    expect(view.text()).not.toContain('Rareté :');
    expect(view.find('dialog').exists()).toBe(false);
    expect(view.text()).not.toContain('Donne 6 points de garde.');
    await view.get('[data-enemy-talent-open]').trigger('click');

    const dialog = view.get('dialog');
    expect(dialog.text()).toContain('Sentinelle du seuil');
    expect(dialog.text()).toContain('Consultation');
    expect(dialog.attributes('data-talent-atlas')).toBe('enemy');
    expect(dialog.find('[data-enemy-talent-detail]').exists()).toBe(false);
    await dialog.get('[data-enemy-talent="0"]').trigger('click');
    expect(dialog.text()).toContain('Attaque physique innée.');
    expect(dialog.get('[data-enemy-talent-detail]').text()).not.toContain('+10 %');
    expect(dialog.findAll('svg circle[data-ring-track]')).toHaveLength(5);
    expect(dialog.findAll('[data-empty-ring]')).toHaveLength(4);
    expect(dialog.findAll('button[data-enemy-talent]')).toHaveLength(2);
    expect(dialog.find('[data-heroic]').exists()).toBe(false);
    await dialog.get('[data-enemy-talent="1"]').trigger('click');
    expect(dialog.get('[data-enemy-talent-detail]').text()).toContain('Donne 6 points de garde.');
    expect(dialog.get('[data-enemy-talent-detail]').text()).toContain('+10 % aux caractéristiques de base');
    expect(dialog.text()).not.toContain('Sursaut mécanique');
    view.unmount();
  });

  it('projects an authored final as a distinct ring and does not invent a tree on unknown snapshots', async () => {
    const dto = enemy();
    const view = mount(EnemyBattleDossier, { props: { enemy: dto } });
    expect(view.find('[data-enemy-talent-open]').exists()).toBe(false);
    await view.setProps({ enemy: { ...dto, combatant: { ...dto.combatant,
      enemyTalents: { level: 3, branchName: 'Unique', branchRank: 1, branchSize: 1, talents: [
        { name: 'Innate', kind: 'Innate', detail: 'Toujours actif.' },
        { name: 'Branche active', kind: 'Branch', detail: 'Premier point.' },
        { name: 'Terreur', kind: 'Final', detail: 'Effet sur tout le groupe.' },
      ] },
    } } });
    await view.get('[data-enemy-talent-open]').trigger('click');
    const dialog = view.get('dialog');
    await dialog.get('[data-enemy-talent="2"]').trigger('click');
    expect(dialog.get('[data-enemy-talent-detail]').text()).toContain('Talent final');
    expect(dialog.get('[data-enemy-talent-detail]').text()).toContain('Effet sur tout le groupe.');
    expect(dialog.findAll('[data-empty-ring]')).toHaveLength(0);
    view.unmount();
  });

  it('shows the Sentinelle training tree with the actual lower-case API labels', async () => {
    const dto = enemy();
    dto.combatant.enemyTalents = { level: 7, branchName: 'Bastion', branchRank: 1, branchSize: 1,
      talents: [
        { name: 'Sceau du Seuil', kind: 'innate', detail: 'Marque un rang adverse.' },
        { name: 'Nœud de garde', kind: 'talent', detail: 'Confère de la garde.' },
        { name: 'Dernière Porte', kind: 'final', detail: 'Marque deux rangs adverses.' },
      ] };
    const view = mount(EnemyBattleDossier, { props: { enemy: dto } });
    await view.get('[data-enemy-talent-open]').trigger('click');
    const dialog = view.get('[data-talent-atlas="enemy"]');
    expect(dialog.findAll('button[data-enemy-talent]')).toHaveLength(3);
    await dialog.get('[data-enemy-talent="2"]').trigger('click');
    expect(dialog.get('[data-enemy-talent-detail]').text()).toContain('Marque deux rangs adverses.');
    view.unmount();
  });

  it('opens the index over the constellation, then closes it when a talent is chosen', async () => {
    const dto = enemy();
    dto.combatant.enemyTalents = { level: 1, branchName: null, branchRank: 0, branchSize: 5,
      talents: [{ name: 'Frappe de bois', kind: 'Innate', detail: 'Attaque physique.' }] };
    const view = mount(EnemyBattleDossier, { props: { enemy: dto } });
    await view.get('[data-enemy-talent-open]').trigger('click');
    const dialog = view.get('[data-talent-atlas="enemy"]');
    expect(dialog.find('nav[aria-label="Talents actifs"]').exists()).toBe(false);
    await dialog.get('.rings-index-toggle').trigger('click');
    const index = dialog.get('nav[aria-label="Talents actifs"]');
    expect(index.attributes('data-atlas-float')).toBe('left');
    await index.get('[data-enemy-talent-index="0"]').trigger('click');
    expect(dialog.find('nav[aria-label="Talents actifs"]').exists()).toBe(false);
    expect(dialog.get('[data-enemy-talent-detail]').attributes('data-atlas-float')).toBe('right');
    view.unmount();
  });

  it('restores focus on the dossier button after escaping the nested view without closing the dossier', async () => {
    const dto = enemy();
    dto.combatant.enemyTalents = { level: 1, branchName: null, branchRank: 0, branchSize: 5,
      talents: [{ name: 'Frappe de bois', kind: 'Innate', detail: 'Attaque physique.' }] };
    const view = mount(EnemyBattleDossier, { attachTo: document.body, props: { enemy: dto } });
    const opener = view.get<HTMLButtonElement>('[data-enemy-talent-open]');
    opener.element.focus();
    await opener.trigger('click');
    const dialog = view.get('dialog');
    expect(dialog.element.contains(document.activeElement)).toBe(true);
    expect(dialog.text()).toContain('Aucune branche active');
    await dialog.trigger('keydown', { key: 'Escape', repeat: true });
    expect(view.find('dialog').exists()).toBe(true);
    await dialog.trigger('keydown', { key: 'Escape' });
    expect(view.find('dialog').exists()).toBe(false);
    expect(view.emitted('close')).toBeUndefined();
    expect(document.activeElement).toBe(opener.element);
    await opener.trigger('keydown', { key: 'Escape' });
    expect(view.emitted('close')).toHaveLength(1);
    view.unmount();
  });

  it('reports server-projected affinities and effective multipliers, excluding internal register codes', () => {
    const view = mount(EnemyBattleDossier, { props: { enemy: enemy() } });
    expect(view.get('[data-outcome="Weak"]').text()).toContain('Faiblesse · ×1,5');
    expect(view.get('[data-outcome="Weak"]').text()).toContain('Mémoire');
    expect(view.get('[data-outcome="Immune"]').text()).toContain('Immunité');
    expect(view.get('[data-outcome="Immune"]').text()).not.toContain('×0');
  });

  it('does not make up unknown rarity, statistics, register or a duplicate attack register', async () => {
    const dto = enemy();
    dto.combatant.naturalEmotionalRegister = dto.combatant.effectiveAttackRegister;
    dto.combatant.attackPower = Number.NaN;
    dto.combatant.incomingAffinities = [];
    dto.combatant.skills = [];
    dto.combatant.status = 'Defeated';
    const view = mount(EnemyBattleDossier, { props: { enemy: dto, rarity: 'NoSuchRarity' } });
    expect(view.find('[data-enemy-rarity]').exists()).toBe(false);
    expect(view.text()).toContain('K.O.');
    expect(view.text()).not.toContain('NoSuchRarity');
    expect(view.text()).not.toContain('Registre d’attaque');
    expect(view.text()).not.toContain('NaN');
    expect(view.text()).not.toContain('undefined');
    expect(view.text()).not.toContain('Aucune faiblesse ni résistance signalée.');
    expect(view.text()).toContain('Aucune technique renseignée.');

    await view.setProps({ enemy: { ...dto, combatant: { ...dto.combatant, rarity: 'Uncommon' } } as TacticalCombatantRuntimeDto, rarity: null });
    expect(view.get('h2').attributes('data-enemy-rarity')).toBe('uncommon');
  });

  it('contains click and keyboard interactions without dispatching a battle action', async () => {
    const outerClick = vi.fn();
    const outerKeyboard = vi.fn();
    const close = vi.fn();
    const view = mount(defineComponent({
      setup: () => () => h('div', { onClick: outerClick, onKeydown: outerKeyboard }, [
        h(EnemyBattleDossier, { enemy: enemy(), onClose: close }),
      ]),
    }));
    await view.get('.dossier-body').trigger('click');
    await view.get('.dossier-body').trigger('keydown', { key: '3' });
    expect(outerClick).not.toHaveBeenCalled();
    expect(outerKeyboard).not.toHaveBeenCalled();
    expect(close).not.toHaveBeenCalled();
    const closeButton = view.get('[aria-label="Fermer le dossier ennemi"]');
    await closeButton.trigger('click');
    expect(close).toHaveBeenCalledTimes(1);
    expect(outerClick).not.toHaveBeenCalled();
    await closeButton.trigger('keydown', { key: 'Escape' });
    expect(close).toHaveBeenCalledTimes(2);
    expect(outerKeyboard).not.toHaveBeenCalled();
  });
});
