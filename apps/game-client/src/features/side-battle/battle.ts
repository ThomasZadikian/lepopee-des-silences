import type { CombatMotion } from '../combat/types/combatContracts';
export type { CombatMotion } from '../combat/types/combatContracts';
import type { CombatantStatusEffectDto, EmotionalRegisterCode } from '../combat/types/combatContracts';
import type { CombatRank } from './ranks';

export type BattleAction = 'strike' | 'cover' | 'interrupt' | 'pass' | 'move' | 'enemy';
export type BattlePose = {
  actor: string;
  target: string;
  action: BattleAction;
  message: string;
  motion?: CombatMotion;
  previousRank?: CombatRank;
  riposteChain?: 'opening' | 'closing';
  interpose?: { protectorId: string; protectedId: string; protectedRank?: CombatRank };
};
type Side = 'ally' | 'enemy';
export type Fighter = {
  id: string; name: string; side: Side; figure: string;
  hp: number; maxHp: number;
  level?: number | null;
  rarity?: string | null;
  isBoss?: boolean;
  inInitiative?: boolean;
  rank: CombatRank;
  isRearProtected?: boolean;
  counterGuardPrimed?: boolean;
  guardDesignatedBy?: string;
  delayedRiposteRound?: number;
  guardianProtectedBy?: { id: string; name: string };
  slot?: number;
  mana?: number; maxMana?: number; guard?: number; charge?: number;
  attackRegister?: EmotionalRegisterCode;
  spellRegisters?: Readonly<Record<string, EmotionalRegisterCode>>;
  spellRegistersByName?: Readonly<Record<string, EmotionalRegisterCode>>;
  /** Learned techniques of a unit with a declared enemy talent build. */
  enemyTalentSkillNames?: readonly string[];
  periodicEffects?: readonly CombatantStatusEffectDto[];
  otherEffects?: readonly CombatantStatusEffectDto[];
};
export type Battle = {
  fighters: Fighter[];
  cursor: number;
  round: number;
  outcome: 'active' | 'victory' | 'defeat';
  last: BattlePose | null;
};

export function currentActor(battle: Battle): Fighter | null {
  const candidate = battle.fighters[battle.cursor];
  return battle.outcome === 'active' && candidate && candidate.hp > 0 ? candidate : null;
}

export function hasRearProtectionAura(fighter: Fighter): boolean {
  return fighter.side === 'ally' && fighter.hp > 0 && fighter.isRearProtected === true;
}

/** All active protections share one silhouette outline per living ally. */
export function hasAllyProtectionAura(fighter: Fighter): boolean {
  return fighter.side === 'ally' && fighter.hp > 0 && (fighter.isRearProtected === true
    || fighter.guardDesignatedBy !== undefined || fighter.delayedRiposteRound !== undefined
    || fighter.guardianProtectedBy !== undefined);
}
