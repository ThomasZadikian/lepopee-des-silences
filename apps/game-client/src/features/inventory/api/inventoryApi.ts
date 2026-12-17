import { gameEngineApi } from '../../../shared/api/gameEngineApi';
import type { GetRunInventoryResponse, UseRunItemResponse } from '../types/inventoryTypes';

import type { RunDto } from '../../runs/types/runTypes';

export const inventoryApi = {
  changeRunEquipment(runId: string, characterId: string, position: string, itemId: string | null, upgradeFromKey?: string) {
    return gameEngineApi.post<{ run: RunDto }>(
      `/api/v2/runs/${runId}/party/${characterId}/equipment/${position}`,
      { itemId, ...(upgradeFromKey && { upgradeFromKey }) },
    );
  },

  getRunInventory(runId: string) {
    return gameEngineApi.get<GetRunInventoryResponse>(
      `/api/v2/runs/${runId}/inventory`,
    );
  },

  useItem(runId: string, itemId: string, targetCharacterId?: string) {
    const path = `/api/v2/runs/${runId}/inventory/${itemId}/use`;
    return targetCharacterId
      ? gameEngineApi.post<UseRunItemResponse>(path, { targetCharacterId })
      : gameEngineApi.post<UseRunItemResponse>(path);
  },

};
