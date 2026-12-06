import type { TacticalCombatRuntimeDto } from '../../combat/types/combatContracts';
import type { RunDto, RunPartyMemberDto } from '../../runs/types/runTypes';

export type DevToolsSkillTarget = Pick<RunPartyMemberDto, 'id' | 'displayName' | 'skills'>;

export type DevToolsStatusResponse = {
  enabled: boolean;
  environment: string;
};

export type DevToolsRunResponse = {
  message: string;
  run: RunDto;
};

export type DevToolsCombatResponse = {
  message: string;
  combat: TacticalCombatRuntimeDto;
};

export type DevToolsCombatRiskTier = 'Calme' | 'Tendu' | 'Dangereux' | 'Perilleux' | 'Fatal';

export type DevToolsCombatScenarioResponse = {
  message: string;
  run: RunDto;
  encounterDraft: {
    riskLevel: number;
    encounterType: string;
  };
  combat: TacticalCombatRuntimeDto;
  tacticalEvents: unknown[];
};

export type DevToolsPsycheStep = {
  depth: number;
  dominant: string;
  distribution: Record<string, number>;
};

export type DevToolsRunPsycheResponse = {
  runId: string;
  dominant: string;
  current: Record<string, number>;
  trajectory: DevToolsPsycheStep[];
};

export type PalaceRoomStateKey = 'Neutral' | 'Silent' | 'Painful' | 'Enraged' | 'Violent';

export type RoomClimateKey = 'None' | 'Grey' | 'Rain' | 'Heatwave' | 'Hail';

export type DevToolsStatusKey = 'unknown' | 'available' | 'unavailable';
