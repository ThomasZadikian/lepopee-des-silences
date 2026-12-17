import {
  AdditiveBlending, BufferAttribute, BufferGeometry, CanvasTexture, Mesh, MeshBasicMaterial, PerspectiveCamera,
  PlaneGeometry, Points, PointsMaterial, Scene, Sprite, SpriteMaterial, SRGBColorSpace, Vector3, WebGLRenderer,
} from 'three';
import { createCharacterSpriteArt } from '../side-battle/characterSpriteArt';
import { hallDioramaSpriteFace } from './hallDioramaBoard';
import { loadPalierDioramaArt, type PalierDioramaArt } from './palierDioramaArt';
import { PALIER_ARRIVAL_TEXT, palierArrivalMarks, type samplePalierArrival } from './palierArrivalTiming';

type CinematicFrame = ReturnType<typeof samplePalierArrival>;
const heroes = [
  { figure: 'porteur', height: 1.77, x: -2.22, z: 7.72 },
  { figure: 'mina', height: 1.59, x: -.74, z: 8.04 },
  { figure: 'thomas', height: 1.73, x: .79, z: 7.57 },
  { figure: 'mane-canon', height: 1.64, x: 2.26, z: 7.91 },
] as const;

function canvasMap(draw: (ctx: CanvasRenderingContext2D) => void, width = 128, height = width) {
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  const context = canvas.getContext('2d');
  if (!context) throw new Error('Dessin du Palier indisponible');
  draw(context);
  const texture = new CanvasTexture(canvas);
  texture.colorSpace = SRGBColorSpace;
  return { texture, context };
}

function radialMap(inner: string, middle: string, outer: string) {
  return canvasMap(ctx => {
    const gradient = ctx.createRadialGradient(64, 64, 0, 64, 64, 64);
    gradient.addColorStop(0, inner);
    gradient.addColorStop(.38, middle);
    gradient.addColorStop(1, outer);
    ctx.fillStyle = gradient;
    ctx.fillRect(0, 0, 128, 128);
  }).texture;
}

const writingAreas = [
  { shape: [[204, 76], [279, 57], [363, 62], [444, 89], [447, 435], [350, 402], [243, 408], [166, 439]], textX: 207 },
  { shape: [[520, 86], [606, 62], [708, 61], [780, 76], [814, 440], [730, 408], [629, 402], [510, 437]], textX: 523 },
] as const;

function createInscription(art: PalierDioramaArt) {
  const { texture, context: ctx } = canvasMap(() => {}, 970, 676);
  const pageGeometry = new PlaneGeometry(1, 338 / 485);
  const pageInk = new MeshBasicMaterial({ map: texture, transparent: true, depthWrite: false, toneMapped: false });
  const page = new Mesh(pageGeometry, pageInk);
  page.name = 'palier-arrival-inscription';
  // The text is painted in the coordinate system of the original open pages,
  // not in a HUD. It goes away when the travelling leaves their face.
  page.position.set(0, .939, .048);
  art.tomeRoot.add(page);

  ctx.font = '31px Georgia, serif';
  const lines: Array<{ text: string; first: number }> = [];
  let i = 0, current = '';
  for (const word of PALIER_ARRIVAL_TEXT.split(' ')) {
    if (current && ctx.measureText(`${current} ${word}`).width > 215) {
      lines.push({ text: current, first: i });
      i += current.length + 1;
      current = word;
    } else current += current ? ` ${word}` : word;
  }
  if (current) lines.push({ text: current, first: i });
  const columns = [lines.slice(0, Math.ceil(lines.length / 2)), lines.slice(Math.ceil(lines.length / 2))];
  let previous = -1;
  function paint(letters: number) {
    if (letters === previous) return;
    previous = letters;
    ctx.clearRect(0, 0, 970, 676);
    for (const [index, { shape, textX }] of writingAreas.entries()) {
      ctx.save();
      ctx.beginPath();
      shape.forEach(([x, y], position) => position ? ctx.lineTo(x, y) : ctx.moveTo(x, y));
      ctx.closePath();
      const parchment = ctx.createLinearGradient(0, 56, 0, 452);
      parchment.addColorStop(0, '#f7cb90');
      parchment.addColorStop(.59, '#f8d69f');
      parchment.addColorStop(1, '#edbc83');
      ctx.fillStyle = parchment;
      ctx.filter = 'blur(8px)';
      ctx.fill();
      ctx.filter = 'none';
      ctx.clip();
      // A tiny grain and thin ruling keep the new writing in the original illustration.
      for (let speck = 0; speck < 240; speck++) {
        const x = (speck * 187.17) % 970, y = (speck * 123.967) % 676;
        ctx.fillStyle = speck % 2 ? '#f5ead435' : '#a66f4a19';
        ctx.fillRect(x, y, speck % 3 + .8, 1);
      }
      ctx.font = '31px Georgia, serif';
      ctx.textBaseline = 'alphabetic';
      for (const [lineIndex, line] of (columns[index] ?? []).entries()) {
        const y = 131 + lineIndex * 42;
        ctx.fillStyle = '#9b60392d';
        ctx.fillRect(textX - 1, y + 6, 215, 1);
        ctx.fillStyle = '#4f2755';
        ctx.fillText(line.text.slice(0, Math.max(0, letters - line.first)), textX, y);
      }
      ctx.restore();
    }
    texture.needsUpdate = true;
  }
  return {
    draw(frame: CinematicFrame, time: number) {
      page.visible = time >= palierArrivalMarks.ink - .52 && time < palierArrivalMarks.arc + .25;
      if (!page.visible) return;
      pageInk.opacity = Math.min(1, (time - palierArrivalMarks.ink + .52) / .52);
      paint(frame.letters);
    },
    dispose() {
      page.removeFromParent();
      pageGeometry.dispose();
      pageInk.dispose();
      texture.dispose();
    },
  };
}

export async function createPalierArrivalScene(host: HTMLElement, signal: AbortSignal, onContextLoss: () => void) {
  signal.throwIfAborted();
  const renderer = new WebGLRenderer({ powerPreference: 'high-performance', alpha: false, antialias: true });
  renderer.setClearColor(0x15101c, 1);
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.5));
  let rendererReleased = false;
  function releaseRenderer() {
    if (rendererReleased) return;
    rendererReleased = true;
    renderer.dispose();
    renderer.forceContextLoss();
    renderer.domElement.remove();
  }
  signal.addEventListener('abort', releaseRenderer, { once: true });
  let art: PalierDioramaArt | undefined;
  try {
    art = await loadPalierDioramaArt();
    signal.throwIfAborted();
  } catch (error) {
    art?.dispose();
    releaseRenderer();
    throw error;
  } finally { signal.removeEventListener('abort', releaseRenderer); }

  const root = new Scene();
  const camera = new PerspectiveCamera(38, 1, .08, 180);
  root.add(art.group);
  const sprites = createCharacterSpriteArt(() => {});
  const shadows = radialMap('#100917e8', '#100917a0', '#10091700');
  const green = radialMap('#b4ffc2c4', '#61e3797a', '#16683b00');
  const shadeGeo = new PlaneGeometry(1.25, .71);
  const shadeMat = new MeshBasicMaterial({ map: shadows, transparent: true, depthWrite: false, toneMapped: false });
  const greenFloorMat = new MeshBasicMaterial({ map: green, transparent: true, depthWrite: false,
    blending: AdditiveBlending, toneMapped: false, opacity: 0 });
  const inscription = createInscription(art);
  const sight = heroes.map(hero => ({ x: hero.x as number, y: .9, z: hero.z as number }));
  const party = heroes.map(hero => {
    const sprite = sprites.make(hero.figure, hero.height, 'N');
    if (sprite) root.add(sprite.card);
    const shadow = new Mesh(shadeGeo, shadeMat);
    shadow.rotation.x = -Math.PI / 2;
    const greenFloor = new Mesh(shadeGeo, greenFloorMat);
    greenFloor.rotation.x = -Math.PI / 2;
    greenFloor.scale.setScalar(1.7);
    const auraMaterial = new SpriteMaterial({ map: green, transparent: true, depthWrite: false, blending: AdditiveBlending });
    const aura = new Sprite(auraMaterial);
    aura.scale.set(2, 2.4, 1);
    root.add(shadow, greenFloor, aura);
    return { ...hero, sprite, shadow, greenFloor, aura };
  });
  const motePositions = new Float32Array(party.length * 9 * 3);
  const moteGeometry = new BufferGeometry();
  const moteAttribute = new BufferAttribute(motePositions, 3);
  moteGeometry.setAttribute('position', moteAttribute);
  const moteMaterial = new PointsMaterial({ color: 0xc3ffb2, size: .095, map: green, transparent: true, depthWrite: false,
    blending: AdditiveBlending, toneMapped: false });
  const motes = new Points(moteGeometry, moteMaterial);
  motes.frustumCulled = false;
  root.add(motes);
  const direction = new Vector3();
  host.append(renderer.domElement);
  const resize = () => {
    const width = Math.max(1, host.clientWidth), height = Math.max(1, host.clientHeight);
    camera.aspect = width / height;
    renderer.setSize(width, height, false);
  };
  const observer = new ResizeObserver(resize);
  observer.observe(host);
  resize();

  function contextLost(event: Event) {
    event.preventDefault();
    onContextLoss();
  }
  renderer.domElement.addEventListener('webglcontextlost', contextLost);

  let lastTime = 0;
  let disposed = false;
  return {
    draw(frame: CinematicFrame, time: number) {
      if (disposed) return;
      const dt = lastTime ? Math.min(.09, time - lastTime) : .016;
      lastTime = time;
      camera.position.set(...frame.position);
      camera.lookAt(...frame.aim);
      const nearParty = frame.phase === 'heroes' || frame.phase === 'fade';
      // Wider at the end so four people share the shot below 16:9.
      camera.fov = (nearParty ? 45 : frame.phase === 'travelling' ? 38 + 7 * Math.min(1, (time - palierArrivalMarks.arc)
        / (palierArrivalMarks.steps - palierArrivalMarks.arc)) : 38) + (camera.aspect < 1.55 ? 7 : 0);
      camera.updateProjectionMatrix();
      camera.updateMatrixWorld();
      camera.getWorldDirection(direction);
      greenFloorMat.opacity = frame.aura * (.31 + .04 * Math.sin(time * 2.4));
      for (const [index, hero] of party.entries()) {
        const z = hero.z - frame.walk * 1.31;
        const stride = Math.sin(frame.walk * Math.PI) * Math.sin(frame.walk * Math.PI * 8 + index * .43);
        const x = hero.x + .042 * stride;
        const y = Math.max(0, stride * .095);
        sight[index]!.x = x;
        sight[index]!.z = z;
        hero.shadow.position.set(x, .033, z);
        hero.shadow.scale.setScalar(1 - y * .2);
        hero.greenFloor.visible = frame.aura > .01;
        hero.greenFloor.position.set(x, .039, z);
        if (hero.sprite) {
          const { card } = hero.sprite;
          const yaw = Math.atan2(camera.position.x - x, camera.position.z - z);
          card.position.set(x, .045 + y, z);
          card.rotation.set(0, yaw, stride * .043, 'YXZ');
          card.visible = hero.sprite.ready();
          hero.sprite.face(nearParty ? 'S' : hallDioramaSpriteFace(Math.PI - yaw));
        }
        hero.aura.visible = frame.aura > .01;
        hero.aura.material.opacity = frame.aura * (.58 + .08 * Math.sin(time * 2.4 + index));
        hero.aura.position.set(x + direction.x * .27, .86 + y, z + direction.z * .27);
        for (let m = 0; m < 9; m++) {
          const k = (index * 9 + m) * 3, angle = time * .77 + m * 2.399 + index;
          const radius = .57 + .14 * Math.sin(m * 1.19);
          motePositions[k] = x + radius * Math.cos(angle);
          motePositions[k + 1] = .12 + ((time * .45 + m * .193) % 1) * 1.72;
          motePositions[k + 2] = z + radius * Math.sin(angle);
        }
      }
      motes.visible = frame.aura > .01;
      moteMaterial.opacity = frame.aura * .78;
      moteAttribute.needsUpdate = true;
      art.update(camera, dt, time, true, [0, 0], sight);
      inscription.draw(frame, time);
      renderer.render(root, camera);
    },
    dispose() {
      if (disposed) return;
      disposed = true;
      observer.disconnect();
      renderer.domElement.removeEventListener('webglcontextlost', contextLost);
      inscription.dispose();
      sprites.dispose();
      shadeGeo.dispose();
      shadeMat.dispose();
      greenFloorMat.dispose();
      for (const hero of party) hero.aura.material.dispose();
      green.dispose();
      shadows.dispose();
      moteGeometry.dispose();
      moteMaterial.dispose();
      art.dispose();
      root.clear();
      releaseRenderer();
    },
  };
}
