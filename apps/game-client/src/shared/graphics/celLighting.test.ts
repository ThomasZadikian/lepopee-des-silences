import { expect, it } from 'vitest';
import { Group, Mesh, MeshBasicMaterial, MeshStandardMaterial, ShaderChunk } from 'three';
import { applyCelLighting, toonDiffuseChunk } from './celLighting';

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
