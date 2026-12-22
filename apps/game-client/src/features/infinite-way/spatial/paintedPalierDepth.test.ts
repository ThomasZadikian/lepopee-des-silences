import { expect, it, vi } from 'vitest';
import { createPaintedPalierDepth } from './paintedPalierDepth';
import { paintedLayout } from './paintedRoom';

it('keeps the arcade light under the figures and disposes its resources on exit', () => {
  const stage = createPaintedPalierDepth(paintedLayout(true));
  const [wash] = stage.meshes;
  expect(wash!.material.depthWrite).toBe(false);
  const base = wash!.position.clone();
  stage.update({x:-10,z:10},1,true);
  expect(wash!.position.x).toBeCloseTo(base.x-1.1);
  expect(wash!.position.z).toBeCloseTo(base.z+.55);
  expect(wash!.position.y).toBe(base.y);
  stage.update({x:-10,z:10},0,true);
  expect(wash!.position.equals(base)).toBe(true);
  const geometry = vi.spyOn(wash!.geometry,'dispose');
  const material = vi.spyOn(wash!.material,'dispose');
  stage.dispose();
  expect(geometry).toHaveBeenCalledOnce();
  expect(material).toHaveBeenCalledOnce();
});
