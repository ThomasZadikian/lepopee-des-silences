#!/usr/bin/env python3
"""Regenerate the Camp's static CSS colour treatments (requires Pillow)."""

import json
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2] / "apps/game-client/src/features"
MAP = ROOT / "painted-map"
SRGB_WEIGHTS = (0.213, 0.715, 0.072)  # CSS saturate() matrix weights.


def bake(source: Path, target: Path, brightness: float, saturation: float) -> None:
    with Image.open(source) as source_image:
        image = source_image.convert("RGBA")
    if saturation == 1:
        table = [round(channel * brightness) for channel in range(256)]
        channels = image.split()
        result = Image.merge("RGBA", tuple(c.point(table) for c in channels[:3]) + (channels[3],))
    else:
        def tone(pixel):
            r, g, b, alpha = pixel
            rgb = (r, g, b)
            gray = sum(channel * weight for channel, weight in zip(rgb, SRGB_WEIGHTS))
            return tuple(round(brightness * (channel * saturation + gray * (1 - saturation)))
                         for channel in rgb) + (alpha,)

        result = Image.new("RGBA", image.size)
        result.putdata([tone(pixel) for pixel in image.getdata()])
    target.parent.mkdir(parents=True, exist_ok=True)
    result.save(target, "WEBP", quality=94, alpha_quality=100, method=6, exact=True)


def main() -> None:
    profiles = json.loads((MAP / "painted-tones.json").read_text(encoding="utf-8"))
    for name, profile in profiles.items():
        for art in profile["textures"]:
            bake(MAP / f"art/{art}.webp", MAP / f"tones/{name}/{art}.webp",
                 profile["brightness"], profile["saturation"])
    bake(ROOT / "camp/art/foret.webp", ROOT / "camp/art/tones/foret.webp", 0.83, 1)


if __name__ == "__main__":
    main()
