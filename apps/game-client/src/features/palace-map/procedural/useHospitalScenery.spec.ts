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
  it('only loads in the hospital and releases its resources on exit', async () => {
    vi.stubGlobal('WebGL2RenderingContext', class {});
    const sprite = document.createElement('canvas');
    const renderer = { getSprite: vi.fn(() => sprite), dispose: vi.fn() };
    vi.mocked(createHospitalSprites).mockReturnValue(renderer);
    const { wrapper, theme, repaint, getSprite } = setup();
    expect(createHospitalSprites).not.toHaveBeenCalled();
    theme.value = 'room.hopital';
    await flushPromises();
    expect(createHospitalSprites).toHaveBeenCalledOnce();
    expect(repaint).toHaveBeenCalledOnce();
    expect(getSprite(bed)).toBe(sprite);
    theme.value = 'room.couloirs';
    await flushPromises();
    expect(renderer.dispose).toHaveBeenCalledOnce();
    expect(getSprite(bed)).toBeNull();
    wrapper.unmount();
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
