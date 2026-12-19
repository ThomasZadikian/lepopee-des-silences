import { targetHaloStrength } from './targetHalo';
import { LinearFilter, LinearMipmapLinearFilter, Mesh, MeshBasicMaterial, SRGBColorSpace, Texture, TextureLoader } from 'three';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { illustratedCombat } from './illustratedCombat';
import { createIllustratedCombatMaterial } from './illustratedCombatMaterial';
import { createPalierCombatFigures } from './palierCombatFigures';

afterEach(() => vi.restoreAllMocks());

function interceptedTextures() {
  const waiters = new Map<string, () => void>();
  const load = vi.spyOn(TextureLoader.prototype, 'load').mockImplementation((url, onLoad) => {
    const texture = new Texture();
    waiters.set(url, () => onLoad?.(texture));
    return texture;
  });
  return { load, waiters };
}

describe('illustrated fighter textures', () => {
  it('caches the texture without sharing either a pose or a focus material between identical enemies', () => {
    const { load, waiters } = interceptedTextures();
    const onReady = vi.fn();
    const figures = createPalierCombatFigures(onReady);

    const first = figures.make('porteur-plateau', 'enemy', 2);
    const second = figures.make('porteur-plateau', 'enemy', 2);
    expect(figures.make('porteur-plateau', 'ally', 2)).toBeUndefined();
    expect(figures.make('inconnu', 'enemy', 2)).toBeUndefined();
    expect(load).toHaveBeenCalledOnce();
    expect(first?.ready()).toBe(false);
    const [didLoad] = waiters.values();
    didLoad?.();
    expect(onReady).toHaveBeenCalledOnce();
    expect([first?.ready(), second?.ready()]).toEqual([true, true]);

    const a = first!.card.children[0] as Mesh<never, MeshBasicMaterial>;
    const b = second!.card.children[0] as Mesh<never, MeshBasicMaterial>;
    expect(a.material).not.toBe(b.material);
    expect(a.material.map).toBe(b.material.map);
    expect(a.material.map).toMatchObject({
      colorSpace: SRGBColorSpace, minFilter: LinearMipmapLinearFilter, magFilter: LinearFilter,
    });
    const dispose = vi.spyOn(a.material.map!, 'dispose');
    figures.dispose();
    expect(dispose).toHaveBeenCalledOnce();
  });

  it('preloads variants, holds the same floor pivot and restores base after a cue', () => {
    const { waiters } = interceptedTextures();
    const figures = createPalierCombatFigures(() => {});
    const butler = figures.make('majordome', 'enemy', 2);
    if (!butler || butler.kind !== 'illustration') throw new Error('Illustration du Majordome requise.');
    const mesh = butler.card.children[0] as Mesh<never, MeshBasicMaterial>;
    const base = illustratedCombat('majordome', 'enemy')!;
    const variant = illustratedCombat('majordome', 'enemy', 'majordome-reverence')!;
    expect(waiters.size).toBe(2);

    waiters.get(base.combatUrl)!();
    const source = mesh.material.map;
    const floor = () => mesh.position.y - mesh.scale.y / 4;
    expect(floor()).toBeCloseTo(0);
    expect(mesh.scale.x / mesh.scale.y).toBeCloseTo(base.aspect);
    butler.setPose('majordome-reverence');
    expect(mesh.material.map).toBe(source);
    expect(butler.card.userData.pose).toBeUndefined();

    waiters.get(variant.combatUrl)!();
    butler.setPose('majordome-reverence');
    expect(mesh.material.map).not.toBe(source);
    expect(mesh.scale.x / mesh.scale.y).toBeCloseTo(variant.aspect);
    expect(mesh.scale.y).toBeCloseTo(4 * variant.height / base.height);
    expect(floor()).toBeCloseTo(0);
    expect(butler.card.userData.pose).toBe('majordome-reverence');

    butler.setPose();
    expect(mesh.material.map).toBe(source);
    expect(butler.card.userData.pose).toBeUndefined();
    expect(floor()).toBeCloseTo(0);
    figures.dispose();
  });

  it('renders different ally and enemy halo colors without altering protection or unreachable figures', () => {
    const brush = createIllustratedCombatMaterial(new Texture());
    const shader = { uniforms: {}, fragmentShader: 'void main() { #include <map_fragment> }' } as
      Parameters<MeshBasicMaterial['onBeforeCompile']>[0];
    brush.material.onBeforeCompile(shader, {} as Parameters<MeshBasicMaterial['onBeforeCompile']>[1]);
    expect(shader.fragmentShader).toContain('illustrationGaussian');
    expect(shader.fragmentShader).toContain('dFdx(spriteUv) * illustrationPixelRatio');
    expect(shader.uniforms.illustrationTargetColor!.value.getHexString()).toBe('ff737d');
    brush.setPixelRatio(1.5);
    brush.protect(true);
    brush.tone(false, 'ally');
    brush.haloStrength(targetHaloStrength(700));
    expect(shader.uniforms.illustrationTargetColor!.value.getHexString()).toBe('79f2a5');
    expect(shader.uniforms.illustrationTargetStrength!.value).toBeCloseTo(.58);
    expect(shader.uniforms.illustrationPixelRatio!.value).toBe(1.5);
    expect(shader.uniforms.illustrationProtected!.value).toBe(1);
    expect(shader.uniforms.illustrationFocus!.value).toBe(1);
    brush.tone(false, 'enemy');
    brush.haloStrength(targetHaloStrength(1400));
    expect(shader.uniforms.illustrationTargetColor!.value.getHexString()).toBe('ff737d');
    expect(shader.uniforms.illustrationTargetStrength!.value).toBe(1);
    brush.tone(true, 'enemy');
    expect(shader.uniforms.illustrationMuted!.value).toBe(1);
    expect(shader.uniforms.illustrationFocus!.value).toBe(0);
    expect(shader.uniforms.illustrationProtected!.value).toBe(1);
    brush.material.dispose();
  });
});
