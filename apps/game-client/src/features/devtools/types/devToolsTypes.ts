import type { RoomWeatherType } from '../../room-climate/roomClimateDisplay';
import type { TacticalCombatRuntimeDto } from '../../combat/types/combatContracts';
import type { RunDto } from '../../runs/types/runTypes';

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

export type RoomClimateKey = 'None' | RoomWeatherType;

export type DevToolsStatusKey = 'unknown' | 'available' | 'unavailable';
