// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { defineComponent, h, ref } from 'vue';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { useHospitalScenery } from './useHospitalScenery';
import { createHospitalSprites } from './bakeHospitalSprites';

vi.mock('./bakeHospitalSprites', () => ({ createHospitalSprites: vi.fn() }));

const bed = { kind: 'prop', theme: 'room.hopital', prop: 'cot' } as const;

function setup(initial = 'room.halldentree') {
  const theme = ref(initial);
  const repaint = vi.fn();
  let getSprite: ReturnType<typeof useHospitalScenery> = () => null;
  const wrapper = mount(defineComponent({
    setup() {
      getSprite = useHospitalScenery(theme, repaint);
      return () => h('div');
    },
  }));
  return { wrapper, theme, repaint, getSprite };
}

afterEach(() => {
  vi.unstubAllGlobals();
  vi.resetAllMocks();
});

describe('hospital scenery lifecycle', () => {
  it('loads one shared baker for any room and releases it on change or unmount', async () => {
    vi.stubGlobal('WebGL2RenderingContext', class {});
    const sprite = document.createElement('canvas');
    const original = document.createElement('canvas');
    const renderer = { getSprite: vi.fn(() => sprite), getGround: vi.fn(() => sprite),
      relight: vi.fn(() => sprite), dispose: vi.fn() };
    const next = { ...renderer, getSprite: vi.fn(() => null), dispose: vi.fn() };
    vi.mocked(createHospitalSprites).mockReturnValueOnce(renderer).mockReturnValueOnce(next);
    const { wrapper, theme, repaint, getSprite } = setup();
    expect(getSprite.material?.(original)).toBe(original);
    await flushPromises();
    expect(createHospitalSprites).toHaveBeenCalledOnce();
    expect(repaint).toHaveBeenCalledOnce();
    expect(getSprite.ground?.({ kind: 'floor', tint: 'gold', theme: theme.value, elevation: 0 })).toBe(sprite);
    expect(getSprite.material?.(original)).toBe(sprite);
    theme.value = 'room.hopital';
    await flushPromises();
    expect(renderer.dispose).toHaveBeenCalledOnce();
    expect(createHospitalSprites).toHaveBeenCalledTimes(2);
    expect(getSprite(bed)).toBeNull();
    wrapper.unmount();
    expect(next.dispose).toHaveBeenCalledOnce();
  });

  it('does not initialise after the room is left before the lazy import resolves', async () => {
    vi.stubGlobal('WebGL2RenderingContext', class {});
    const { wrapper } = setup('room.hopital');
    wrapper.unmount();
    await flushPromises();
    expect(createHospitalSprites).not.toHaveBeenCalled();
  });

  it('does not repaint on null or rejected initialisation', async () => {
    vi.stubGlobal('WebGL2RenderingContext', class {});
    vi.mocked(createHospitalSprites).mockReturnValueOnce(null)
      .mockImplementationOnce(() => { throw new Error('device lost during initialization'); });
    const first = setup('room.hopital');
    await flushPromises();
    expect(first.getSprite(bed)).toBeNull();
    expect(first.repaint).not.toHaveBeenCalled();
    first.wrapper.unmount();
    const failed = setup('room.hopital');
    await flushPromises();
    expect(failed.getSprite(bed)).toBeNull();
    expect(failed.repaint).not.toHaveBeenCalled();
    failed.wrapper.unmount();
  });

  it('keeps the existing rendering path without a usable WebGL 2 context', async () => {
    vi.stubGlobal('WebGL2RenderingContext', undefined);
    const { wrapper, getSprite, repaint } = setup('room.hopital');
    await flushPromises();
    expect(getSprite(bed)).toBeNull();
    expect(createHospitalSprites).not.toHaveBeenCalled();
    expect(repaint).not.toHaveBeenCalled();
    wrapper.unmount();
  });
});
