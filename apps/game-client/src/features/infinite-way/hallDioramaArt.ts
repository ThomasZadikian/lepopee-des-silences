import {
  AdditiveBlending, BoxGeometry, BufferGeometry, Color, CylinderGeometry, DataTexture,
  DirectionalLight, DodecahedronGeometry, DoubleSide, Float32BufferAttribute, Group,
  HemisphereLight, LinearFilter, Matrix4, Mesh, MeshBasicMaterial, MeshStandardMaterial, PlaneGeometry, Points,
  PointsMaterial, PointLight, Path, RepeatWrapping, RGBAFormat, Sprite, SpriteMaterial, SRGBColorSpace, Shape, ShapeGeometry,
  TextureLoader, Vector3, type Camera, type Material, type Object3D, type Texture,
} from 'three'
import { HALL_MARBLE_TILE } from './hallFloorLayout'
import floorUrl from '@/assets/hall-diorama/sol.webp'
import farWallUrl from '@/assets/hall-diorama/fond.webp'
import lateralWallUrl from '@/assets/hall-diorama/lateral.webp'
import salonUrl from '@/assets/hall-diorama/salon.webp'
import paintedColumnUrl from '@/assets/hall-diorama/painted/colonne.webp'
import paintedSconceUrl from '@/assets/hall-diorama/painted/applique.webp'
import paintedCorniceUrl from '@/assets/hall-diorama/painted/corniche.webp'
import paintedDoorUrl from '@/assets/hall-diorama/painted/porte-fermee.webp'
import paintedRiserUrl from '@/assets/hall-diorama/painted/contremarche.webp'
import paintedTreadUrl from '@/assets/hall-diorama/painted/marche.webp'
import { HALL_SECONDARY_DOORS } from './hallDecor'
import { framePaintedFlames, paintedExplorationUrls, createPaintedIslandRim } from './paintedExplorationModules'

const GOLD = 0xe0a44c
const STONE = 0x43344b
const DARK = 0x20182d
const HALF_PI = Math.PI / 2

function portalArch<T extends Path>(curve: T, x: number, radius: number, height: number, crown: number, inset: number) {
  const spring = height - crown
  curve.moveTo(x - radius, inset)
  curve.lineTo(x + radius, inset)
  curve.lineTo(x + radius, spring)
  curve.bezierCurveTo(x + radius, height - inset - crown * .43, x + .48 * radius, height - inset, x, height - inset)
  curve.bezierCurveTo(x - .48 * radius, height - inset, x - radius, height - inset - crown * .43, x - radius, spring)
  curve.closePath()
  return curve
}

// Snap in the texture's own coordinate system. Mip gradients come from the
// unrounded UVs so the pattern stays attached to the floor during an orbit.
function hallPixelFinish(material: MeshBasicMaterial, floor: boolean) {
  material.customProgramCacheKey = () => floor ? 'hall-marble-v1' : 'hall-wall-no-baked-fixtures-v2'
  material.onBeforeCompile = shader => {
    const grade = floor ? `
      float rug = step(.35, fract(vMapUv.x)) * step(fract(vMapUv.x), .65);
      vec3 marble = ink.rgb * vec3(.52, .66, 1.68) + vec3(.009, .008, .041);
      float windowLight = pow(abs(cos(vMapUv.y * 6.28318)), 12.);
      marble += windowLight * vec3(.008, .013, .052);
      ink.rgb = mix(marble, ink.rgb * vec3(1.45, .90, 1.6), rug);
    ` : `
      float glass = smoothstep(.015, .18, ink.b - ink.r);
      ink.rgb *= vec3(1.07, .90, 1.21) + glass * vec3(.05, .75, 1.4);
      ink.rgb += vec3(.006, .003, .019);
    `
    shader.fragmentShader = shader.fragmentShader.replace('#include <map_fragment>', `
      vec2 grid = ${floor ? 'vec2(180.)' : 'vec2(528., 352.)'};
      vec2 point = (floor(vMapUv * grid) + .5) / grid;
      vec4 ink = textureGrad(map, point, dFdx(vMapUv), dFdy(vMapUv));
      ${floor ? '' : `
        // The diffuse walls carry static lamps from the previous art pass.
        // Borrow clean stone just below each lamp, preserving the pier's x UV.
        float fixtureX = min(min(abs(point.x - .094), abs(point.x - .232)),
          min(abs(point.x - .376), min(abs(point.x - .623), min(abs(point.x - .768), abs(point.x - .907)))));
        float fixture = (1. - smoothstep(.014, .025, fixtureX))
          * smoothstep(.307, .331, point.y) * (1. - smoothstep(.468, .497, point.y));
        vec2 plainPier = vec2(point.x, mix(.164, .277, clamp((point.y - .307) / .19, 0., 1.)));
        ink = mix(ink, textureGrad(map, plainPier, dFdx(vMapUv), dFdy(vMapUv)), fixture);
      `}
      ${grade}
      vec3 bands = floor(sqrt(max(ink.rgb, vec3(0.))) * 28. + .5) / 28.;
      diffuseColor *= vec4(bands * bands, ink.a);
    `)
  }
}

export interface HallDioramaArt {
  readonly group: Group
  update(camera: Camera, dtSeconds: number, timeSeconds: number, lit?: boolean): void
  setReachableDoors(lanes: readonly number[]): void
  setFurnitureVisible(visible: boolean): void
  dispose(): void
}

// Shared by the run map and the combat stage; this group owns only static art.
export function createHallDioramaArt(onReady?: () => void, footprint: { width: number; depth: number } = { width: 14, depth: 14 }, onFailure?: () => void, roomScale = 1): HallDioramaArt {
  // Combat uses the original footprint and the original texture UVs.
  const { width, depth } = footprint
  const growX = width / 14, growZ = depth / 14
  const expanded = growX !== 1 || growZ !== 1
  const group = new Group()
  group.name = 'hall-diorama'
  const textures = new Set<Texture>()
  const geometries = new Set<BufferGeometry>()
  const materials = new Set<Material>()
  const knownMaterials = new Map<number, MeshStandardMaterial>()
  const loader = new TextureLoader()
  let disposed = false
  let pendingTextures = expanded ? 15 : 4
  let failed = false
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
      if (--pendingTextures === 0 && !disposed && !failed)
        onReady?.()
    }
    const value = loader.load(url, finished, undefined, () => {
      if (disposed || failed) return
      // Only a completed set of real textures is ready to reveal.
      failed = true
      onFailure?.()
    })
    textures.add(value)
    value.colorSpace = SRGBColorSpace
    value.anisotropy = expanded ? 8 : 4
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
  if (!expanded) { floor.repeat.set(2, 2); floor.offset.x = -.5 }
  const sideWall = texture(lateralWallUrl)
  const endWall = texture(farWallUrl)
  const salon = texture(salonUrl)
  const painted = expanded ? {
    column: texture(paintedColumnUrl),
    sconce: texture(paintedSconceUrl),
    flame: texture(paintedExplorationUrls.flames),
    cornice: texture(paintedCorniceUrl),
    door: texture(paintedDoorUrl),
    riser: texture(paintedRiserUrl),
    tread: texture(paintedTreadUrl),
  } : undefined
  let flameTime = 0
  if (painted) framePaintedFlames(painted.flame)
  const portraitColumns: Mesh<BufferGeometry, MeshBasicMaterial>[] = []
  const sconceFlames: Mesh<BufferGeometry, MeshBasicMaterial>[] = []
  const paintedMaterials = new Map<MeshBasicMaterial, Color>()
  const paintedCard = (
    parent: Object3D, x: number, y: number, z: number, w: number, h: number,
    options: ConstructorParameters<typeof MeshBasicMaterial>[0],
  ) => {
    const value = card(parent, x, y, z, w, h, options)
    paintedMaterials.set(value.material, value.material.color.clone())
    return value
  }

  const sharedPaint = expanded ? {
    stone: texture(paintedExplorationUrls.stone),
    corner: texture(paintedExplorationUrls.corner),
    ornament: texture(paintedExplorationUrls.ornament),
    drift: texture(paintedExplorationUrls.driftingStone),
  } : undefined
  const rim = sharedPaint ? createPaintedIslandRim(sharedPaint, width + .3, depth + .3, -.67, .62) : undefined
  if (rim) island.add(rim.group)

  const foundation = [
    [14.55, -.15, .28, STONE], [14.65, -.33, .09, GOLD], [14.3, -.67, .62, DARK],
    [14.4, -1, .09, GOLD], [14, -1.23, .38, STONE],
  ] as const
  foundation.forEach(([side, y, h, c]) => box(island, 0, y, 0, side+width-14, h, side+depth-14, c))
  const interiorMaterials: MeshBasicMaterial[] = []
  if (!expanded) {
    const original = card(island, 0, .005, 0, 14, 14, { map: floor })
    original.rotation.x = -HALF_PI
    original.name = 'hall-diorama-floor'
    interiorMaterials.push(original.material)
  } else {
    // Repeat the existing marbling at the same scale; the centre rug stays single.
    const tile = HALL_MARBLE_TILE / roomScale
    const rugHalf = 1.03 / roomScale
    const rug = new PlaneGeometry(rugHalf * 2, depth)
    const v = depth / (10 * tile)
    rug.setAttribute('uv', new Float32BufferAttribute([.353, v, .647, v, .353, 0, .647, 0], 2))
    const material = new MeshBasicMaterial({ map: floor, toneMapped: false })
    const rugMesh = mesh(island, rug, material, 0, .005, 0)
    rugMesh.name = 'hall-diorama-floor'
    rugMesh.rotation.x = -HALF_PI
    interiorMaterials.push(material)
    const xyz: number[] = [], uv: number[] = [], indices: number[] = []
    function addMarbleStrip(x0: number, x1: number, u0: number, u1: number) {
      const first = xyz.length / 3
      xyz.push(x0, 0, -depth/2, x1, 0, -depth/2, x0, 0, depth/2, x1, 0, depth/2)
      uv.push(u0, v, u1, v, u0, 0, u1, 0)
      indices.push(first, first+2, first+1, first+1, first+2, first+3)
    }
    for (let edge = rugHalf, course = 0; edge < width / 2 - .001; course++) {
      const end = Math.min(width / 2, edge + tile)
      const u0 = course % 2 === 0 ? .1 : .2
      const u1 = u0 + .10 * (end - edge) / tile
      addMarbleStrip(edge, end, u0, u1)
      addMarbleStrip(-end, -edge, u1, u0)
      edge = end
    }
    const marble = new BufferGeometry()
    marble.setAttribute('position', new Float32BufferAttribute(xyz, 3))
    marble.setAttribute('uv', new Float32BufferAttribute(uv, 2))
    marble.setIndex(indices)
    mesh(island, marble, material, 0, .005, 0).name = 'hall-diorama-marble'
  }
  const floorTint = card(island, 0, .007, 0, width, depth, {
    color: 0x140e26, transparent: true, opacity: 80 / 255, depthWrite: false,
  })
  floorTint.rotation.x = -HALF_PI
  for (let x = -3; x <= 3; x++) {
    for (let z = -3; z <= 3; z++) {
      const height = 1.5 + (4 - Math.hypot(x, z)) * .91 + random() * 1.4
      const color = [0x302440, 0x473355, 0x26223e, 0x433151][Math.floor(random() * 4)]!
      const rock = mesh(island, new CylinderGeometry(1.48, .06, height, 5), material(color),
        x * 1.94*growX, -1.29 - height / 2, z * 1.94*growZ)
      rock.scale.set(growX,1,growZ)
      rock.rotation.set((random() - .5) * .24, random() * 4, (random() - .5) * .24)
    }
  }

  const floaters: { rock: Object3D; y: number }[] = []
  const drift = sharedPaint ? new SpriteMaterial({ map: sharedPaint.drift, color: 0x74617d,
    alphaTest: .44, toneMapped: false }) : undefined
  if (drift) materials.add(drift)
  const driftingSolid = drift ? undefined : new DodecahedronGeometry(1)
  for (let i = 0; i < 48; i++) {
    const theta = random() * Math.PI * 2
    const radius = (expanded ? Math.max(10, Math.hypot(width / 2, depth / 2) + .55) : 10) + random() * 5
    const rock = drift ? add(group, new Sprite(drift),
      Math.cos(theta) * radius, random() * 6 - 6, Math.sin(theta) * radius)
      : mesh(group, driftingSolid!, material(i % 9 ? STONE : GOLD),
      Math.cos(theta) * radius, random() * 6 - 6, Math.sin(theta) * radius)
    if (drift) rock.name = 'hall-diorama-painted-drift'
    rock.scale.setScalar(.05 + random() ** 3 * .49)
    rock.scale.y *= expanded ? 1.08 : 1.6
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
    const long=index%2!==0
    const span=long?depth:width
    const perpendicular=long?width:depth
    for (let x = -6; !expanded && x <= 6; x += 2)
      box(side, x*span/14, -.67, perpendicular/2+.165, .235, .235, .08, GOLD).rotation.z = Math.PI / 4
    if (index === 2) continue
    const wall = add(side, new Group(), 0, 0, -perpendicular/2+.04)
    wall.name = `hall-diorama-wall-${index}`
    walls.push({ wall, index })
    if (!expanded || long)
      interiorMaterials.push(card(wall, 0, 3.54, .02, span, 7.08, { map: index === 0 ? endWall : sideWall }).material)
    else {
      const wallHeight = 7.08
      const panel = (a: number, b: number, low: number, high: number, u: number, v: number) => {
        const tile = new PlaneGeometry(b - a, high - low)
        const top = high / wallHeight, bottom = low / wallHeight
        tile.setAttribute('uv', new Float32BufferAttribute([u, top, v, top, u, bottom, v, bottom], 2))
        const face = mesh(wall, tile, new MeshBasicMaterial({ map: endWall, toneMapped: false }), (a + b) / 2, (low + high) / 2, .02)
        interiorMaterials.push(face.material)
        return face
      }
      const jamb = 2.36
      panel(-span / 2, -jamb, 0, wallHeight, 0, .3314)
      panel(-jamb, jamb, 0, wallHeight, .3314, .6686).name = 'hall-diorama-door'

      // Replace only the first stained-glass bay to the right of the grand
      // staircase. The upper gallery and the next window keep their original UVs.
      const turtle = HALL_SECONDARY_DOORS.find(portal => portal.wall === 0)!
      const bayEnd = turtle.along + 1.39, bayTop = 4.49
      const uEnd = .6686 + (bayEnd - jamb) * (1 - .6686) / (span / 2 - jamb)
      panel(jamb, bayEnd, bayTop, wallHeight, .6686, uEnd)
      panel(bayEnd, span / 2, 0, wallHeight, uEnd, 1)

      const bay = new Shape()
      bay.moveTo(jamb, 0).lineTo(bayEnd, 0).lineTo(bayEnd, bayTop).lineTo(jamb, bayTop).closePath()
      const radius = turtle.width * .5
      bay.holes.push(portalArch(new Path(), turtle.along, radius + .11, turtle.height, radius * .57, .025))
      const faceGeometry = new ShapeGeometry(bay, 16)
      const positions = faceGeometry.getAttribute('position'), uv: number[] = []
      for (let i = 0; i < positions.count; i++) {
        uv.push(.423 + .154 * (positions.getX(i) - jamb) / (bayEnd - jamb), positions.getY(i) / wallHeight)
      }
      faceGeometry.setAttribute('uv', new Float32BufferAttribute(uv, 2))
      const face = mesh(wall, faceGeometry, new MeshBasicMaterial({ map: sideWall, toneMapped: false }), 0, 0, .02)
      face.name = 'hall-diorama-turtle-bay'
      interiorMaterials.push(face.material)
    }
    if (painted) {
      // A low backing retains the edge thickness; one repeated illustrated
      // surface replaces the former three strips of flat color.
      box(wall, 0, 7.22, .02, span + .18, .41, .40, DARK)
      const cornice = paintedCard(wall, 0, 7.20, .226, span + .18, .43,
        { map: painted.cornice, color: 0xbda6b6 })
      cornice.name = 'hall-diorama-painted-cornice'
      painted.cornice.wrapS = RepeatWrapping
      const u = cornice.geometry.getAttribute('uv')
      const repeats = Math.max(1, Math.round(span / 1.86))
      for (let i = 0; i < u.count; i++) u.setX(i, u.getX(i) * repeats)
    } else {
      for (const [y, h, d, c] of [[7.12, .18, .44, STONE], [7.24, .07, .49, GOLD], [7.31, .1, .38, DARK]] as const)
        box(wall, 0, y, 0, span+.18, h, d, c)
    }
    const glowX = (x:number) => long||!expanded? x*span/14 : Math.sign(x)*(Math.abs(x)<=2.36?Math.abs(x): 2.36+(Math.abs(x)-2.36)*(span/2-2.36)/(7-2.36))
    for (const [pier, x] of [-5.7, -3.74, -1.72, 1.72, 3.74, 5.7].entries()) {
      // The entrance to the Turtle room occupies this pier.
      if (painted && index === 0 && pier === 4) continue
      const wallX = glowX(x)
      if (painted) {
        const sconce = paintedCard(wall, wallX, 2.73, .06, .385, 1.31,
          { map: painted.sconce, alphaTest: .40, color: 0xd8c5cb })
        sconce.name = 'hall-diorama-painted-sconce'
        // Its visible flame gets the one existing bay halo.
        const flame = card(wall, wallX, 2.73, .082, .132, .145, { map: painted.flame, alphaTest: .36 })
        flame.name = 'hall-diorama-painted-flame'
        sconceFlames.push(flame)
      }
      glow(wall, wallX, 2.73, .1, painted ? 1.10 : 1.38)
    }
  }
  // Mount the illustrated doors on the facade that owns each bay, so the
  // cutaway hides the near-side door and wall together as the camera orbits.

  const exitSignals = new Map<number, Mesh>()
  if (painted) for (const gap of HALL_SECONDARY_DOORS) {
    const facade = walls.find(({ index }) => index === gap.wall)?.wall
    if (!facade) continue
    const recessed = gap.wall === 0
    const door = add(facade, new Group(), gap.along, 0, recessed ? -.16 : .058)
    door.name = 'hall-diorama-side-door-' + gap.lane
    const buff = 0xb99572, shadowGold = 0x67452e
    const radius = gap.width * .5
    // A real recessed lining closes the rear opening behind the illustrated
    // face. Flush portals sit on the wall's opaque panel; the cutout remains
    // confined to the actual Turtle doorway.
    if (recessed)
      mesh(door, new ShapeGeometry(portalArch(new Shape(), 0, radius + .14, gap.height, radius * .57, 0), 16),
        material(DARK), 0, 0, .009)
    const doorFace = paintedCard(door, 0, gap.height * .5, recessed ? .044 : .034,
      gap.width + .24, gap.height,
      { map: painted.door, color: 0xd1bbbf, alphaTest: .4 })
    doorFace.name = 'hall-door-illustrated-inlay'
    if (!recessed) {
      box(door, 0, .06, .48, gap.width + .38, .12, .99, STONE)
      box(door, 0, .121, .79, gap.width + .25, .026, .43, buff)
      box(door, 0, .143, .91, gap.width + .12, .024, .058, shadowGold)
    } else {
      // A low sill spans the inset without creating a plinth in the aisle.
      box(door, 0, .023, .16, gap.width + .22, .046, .42, shadowGold)
      box(door, 0, .046, .32, gap.width + .08, .016, .075, buff)
    }
    const signal = recessed
      ? box(door, 0, .057, .32, gap.width + .08, .012, .050, 0xf6c776)
      : box(door, 0, .164, .91, gap.width + .12, .022, .058, 0xf6c776)
    signal.name = 'hall-diorama-exit-signal-' + gap.lane
    signal.visible = false
    exitSignals.set(gap.lane, signal)
  }
  for (let index = 0; index < 5; index++) {
    const stepDepth = 1.46 - index * .28
    const stepWidth = 4.6 - .28 * index
    const centerY = .09 + index * .18
    const centerZ = -depth / 2 + .11 + stepDepth / 2
    box(island, 0, centerY, centerZ, stepWidth, .18, stepDepth, painted ? STONE : 0xc3a17d)
    if (painted) {
      const face = paintedCard(island, 0, centerY, centerZ + stepDepth / 2 + .002, stepWidth, .18,
        { map: painted.riser, color: 0xbc9aac })
      face.name = 'hall-diorama-painted-step-riser'
      const tread = paintedCard(island, 0, centerY + .092, centerZ, stepWidth, stepDepth,
        { map: painted.tread, color: 0x93798e })
      tread.rotation.x = -HALF_PI
      tread.name = 'hall-diorama-painted-step-tread'
    } else {
      box(island, 0, .177 + index * .18, -depth / 2 + .11 + stepDepth, 4.64 - .28 * index, .035, .05, GOLD)
    }
  }
  const columns: Group[] = []
  const shaft = new CylinderGeometry(.34, .4, 5.58, 16)
  const flute = new CylinderGeometry(.047, .054, 5.15, 6)
  const band = new CylinderGeometry(.48, .48, .12, 16)
  for (const x of [-width/2+.68, width/2-.68]) {
    for (const z of [-depth/2+.71, -2.52*growZ, 1.85*growZ, depth/2-.72]) {
      const column = add(island, new Group(), x, 0, z)
      column.name = `hall-diorama-column-${columns.length}`
      column.scale.set(.74, 1, .74)
      columns.push(column)
      shade(island, x, z, 2.6, 2.1)
      if (painted) {
        const height = 7.24
        const portrait = paintedCard(column, 0, height / 2, 0, height * 86 / 436, height,
          { map: painted.column, color: 0xb3a0b1, alphaTest: .42, side: DoubleSide })
        portrait.name = 'hall-diorama-painted-column'
        portraitColumns.push(portrait)
        continue
      }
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
  for (const x of [-width/2+1.53, width/2-1.53]) {
    shade(furniture, x, -depth/2+2.04, 3.6, 1.6)
    const chair = card(furniture, x, .55, -depth/2+2.04, 2.1, 1.4, { map: salon, alphaTest: .49, side: DoubleSide })
    chairs.push(chair)
    interiorMaterials.push(chair.material)
    add(sconces, new PointLight(0xffb359, 4, 4), x, 1.8, -depth/2+3.15)
  }

  if (expanded) {
    for (const surface of interiorMaterials) {
      if (surface.map === floor || surface.map === endWall || surface.map === sideWall)
        hallPixelFinish(surface, surface.map === floor)
    }
  }
  const direction = new Vector3(), eye = new Vector3()
  const inverse = new Matrix4()
  return {
    group,
    update(camera, dtSeconds, timeSeconds, lit = true) {
      if (disposed) return
      sconces.visible = lit
      hemisphere.intensity = lit ? 1.35 : .95
      keyLight.intensity = lit ? 2.1 : 1.35
      for (const value of interiorMaterials) value.color.setScalar(lit ? 1 : .68)
      for (const [value, tint] of paintedMaterials) value.color.copy(tint).multiplyScalar(lit ? 1 : .68)
      group.updateWorldMatrix(true, false)
      inverse.copy(group.matrixWorld).invert()
      camera.getWorldDirection(direction).negate().transformDirection(inverse)
      if (expanded) camera.getWorldPosition(eye).applyMatrix4(inverse)
      const angle = Math.atan2(direction.x, direction.z)
      const sin = Math.sin(angle)
      const cos = Math.cos(angle)
      for (const { wall, index } of walls)
        wall.visible = expanded && index % 2 !== 0
          ? (index === 1 ? eye.x : -eye.x) > -width / 2 + .05
          : Math.cos(angle - index * HALF_PI) > .045
      for (const column of columns)
        column.visible = column.position.x * sin + column.position.z * cos < 1.6
      // The card writes to the depth buffer only on opaque pixels and inherits
      // the original column cutaway. Collision remains in the spatial profile.
      for (const portrait of portraitColumns) portrait.rotation.y = angle
      for (const flame of sconceFlames) flame.visible = lit
      if (painted && lit && dtSeconds > 0) {
        flameTime += dtSeconds
        framePaintedFlames(painted.flame, flameTime)
      }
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
    setReachableDoors(lanes) {
      for (const [lane, signal] of exitSignals) signal.visible = lanes.includes(lane)
    },
    setFurnitureVisible(visible) {
      furniture.visible = visible
    },
    dispose() {
      if (disposed) return
      disposed = true
      group.removeFromParent()
      group.clear()
      rim?.dispose()
      textures.forEach(value => value.dispose())
      materials.forEach(value => value.dispose())
      geometries.forEach(value => value.dispose())
    },
  }
}
