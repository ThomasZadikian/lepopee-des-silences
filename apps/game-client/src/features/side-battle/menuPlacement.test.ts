import { describe, expect, it } from 'vitest';
import { placeActionMenu } from './menuPlacement';

const actor = { left: 320, right: 370, top: 355, bottom: 420 };
const area = { left: 12, right: 980, top: 110, bottom: 670 };
const size = { width: 190, height: 170 };

describe('ancrage du menu de combat', () => {
  it('places the menu against the active fighter and opens toward its opponent', () => {
    expect(placeActionMenu(actor, area, size, [], false)).toMatchObject({ left: 380, top: 345, align: 'right' });
    expect(placeActionMenu(actor, area, size, [], true)).toMatchObject({ left: 120, top: 345, align: 'left' });
  });

  it('tries the other side when a nearby fighter would be covered', () => {
    const target = { left: 390, top: 315, right: 500, bottom: 535 };
    expect(placeActionMenu(actor, area, size, [target], false)).toMatchObject({ left: 120, top: 345, align: 'left' });
  });

  it('slides past a target when the other side is blocked as well', () => {
    const target = { left: 380, top: 350, right: 470, bottom: 410 };
    const other = { left: 120, top: 255, right: 320, bottom: 670 };
    const placement = placeActionMenu(actor, area, size, [target, other], false);
    expect(placement.left).toBe(380);
    expect(placement.top).toBe(420);
  });

  it('moves sideways rather than hiding a fighter when a tall submenu cannot slide past', () => {
    const narrow = { ...area, right: 750, bottom: 560 };
    const nearby = { left: 390, top: 225, right: 455, bottom: 335 };
    const blockedLeft = { left: 12, top: 110, right: 320, bottom: 560 };
    const placement = placeActionMenu(actor, narrow, { ...size, height: 330 }, [nearby, blockedLeft], false);
    expect(placement.left).toBe(465);
    expect(placement.top).toBe(230);
  });

  it('keeps the expanded menu above the viewport footer', () => {
    const bottomActor = { ...actor, top: 598, bottom: 650 };
    const expanded = { ...size, height: 300 };
    expect(placeActionMenu(bottomActor, area, expanded, [], false).top).toBe(370);
  });
});
