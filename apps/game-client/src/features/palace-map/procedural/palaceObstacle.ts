import { CylinderGeometry, DodecahedronGeometry, Group, Mesh, type BufferGeometry, type Material } from 'three';
import type { ObstacleRecipe } from './palaceMaterials';

type Vec3 = readonly [number, number, number];
type PlacePiece = (geometry: BufferGeometry, material: Material, at: Vec3, size: Vec3, lean?: number) => void;

export function makePalaceObstacle(box: BufferGeometry) {
  const shaft = new CylinderGeometry(.42, .5, 1, 10);
  const shard = new CylinderGeometry(.015, .52, 1, 5);
  const rock = new DodecahedronGeometry(.54, 0);

  function gate(piece: PlacePiece, body: Material, trim: Material, dark: Material) {
    for (const x of [-.31, .31]) piece(box, body, [x, .39, 0], [.13, .78, .16]);
    for (const x of [-.19, -.064, .064, .19]) piece(shaft, dark, [x, .38, 0], [.048, .71, .05]);
    for (const lift of [.18, .66]) piece(box, trim, [0, lift, .015], [.67, .062, .105]);
  }

  function shelf(piece: PlacePiece, body: Material, trim: Material, dark: Material) {
    piece(box, dark, [0, .36, -.11], [.65, .71, .23]);
    for (const x of [-.32, .32]) piece(box, trim, [x, .37, .015], [.08, .74, .36]);
    for (const lift of [.1, .34, .58, .737]) piece(box, body, [0, lift, .025], [.67, .048, .37]);
    for (const [x, lift, h] of [[-.19, .23, .17], [.11, .21, .14], [.2, .45, .16]] as const) {
      piece(box, trim, [x, lift, .145], [.068, h, .13]);
    }
  }

  function crates(piece: PlacePiece, body: Material, trim: Material, dark: Material) {
    piece(box, dark, [-.18, .206, -.06], [.38, .40, .43]);
    piece(box, body, [.17, .15, .076], [.36, .29, .41]);
    piece(box, trim, [-.17, .333, .16], [.29, .026, .035]);
    piece(box, trim, [.17, .215, .28], [.28, .024, .022]);
  }

  return {
    add(group: Group, recipe: ObstacleRecipe, y: number, body: Material, trim: Material, dark: Material) {
      function piece(geometry: BufferGeometry, material: Material, at: Vec3, size: Vec3, lean = 0) {
        const mesh = new Mesh(geometry, material);
        mesh.scale.set(...size);
        mesh.position.set(at[0], y + at[1], at[2]);
        mesh.rotation.z = lean;
        mesh.castShadow = true;
        mesh.receiveShadow = true;
        group.add(mesh);
      }
      switch (recipe.obstacle) {
        case 'gate': gate(piece, body, trim, dark); break;
        case 'shelf': shelf(piece, body, trim, dark); break;
        case 'crates': crates(piece, body, trim, dark); break;
        case 'trunk': case 'deadfall':
          piece(shaft, body, [0, .33, 0], [.38, .66, .39], recipe.obstacle === 'trunk' ? -.11 : Math.PI / 3.1);
          piece(shaft, trim, [-.22, .26, -.12], [.14, .43, .14], .78);
          piece(rock, dark, [.23, .074, .1], [.33, .14, .23]);
          break;
        case 'spire': case 'shard': case 'obelisk':
          piece(shard, body, [0, .42, -.055], [.39, .84, .40], -.13);
          piece(shard, trim, [.19, .26, .08], [.27, .49, .24], -.35);
          piece(rock, dark, [-.21, .10, .12], [.27, .18, .28]);
          break;
        case 'column': case 'brokenColumn': case 'monolith': {
          const height = recipe.obstacle === 'brokenColumn' ? .45 : .89;
          piece(box, trim, [0, .043, 0], [.55, .082, .55]);
          piece(recipe.obstacle === 'monolith' ? box : shaft, body, [0, height / 2 + .08, 0], [.41, height, .41]);
          piece(box, trim, [0, height + .075, 0], [.47, .064, .46]);
          break;
        }
        default: {
          const large = recipe.obstacle === 'boulder' ? .62 : .40;
          piece(rock, body, [-.11, large * .4, -.07], [large, large, .56], .28);
          piece(rock, trim, [.21, .12, .15], [.34, .29, .39], -.22);
          piece(rock, dark, [-.25, .085, .17], [.27, .22, .26], .33);
        }
      }
    },
    dispose() { shaft.dispose(); shard.dispose(); rock.dispose(); },
  };
}
