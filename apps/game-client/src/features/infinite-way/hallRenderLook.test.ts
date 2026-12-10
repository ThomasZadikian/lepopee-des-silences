import { PerspectiveCamera, Texture } from 'three';
import { describe, expect, it } from 'vitest';
import { makeHallLightSurface } from './hallCandlelight';
import { HALL_HD2D_PIXEL_RATIO, isHallHd2dPreview } from './hallRenderLook';

describe('étude de rendu HD-2D du Hall', () => {
  it('does not alter the regular look unless explicitly requested', () => {
    expect(isHallHd2dPreview('')).toBe(false);
    expect(isHallHd2dPreview('?rendu=normal')).toBe(false);
    expect(isHallHd2dPreview('?rendu=hd2d')).toBe(true);
    expect(isHallHd2dPreview('?probe=1&rendu=hd2d')).toBe(true);
    expect(HALL_HD2D_PIXEL_RATIO).toBeLessThan(1);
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
