import { hangings } from "./architecture"
import { encounter, frameFor, routeFor, themes, type Route } from "./choreography"
import rites from "./rites.webp"
import reception from "./reception.webp"
import violin from "./violon.webp"
import scribe from "./copiste.webp"
import patrols from "./rondes.webp"
import type { Texture } from "three"
import {createResident} from '../../locomotion/resident'
import {bearingRows} from '../../locomotion/actor'
import {hallSector} from '../hallPixelActors'
import { CanvasTexture, LinearFilter, Sprite, SpriteMaterial, SRGBColorSpace, TextureLoader, Vector3, type Camera, type Scene } from 'three'
import { signFor, type PalaceView } from './palaceLife'
import furniture from './mobilier.webp'
import people from './habitants.webp'
import interiors from './salles.webp'
import staff from './veilleurs.webp'

type Point = { x: number; z: number }
const occupation: Record<string, [string, number]> = {
  ordinaire: [people, 1], deuil: [people, 0], fete: [people, 2], melancolique: [people, 3],
  hostile: [staff, 0], assoupi: [staff, 1], curieux: [staff, 2], bienveillant: [staff, 3], oublie: [people, 1],
}

const sheets = import.meta.glob<string>('./*.webp', {eager:true,query:'?url',import:'default'})
const mobile = (name:string) => sheets['./'+name+'.webp']!
type Job = { card: Sprite; walk: Texture; gestures?: Texture; role: number; row: number }
type Lamp = { card:Sprite; tile:number; height:number; moving?:boolean }

function atlas(t:Texture, tile:number, mirror = false) {
  t.repeat.set(mirror ? -.246 : .246,.246)
  t.offset.set((tile%4)*.25+(mirror ? .248 : .002), (3-Math.floor(tile/4))*.25+.002)
}

export function createPalaceLayer(scene: Scene, palier: boolean, y: number, redraw: () => void, scale = 1, painted = false) {
  const loader = new TextureLoader()
  let walls: ReturnType<typeof hangings> | undefined
  const cards: Sprite[] = []
  const residents: Job[] = []
  // The same non-disappearing mask applies to roaming actors and complete
  // vignettes: several room plates contain their inhabitants in the artwork.
  const scenePresence = new Set<Sprite>()
  const actorSizes = new Map<Sprite,number>()
  const fixedHallFurniture = new Set<Sprite>()
  const decor: Lamp[] = []
  const textures = new Map<string,Texture>()
  let handoff: Sprite | undefined
  let guestWalk: Texture | undefined
  let guestOrigin = 0
  let greeting = false
  let frozen = false
  const children: { parent: Sprite; child: Sprite }[] = []
  let signature = ''
  let protectedPoints: Vector3[] = []
  let route: Route | null = null
  let clock = 0, halt = 0, nuance = ''
  const projected = new Vector3(), center = new Vector3()
  const walkers = new Map<Sprite,{render: ReturnType<typeof createResident>; map: CanvasTexture; sector?: number}>()
  function stride(obj:Sprite,walk:Texture,gestures:Texture|undefined,row:number,dx:number,dz:number,dt:number){
    if (!painted || !walk.image || !gestures?.image || typeof CanvasRenderingContext2D==='undefined') return false
    let actor=walkers.get(obj)
    if(!actor){
      const canvas=document.createElement('canvas')
      canvas.width=canvas.height=192
      const map=new CanvasTexture(canvas)
      map.colorSpace=SRGBColorSpace
      map.minFilter=LinearFilter
      map.generateMipmaps=false
      actor={map,render:createResident(canvas,walk.image as HTMLImageElement,gestures.image as HTMLImageElement,row)}
      walkers.set(obj,actor)
    }
    const distance=Math.hypot(dx,dz)
    const sector=distance>.00001?hallSector(Math.atan2(dx,dz),actor.sector):actor.sector??0
    actor.sector=sector
    if(!actor.render(dt,distance*128/(actorSizes.get(obj) ?? obj.scale.x),bearingRows[sector]!,sector>4,true))return false
    actor.map.needsUpdate=true
    obj.material.map=actor.map
    return true
  }
  function dispose() {
    for(const actor of walkers.values())actor.map.dispose()
    walkers.clear()
    walls?.dispose()
    walls = undefined
    for (const card of cards) {
      card.removeFromParent()
      card.material.dispose()
    }
    for (const t of textures.values()) t.dispose()
    textures.clear()
    cards.length = residents.length = decor.length = 0
    scenePresence.clear()
    fixedHallFurniture.clear()
    actorSizes.clear()
    handoff = guestWalk = undefined
    children.length = 0
    signature = ''
  }
  // Every frame keeps its own UV transform while sharing a single Three.js source per atlas.
  function texture(url:string, tile:number, variant = '') {
    const key = url + '#' + tile + variant
    const cached = textures.get(key)
    if (cached) return cached
    let source = textures.get(url)
    if (!source) {
      source = loader.load(url, loaded => {
        if (textures.get(url) !== loaded) return
        for (const t of textures.values()) if (t.source === loaded.source) t.needsUpdate = true
        redraw()
      })
      source.colorSpace = SRGBColorSpace
      textures.set(url,source)
    }
    const t = source.clone()
    atlas(t,tile)
    textures.set(key,t)
    return t
  }
  function card(map:Texture,x:number,z:number,size:number,base=0) {
    const obj = new Sprite(new SpriteMaterial({map,depthWrite:false,transparent:true,alphaTest:.07,toneMapped:false}))
    obj.center.set(.5,0)
    obj.position.set(x,y+base,z)
    obj.scale.setScalar(size)
    obj.visible = false
    scene.add(obj)
    cards.push(obj)
    return obj
  }
  let tempo = 1, subdued = false
  function update(view: PalaceView | null | undefined, reserved: Point[], voices: readonly {id:string;point:Point}[] = []) {
    protectedPoints = reserved.map(p => new Vector3(p.x, y + .55, p.z))
    if (!view || view.version !== 2 || !Object.hasOwn(occupation,view.theme)) { dispose(); return }
    const {theme, intensity} = view
    frozen = !!view.traces?.includes('anomaly')
    if (!greeting && view.traces?.includes('greet')) clock = 5.2
    greeting = !!view.traces?.includes('greet')
    if (signature && nuance !== (view.nuance ?? '')) halt = 2.4
    nuance = view.nuance ?? ''
    tempo = new Map([['hostile',1.22],['fete',1.34],['deuil',.68],['assoupi',.53],
      ['bienveillant',.93],['oublie',.8],['curieux',1.12],['melancolique',.74]]).get(theme) ?? 1
    subdued = ['deuil','assoupi','hostile'].includes(theme)
    const index = themes.indexOf(theme)
    const left = routeFor(reserved, -1, palier, scale), right = routeFor(reserved, 1, palier, scale)
    const moveRight = palier || theme === 'fete'
    route = (moveRight ? right : left) ?? (moveRight ? left : right)
    const opposite = route === right ? left : right
    // Greetings and visions affect the clock only. Keep the existing GPU resources.
    const props = ['lily','butler'].filter(id => view.traces?.includes(id))
    const key = JSON.stringify([theme,intensity,route,opposite,props,voices,reserved.map(r=>[r.x,r.z])])
    if (signature === key) return
    dispose()
    signature = key
    for (const {id,point} of voices) {
      const first = id === 'First'
      const sheet = mobile(first ? 'domestique' : 'messager') ?? people
      const speaker = card(texture(sheet,first ? 4 : 8),point.x,point.z-.48,painted ? 2.45 : 1.58)
      scenePresence.add(speaker)
      actorSizes.set(speaker,speaker.scale.x)
    }
    if (index>=0 && !painted) walls = hangings(scene,palier ? 6 : 7.08,index,intensity,redraw,scale)
    const safe = (x:number,z:number) => !reserved.some(r => Math.hypot(x-r.x,z-r.z)<1.76)
    let support:Sprite|undefined
    function prop(url:string,tile:number,x:number,z:number,size:number,height=0,moving=false) {
      if (!safe(x,z)) return
      const obj = card(texture(url,tile),x,z,size,height)
      if (support) children.push({parent:support,child:obj})
      decor.push({card:obj,tile,height,moving})
      return obj
    }
    // Side bays, outside the central walking lanes. Reserved sites always win.
    if (painted) {
      for (const side of [-1,1]) {
        const x=side*11.35*scale;
        const bay = (tile:number,z:number,size:number) => {
          const object = prop(furniture,tile,x,z*scale,size);
          if (!palier && object) fixedHallFurniture.add(object);
        };
        bay(1,-6.5,2.7);
        bay(palier ? 2 : 0,palier ? -2 : -3.4,2.95);
        bay(theme === 'deuil' ? 4 : 12,palier ? 2.4 : 4.65,2.2);
        bay(palier ? 3 : 14,palier ? 6.6 : 7,2.9);
        bay(1,9,3.2);
      }
    }
    const feast = theme === 'fete', funeral = theme === 'deuil'
    const role = ['hostile','assoupi','curieux','bienveillant'].indexOf(theme)
    if (route) {
      const job = (name:string,who:number) => {
        const patrol = name === 'rondes'
        const row = patrol ? Math.max(role,0) : 0
        const walk = texture(patrol ? patrols : mobile(name) ?? people, row*4,'walk'+who)
        const gestures = texture(patrol ? staff : mobile(name+'-gestes') ?? people, row*4, 'work'+who)
        const obj = card(walk,route!.x,who ? route!.end : route!.start,painted ? 2.45 : 1.58)
        residents.push({card:obj,walk,gestures,role:who,row:patrol ? row : -1})
        scenePresence.add(obj)
        actorSizes.set(obj,obj.scale.x)
      }
      job(feast ? palier ? 'messager' : 'serveuse' : role >= 0 ? 'rondes' : funeral ? 'domestique' : 'messager',0)
      if (intensity >= 2 && index >= 0) {
        job(feast ? palier ? 'serveuse' : 'invite' : 'messager',1)
        handoff = card(texture(furniture,feast ? 7 : signFor(theme)),route.x,route.start,.55)
      }
    }
    if (index<0) {
      if (palier && opposite) {
        const clerk = prop(scribe,0,opposite.x,opposite.start,1.52)
        if (clerk) {
          clerk.name = 'full'
          scenePresence.add(clerk)
          actorSizes.set(clerk,clerk.scale.x)
        }
      }
      return
    }
    const x = opposite?.x ?? (route && route.x>0 ? -9 : 9)*scale
    const z = opposite ? Math.min(opposite.end-.45, opposite.start+4.4) : 2
    const station = opposite ? opposite.start+.35 : -3
    const sign = feast && !palier ? prop(reception,1,x,z,2.9) : prop(interiors,index+(palier ? 8 : 0),x,z,2.55)
    support = sign
    if (sign) scenePresence.add(sign)
    if (sign && feast) {
      const samples = palier ? [[reception,5],[rites,12],[reception,6]] as const
        : [[reception,2],[reception,3],[reception,4]] as const
      samples.forEach(([url,tile],i)=>prop(url,tile,x+(i-1)*.63,z+.1,.66,1.01,i===2 && palier))
      prop(rites,14,x+.44,z+.27,.38,.9)
      prop(reception,0,x,z+.27,.82,.93)
      prop(rites,15,x-.64,z+.24,.45,.6)
    }
    if (sign && funeral) {
      if (palier) prop(rites,10,x,z+.06,1.14,.28)
      else prop(rites,5,x-.2,z+.09,1.05,.1)
      prop(rites,1,x-.42,z+.05,.42,.71)
      if (view.traces?.includes('lily')) prop(rites,2,x,z+.24,.86,.75)
    }
    support = undefined
    if (safe(x,station) && Math.abs(z-station)>2 && intensity>=2 && !(funeral && !palier)) {
      const [sheet,tile] = occupation[theme]!
      const instrument = feast || theme === 'melancolique'
      const desk = palier || theme === 'oublie'
      const actor = prop(desk ? scribe : instrument ? violin : sheet,
        desk || instrument ? 0 : tile,x,station,1.7)
      if (actor) {
        scenePresence.add(actor)
        actorSizes.set(actor,actor.scale.x)
      }
      if (actor && desk && feast) actor.material.color.setHex(0xffc28e)
      if (actor && (desk || instrument || sheet === staff || sheet === people)) actor.name = desk || instrument ? 'full' : 'idle'
    }
    if (feast && !palier && intensity >= 3 && opposite) {
      const guest = prop(mobile('invitee-gestes'),8,x,(station+z)/2,1.68)
      if (guest) {
        scenePresence.add(guest)
        actorSizes.set(guest,guest.scale.x)
        guest.name = 'guest'
        guestOrigin = guest.position.z
        guestWalk = texture(mobile('invitee') ?? people,0,'guest')
      }
    }
    if (intensity >= 2) {
      const s = moveRight ? 1 : -1
      prop(funeral ? rites : furniture,funeral ? 7 : signFor(theme),s*8.15,-6.32,1.6)
      if (funeral) {
        prop(rites,3,-4.18,-7.12,1.12)
        prop(rites,4,4.18,-7.12,1.13)
        prop(rites,6,x+.72,z+.38,.63)
        if (view.traces?.includes('butler')) prop(rites,9,-6.4,5.7,.85)
      }

    }
  }
  function draw(camera: Camera, dt: number, player: Point, motion: boolean, perspective?: (z:number)=>number) {
    if (!signature) return
    if (motion && !frozen) {
      if (halt>0) halt -= dt
      else clock += dt
    }
    const seconds = clock
    walls?.draw(camera,seconds)
    for (const {card:obj,tile,moving,height} of decor) {
      if (moving) {
        obj.position.y = y+height+.65*(1-Math.cos(seconds*1.35))
        obj.material.rotation = .24*Math.sin(seconds*1.35)
      }
      if (obj.name==='guest' && guestWalk?.image && seconds%14 < 3.2) {
        const t = seconds%14
        const prevZ=obj.position.z
        obj.position.z = guestOrigin + .42*Math.sin(t*Math.PI/1.6)
        if(motion && stride(obj,guestWalk,texture(mobile("invitee-gestes"),8),-1,0,obj.position.z-prevZ,dt))continue
        obj.material.map = guestWalk
        atlas(guestWalk,4+Math.floor(t*5)%4,t>.8 && t<2.4)
      } else if (obj.name) {
        if (obj.name === 'guest') {
          obj.position.z = guestOrigin
          obj.material.map = texture(mobile('invitee-gestes'),8)
        }
        const count = obj.name === 'full' ? 16 : 4
        const phase = seconds%10
        atlas(obj.material.map!,tile+(phase<4 ? Math.floor(phase*count/4) : 0))
      }
    }
    if (route) {
      // Preserve the greeting, handoff and 23-second rendezvous across moods.
      const phase = seconds % 23
      const local = phase < 5 ? phase : phase >= 10 && phase < 15 ? phase-10 : 0
      const action = encounter(route,phase+(tempo-1)*Math.sin(Math.PI*local/5),subdued)
      for (const {card:obj,walk,gestures,role,row} of residents) {
        const {x,z}=obj.position
        obj.position.z = role ? action.partner : action.z
        const proximity = Math.max(0, 1-Math.hypot(player.x-route.x,player.z-obj.position.z)/2)
        const side = player.x < route.x ? 1 : -1
        const destination = route.x + side*proximity*.58
        obj.position.x += (destination-obj.position.x)*(motion ? 1-Math.exp(-7*dt) : 1)
        if(motion && action.walking && stride(obj,walk,gestures,row,obj.position.x-x,obj.position.z-z,dt))continue
        const yaw = painted ? 0 : Math.atan2(camera.position.x-obj.position.x,camera.position.z-obj.position.z)
        const facing = frameFor(yaw,action.direction*(role ? -1 : 1),action.step)
        const work = !action.walking && gestures?.image
        const backLeft = facing.row === 2 && facing.mirror
        const map = (work || ((facing.row === 4 || backLeft) && row<0 && gestures?.image)) ? gestures! : walk
        const pose = action.gesture ? Math.min(7,Math.floor((action.phase-5)*1.6)) : 0
        const tile = row>=0 ? row*4+(work ? pose%4 : facing.col) : work ? 8+pose
          : backLeft && map === gestures ? 4+facing.col : facing.row === 4 ? facing.col : facing.row*4+facing.col
        obj.material.map = map
        atlas(map,tile,backLeft && !work && map === gestures ? false : facing.mirror)
      }
      if (handoff) handoff.position.set(route.x,y+action.height,action.objectZ)
      if (handoff) handoff.userData.hidden = !action.transfer || residents.some(r=>!r.card.material.map?.image)
    }
    if (painted && perspective) for (const [actor,size] of actorSizes)
      actor.scale.setScalar(size*perspective(actor.position.z))
    for (const obj of cards) {
      const {x,z} = obj.position
      if (!obj.material.map?.image || obj.userData.hidden) {
        obj.visible = false
        continue
      }
      if (fixedHallFurniture.has(obj)) {
        // Reservation checks already ran at placement. Keep these painted props
        // opaque and let their world depth sort them against the Porteur.
        obj.visible = true
        continue
      }
      center.set(x, obj.position.y + obj.scale.y / 2, z).project(camera)
      const playerGap = Math.hypot(player.x - x, player.z - z)
      if (scenePresence.has(obj)) {
        // The HTML map owns selection. A short overlap is presentational only:
        // soften a resident in front of a marker, without breaking the choreography.
        let cover = Math.max(0, 1 - playerGap / 1.65)
        if (center.z >= -1 && center.z <= 1) for (const point of protectedPoints) {
          projected.copy(point).project(camera)
          if (projected.z < center.z || projected.z > 1) continue
          const screenGap = Math.hypot((projected.x - center.x) / .064, (projected.y - center.y) / .106)
          cover = Math.max(cover, 1 - screenGap)
        }
        const target = 1 - .45 * cover * cover * (3 - 2 * cover)
        const blend = motion ? 1 - Math.exp(-12 * dt) : 1
        obj.visible = true
        obj.material.opacity += (target - obj.material.opacity) * blend
      } else {
        obj.visible = playerGap > 2.2 && !protectedPoints.some(point => {
          projected.copy(point).project(camera)
          return Math.abs(projected.x - center.x) < .074 && Math.abs(projected.y - center.y) < .127
        })
      }
    }
    for (const {parent,child} of children) {
      if (!parent.visible) child.visible = false
      else child.material.opacity = parent.material.opacity
    }
    if (handoff && residents.some(r=>!r.card.visible)) handoff.visible = false
  }
  return { update, draw, dispose }
}
