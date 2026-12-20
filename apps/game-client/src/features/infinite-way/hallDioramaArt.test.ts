import { afterEach, describe, expect, it, vi } from 'vitest'
import { Group, Mesh, PerspectiveCamera, PlaneGeometry, ShapeGeometry, Sprite, Texture, TextureLoader } from 'three'
import { createHallDioramaArt } from './hallDioramaArt'

function mockTextures() {
  const finishes: (() => void)[] = []
  const textures: Texture[] = []
  const failures: (() => void)[] = []
  vi.spyOn(TextureLoader.prototype, 'load').mockImplementation((_url, ready, _progress, failure) => {
    const texture = new Texture()
    textures.push(texture)
    finishes.push(() => ready?.(texture))
    failures.push(() => failure?.(new Error('Texture failed to load')))
    return texture
  })
  return { finishes, textures, failures }
}

function cameraFrom(x: number, z: number) {
  const camera = new PerspectiveCamera(39, 1, .1, 180)
  camera.position.set(x, 8, z)
  camera.lookAt(0, 0, 0)
  return camera
}

afterEach(() => vi.restoreAllMocks())

describe('Hall diorama art', () => {
  it('keeps the approved scale and motif and redraws only when all four textures are ready', () => {
    const { finishes, textures } = mockTextures()
    const ready = vi.fn()
    const art = createHallDioramaArt(ready)
    const floor = art.group.getObjectByName('hall-diorama-floor')
    expect(floor).toBeInstanceOf(Mesh)
    expect(((floor as Mesh).geometry as PlaneGeometry).parameters).toMatchObject({ width: 14, height: 14 })
    expect(textures[0]!.repeat.toArray()).toEqual([2, 2])
    expect(textures[0]!.offset.toArray()).toEqual([-.5, 0])
    expect(art.group.getObjectByName('hall-diorama-wall-2')).toBeUndefined()
    finishes.slice(0, 3).forEach(finish => finish())
    expect(ready).not.toHaveBeenCalled()
    finishes[3]!()
    expect(ready).toHaveBeenCalledOnce()
    art.dispose()
  })

  it('does not present a room with an incomplete texture set', () => {
    const { finishes, failures } = mockTextures()
    const ready = vi.fn(), failed = vi.fn()
    const art = createHallDioramaArt(ready, undefined, failed)
    failures[0]!()
    failures[1]!()
    finishes.slice(2).forEach(finish => finish())
    expect(failed).toHaveBeenCalledOnce()
    expect(ready).not.toHaveBeenCalled()
    art.dispose()
  })

  it('extends exploration to 24 × 20 without scaling the carpet, door or columns', () => {
    const { textures } = mockTextures()
    const art = createHallDioramaArt(undefined, { width: 24, depth: 20 })
    const floor = art.group.getObjectByName('hall-diorama-floor')
    expect(((floor as Mesh).geometry as PlaneGeometry).parameters).toMatchObject({ width: 2.06, height: 20 })
    expect(textures[0]!.repeat.toArray()).toEqual([1, 1])
    const column = art.group.getObjectByName('hall-diorama-column-0')!
    expect(column.position.x).toBeCloseTo(-11.32)
    expect(column.scale.toArray()).toEqual([.74, 1, .74])
    const end = art.group.getObjectByName('hall-diorama-wall-0')!
    expect(end.position.z).toBeCloseTo(-9.96)
    const door = end.getObjectByName('hall-diorama-door') as Mesh
    expect((door.geometry as PlaneGeometry).parameters.width).toBeCloseTo(4.72)
    art.dispose()
  })

  it('builds the three secondary passages only for the exploration diorama', () => {
    mockTextures()
    const art = createHallDioramaArt(undefined, { width: 24, depth: 20 })
    const combat = createHallDioramaArt()
    for (const lane of [1, 7, 9]) {
      expect(art.group.getObjectByName('hall-diorama-side-door-' + lane)).toBeInstanceOf(Group)
      expect(combat.group.getObjectByName('hall-diorama-side-door-' + lane)).toBeUndefined()
    }
    const indicator = art.group.getObjectByName('hall-diorama-exit-signal-9')!
    expect(indicator.visible).toBe(false)
    art.setReachableDoors([9])
    expect(indicator.visible).toBe(true)
    art.setReachableDoors([])
    expect(indicator.visible).toBe(false)
    art.dispose()
    combat.dispose()
  })

  it('fits the left and right doors inside their side-wall bays with painted Hall motifs', () => {
    const { textures } = mockTextures()
    const art = createHallDioramaArt(undefined, { width: 24, depth: 20 })
    art.group.updateMatrixWorld(true)
    const door = (lane: number) => art.group.getObjectByName('hall-diorama-side-door-' + lane)!
    for (const [lane, wall] of [[1, 1], [7, 0], [9, 3]] as const) {
      expect(door(lane).parent?.name).toBe('hall-diorama-wall-' + wall)
      expect((door(lane).getObjectByName('hall-door-illustrated-inlay') as Mesh)?.material)
        .toMatchObject({ map: textures[8] })
      if (lane !== 7) expect(Math.abs(door(lane).position.x)).toBeLessThan(1.25)
    }
    art.update(cameraFrom(5, 28), .016, 1)
    expect(door(1).parent?.visible).toBe(true)
    expect(door(9).parent?.visible).toBe(true)
    art.update(cameraFrom(28, 0), .016, 2)
    expect(door(1).parent?.visible).toBe(true)
    expect(door(9).parent?.visible).toBe(false)
    art.dispose()
  })

  it('replaces the window bay beside the stairs and recesses the Turtle leaf inside its opening', () => {
    const { textures } = mockTextures()
    const art = createHallDioramaArt(undefined, { width: 24, depth: 20 })
    const wall = art.group.getObjectByName('hall-diorama-wall-0')!
    const bay = wall.getObjectByName('hall-diorama-turtle-bay') as Mesh<ShapeGeometry>
    const turtle = wall.getObjectByName('hall-diorama-side-door-7')!
    const leaf = turtle.getObjectByName('hall-door-illustrated-inlay')!
    expect(bay.material).toMatchObject({ map: textures[1] })
    const shape = bay.geometry.parameters.shapes
    expect((Array.isArray(shape) ? shape[0] : shape)?.holes).toHaveLength(1)
    expect(turtle.position.z + leaf.position.z).toBeLessThan(bay.position.z - .05)
    expect(turtle.getObjectByName('hall-diorama-exit-signal-7')!.position.z).toBeLessThan(.55)
    expect(wall.getObjectByName('hall-diorama-door')!.position.x).toBe(0)
    art.dispose()
  })

  it('opens the near side and hides foreground columns in the rotated stage', () => {
    mockTextures()
    const art = createHallDioramaArt()
    const stage = new Group()
    stage.rotation.y = Math.PI / 2
    stage.scale.setScalar(1.76)
    stage.add(art.group)
    const wall = (i: number) => art.group.getObjectByName(`hall-diorama-wall-${i}`)!
    const column = (i: number) => art.group.getObjectByName(`hall-diorama-column-${i}`)!
    art.update(cameraFrom(20, 0), .016, 1)
    expect(wall(0).visible).toBe(true)
    expect([wall(1).visible, wall(3).visible]).toEqual([false, false])
    expect([column(0).visible, column(3).visible]).toEqual([true, false])
    art.update(cameraFrom(0, -20), .016, 2)
    expect([wall(0).visible, wall(1).visible, wall(3).visible]).toEqual([false, true, false])
    art.dispose()
  })

  it('extinguishes flares, preserves the base lights and lets combat hide chairs and their shadows', () => {
    mockTextures()
    const art = createHallDioramaArt()
    const flares: Sprite[] = []
    art.group.traverse(child => { if (child instanceof Sprite) flares.push(child) })
    expect(flares).toHaveLength(18)
    const camera = cameraFrom(0, 20)
    art.update(camera, .016, 0, false)
    expect(flares.every(flare => !flare.visible)).toBe(true)
    expect(art.group.getObjectByName('hall-diorama-lighting')!.visible).toBe(true)
    art.setFurnitureVisible(false)
    expect(art.group.getObjectByName('hall-diorama-furniture')!.visible).toBe(false)
    art.update(camera, .016, 1)
    expect(flares.every(flare => flare.visible)).toBe(true)
    art.dispose()
  })

  it('uses coordinated painted features throughout exploration and lights each fixture once', () => {
    const { finishes, textures } = mockTextures()
    const ready = vi.fn()
    const art = createHallDioramaArt(ready, { width: 24, depth: 20 })
    const sconce = art.group.getObjectByName('hall-diorama-painted-sconce') as Mesh
    const flame = art.group.getObjectByName('hall-diorama-painted-flame') as Mesh
    const column = art.group.getObjectByName('hall-diorama-column-2')!
    const paint = column.getObjectByName('hall-diorama-painted-column') as Mesh
    expect(column.children).toEqual([paint])
    expect(paint.material).toMatchObject({ map: textures[4], depthWrite: true, alphaTest: .42 })
    expect(sconce.parent?.name).toBe('hall-diorama-wall-0')
    expect(sconce.material).toMatchObject({ map: textures[5] })
    expect(flame.material).toMatchObject({ map: textures[6] })
    expect(sconce.parent?.children.filter(child => child instanceof Sprite &&
      child.position.x === sconce.position.x && child.position.y === sconce.position.y)).toHaveLength(1)
    const named = (label: string) => {
      const result: Mesh[] = []
      art.group.traverse(value => { if (value instanceof Mesh && value.name === label) result.push(value) })
      return result
    }
    const columns = named(paint.name)
    const fixtures = named(sconce.name)
    const flames = named(flame.name)
    expect(columns).toHaveLength(8)
    expect(fixtures).toHaveLength(17)
    expect(flames).toHaveLength(fixtures.length)
    for (const fixture of fixtures) {
      expect(fixture.parent?.children.filter(child => child instanceof Sprite &&
        child.position.x === fixture.position.x && child.position.y === fixture.position.y)).toHaveLength(1)
    }
    expect(named('hall-diorama-painted-cornice')).toHaveLength(3)
    const treads = named('hall-diorama-painted-step-tread')
    const risers = named('hall-diorama-painted-step-riser')
    expect(treads).toHaveLength(5)
    expect(risers).toHaveLength(treads.length)
    expect(treads.every(tread => tread.rotation.x === -Math.PI / 2)).toBe(true)
    expect(risers[4]!.position.y - risers[0]!.position.y).toBeCloseTo(.72)
    expect(risers[4]!.position.z).toBeLessThan(risers[0]!.position.z)
    finishes.slice(0, -1).forEach(finish => finish())
    expect(ready).not.toHaveBeenCalled()
    finishes.at(-1)!()
    expect(ready).toHaveBeenCalledOnce()

    art.update(cameraFrom(11, 20), .016, 1, false)
    expect(column.visible).toBe(true)
    expect(fixtures.every(fixture => fixture.visible)).toBe(true)
    expect(flames.every(effect => !effect.visible)).toBe(true)
    expect(art.group.getObjectByName('hall-diorama-lighting')!.children
      .filter(child => child instanceof Group).flatMap(child => child.children)).toHaveLength(2)
    const rotation = paint.rotation.y
    art.update(cameraFrom(-20, 0), .016, 2)
    expect(column.visible).toBe(false)
    expect(paint.rotation.y).not.toBe(rotation)
    expect(flames.every(effect => effect.visible)).toBe(true)
    const initialFrame = textures[6]!.offset.x
    art.update(cameraFrom(-20, 0), 0, 50)
    expect(textures[6]!.offset.x).toBe(initialFrame)
    art.update(cameraFrom(-20, 0), .20, 51)
    expect(textures[6]!.offset.x).not.toBe(initialFrame)
    const small = createHallDioramaArt()
    expect(small.group.getObjectByName(paint.name)).toBeUndefined()
    expect(small.group.getObjectByName(sconce.name)).toBeUndefined()
    small.dispose()
    art.dispose()
  })

  it('releases each resource once, removes its scene group, and ignores late texture completion', () => {
    const { finishes, textures } = mockTextures()
    const ready = vi.fn()
    const art = createHallDioramaArt(ready)
    const stage = new Group()
    stage.add(art.group)
    const floor = art.group.getObjectByName('hall-diorama-floor') as Mesh
    const releaseFloor = vi.spyOn(floor.geometry, 'dispose')
    const releaseTextures = textures.map(texture => vi.spyOn(texture, 'dispose'))
    art.dispose()
    art.dispose()
    finishes.forEach(finish => finish())
    expect(ready).not.toHaveBeenCalled()
    expect(stage.children).toHaveLength(0)
    expect(releaseFloor).toHaveBeenCalledOnce()
    for (const release of releaseTextures) expect(release).toHaveBeenCalledOnce()
  })
})
