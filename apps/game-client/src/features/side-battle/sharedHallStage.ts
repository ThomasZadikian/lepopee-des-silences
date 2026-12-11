import { createHallInterior } from '../infinite-way/hallInterior';
import { type HallDoorAnchor } from '../infinite-way/hallDecor';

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
