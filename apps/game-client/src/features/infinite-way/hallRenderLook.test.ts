import { Color, NearestFilter, PerspectiveCamera, Texture, WebGLRenderTarget, type WebGLRenderer } from 'three';
import { describe, expect, it, vi } from 'vitest';
import { createHallHd2dFigurePass } from './hallHd2d';
import { makeHallLightSurface } from './hallCandlelight';
import { HALL_HD2D_FIGURE_SCALE, isHallHd2dPreview } from './hallRenderLook';

describe('étude de rendu HD-2D du Hall', () => {
  it('does not alter the regular look unless explicitly requested', () => {
    expect(isHallHd2dPreview('')).toBe(false);
    expect(isHallHd2dPreview('?rendu=normal')).toBe(false);
    expect(isHallHd2dPreview('?rendu=hd2d')).toBe(true);
    expect(isHallHd2dPreview('?probe=1&rendu=hd2d')).toBe(true);
    expect(HALL_HD2D_FIGURE_SCALE).toBeLessThan(1);
  });

  it('pixelates the transparent figures at CSS scale without resizing or clearing the main canvas', () => {
    const figurePass = createHallHd2dFigurePass();
    const canvasClear = new Color('#243745');
    const renderer = {
      autoClear: true,
      getRenderTarget: () => null,
      getClearColor: (out: Color) => out.copy(canvasClear),
      getClearAlpha: () => 1,
      setRenderTarget: vi.fn(),
      setClearColor: vi.fn(),
      clear: vi.fn(),
      render: vi.fn(),
    };
    const figures = vi.fn(() => expect(renderer.autoClear).toBe(false));
    try {
      figurePass.resize(1400, 800);
      figurePass.render(renderer as unknown as WebGLRenderer, figures);
      const target = renderer.setRenderTarget.mock.calls[0]?.[0] as WebGLRenderTarget;
      expect([target.width, target.height]).toEqual([658, 376]);
      expect(target.texture.magFilter).toBe(NearestFilter);
      expect(renderer.setClearColor.mock.calls).toEqual([[0, 0], [canvasClear, 1]]);
      expect(renderer.setRenderTarget.mock.calls[1]).toEqual([null]);
      expect(renderer.autoClear).toBe(true);
      expect(renderer.clear).toHaveBeenCalledTimes(1);
      expect(figures).toHaveBeenCalledOnce();
      expect(renderer.render).toHaveBeenCalledOnce();
    } finally { figurePass.dispose(); }
  });

  it('uses the architecture depth for the study but not the standard composition', () => {
    const color = new Texture();
    const depth = new Texture();
    const standard = makeHallLightSurface(color, depth, []);
    const study = makeHallLightSurface(color, depth, [], true);
    try {
      study.setCamera(new PerspectiveCamera(38, 1, .2, 70));
      expect(standard.material.uniforms.architectureDepth).toBeUndefined();
      expect(standard.material.fragmentShader).not.toContain('hallHd2dGrade');
      expect(study.material.uniforms.architectureDepth?.value).toBe(depth);
      expect(study.material.uniforms.clipDepth?.value.toArray()).toEqual([.2, 70]);
      expect(study.material.fragmentShader).toContain('hallHd2dGrade');
    } finally {
      study.dispose();
      standard.dispose();
      color.dispose();
      depth.dispose();
    }
  });
});
