#!/usr/bin/env python3
"""Bake static watercolor minimap sheets from the game's published scene art.

Run from any directory with Pillow installed. Source terrain/props remain the
single art source; the runtime grid owns all traversal and route rules.
"""
from pathlib import Path
import json
from PIL import Image, ImageEnhance, ImageOps

BASE = Path(__file__).resolve().parents[2] / 'apps/game-desktop/assets'
OUT = BASE / 'prologue-minimaps'
ROOMS = {
    'camp': 'camp.json',
    'clearing': 'clairiere/map.json',
    'temple': 'temple/atrium.json',
    **{r: f'temple/{r}.json' for r in ('gallery', 'lentilles', 'folie', 'grotte', 'faille', 'corridor')},
    **{'annexe-' + p.stem: str(p.relative_to(BASE)) for p in (BASE / 'temple/annexes').glob('*.json')},
}


def load(texture):
    with Image.open(BASE.parent / texture.removeprefix('res://')) as source:
        return source.convert('RGBA')


def paste(canvas, prop, x, y, width, height, ratio, mirror=False):
    size = (max(1, round(width * ratio)), max(1, round(height * ratio)))
    art = prop.resize(size, Image.Resampling.LANCZOS)
    if mirror:
        art = ImageOps.mirror(art)
    canvas.alpha_composite(art, (round(x * ratio), round(y * ratio)))


def paint(room, data):
    width, height = data['width'], data['height']
    ratio = min(1., 960 / width)
    dim = (round(width * ratio), round(height * ratio))
    if room == 'camp':
        canvas = load(data['forest']).resize(dim, Image.Resampling.LANCZOS)
        canvas.alpha_composite(load(data['floor']).resize(dim, Image.Resampling.LANCZOS))
    elif room == 'clearing':
        canvas = load(data['plates'][0]['texture']).resize(dim, Image.Resampling.LANCZOS)
    else:
        source = data.get('texture', f'res://assets/temple/{room}/architecture.webp')
        canvas = load(source).resize(dim, Image.Resampling.LANCZOS)

    # No characters, collectibles, temporary overlays, quest markers or combat.
    # The cave plates already contain the painted architecture, water and flora.
    props = data.get('pieces', []) if room not in ('corridor', 'grotte', 'faille') else []
    if room in ('camp', 'clearing'):
        for p in sorted(props, key=lambda prop: prop.get('key', 0)):
            if p.get('layer') in ('medicinales', 'ombre-avant', 'foreground', 'premier-plan', 'voute', 'lamps') or p.get('fire'):
                continue
            pw, ph = p['w'], p['h']
            x, y = p['x'], p['y']
            # Camp coordinates are top-left; clearing ones are bottom-centre.
            if room == 'clearing':
                x -= pw / 2
                y -= ph
            paste(canvas, load(p['texture']), x, y, pw, ph, ratio, p.get('flip', False))
    else:
        for p in sorted(props, key=lambda prop: (not prop.get('ground', False), prop['at'][1])):
            if p.get('group') in ('premier-plan', 'luminaires') or p.get('id', '').startswith('lierre'):
                continue
            art = load(p['texture'])
            pw = p['width'] * width
            ph = pw * art.height / art.width
            x, y = p['at'][0] * width - pw / 2, p['at'][1] * height - ph
            paste(canvas, art, x, y, pw, ph, ratio, p.get('flip', False))

    # Retain brushwork and lift shadow details for the compact circular card.
    canvas = ImageEnhance.Color(canvas.convert('RGB')).enhance(.84)
    canvas = ImageEnhance.Contrast(canvas).enhance(.91)
    return ImageEnhance.Brightness(canvas).enhance(1.13)


def main():
    OUT.mkdir(exist_ok=True)
    for room, path in sorted(ROOMS.items()):
        data = json.loads((BASE / path).read_text(encoding='utf-8'))
        image = paint(room, data)
        image.save(OUT / (room + '.webp'), quality=83, method=4)
        print(room, image.size)


if __name__ == '__main__':
    main()
