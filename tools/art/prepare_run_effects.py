"""Takes the color out of the painted seed impact, so every dish can burst in its own color (BoonEffects.Burst).

Run from the project root: python tools/art/prepare_run_effects.py
"""
from pathlib import Path

from PIL import Image

SOURCE = Path("art_source/first_run/effects")
TARGET = Path("assets/vfx/common/dish_burst")
DARKEST = 120  # the clouds stay clouds of light, nothing turns black

if __name__ == "__main__":
    TARGET.mkdir(parents=True, exist_ok=True)
    for frame in range(4):
        picture = Image.open(SOURCE / f"seed_impact_{frame}.png").convert("RGBA")
        light = picture.convert("RGB").convert("L")
        low, high = light.getextrema()
        light = light.point(lambda value: DARKEST + (255 - DARKEST) * (value - low) // max(1, high - low))
        Image.merge("RGBA", (light, light, light, picture.getchannel("A"))).save(TARGET / f"frame_{frame}.png")
