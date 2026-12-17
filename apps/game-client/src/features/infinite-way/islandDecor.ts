/** All authored rooms in the non-canonical testing world share its coastal kit. */
export function isDeveloperIslandRoom(key?: string | null) {
  return key?.startsWith('room.developer-island.') ?? false;
}

export const ISLAND_PALETTE = {
  sky: '#517f8e',
  haze: '#9ab9ae',
  sea: '#2b7c86',
  stone: '#8fa29f',
  lightStone: '#c4c6a9',
  shadow: '#3e5a62',
  deep: '#253f52',
  brass: '#bd8b52',
  gold: '#ffe5a0',
  enamel: '#247980',
  pine: '#275c55',
  needle: '#538270',
} as const;
