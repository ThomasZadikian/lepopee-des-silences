import {
  AdditiveBlending, BoxGeometry, BufferGeometry, CylinderGeometry, DataTexture,
  DirectionalLight, DodecahedronGeometry, DoubleSide, Float32BufferAttribute, Group,
  HemisphereLight, LinearFilter, Matrix4, Mesh, MeshBasicMaterial, MeshStandardMaterial, PlaneGeometry, Points,
  PointsMaterial, PointLight, RepeatWrapping, RGBAFormat, Sprite, SpriteMaterial, SRGBColorSpace,
  TextureLoader, Vector3, type Camera, type Material, type Object3D, type Texture,
} from 'three'
import floorUrl from '@/assets/hall-diorama/sol.webp'
import farWallUrl from '@/assets/hall-diorama/fond.webp'
import lateralWallUrl from '@/assets/hall-diorama/lateral.webp'
import salonUrl from '@/assets/hall-diorama/salon.webp'

const GOLD = 0xe0a44c
const STONE = 0x43344b
const DARK = 0x20182d
const HALF_PI = Math.PI / 2

export interface HallDioramaArt {
  readonly group: Group
  update(camera: Camera, dtSeconds: number, timeSeconds: number, lit?: boolean): void
  setFurnitureVisible(visible: boolean): void
  dispose(): void
}

// Shared by the run map and the combat stage; this group owns only static art.
export function createHallDioramaArt(onReady?: () => void): HallDioramaArt {
  const group = new Group()
  group.name = 'hall-diorama'
  const textures = new Set<Texture>()
  const geometries = new Set<BufferGeometry>()
  const materials = new Set<Material>()
  const knownMaterials = new Map<number, MeshStandardMaterial>()
  const loader = new TextureLoader()
  let disposed = false
  let pendingTextures = 4
  let seed = 47

  const random = () => {
    seed = seed * 16807 % 2147483647
    return seed / 2147483647
  }
  const add = <T extends Object3D>(parent: Object3D, object: T, x = 0, y = 0, z = 0): T => {
    object.position.set(x, y, z)
    parent.add(object)
    return object
  }
  const texture = (url: string) => {
    const finished = () => {
      if (--pendingTextures === 0 && !disposed)
        onReady?.()
    }
    const value = loader.load(url, finished, undefined, finished)
    textures.add(value)
    value.colorSpace = SRGBColorSpace
    value.anisotropy = 4
    return value
  }
  const mesh = <M extends Material>(parent: Object3D, geometry: BufferGeometry, material: M, x: number, y: number, z: number) => {
    geometries.add(geometry)
    materials.add(material)
    return add(parent, new Mesh(geometry, material), x, y, z)
  }
  const material = (color: number) => {
    let value = knownMaterials.get(color)
    if (!value) {
      value = new MeshStandardMaterial({ color, roughness: .72, metalness: color === GOLD ? .42 : .08, toneMapped: false })
      knownMaterials.set(color, value)
    }
    return value
  }
  const cube = new BoxGeometry()
  const box = (p: Object3D, x: number, y: number, z: number, w: number, h: number, d: number, c: number) => {
    const value = mesh(p, cube, material(c), x, y, z)
    value.scale.set(w, h, d)
    return value
  }
  const card = (
    p: Object3D, x: number, y: number, z: number, w: number, h: number,
    options: ConstructorParameters<typeof MeshBasicMaterial>[0],
  ) => mesh(p, new PlaneGeometry(w, h), new MeshBasicMaterial({ toneMapped: false, ...options }), x, y, z)

  const lighting = add(group, new Group())
  lighting.name = 'hall-diorama-lighting'
  const hemisphere = add(lighting, new HemisphereLight(0xffe6d9, 0x8977dc, 1.35))
  const keyLight = add(lighting, new DirectionalLight(0xffd49a, 2.1), 5, 12, 7)
  add(lighting, new DirectionalLight(0x9aaaff, 1.6), -6, 1, -7)
  const sconces = add(lighting, new Group())
  const island = add(group, new Group())
  island.name = 'hall-diorama-island'

  const floor = texture(floorUrl)
  floor.wrapS = floor.wrapT = RepeatWrapping
  floor.repeat.set(2, 2)
  floor.offset.x = -.5
  const sideWall = texture(lateralWallUrl)
  const endWall = texture(farWallUrl)
  const salon = texture(salonUrl)

  const foundation = [
    [14.55, -.15, .28, STONE], [14.65, -.33, .09, GOLD], [14.3, -.67, .62, DARK],
    [14.4, -1, .09, GOLD], [14, -1.23, .38, STONE],
  ] as const
  foundation.forEach(([side, y, h, c]) => box(island, 0, y, 0, side, h, side, c))
  const floorMesh = card(island, 0, .005, 0, 14, 14, { map: floor })
  const interiorMaterials = [floorMesh.material]
  floorMesh.name = 'hall-diorama-floor'
  floorMesh.rotation.x = -HALF_PI
  const floorTint = card(island, 0, .007, 0, 14, 14, {
    color: 0x140e26, transparent: true, opacity: 80 / 255, depthWrite: false,
  })
  floorTint.rotation.x = -HALF_PI
  for (let x = -3; x <= 3; x++) {
    for (let z = -3; z <= 3; z++) {
      const height = 1.5 + (4 - Math.hypot(x, z)) * .91 + random() * 1.4
      const color = [0x302440, 0x473355, 0x26223e, 0x433151][Math.floor(random() * 4)]!
      const rock = mesh(island, new CylinderGeometry(1.48, .06, height, 5), material(color),
        x * 1.94, -1.29 - height / 2, z * 1.94)
      rock.rotation.set((random() - .5) * .24, random() * 4, (random() - .5) * .24)
    }
  }

  const floaters: { rock: Mesh; y: number }[] = []
  const floaterGeometry = new DodecahedronGeometry(1)
  for (let i = 0; i < 48; i++) {
    const theta = random() * Math.PI * 2
    const radius = 10 + random() * 5
    const rock = mesh(group, floaterGeometry, material(i % 9 ? STONE : GOLD),
      Math.cos(theta) * radius, random() * 6 - 6, Math.sin(theta) * radius)
    rock.scale.setScalar(.05 + random() ** 3 * .49)
    rock.scale.y *= 1.6
    floaters.push({ rock, y: rock.position.y })
  }
  const starGeometry = new BufferGeometry()
  const positions: number[] = []
  for (let i = 0; i < 3800; i++) {
    const angle = random() * Math.PI * 2
    const height = random() * 2 - 1
    const distance = 45 + random() * 37
    const radial = distance * Math.sqrt(1 - height * height)
    positions.push(radial * Math.cos(angle), distance * height, radial * Math.sin(angle))
  }
  starGeometry.setAttribute('position', new Float32BufferAttribute(positions, 3))
  const starMaterial = new PointsMaterial({ color: 0xffe4bf, size: .095, transparent: true, opacity: .76, toneMapped: false })
  geometries.add(starGeometry)
  materials.add(starMaterial)
  add(group, new Points(starGeometry, starMaterial)).name = 'hall-diorama-stars'

  const gradientSize = 128
  const gradientPixels = new Uint8Array(gradientSize * gradientSize * 4)
  for (let y = 0; y < gradientSize; y++) {
    for (let x = 0; x < gradientSize; x++) {
      const index = (x + y * gradientSize) * 4
      const radius = Math.hypot(x + .5 - 64, y + .5 - 64) / 64
      gradientPixels[index] = gradientPixels[index + 1] = gradientPixels[index + 2] = 255
      gradientPixels[index + 3] = Math.round(Math.max(0, radius < .28
        ? 255 - 127 * radius / .28 : 128 * (1 - radius) / .72))
    }
  }
  const soft = new DataTexture(gradientPixels, gradientSize, gradientSize, RGBAFormat)
  soft.magFilter = soft.minFilter = LinearFilter
  soft.needsUpdate = true
  textures.add(soft)
  const flares: { sprite: Sprite; material: SpriteMaterial }[] = []
  const glow = (p: Object3D, x: number, y: number, z: number, size: number) => {
    const value = new SpriteMaterial({ map: soft, color: 0xff8826, transparent: true, opacity: .45,
      blending: AdditiveBlending, depthWrite: false, toneMapped: false })
    materials.add(value)
    const sprite = add(p, new Sprite(value), x, y, z)
    flares.push({ sprite, material: value })
    sprite.scale.set(size, size, 1)
  }
  const shade = (p: Object3D, x: number, z: number, width: number, depth: number) => {
    const shadow = card(p, x, .022, z, width, depth,
      { map: soft, transparent: true, depthWrite: false, color: 0x100718, opacity: .94 })
    shadow.rotation.x = -HALF_PI
  }

  const walls: { wall: Group; index: number }[] = []
  for (let index = 0; index < 4; index++) {
    const side = add(island, new Group())
    side.rotation.y = index * HALF_PI
    for (let x = -6; x <= 6; x += 2)
      box(side, x, -.67, 7.165, .235, .235, .08, GOLD).rotation.z = Math.PI / 4
    if (index === 2) continue // Open entrance at +Z, never a fourth wall.
    const wall = add(side, new Group(), 0, 0, -6.96)
    wall.name = `hall-diorama-wall-${index}`
    walls.push({ wall, index })
    interiorMaterials.push(card(wall, 0, 3.54, .02, 14, 7.08, { map: index === 0 ? endWall : sideWall }).material)
    for (const [y, h, d, c] of [[7.12, .18, .44, STONE], [7.24, .07, .49, GOLD], [7.31, .1, .38, DARK]] as const)
      box(wall, 0, y, 0, 14.18, h, d, c)
    for (const x of [-5.7, -3.74, -1.72, 1.72, 3.74, 5.7])
      glow(wall, x, 2.73, .1, 1.38)
  }
  for (let index = 0; index < 5; index++) {
    const depth = 1.46 - index * .28
    box(island, 0, .09 + index * .18, -6.89 + depth / 2, 4.6 - .28 * index, .18, depth, 0xc3a17d)
    box(island, 0, .177 + index * .18, -6.89 + depth, 4.64 - .28 * index, .035, .05, GOLD)
  }
  const columns: Group[] = []
  const shaft = new CylinderGeometry(.34, .4, 5.58, 16)
  const flute = new CylinderGeometry(.047, .054, 5.15, 6)
  const band = new CylinderGeometry(.48, .48, .12, 16)
  for (const x of [-6.32, 6.32]) {
    for (const z of [-6.29, -2.52, 1.85, 6.28]) {
      const column = add(island, new Group(), x, 0, z)
      column.name = `hall-diorama-column-${columns.length}`
      column.scale.set(.74, 1, .74)
      columns.push(column)
      shade(island, x, z, 2.6, 2.1)
      for (const [y, s, h, c] of [
        [.14, 1.24, .28, STONE], [.32, 1.14, .09, GOLD], [.65, .96, .6, 0x59273d],
        [.98, 1.08, .12, GOLD], [6.68, .99, .21, GOLD], [6.95, 1.28, .34, STONE], [7.18, 1.37, .13, GOLD],
      ] as const) box(column, 0, y, 0, s, h, s, c)
      mesh(column, shaft, material(0xe4c6a9), 0, 3.8, 0)
      for (let i = 0; i < 10; i++) {
        const a = i * Math.PI / 5
        mesh(column, flute, material(0xdabb97), .365 * Math.sin(a), 3.81, .365 * Math.cos(a))
      }
      for (const y of [1.14, 1.31, 6.29, 6.48])
        mesh(column, band, material(GOLD), 0, y, 0)
      for (let i = 0; i < 4; i++) {
        const facing = add(column, new Group())
        facing.rotation.y = i * HALF_PI
        box(facing, 0, .65, .49, .21, .21, .045, GOLD).rotation.z = Math.PI / 4
      }
    }
  }

  const furniture = add(island, new Group())
  furniture.name = 'hall-diorama-furniture'
  const chairs: Mesh[] = []
  for (const x of [-5.47, 5.47]) {
    shade(furniture, x, -4.96, 3.6, 1.6)
    const chair = card(furniture, x, .55, -4.96, 2.1, 1.4, { map: salon, alphaTest: .49, side: DoubleSide })
    chairs.push(chair)
    interiorMaterials.push(chair.material)
    add(sconces, new PointLight(0xffb359, 4, 4), x, 1.8, -3.85)
  }

  const direction = new Vector3()
  const inverse = new Matrix4()
  return {
    group,
    update(camera, dtSeconds, timeSeconds, lit = true) {
      if (disposed) return
      sconces.visible = lit
      hemisphere.intensity = lit ? 1.35 : .95
      keyLight.intensity = lit ? 2.1 : 1.35
      for (const value of interiorMaterials) value.color.setScalar(lit ? 1 : .68)
      group.updateWorldMatrix(true, false)
      camera.getWorldDirection(direction).negate().transformDirection(inverse.copy(group.matrixWorld).invert())
      const angle = Math.atan2(direction.x, direction.z)
      const sin = Math.sin(angle)
      const cos = Math.cos(angle)
      for (const { wall, index } of walls)
        wall.visible = Math.cos(angle - index * HALF_PI) > .045
      for (const column of columns)
        column.visible = column.position.x * sin + column.position.z * cos < 1.6
      for (const chair of chairs)
        chair.rotation.y = angle
      flares.forEach(({ sprite, material }, i) => {
        sprite.visible = lit
        material.opacity = .4 + .08 * Math.sin(5 * timeSeconds + i)
      })
      floaters.forEach(({ rock, y }, i) => {
        rock.rotation.y += dtSeconds * .17
        rock.position.y = y + .21 * Math.sin(timeSeconds * .7 + i)
      })
    },
    setFurnitureVisible(visible) {
      furniture.visible = visible
    },
    dispose() {
      if (disposed) return
      disposed = true
      group.removeFromParent()
      group.clear()
      textures.forEach(value => value.dispose())
      materials.forEach(value => value.dispose())
      geometries.forEach(value => value.dispose())
    },
  }
}
