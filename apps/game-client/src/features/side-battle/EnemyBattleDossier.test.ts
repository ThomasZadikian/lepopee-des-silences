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

  it('shows the specific unit’s rank, known rarity, combat stats, register and actual techniques', () => {
    const view = mount(EnemyBattleDossier, {
      props: {
        enemy: enemy(), rarity: 'Rare',
        skillDescriptions: { 'private.technique': 'Attaque de la sentinelle sur le même rang.' },
      },
    });
    const text = view.text();
    expect(view.get('aside').attributes('aria-labelledby')).toBe(view.get('h2').attributes('id'));
    expect(view.get('h2').text()).toBe('Sentinelle du seuil');
    expect(view.get('[data-rarity="rare"]').text()).toBe('Rare');
    expect(text).toContain('Rang Milieu');
    expect(text).toContain('Position 2');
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

  it('describes the exact level, branch and unlocked talents supplied by the engine', async () => {
    const dto = enemy();
    const innate = { name: 'Frappe de bois', kind: 'Innate', detail: 'Attaque physique innée.' } as const;
    dto.combatant.rarity = 'Rare';
    dto.combatant.rarityStatBonusPercent = 25;
    dto.talentStatBonusPercent = 10;
    dto.combatant.enemyTalents = { level: 2, branchName: 'Déni', branchRank: 1, branchSize: 5,
      talents: [innate, { name: 'Arc-bouté', kind: 'Branch', detail: 'Donne 6 points de garde.' }] };
    const view = mount(EnemyBattleDossier, { props: { enemy: dto } });
    expect(view.get('.dossier-meta').text()).toContain('Niveau 2');
    expect(view.get('.dossier-talents').text()).toContain('Branche : Déni');
    expect(view.get('.dossier-talents').text()).toContain('1/5 talents');
    expect(view.get('.dossier-talents').text()).toContain('Donne 6 points de garde.');
    expect(view.get('.dossier-talents').text()).toContain('Talents : +10 % aux caractéristiques de base');
    expect(view.get('.dossier-talents li:nth-child(2)').text()).toContain('Ce point de talent ajoute +10 %');
    expect(view.get('.dossier-talents li:first-child').text()).not.toContain('+10 %');
    expect(view.text()).toContain('Rareté : +25 %');
    expect(view.get('.dossier-talents').text()).not.toContain('Sursaut mécanique');

    await view.setProps({ enemy: { ...dto, combatant: { ...dto.combatant,
      enemyTalents: { level: 1, branchName: null, branchRank: 0, branchSize: 5, talents: [innate] },
    } } });
    expect(view.get('.dossier-talents').text()).toContain('Aucune branche active');
    expect(view.get('.dossier-talents').text()).not.toContain('Arc-bouté');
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
    expect(view.find('[data-rarity]').exists()).toBe(false);
    expect(view.text()).toContain('K.O.');
    expect(view.text()).not.toContain('NoSuchRarity');
    expect(view.text()).not.toContain('Registre d’attaque');
    expect(view.text()).not.toContain('NaN');
    expect(view.text()).not.toContain('undefined');
    expect(view.text()).not.toContain('Aucune faiblesse ni résistance signalée.');
    expect(view.text()).toContain('Aucune technique renseignée.');

    await view.setProps({ enemy: { ...dto, combatant: { ...dto.combatant, rarity: 'Uncommon' } } as TacticalCombatantRuntimeDto, rarity: null });
    expect(view.get('[data-rarity="uncommon"]').text()).toBe('Non commun');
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
