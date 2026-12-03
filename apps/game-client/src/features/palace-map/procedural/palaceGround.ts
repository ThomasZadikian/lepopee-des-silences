import {
  BoxGeometry, Color, DataTexture, Group, LinearFilter, Mesh, MeshStandardMaterial, RepeatWrapping, SRGBColorSpace,
} from 'three';
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js';
import { SPRITE_W, TILE } from '../composables/tilecraft';
import { generatedSurface, MATERIAL_SIZE, paletteFor, type GroundRecipe, type ObstacleRecipe, type SurfaceMaterial } from './palaceMaterials';

import { makePalaceObstacle } from './palaceObstacle';
import { makePalaceProps, type PropRecipe } from './palaceProps';

const heightPerStep = TILE.STEP / ((SPRITE_W / Math.SQRT2) * Math.cos(Math.PI / 6));

type Vec3 = readonly [number, number, number];
type Slab = (material: MeshStandardMaterial, at: Vec3, size: Vec3, bevel?: boolean) => void;

function paintSurface(slab: Slab, surface: MeshStandardMaterial, rim: MeshStandardMaterial,
  elevation: number, material: SurfaceMaterial, carpet: boolean) {
  if (material === 'plank') {
    for (const x of [-.326, 0, .326]) slab(surface, [x, elevation -.011, 0], [.312, .034, .98], true);
  } else {
    slab(surface, [0, elevation -.011, 0], [.982, .034, .982], true);
  }
  if (carpet) {
    // The extra material belongs only to authored carpet cells, not every tile in the Hall.
    for (const edge of [-.453, .453]) {
      slab(rim, [edge, elevation + .008, 0], [.011, .009, .92]);
      slab(rim, [0, elevation + .008, edge], [.92, .009, .011]);
    }
  }
}

function obstacleSurface(obstacle: ObstacleRecipe['obstacle']): SurfaceMaterial {
  if (['trunk', 'deadfall', 'shelf', 'crates'].includes(obstacle)) return 'plank';
  return ['shard', 'spire', 'obelisk'].includes(obstacle) ? 'crystal' : 'flagstone';
}

export function makePalaceGround() {
  const edgeGeometry = new BoxGeometry();
  const surfaceGeometry = new RoundedBoxGeometry(1, 1, 1, 1, .045);
  const obstacles = makePalaceObstacle(surfaceGeometry);
  const props = makePalaceProps(surfaceGeometry);
  const materials = new Map<string, { surface: MeshStandardMaterial; grout: MeshStandardMaterial; rim: MeshStandardMaterial }>();
  const textures = new Map<string, DataTexture>();
  function makeMaterials(theme: string, variant: number, override?: SurfaceMaterial) {
    const id = `${theme}:${variant}:${override ?? ''}`;
    const found = materials.get(id);
    if (found) return found;
    const palette = paletteFor(theme, override);
    const textureKey = `${palette.material}:${variant}`;
    let map = textures.get(textureKey);
    if (!map) {
      map = new DataTexture(generatedSurface(palette.material, variant), MATERIAL_SIZE, MATERIAL_SIZE);
      // Using a single generated texture for colour and low-amplitude bump keeps the two aligned.
      map.colorSpace = SRGBColorSpace;
      map.magFilter = map.minFilter = LinearFilter;
      map.wrapS = map.wrapT = RepeatWrapping;
      map.needsUpdate = true;
      textures.set(textureKey, map);
    }
    const surface = new MeshStandardMaterial({
      color: new Color(palette.top).multiplyScalar(.69 + variant * .025), map, bumpMap: map, bumpScale: .018,
      roughness: palette.material === 'marble' || palette.material === 'crystal' ? .55 : .86,
    });
    const result = {
      surface,
      grout: new MeshStandardMaterial({ color: new Color(palette.shadow).multiplyScalar(.6), roughness: .97 }),
      rim: new MeshStandardMaterial({ color: palette.trim, roughness: .87 }),
    };
    materials.set(id, result);
    return result;
  }

  return {
    build(recipe: GroundRecipe | ObstacleRecipe | PropRecipe) {
      const { theme, variant } = recipe;
      const override = 'surface' in recipe ? recipe.surface : undefined;
      const { surface, grout, rim } = makeMaterials(theme, variant, override);
      const group = new Group();
      if ('prop' in recipe) {
        props.add(group, recipe.prop, surface, rim, grout);
        return group;
      }
      const elevation = recipe.lift * heightPerStep;
      const blocked = 'obstacle' in recipe;
      function slab(material: MeshStandardMaterial, at: Vec3, size: Vec3, bevel = false) {
        const part = new Mesh(bevel ? surfaceGeometry : edgeGeometry, material);
        part.scale.set(...size);
        part.position.set(...at);
        part.receiveShadow = blocked;
        group.add(part);
      }
      slab(grout, [0, (elevation - .06) / 2, 0], [1, elevation + .06, 1]);
      paintSurface(slab, surface, rim, elevation, paletteFor(theme, override).material, override === 'carpet');
      if (blocked) {
        const structure = makeMaterials(theme, variant, obstacleSurface(recipe.obstacle));
        obstacles.add(group, recipe, elevation, structure.surface, structure.rim, structure.grout);
        return group;
      }
      if (elevation > 0 || recipe.cliffLeft) slab(rim, [.48, elevation - .061, 0], [.037, .087, .973], true);
      if (elevation > 0 || recipe.cliffRight) slab(rim, [0, elevation - .061, .48], [.973, .087, .037], true);
      if (recipe.farLeft) slab(rim, [-.48, elevation - .019, 0], [.032, .044, .973], true);
      if (recipe.farRight) slab(rim, [0, elevation - .019, -.48], [.973, .044, .032], true);
      return group;
    },
    dispose() {
      for (const map of textures.values()) map.dispose();
      for (const mats of materials.values()) for (const mat of Object.values(mats)) mat.dispose();
      obstacles.dispose();
      props.dispose();
      edgeGeometry.dispose();
      surfaceGeometry.dispose();
    },
  };
}
