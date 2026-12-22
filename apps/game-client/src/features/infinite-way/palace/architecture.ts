import { BufferGeometry, Color, Float32BufferAttribute, Group, Mesh, MeshBasicMaterial, PlaneGeometry, Points, PointsMaterial, SRGBColorSpace, TextureLoader, type Camera, type Scene } from 'three'
import drapes from './tentures.webp'
import rites from './rites.webp'
import reception from './reception.webp'
import { tones } from './choreography'

export function hangings(scene: Scene, cameraHeight: number, index: number, intensity: number, redraw: () => void, scale = 1) {
  const root = new Group()
  root.scale.setScalar(scale)
  const loader = new TextureLoader()
  const materials: MeshBasicMaterial[] = []
  const geometry = new PlaneGeometry(1,1)
  let disposed = false
  function motif(url: string, tile: number) {
    const map = loader.load(url, () => { if (!disposed) redraw() })
    map.colorSpace = SRGBColorSpace
    map.repeat.set(.246,.246)
    map.offset.set(tile%4*.25+.002, (3-Math.floor(tile/4))*.25+.002)
    const material = new MeshBasicMaterial({map, transparent:true, depthWrite:false, alphaTest:.11, toneMapped:false})
    materials.push(material)
    return material
  }
  const swag = motif(drapes,index)
  const banner = motif(drapes,index+8)
  const pin = index < 2 ? motif(rites,index === 0 ? 0 : 13) : null
  const flags = index === 1 ? motif(reception,7) : null
  const walls = [-1,0,1].map(side => {
    const wall = new Group()
    const depth = side ? 12 : 10
    wall.rotation.y = -side * Math.PI/2
    root.add(wall)
    function add(material: MeshBasicMaterial, x: number, y: number, w: number, h: number, depthOffset: number) {
      const mesh = new Mesh(geometry,material)
      mesh.scale.set(w,h,1)
      mesh.position.set(x,y,-depth+depthOffset)
      mesh.renderOrder = Math.round(depthOffset*100)
      wall.add(mesh)
    }
    const step = side ? 10/3 : 4
    for (let i=-3;i<3;i++) {
      if (!side && (i === -1 || i === 0)) continue
      add(swag,(i+.5)*step,cameraHeight-.82,step*1.12,2.1,.55)
      if (flags && intensity>=2) add(flags,(i+.5)*step,cameraHeight-1.6,step,1.3,.62)
    }
    for (const i of [-2,-1,1,2]) {
      if (intensity > 1 || Math.abs(i) === 2) add(banner,i*step,cameraHeight-1.64,1.32,3.55,.68)
      if (pin) add(pin,i*step,cameraHeight-.55,.56,.56,.76)
    }
    return {side,wall}
  })
  // Light falls on the stone only. It never tints the units, cards or UI.
  const pools = new MeshBasicMaterial({color:tones[index],transparent:true,opacity:.08 + intensity*.023,depthWrite:false})
  materials.push(pools)
  for (const side of [-1,1]) {
    const runner = new Mesh(geometry,pools)
    runner.position.set(9.4*side,.025,0)
    runner.scale.set(3.4,17.8,1)
    runner.rotation.x = -Math.PI/2
    root.add(runner)
  }
  const dust = new BufferGeometry()
  const vertices: number[] = []
  const seed = index*97 + (cameraHeight === 6 ? 23 : 0)
  const fract = (x: number) => x - Math.floor(x)
  for (let i=0;i<32*intensity;i++) {
    const r = (k: number) => fract(Math.sin(7.7*i+seed+k)*4923.77)
    vertices.push((i%2 ? 1 : -1)*(7.8+3*r(1)),i%3 ? .07 : .1+3.4*r(2),r(3)*15-7.5)
  }
  dust.setAttribute('position',new Float32BufferAttribute(vertices,3))
  const mat = new PointsMaterial({color:new Color(tones[index]),size:.075,transparent:true,opacity:.73,depthWrite:false})
  const particles = new Points(dust,mat)
  if (intensity>=2) root.add(particles)
  scene.add(root)
  return {
    draw(camera: Camera, t: number) {
      const yaw = Math.atan2(camera.position.x,camera.position.z)
      for (const {side,wall} of walls) {
        wall.visible = cameraHeight === 6 ? Math.cos(yaw+side*Math.PI/2)>-.29
          : side ? side*camera.position.x < 11.95*scale : Math.cos(yaw) > .045
        if (index === 3 && t) wall.position.y = .055*Math.sin(t*.92)
      }
      if (intensity >= 3 && t) {
        particles.position.x = Math.sin(t*.56)*.15
        mat.opacity = .64 + .14*Math.sin(t*1.47)
      }
    },
    dispose() {
      disposed = true
      root.removeFromParent()
      geometry.dispose()
      mat.dispose()
      dust.dispose()
      for (const m of materials) { m.map?.dispose(); m.dispose() }
    },
  }
}
