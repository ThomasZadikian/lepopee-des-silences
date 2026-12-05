import {
  AmbientLight, Color, DepthTexture, DirectionalLight, Fog, Mesh, MeshBasicMaterial, OrthographicCamera,
  PerspectiveCamera, PlaneGeometry, Scene, UnsignedIntType, WebGLRenderTarget, type WebGLRenderer,
} from 'three';
import { makeConstellationArt } from '../side-battle/constellationArt';
import { ISLAND_PALETTE as c } from './islandDecor';
import type { HallDoorAnchor } from './hallDecor';
import { createIslandInterior, frameIslandInterior } from './islandInterior';

/** Bake the static coastal architecture. The transparent paths and animated
 * miniatures do not force a full terrace redraw every frame. */
export function createIslandProjectionArt(doors: readonly HallDoorAnchor[]) {
  const scenery = createIslandInterior(doors);
  const art = makeConstellationArt();
  const background = new Scene();
  background.background = new Color(c.sky);
  background.fog = new Fog(c.haze, 29, 90);
  const key = new DirectionalLight('#ffe3af', 1.8);
  key.position.set(-7, 5, 6);
  const rim = new DirectionalLight('#8ad9ce', .65);
  rim.position.set(6, 8, -8);
  background.add(scenery.group, new AmbientLight('#b8dbdb', 1.05), key, rim);

  const camera = new PerspectiveCamera(42, 1, 1.25, 120);
  const compositor = new Scene();
  const clip = new OrthographicCamera(-1, 1, 1, -1, 0, 2);
  clip.position.z = 1;
  const surface = new PlaneGeometry(2, 2);
  // Architectural inlays share near-parallel planes. A dedicated 24-bit
  // depth surface keeps the projection from flattening them into the floor.
  const buffer = new WebGLRenderTarget(1, 1, {
    stencilBuffer: false, depthTexture: new DepthTexture(1, 1, UnsignedIntType),
  });
  const image = new MeshBasicMaterial({ map: buffer.texture, toneMapped: false, depthTest: false, depthWrite: false });
  compositor.add(new Mesh(surface, image));

  return {
    figure(asset: string) {
      if (asset !== 'training-dummy' && asset !== 'training-warden' && asset !== 'island-keeper') return undefined;
      const figure = art.figure(asset);
      figure.scale.setScalar(asset === 'island-keeper' ? .37 : .43);
      return figure;
    },
    resize(renderer: WebGLRenderer, width: number, height: number) {
      frameIslandInterior(camera, width, height);
      buffer.setSize(width, height);
      renderer.setRenderTarget(buffer);
      try {
        renderer.clear();
        renderer.render(background, camera);
      } finally { renderer.setRenderTarget(null); }
    },
    render(renderer: WebGLRenderer) {
      renderer.clear();
      renderer.render(compositor, clip);
      renderer.clearDepth();
    },
    dispose() {
      art.dispose();
      scenery.dispose();
      surface.dispose();
      image.dispose();
      buffer.dispose();
    },
  };
}
