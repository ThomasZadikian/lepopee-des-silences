import {
  CylinderGeometry, DodecahedronGeometry, Group, Mesh, TorusGeometry, type Material, type BufferGeometry,
} from 'three';
import type { SpriteKey } from '../composables/useTerrainSprites';
import { HOSPITAL_ROOM } from './hospitalTheme';

export const SCULPTED_PROPS = ['bench', 'chest', 'urn', 'basin', 'column', 'cairn', 'rack', 'arch',
  'salonTable', 'hallMalles', 'wellhead', 'birdbath', 'sundial', 'iceShard'] as const;
type SculptedProp = typeof SCULPTED_PROPS[number];
type Vec3 = readonly [number, number, number];
type PlacePiece = (geometry: BufferGeometry, material: Material, at: Vec3, size: Vec3) => Mesh;

export function propRecipe(key: SpriteKey) {
  if (key.kind !== 'prop' || key.theme === HOSPITAL_ROOM) return null;
  const sculpted = SCULPTED_PROPS.find(candidate => key.prop === candidate);
  return sculpted ? { theme: key.theme ?? 'Threshold', variant: 0, prop: sculpted } : null;
}
export type PropRecipe = NonNullable<ReturnType<typeof propRecipe>>;

export function makePalaceProps(box: BufferGeometry) {
  const vessel = new CylinderGeometry(.41, .47, 1, 16);
  const lip = new TorusGeometry(.47, .061, 7, 24);
  lip.rotateX(-Math.PI / 2);
  const chunk = new DodecahedronGeometry(.5);
  const crystal = new CylinderGeometry(.024, .5, 1, 5);

  function seating(piece: PlacePiece, prop: SculptedProp, stone: Material, trim: Material, dark: Material) {
    const table = prop === 'salonTable';
    const height = table ? .42 : .22;
    const depth = table ? .55 : .32;
    piece(box, stone, [0, height, 0], [.74, .053, depth]);
    for (const x of [-.27, .27]) for (const z of [-depth * .32, depth * .32]) {
      piece(box, dark, [x, height * .48, z], [.077, height * .98, .075]);
    }
    if (!table) {
      for (const x of [-.27, .27]) piece(box, trim, [x, .36, -.12], [.049, .32, .049]);
      for (const y of [.36, .44]) piece(box, stone, [0, y, -.12], [.70, .056, .054]);
    } else {
      piece(vessel, trim, [.08, .50, -.048], [.11, .13, .11]);
      piece(vessel, dark, [-.14, .469, .01], [.19, .053, .16]);
    }
  }

  function storage(piece: PlacePiece, prop: SculptedProp, stone: Material, trim: Material, dark: Material) {
    piece(box, stone, [0, .164, 0], [.63, .30, .47]);
    piece(box, dark, [0, .324, -.004], [.65, .075, .49]);
    for (const x of [-.215, .215]) {
      piece(box, trim, [x, .367, -.003], [.043, .020, .489]);
      piece(box, trim, [x, .182, .237], [.043, .31, .021]);
    }
    piece(box, trim, [0, .268, .249], [.082, .108, .025]);
    if (prop === 'hallMalles') piece(box, trim, [.17, .448, -.02], [.30, .147, .27]);
  }

  function vesselProp(piece: PlacePiece, prop: SculptedProp, stone: Material, trim: Material, dark: Material) {
    const urn = prop === 'urn', well = prop === 'wellhead', bath = prop === 'birdbath';
    const baseWidth = well ? .72 : .63;
    const baseHeight = bath ? .40 : .25;
    const width = urn ? .39 : baseWidth;
    const y = urn ? .29 : baseHeight;
    piece(vessel, dark, [0, y * .50, 0], [width * .59, y, width * .59]);
    piece(vessel, stone, [0, y, 0], [width, urn ? .29 : .17, width]);
    piece(lip, trim, [0, y + (urn ? .145 : .082), 0], [width, width, width]);
    piece(vessel, dark, [0, y + (urn ? .142 : .073), 0], [width * .83, .019, width * .83]);
  }

  function shelf(piece: PlacePiece, stone: Material, trim: Material, dark: Material) {
    for (const x of [-.29, .29]) piece(box, trim, [x, .39, 0], [.072, .76, .35]);
    for (const y of [.125, .34, .57, .75]) piece(box, stone, [0, y, 0], [.62, .041, .313]);
    for (const x of [-.19, 0, .18]) piece(vessel, dark, [x, .427, .04], [.11, .145, .10]);
  }

  function stonework(piece: PlacePiece, prop: SculptedProp, stone: Material, trim: Material) {
    for (const x of prop === 'column' ? [0] : [-.28, .28]) {
      for (const y of [.052, .74]) piece(box, trim, [x, y, 0], [.24, .10, .26]);
      piece(vessel, stone, [x, .397, 0], [.17, .63, .18]);
    }
    if (prop === 'arch') {
      for (const angle of [-1, -.65, -.33, 0, .33, .65, 1]) {
        const x = Math.sin(angle) * .32, y = .69 + Math.cos(angle) * .26;
        piece(box, stone, [x, y, 0], [.132, .18, .19]).rotation.z = -angle;
      }
    }
  }

  function sundial(piece: PlacePiece, stone: Material, trim: Material, dark: Material) {
    piece(vessel, dark, [0, .174, 0], [.29, .34, .28]);
    piece(vessel, stone, [0, .382, 0], [.59, .08, .59]).rotation.x = -.14;
    piece(box, trim, [0, .458, -.025], [.04, .183, .20]).rotation.x = .55;
  }

  function ice(piece: PlacePiece, stone: Material, trim: Material) {
    for (const [x, y, z, width, height, angle] of [[-.12, .31, -.05, .34, .62, .20], [.17, .21, .08, .23, .42, -.34]]) {
      piece(crystal, x < 0 ? stone : trim, [x, y, z], [width, height, width]).rotation.z = angle;
    }
  }

  function cairn(piece: PlacePiece, stone: Material, trim: Material) {
    for (const [y, w, h] of [[.155, .57, .29], [.345, .36, .22], [.485, .235, .153]]) {
      piece(chunk, y > .48 ? trim : stone, [0, y, 0], [w, h, w]).rotation.y = y * 4;
    }
  }

  return {
    add(group: Group, prop: SculptedProp, stone: Material, trim: Material, dark: Material) {
      function piece(geometry: BufferGeometry, material: Material, at: Vec3, size: Vec3) {
        const part = new Mesh(geometry, material);
        part.scale.set(...size);
        part.position.set(...at);
        part.castShadow = true;
        part.receiveShadow = true;
        group.add(part);
        return part;
      }
      switch (prop) {
        case 'bench': case 'salonTable': seating(piece, prop, stone, trim, dark); break;
        case 'chest': case 'hallMalles': storage(piece, prop, stone, trim, dark); break;
        case 'urn': case 'basin': case 'wellhead': case 'birdbath': vesselProp(piece, prop, stone, trim, dark); break;
        case 'rack': shelf(piece, stone, trim, dark); break;
        case 'column': case 'arch': stonework(piece, prop, stone, trim); break;
        case 'sundial': sundial(piece, stone, trim, dark); break;
        case 'iceShard': ice(piece, stone, trim); break;
        case 'cairn': cairn(piece, stone, trim); break;
      }
    },
    dispose() { vessel.dispose(); lip.dispose(); chunk.dispose(); crystal.dispose(); },
  };
}
