import { createHallInterior } from '../infinite-way/hallInterior';
import { type HallDoorAnchor } from '../infinite-way/hallDecor';
import { createHallDioramaArt } from '../infinite-way/hallDioramaArt';

/**
 * The authored 14-unit island is expanded only in the combat scene: existing
 * back ranks sit at ±9.05 and the opening can travel 2.65 units farther.
 * The 0.62 margin leaves both feet and contact shadows on the floor, without
 * moving tactical anchors or changing the existing camera.
 */
export const HALL_BATTLE_ISLAND_SCALE = 1.76;

export function createHallDioramaBattleStage(onReady?: () => void) {
  const hall = createHallDioramaArt(onReady);
  // The exploration entrance is +Z. Viewing the corridor across the aisle
  // (+X in its own space) matches the prototype's combat preset.
  hall.group.rotation.y = -Math.PI / 2;
  hall.group.scale.setScalar(HALL_BATTLE_ISLAND_SCALE);
  // Keep the art's floor wash below the existing unit shadows at y=.012.
  hall.group.position.y = -.007 * HALL_BATTLE_ISLAND_SCALE;
  hall.setFurnitureVisible(false);
  hall.group.updateMatrixWorld(true);
  return hall;
}

/** Face across the aisle, not down the path. World formation coordinates stay
 * unchanged; the room's authored props move together as one rigid layout. */
export function createSharedHallStage(doors: readonly HallDoorAnchor[]) {
  const hall = createHallInterior(doors);
  hall.group.rotation.y = -Math.PI / 2;
  // Center the level part of the gallery, keeping the rear stairs off the arena.
  hall.group.position.x = 2.8;
  hall.cutAwayNearSide();
  hall.group.updateMatrixWorld(true);
  return hall;
}
