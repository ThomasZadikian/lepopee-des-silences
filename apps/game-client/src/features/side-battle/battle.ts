import type { CombatantStatusEffectDto, EmotionalRegisterCode } from '../combat/types/combatContracts';
import type { CombatRank } from './ranks';

export type BattleAction = 'strike' | 'cover' | 'interrupt' | 'pass' | 'move' | 'enemy';
type Side = 'ally' | 'enemy';
export type Fighter = {
  id: string; name: string; side: Side; figure: string;
  hp: number; maxHp: number;
  rank: CombatRank;
  slot?: number;
  mana?: number; maxMana?: number; guard?: number; charge?: number;
  attackRegister?: EmotionalRegisterCode;
  spellRegisters?: Readonly<Record<string, EmotionalRegisterCode>>;
  periodicEffects?: readonly CombatantStatusEffectDto[];
};
export type Battle = {
  fighters: Fighter[];
  cursor: number;
  round: number;
  outcome: 'active' | 'victory' | 'defeat';
  last: { actor: string; target: string; action: BattleAction; message: string } | null;
};

export function currentActor(battle: Battle): Fighter | null {
  return battle.outcome === 'active' ? battle.fighters[battle.cursor] ?? null : null;
}
