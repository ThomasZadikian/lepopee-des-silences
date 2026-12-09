import { describe, expect, it } from 'vitest';
import { actionMenuAnchor, placeActionMenu, placeActionMenuBranch, reserveInitiativeColumn } from './menuPlacement';

const actor = { left: 320, right: 370, top: 355, bottom: 420 };
const area = { left: 12, right: 980, top: 110, bottom: 670 };
const size = { width: 190, height: 170 };

describe('ancrage du menu de combat', () => {
  it('places the menu against the active fighter and opens toward its opponent', () => {
    expect(placeActionMenu(actor, area, size, [], false)).toMatchObject({ left: 380, top: 345, align: 'right' });
    expect(placeActionMenu(actor, area, size, [], true)).toMatchObject({ left: 120, top: 345, align: 'left' });
  });

  it('keeps the active menu off the initiative column when there is room beside it', () => {
    const allyAtBack = { left: 230, right: 285, top: 245, bottom: 335 };
    const initiativeEdge = 95;
    expect(placeActionMenu(allyAtBack, area, size, [], true).left).toBeLessThan(initiativeEdge);
    const safeArea = reserveInitiativeColumn(area, initiativeEdge, size.width);
    const placement = placeActionMenu(allyAtBack, safeArea, size, [], true);
    expect(placement.left).toBeGreaterThan(initiativeEdge);
    expect(placement.left + size.width).toBeLessThanOrEqual(area.right);
    expect(reserveInitiativeColumn({ ...area, right: 290 }, initiativeEdge, size.width).left).toBe(area.left);
  });

  it('keeps Élise’s actions near her frame instead of below Mina when both are on the left', () => {
    const screen = { left: 95, top: 90, right: 1882, bottom: 872 };
    const combatant = { left: 246, top: 371, right: 338, bottom: 455 };
    const status = { left: 239, top: 265, right: 350, bottom: 368 };
    const mina = { left: 422, top: 418, right: 524, bottom: 571 };
    const porteur = { left: 610, top: 539, right: 747, bottom: 741 };
    const journal = { left: 1520, top: 710, right: 1878, bottom: 870 };
    const menuSize = { width: 206, height: 276 };
    const anchor = actionMenuAnchor(combatant, status);
    const previousPosition = placeActionMenu({ ...anchor, top: combatant.top }, screen, menuSize, [mina, porteur, journal], false);
    expect(previousPosition.top).toBeGreaterThan(mina.bottom);
    const position = placeActionMenu(anchor, screen, menuSize, [mina, porteur, journal], false, status);
    expect(position.top).toBeLessThanOrEqual(status.bottom);
    expect(position.top + menuSize.height).toBeGreaterThan(status.top);
    expect(position.left).toBeGreaterThanOrEqual(screen.left);
    expect(position.left).toBeLessThan(mina.right + 16);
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

describe('cascade de panneaux du combat', () => {
  const parent = { left: 250, right: 440, top: 280, bottom: 450 };

  it('unfolds consecutive levels to the right with a mild downward stagger', () => {
    const second = placeActionMenuBranch([parent], area, size, []);
    expect(second).toMatchObject({ left: 449, top: 294, align: 'right' });
    const pane = { left: second.left, right: second.left + size.width, top: second.top, bottom: second.top + size.height };
    expect(placeActionMenuBranch([parent, pane], area, size, [])).toMatchObject({ left: 648, top: 308, align: 'right' });
  });

  it('uses the left side instead of covering a scene target holding the right lane', () => {
    const enemy = { left: 448, right: 980, top: 110, bottom: 670 };
    const position = placeActionMenuBranch([parent], area, size, [enemy]);
    expect(position).toMatchObject({ left: 51, top: 294, align: 'left' });
  });

  it('keeps panels on screen in short, narrow viewports without erasing the ancestor', () => {
    const compactArea = { left: 12, right: 342, top: 110, bottom: 295 };
    const compactParent = { left: 63, right: 253, top: 115, bottom: 285 };
    const child = placeActionMenuBranch([compactParent], compactArea, size, []);
    expect(child.left).toBeGreaterThanOrEqual(compactArea.left);
    expect(child.left + size.width).toBeLessThanOrEqual(compactArea.right);
    expect(child.top).toBeGreaterThanOrEqual(compactArea.top);
    expect(child.top + size.height).toBeLessThanOrEqual(compactArea.bottom);
    expect(child.left).not.toBe(compactParent.left);
  });
});
