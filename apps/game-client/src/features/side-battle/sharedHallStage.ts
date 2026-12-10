import { createHallInterior } from '../infinite-way/hallInterior';
import { HALL_COMBAT_CENTER, HALL_COMBAT_SCALE, type HallDoorAnchor } from '../infinite-way/hallDecor';

/** Face across the aisle, not down the path. World formation coordinates stay
 * unchanged; the room's authored props move together as one rigid layout. */
export function createSharedHallStage(doors: readonly HallDoorAnchor[]) {
  const hall = createHallInterior(doors);
  hall.group.rotation.y = -Math.PI / 2;
  hall.group.scale.setScalar(HALL_COMBAT_SCALE);
  hall.group.position.set(HALL_COMBAT_CENTER * HALL_COMBAT_SCALE, -.066, 0);
  hall.cutAwayNearSide();
  hall.group.updateMatrixWorld(true);
  return hall;
}
