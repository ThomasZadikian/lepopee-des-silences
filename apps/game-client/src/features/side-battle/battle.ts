import type { CombatMotion } from '../combat/types/combatContracts';
export type { CombatMotion } from '../combat/types/combatContracts';
import type { CombatantStatusEffectDto, EmotionalRegisterCode } from '../combat/types/combatContracts';
import type { SpellFootprintTone } from './spellFootprint';
import type { NativeStrikeArt } from './nativeStrikeArt';
import type { MannequinSpellArt } from './mannequinSpellArt';
import type { PlateauArt } from './plateauSignature';
import type { PorteurMotionArt } from './porteurSpellArt';
import type { HimlitDuelPose } from './himlitDuel';
import type { CombatRank } from './ranks';

export type BattleAction = 'strike' | 'cover' | 'interrupt' | 'pass' | 'move' | 'enemy';
export type StandProudVariant = 'strike' | 'heal' | 'restoration' | 'gold-strike' | 'gold-heal' | 'gold-guard';
export type MotionTiming = { durationMs: number; contactMs: number };
export type BattlePose = {
  actor: string;
  target: string;
  action: BattleAction;
  message: string;
  motion?: CombatMotion;
  timing?: MotionTiming;
  spellFootprint?: SpellFootprintTone;
  porteurArt?: PorteurMotionArt;
  plateauArt?: PlateauArt;
  mannequinArt?: MannequinSpellArt;
  nativeStrikeArt?: NativeStrikeArt;
  reading?: true;
  watcherLantern?: true;
  watcherPull?: true;
  standProud?: StandProudVariant;
  previousRank?: CombatRank;
  riposteChain?: 'opening' | 'closing';
  flurryChain?: 'opening' | 'middle' | 'closing';
  interpose?: { protectorId: string; protectedId: string; protectedRank?: CombatRank };
};
type Side = 'ally' | 'enemy';
export type Fighter = {
  id: string; name: string; side: Side; figure: string; sourceKey?: string | null;
  hp: number; maxHp: number;
  level?: number | null;
  rarity?: string | null;
  rarityStatBonusPercent?: number;
  isBoss?: boolean;
  /** Presentation-only position for the first Hall duel. */
  obscuredDossier?: true;
  himlitDuelPose?: HimlitDuelPose;
  inInitiative?: boolean;
  rank: CombatRank;
  isRearProtected?: boolean;
  counterGuardPrimed?: boolean;
  counterGuardFirm?: boolean;
  secondOpeningReady?: boolean;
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

/** Once reused, a KO enemy stays retired even if its replacement is KO later. */
export function isRetiredEnemy(fighters: readonly Fighter[], fighter: Fighter): boolean {
  if (fighter.hp || fighter.side !== 'enemy' || fighter.slot == null) return false;
  const index = fighters.findIndex(unit => unit.id === fighter.id);
  return fighters.some((unit, i) => unit.id !== fighter.id && unit.side === 'enemy' && unit.slot === fighter.slot
    && (unit.hp > 0 || i > index));
}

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
    || fighter.counterGuardPrimed === true || fighter.secondOpeningReady === true);
}
