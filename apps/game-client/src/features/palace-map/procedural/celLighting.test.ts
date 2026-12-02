import { expect, it, vi } from 'vitest';
import { Group, Mesh, MeshBasicMaterial, MeshStandardMaterial, ShaderChunk } from 'three';
import { applyCelLighting, drawInkedSprite, toonDiffuseChunk } from './celLighting';

it('bands the direct light without replacing shadow, indirect diffuse or material code', () => {
  const chunk = ShaderChunk.lights_physical_pars_fragment;
  const patched = toonDiffuseChunk(chunk);
  expect(patched).toContain('smoothstep( 0.41, 0.45, dotNL )');
  expect(patched).toContain('RE_IndirectDiffuse_Physical');
  expect(patched).toContain('directLight.color');
  expect(toonDiffuseChunk('other chunk')).toBe('other chunk');
  const standard = new MeshStandardMaterial();
  const marker = new MeshBasicMaterial();
  const group = new Group();
  group.add(new Mesh(undefined, [standard, marker]), new Mesh(undefined, standard));
  const unlit = marker.onBeforeCompile;
  applyCelLighting(group);
  const compiled = standard.onBeforeCompile;
  applyCelLighting(group);
  expect(standard.onBeforeCompile).toBe(compiled);
  expect(marker.onBeforeCompile).toBe(unlit);
  const shader = { fragmentShader: '#include <lights_physical_pars_fragment>' };
  standard.onBeforeCompile(shader as never, {} as never);
  expect(shader.fragmentShader).toBe(patched);
});

it('inks the sprite without moving it or leaving a canvas filter behind', () => {
  const sprite = {} as HTMLCanvasElement;
  const drawn = vi.fn();
  const ctx = { save: vi.fn(), restore: vi.fn(), drawImage: drawn, filter: 'none' };
  const ctx2d = ctx as unknown as CanvasRenderingContext2D;
  drawInkedSprite(ctx2d, sprite, false);
  expect(drawn).toHaveBeenLastCalledWith(sprite, 0, 0);
  expect(ctx.filter).toBe('none');
  drawInkedSprite(ctx2d, sprite, true);
  expect(ctx.filter).toContain('drop-shadow');
  expect(ctx.save).toHaveBeenCalledOnce();
  expect(ctx.restore).toHaveBeenCalledOnce();
});
