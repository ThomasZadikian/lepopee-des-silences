import type { RunDto } from '../../runs/types/runTypes';
import type { RewardOfferDto } from '../../rewards/types/rewardTypes';
import type { HallSpatialCell } from './hallSpatialPreviewApi';

export type HallSpatialMerchantAction = 'buy' | 'sell';
export type HallSpatialMerchantQuote = Readonly<{ displayName: string; price: number; description?: string }>;
export type HallSpatialMerchantView = Readonly<{
  siteId: 'comptoir-du-hall';
  approachCell: HallSpatialCell;
  range: number;
  canInteract: boolean;
  runRevision: number;
  state: 'available' | 'pending' | 'traded';
  purchase: (HallSpatialMerchantQuote & { definitionKey: string }) | null;
  sales: readonly (HallSpatialMerchantQuote & { itemId: string })[];
  pendingAttemptId: string | null;
  lastTrade: { action: HallSpatialMerchantAction; price: number } | null;
}>;
export type HallSpatialMerchantOrder = Readonly<{
  requestId: string;
  expectedRunRevision: number;
  expectedMovementRevision: number;
  expectedGeometryRevision: number;
  action: HallSpatialMerchantAction;
  itemId?: string;
}>;
export type HallSpatialMerchantResult = Readonly<{
  status: 'Purchased' | 'Sold' | 'Replayed' | 'Pending' | 'InsufficientFunds';
  view: HallSpatialMerchantView;
  run?: RunDto | null;
}>;

export const spatialMerchantBuyChoice = 'spatial-merchant-buy';
const validPrice = (price: number) => Number.isSafeInteger(price) && price >= 0;
const validQuote = (q: HallSpatialMerchantQuote) => q && validPrice(q.price)
  && typeof q.displayName === 'string' && !!q.displayName.trim()
  && (q.description === undefined || typeof q.description === 'string');
export function isHallSpatialMerchantView(value: HallSpatialMerchantView | null | undefined,
  walkable: (cell: HallSpatialCell) => boolean, validId: (id: string) => boolean): value is HallSpatialMerchantView {
  if (!value || value.siteId !== 'comptoir-du-hall' || !walkable(value.approachCell) || value.range !== 1.25
    || typeof value.canInteract !== 'boolean' || !Number.isSafeInteger(value.runRevision) || value.runRevision < 0
    || !['available', 'pending', 'traded'].includes(value.state) || !Array.isArray(value.sales)
    || value.sales.some(sale => !validQuote(sale) || typeof sale.itemId !== 'string' || !validId(sale.itemId))
    || new Set(value.sales.map(sale => sale.itemId)).size !== value.sales.length
    || (value.purchase !== null && (!validQuote(value.purchase) || typeof value.purchase.definitionKey !== 'string' || !value.purchase.definitionKey.trim()))) return false;
  return (value.state === 'pending' ? typeof value.pendingAttemptId === 'string' && validId(value.pendingAttemptId) : value.pendingAttemptId === null)
    && (value.state === 'traded' ? !!value.lastTrade && ['buy', 'sell'].includes(value.lastTrade.action) && validPrice(value.lastTrade.price) : value.lastTrade === null);
}

/** Adapter for the existing Nocturne panel only. No reward offer is created or consumed. */
export function merchantPresentation(view: HallSpatialMerchantView): RewardOfferDto {
  return {
    id: view.siteId,
    choices: [
      ...(view.purchase ? [{
        id: spatialMerchantBuyChoice, rewardType: 'TemporaryItem', label: view.purchase.displayName,
        description: view.purchase.description ?? '', palaceShardCost: view.purchase.price,
      }] : []),
      ...view.sales.map(sale => ({ id: sale.itemId, rewardType: 'MerchantSale',
        label: sale.displayName, description: sale.description ?? '', palaceShardSalePrice: sale.price })),
    ],
  };
}
