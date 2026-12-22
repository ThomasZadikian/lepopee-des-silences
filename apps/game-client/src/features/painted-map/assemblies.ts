import { piece } from './scenery';

export const pavilion = [
  piece('tent', 'big-body', 'canvas', 0, 0, 559, 314, {depth: -29, pivot: -36, shadow: 0.89, fabric: true, footprint: {ellipse: [-4, -115, 188, 75]}}),
  piece('trunk', 'trunk', 'interiors', 97, -46, 75, 60, {depth: -5, pivot: 0, shadow: 0.93}),
  piece('pendant', 'big-pendant', 'lamps', 0, 0, 559, 314, {depth: -26, pivot: -36, fabric: true, lamp: [0.694, 0.535]}),
  piece('ridge', 'big-ridge', 'posts', 0, 0, 559, 314, {depth: -28, pivot: -36, fabric: true}),
  piece('cross', 'big-cross', 'posts', 0, 0, 559, 314, {depth: -28, pivot: -36, fabric: true}),
  piece('far', 'big-far', 'ropes', 0, 0, 559, 314, {depth: -40, pivot: -36, fabric: true}),
  piece('left', 'big-left', 'ropes', 0, 0, 559, 314, {depth: -27, pivot: -36, fabric: true}),
  piece('near', 'big-near', 'ropes', 0, 0, 559, 314, {depth: -27, pivot: -36, fabric: true}),
  piece('right', 'big-right', 'ropes', 0, 0, 559, 314, {depth: -27, pivot: -36, fabric: true}),
  piece('inside', 'big-inside', 'interiors', 0, 0, 559, 314, {depth: -91, pivot: -36, fabric: true}),
  piece('flap', 'big-flap', 'canvas', 0, 0, 559, 314, {depth: -28.8, pivot: -36, fabric: true}),
  piece('side', 'big-side', 'canvas', 0, 0, 559, 314, {depth: -29.1, pivot: -36, fabric: true}),
] as const;

export const ridgeShelter = [
  piece('tent', 'middle-body', 'canvas', 0, 0, 362, 220, {depth: -40, pivot: -31, shadow: 0.93, fabric: true, footprint: {ellipse: [-3, -66, 117, 43]}}),
  piece('pendant', 'middle-pendant', 'lamps', 0, 0, 362, 220, {depth: -37, pivot: -31, fabric: true, lamp: [0.879, 0.38]}),
  piece('boom', 'middle-boom', 'posts', 0, 0, 362, 220, {depth: -39, pivot: -31, fabric: true}),
  piece('ridge', 'middle-ridge', 'posts', 0, 0, 362, 220, {depth: -39, pivot: -31, fabric: true}),
  piece('cross', 'middle-cross', 'posts', 0, 0, 362, 220, {depth: -39, pivot: -31, fabric: true}),
  piece('left', 'middle-left', 'ropes', 0, 0, 362, 220, {depth: -38, pivot: -31, fabric: true}),
  piece('near', 'middle-near', 'ropes', 0, 0, 362, 220, {depth: -38, pivot: -31, fabric: true}),
  piece('right', 'middle-right', 'ropes', 0, 0, 362, 220, {depth: -38, pivot: -31, fabric: true}),
  piece('inside', 'middle-inside', 'interiors', 0, 0, 362, 220, {depth: -90, pivot: -31, fabric: true}),
  piece('flap', 'middle-flap', 'canvas', 0, 0, 362, 220, {depth: -39.8, pivot: -31, fabric: true}),
  piece('side', 'middle-side', 'canvas', 0, 0, 362, 220, {depth: -40.1, pivot: -31, fabric: true}),
] as const;

export const scoutTent = [
  piece('tent', 'small-body', 'canvas', 0, 0, 231, 155, {depth: -17, pivot: -20, shadow: 0.93, fabric: true, footprint: {ellipse: [-4, -31, 73, 28]}}),
  piece('pendant', 'small-pendant', 'lamps', 0, 0, 231, 155, {depth: -14, pivot: -20, fabric: true, lamp: [0.628, 0.337]}),
  piece('ridge', 'small-ridge', 'posts', 0, 0, 231, 155, {depth: -16, pivot: -20, fabric: true}),
  piece('cross', 'small-cross', 'posts', 0, 0, 231, 155, {depth: -16, pivot: -20, fabric: true}),
  piece('left', 'small-left', 'ropes', 0, 0, 231, 155, {depth: -15, pivot: -20, fabric: true}),
  piece('right', 'small-right', 'ropes', 0, 0, 231, 155, {depth: -15, pivot: -20, fabric: true}),
  piece('near', 'small-near', 'ropes', 0, 0, 231, 155, {depth: -15, pivot: -20, fabric: true}),
  piece('inside', 'small-inside', 'interiors', 0, 0, 231, 155, {depth: -92, pivot: -20, fabric: true}),
  piece('flap', 'small-flap', 'canvas', 0, 0, 231, 155, {depth: -16.8, pivot: -20, fabric: true}),
  piece('side', 'small-side', 'canvas', 0, 0, 231, 155, {depth: -17.1, pivot: -20, fabric: true}),
] as const;

export const trailTent = [
  piece('tent', 'small-body', 'canvas', 0, 0, 399, 233, {depth: -60, pivot: -38, shadow: 0.93, fabric: true, footprint: {polygon: [-172, -72, -131, -112, -26, -130, 90, -144, 113, -128, 132, -93, 139, -60, 93, -43, -32, -16, -102, -27]}}),
  piece('box', 'box', 'interiors', 45, -29, 67, 61, {depth: -57, shadow: 0.93}),
  piece('pendant', 'small-pendant', 'lamps', 0, 0, 399, 233, {depth: -57, pivot: -38, fabric: true, lamp: [0.628, 0.337]}),
  piece('ridge', 'small-ridge', 'posts', 0, 0, 399, 233, {depth: -59, pivot: -38, fabric: true}),
  piece('cross', 'small-cross', 'posts', 0, 0, 399, 233, {depth: -59, pivot: -38, fabric: true}),
  piece('left', 'small-left', 'ropes', 0, 0, 399, 233, {depth: -58, pivot: -38, fabric: true}),
  piece('right', 'small-right', 'ropes', 0, 0, 399, 233, {depth: -58, pivot: -38, fabric: true}),
  piece('near', 'small-near', 'ropes', 0, 0, 399, 233, {depth: -58, pivot: -38, fabric: true}),
  piece('inside', 'small-inside', 'interiors', 0, 0, 399, 233, {depth: -135, pivot: -38, fabric: true}),
  piece('flap', 'small-flap', 'canvas', 0, 0, 399, 233, {depth: -59.8, pivot: -38, fabric: true}),
  piece('side', 'small-side', 'canvas', 0, 0, 399, 233, {depth: -60.1, pivot: -38, fabric: true}),
] as const;

export const canopy = [
  piece('awning', 'roof-body', 'canvas', 0, 0, 408, 330, {depth: -20, pivot: -58, shadow: 0.65, fabric: true}),
  piece('pendant', 'roof-pendant', 'lamps', 0, 0, 408, 330, {depth: -17, pivot: -58, fabric: true, lamp: [0.151, 0.344]}),
  piece('back-left', 'roof-backL', 'posts', 0, 0, 408, 330, {depth: -160, pivot: -58, fabric: true}),
  piece('back-right', 'roof-backR', 'posts', 0, 0, 408, 330, {depth: -160, pivot: -58, fabric: true}),
  piece('front-left', 'roof-frontL', 'posts', 0, 0, 408, 330, {depth: -19, pivot: -58, fabric: true}),
  piece('front-right', 'roof-frontR', 'posts', 0, 0, 408, 330, {depth: -18, pivot: -58, fabric: true}),
  piece('cap', 'roof-cap', 'posts', 0, 0, 408, 330, {depth: -19, pivot: -58, fabric: true}),
  piece('border', 'roof-border', 'canvas', 0, 0, 408, 330, {depth: -19.9, pivot: -58, fabric: true}),
] as const;

export const fieldDesk = [
  piece('desk', 'desk', 'excavation', 0, 0, 261, 152, {depth: -11, pivot: -16, shadow: 0.93, footprint: {ellipse: [0, -45, 127, 45]}}),
  piece('chart', 'chart', 'excavation', -37, -73, 113, 42, {depth: 63, pivot: 57}),
  piece('journal', 'journal', 'excavation', 55, -95, 77, 39, {depth: 86, pivot: 79}),
  piece('brush', 'brush', 'excavation', -12, -113, 35, 55, {depth: 105, pivot: 97}),
  piece('lamp', 'lamp', 'lamps', -84, -91, 26, 47, {depth: 84, pivot: 75, lamp: [0.5, 0.55]}),
] as const;

export const stack = [
  piece('box', 'box', 'luggage', 0, 0, 64, 59, {shadow: 0.93, footprint: {ellipse: [0,-15,29,17]}}),
  piece('box-19', 'box', 'luggage', 1, -39, 47, 45, {depth: 58, pivot: 39}),
  piece('rope', 'rope', 'luggage', -5, -53, 42, 21, {depth: 73, pivot: 53}),
] as const;

export const luggage = [
  piece('trunk', 'trunk', 'luggage', 0, 0, 153, 100, {shadow: 0.93, footprint: {polygon: [-74, -80, 78, -101, 112, -48, 73, -5, -49, -13, -76, -35]}}),
  piece('roll', 'roll', 'luggage', 3, -73, 114, 52, {depth: 75, pivot: 72}),
] as const;

export const digTools = [
  piece('shovel', 'shovel', 'excavation', 0, 0, 101, 110, {shadow: 0.93, footprint: {ellipse: [-24, -13, 21, 12]}}),
  piece('pick', 'pick', 'excavation', 46, 5, 92, 102, {shadow: 0.93, footprint: {ellipse: [-28, -16, 23, 13]}}),
] as const;

export const readingChest = [
  piece('trunk', 'trunk', 'luggage', 0, 0, 119, 72, {shadow: 0.93, footprint: {polygon: [-54, -62, 26, -72, 53, -51, 36, -5, -44, -1, -65, -29]}}),
  piece('lamp', 'lamp', 'lamps', -20, -54, 26, 43, {depth: 60, pivot: 46, lamp: [0.5, 0.55]}),
  piece('journal', 'journal', 'excavation', 17, -38, 53, 25, {depth: 45, pivot: 30}),
] as const;

export const campfire = [
  piece('ash', 'ash', 'hearth', 0, 0, 165, 83, {depth: -78, pivot: -32, shadow: 0.93, relief: 0, fire: true, footprint: {ellipse: [-8, -41, 98, 53]}}),
  piece('pebble', 'pebble', 'hearth', 62.6, -22.09, 37.41, 23.6, {shadow: 0.93, flip: true}),
  piece('pebble-133', 'pebble', 'hearth', 53.34, -11.17, 28.26, 22.99, {shadow: 0.93}),
  piece('pebble-134', 'pebble', 'hearth', 33.52, -2.99, 28.26, 19.17, {shadow: 0.93}),
  piece('granite', 'granite', 'hearth', 7.05, 0.84, 37.41, 24.54, {shadow: 0.93, flip: true}),
  piece('pebble-136', 'pebble', 'hearth', -20.81, -0.46, 33.34, 21.66, {shadow: 0.93}),
  piece('granite-137', 'granite', 'hearth', -44.55, -6.62, 26, 19.88, {shadow: 0.93}),
  piece('pebble-138', 'pebble', 'hearth', -59.46, -16.41, 33.34, 24.98, {shadow: 0.93, flip: true}),
  piece('pebble-139', 'pebble', 'hearth', -62.6, -27.91, 37.41, 20.4, {shadow: 0.93}),
  piece('granite-140', 'granite', 'hearth', -53.34, -38.83, 28.26, 21.01, {shadow: 0.93}),
  piece('pebble-141', 'pebble', 'hearth', -33.52, -47.01, 28.26, 24.83, {shadow: 0.93, flip: true}),
  piece('pebble-142', 'pebble', 'hearth', -7.05, -50.84, 37.41, 19.46, {shadow: 0.93}),
  piece('granite-143', 'granite', 'hearth', 20.81, -49.54, 33.34, 22.34, {shadow: 0.93}),
  piece('pebble-144', 'pebble', 'hearth', 44.55, -43.38, 26, 24.12, {shadow: 0.93, flip: true}),
  piece('granite-145', 'granite', 'hearth', 59.46, -33.59, 33.34, 19.02, {shadow: 0.93}),
  piece('log', 'log', 'hearth', -5, -33, 83, 28, {shadow: 0.93}),
  piece('log-147', 'log', 'hearth', 5, -27, 80, 33, {depth: -5, shadow: 0.93, flip: true}),
  piece('log-148', 'log', 'hearth', -11, -22, 69, 29, {depth: -9, shadow: 0.93}),
  piece('log-149', 'log', 'hearth', 12, -19, 62, 30, {depth: -11, shadow: 0.93, flip: true}),
] as const;
