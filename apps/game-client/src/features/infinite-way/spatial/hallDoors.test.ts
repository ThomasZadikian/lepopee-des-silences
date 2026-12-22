// @vitest-environment jsdom
import {afterEach, expect, it, vi} from 'vitest';
import {createHallDoors, galleryAt} from './hallDoors';
import {HALL_SPATIAL_DESTINATIONS} from './hallSpatialNavigation';

afterEach(() => vi.restoreAllMocks());

it('projects both flights of steps without capturing the aisle', () => {
  for (const [x, id] of [[85, 'west-gallery'], [1672-85, 'east-gallery']] as const) {
    expect(galleryAt(x/1672,630/941)).toBe(id);
  }
  expect(galleryAt(130/1672,660/941)).toBeUndefined();
});

it('only animates the nearby gallery, closes it on departure and gates the central door explicitly', () => {
  const brush = new Proxy({}, {get: () => () => undefined});
  vi.spyOn(HTMLCanvasElement.prototype,'getContext').mockReturnValue(brush as CanvasRenderingContext2D);
  const doors = createHallDoors(52,62,0);
  doors.load(new Image());
  const versions = () => doors.meshes.map(mesh=>mesh.material.map!.version);
  const at = (id:string) => HALL_SPATIAL_DESTINATIONS.find(d=>d.id===id)!.point;
  const initial = versions();
  doors.update(at('threshold'),1,true);
  expect(versions()).toEqual(initial);
  doors.update(at('west-gallery'),.4,true);
  doors.update(at('west-gallery'),.4,true);
  expect(versions()).toEqual([initial[0]!+2,initial[1],initial[2]]);
  doors.update(at('east-gallery'),0,false);
  expect(versions()).toEqual([initial[0]!+3,initial[1]!+1,initial[2]]);
  doors.setThreshold(true);
  doors.update(at('threshold'),1,true);
  expect(versions()).toEqual([initial[0]!+3,initial[1]!+2,initial[2]!+1]);
  const settled=versions();
  doors.update(at('threshold'),1,true);
  expect(versions()).toEqual(settled);
});
