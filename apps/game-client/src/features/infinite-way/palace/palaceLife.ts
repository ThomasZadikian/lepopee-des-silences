export type PalaceView = {
  version: number
  theme: string
  name: string
  intensity: number
  notice: string
  activity: string
  nextStep?: string | null
  lastInteraction?: string | null
  nuance?: string | null
  offers: { id: string; title: string; hint?: string | null; choices: { id: string; label: string }[] }[]
  history: string[]
  traces?: string[]
}

const signs: Record<string, number> = {
  ordinaire: 2, deuil: 4, fete: 6, melancolique: 8, hostile: 9,
  assoupi: 10, curieux: 11, bienveillant: 12, oublie: 13,
}
export function signFor(theme: string) { return signs[theme] ?? 2 }

export function actorRow(name: string) {
  return ['porteur', 'mina', 'thomas', 'mane'].findIndex(key =>
    name.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().includes(key))
}

export function cell(index: number) {
  return { backgroundPosition: `${(index % 4) * 100 / 3}% ${Math.floor(index / 4) * 100 / 3}%` }
}
