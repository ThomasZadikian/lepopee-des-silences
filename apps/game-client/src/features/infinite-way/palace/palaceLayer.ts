import { Sprite, SpriteMaterial, SRGBColorSpace, TextureLoader, Vector3, type Camera, type Scene } from 'three'
import { signFor, type PalaceView } from './palaceLife'
import furniture from './mobilier.webp'
import people from './habitants.webp'
import interiors from './salles.webp'
import staff from './veilleurs.webp'

type Point = { x: number; z: number }
type Slot = Point & { url: string; tile: number; size: number }
const occupation: Record<string, [string, number]> = {
  ordinaire: [people, 1], deuil: [people, 0], fete: [people, 2], melancolique: [people, 3],
  hostile: [staff, 0], assoupi: [staff, 1], curieux: [staff, 2], bienveillant: [staff, 3], oublie: [people, 1],
}

export function slots(view: PalaceView | null | undefined, palier: boolean, reserved: readonly Point[]): Slot[] {
  if (!view || view.version !== 2) return []
  const actor = occupation[view.theme]
  if (!actor) return []
  const [url, row] = actor
  const side = palier ? 9.35 : 8.85
  const index = ['deuil', 'fete', 'melancolique', 'hostile', 'assoupi', 'curieux', 'bienveillant', 'oublie'].indexOf(view.theme)
  const picks: Slot[] = [
    { x: -side, z: -1.6, url, tile: row * 4, size: 1.65 },
    { x: side, z: 2.45, url: interiors, tile: Math.max(0, index) + (palier ? 8 : 0), size: 1.85 },
    { x: side, z: -3.1, url: people, tile: view.theme === 'fete' ? 12 : 4, size: 1.55 },
    { x: -side, z: 3.2, url: furniture, tile: signFor(view.theme), size: 1.6 },
  ]
  return picks.slice(0, view.theme === 'ordinaire' ? 1 : Math.min(4, view.intensity + 1))
    .filter(p => !reserved.some(r => Math.hypot(p.x - r.x, p.z - r.z) < 1.95))
}

export function createPalaceLayer(scene: Scene, palier: boolean, y: number, redraw: () => void) {
  const loader = new TextureLoader()
  const cards: { sprite: Sprite; slot: Slot }[] = []
  let signature = ''
  let protectedPoints: Vector3[] = []
  const projected = new Vector3()
  const center = new Vector3()
  function dispose() {
    for (const { sprite } of cards) {
      sprite.removeFromParent()
      sprite.material.map?.dispose()
      sprite.material.dispose()
    }
    cards.length = 0
    signature = ''
  }
  function update(view: PalaceView | null | undefined, reserved: Point[]) {
    protectedPoints = reserved.map(p => new Vector3(p.x, y + .55, p.z))
    const plan = slots(view, palier, reserved)
    const key = JSON.stringify(plan)
    if (signature === key) return
    dispose()
    signature = key
    for (const slot of plan) {
      const texture = loader.load(slot.url, loaded => {
        if (cards.some(c => c.sprite.material.map === loaded)) redraw()
      })
      texture.colorSpace = SRGBColorSpace
      texture.repeat.set(.247, .247)
      const sprite = new Sprite(new SpriteMaterial({ map: texture, depthWrite: false, transparent: true }))
      sprite.center.set(.5, 0)
      sprite.scale.setScalar(slot.size)
      sprite.position.set(slot.x, y, slot.z)
      sprite.visible = false
      scene.add(sprite)
      cards.push({ sprite, slot })
    }
  }
  function draw(camera: Camera, seconds: number, player: Point) {
    for (const { sprite, slot } of cards) {
      const texture = sprite.material.map!
      if (!texture.image) continue
      const phase = seconds ? (seconds + Math.abs(slot.z)) % 10 : 0
      const frame = (slot.url === furniture || slot.url === interiors) ? 0 : phase < 4 ? 0 : phase < 4.3 ? 1 : phase < 6 ? 2 : phase < 7 ? 3 : 0
      const tile = slot.tile + frame
      texture.offset.set((tile % 4) / 4 + .0015, (3 - Math.floor(tile / 4)) / 4 + .0015)
      center.set(slot.x, y + slot.size / 2, slot.z).project(camera)
      sprite.visible = Math.hypot(player.x - slot.x, player.z - slot.z) > 2.2 && !protectedPoints.some(p => {
        projected.copy(p).project(camera)
        return Math.abs(projected.x - center.x) < .105 && Math.abs(projected.y - center.y) < .18
      })
    }
  }
  return { update, draw, dispose }
}
