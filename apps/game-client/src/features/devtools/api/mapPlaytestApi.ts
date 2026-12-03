import { gameEngineApi } from '../../../shared/api/gameEngineApi';
import type { RunDto, GetOpenRunResponse } from '../../runs/types/runTypes';
import type { MapDraft } from '../map-editor/mapDraft';

const sandboxPath = '/api/dev/v2/sandboxes';
const authorization = (accessToken: string) => ({ Authorization: `Bearer ${accessToken}` });

export const mapPlaytestApi = {
  checkAccess(characterId: string, accessToken: string) {
    return gameEngineApi.getWithHeaders<GetOpenRunResponse>(
      `${sandboxPath}/current?characterId=${encodeURIComponent(characterId)}`, authorization(accessToken),
    );
  },

  start(characterId: string, accessToken: string, draft: MapDraft) {
    return gameEngineApi.postWithHeaders<{ run: RunDto }, { characterId: string; draft: MapDraft }>(
      `${sandboxPath}/map-playtest`, { characterId, draft }, authorization(accessToken),
    );
  },
};
