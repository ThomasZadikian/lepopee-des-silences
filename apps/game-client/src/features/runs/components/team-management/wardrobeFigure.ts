import { AmbientLight, Box3, DirectionalLight, OrthographicCamera, Scene, Vector3, WebGLRenderer } from 'three';
import { makeConstellationArt } from '../../../side-battle/constellationArt';

/** Renders once into a normal canvas; no second persistent WebGL loop alongside the Hall. */
export function renderWardrobeFigure(output: HTMLCanvasElement, figure: string): boolean {
  const context = output.getContext('2d');
  if (!context) return false;
  let renderer: WebGLRenderer | undefined;
  let art: ReturnType<typeof makeConstellationArt> | undefined;
  try {
    renderer = new WebGLRenderer({ alpha: true, antialias: true, preserveDrawingBuffer: true });
    renderer.setSize(output.width, output.height, false);
    art = makeConstellationArt();
    const model = art.figure(figure);
    model.rotation.y = -.24;
    const bounds = new Box3().setFromObject(model);
    const center = bounds.getCenter(new Vector3());
    const size = bounds.getSize(new Vector3());
    const aspect = output.width / output.height;
    const half = Math.max(size.y, size.x / aspect) * .55;
    const camera = new OrthographicCamera(-half * aspect, half * aspect, half, -half, .1, 25);
    camera.position.set(center.x, center.y + .05, center.z + 7);
    camera.lookAt(center);
    const scene = new Scene();
    const key = new DirectionalLight('#ffe3b0', 2);
    key.position.set(-3, 5, 6);
    scene.add(model, new AmbientLight('#c6d9ff', 1.65), key);
    renderer.render(scene, camera);
    context.clearRect(0, 0, output.width, output.height);
    context.drawImage(renderer.domElement, 0, 0);
    return true;
  } catch {
    return false;
  } finally {
    art?.dispose();
    if (renderer) {
      renderer.dispose();
      renderer.forceContextLoss();
    }
  }
}
