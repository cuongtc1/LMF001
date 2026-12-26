"""Pictures of the first run that are made from other pictures: a burst without color, so every dish can burst in its own
(BoonEffects.Burst), and the map badge of the elite room with the big beetle that waits there.

Run from the project root: python tools/art/prepare_run_pictures.py
"""
from pathlib import Path

from PIL import Image, ImageDraw

EFFECTS = Path("art_source/first_run/effects")
BURST = Path("assets/vfx/common/dish_burst")
DARKEST = 120  # the clouds stay clouds of light, nothing turns black

BADGE = Path("assets/ui/icons/map/elite.png")
BEETLE = Path("assets/monsters/combat_test/beetle/idle.png")
SIZE = 256
SHARP = 4  # drawn this much larger, then scaled down
INK, PAPER, LILAC, LIGHT = (52, 28, 36), (255, 248, 236), (176, 148, 208), (204, 184, 226)
RINGS = [(0, INK), (8, PAPER), (24, INK), (28, LILAC)]
FACE = (34, 2, 0.72)  # x, y and scale of the beetle in the badge: the face fills it


def burst():
    BURST.mkdir(parents=True, exist_ok=True)
    for frame in range(4):
        picture = Image.open(EFFECTS / f"seed_impact_{frame}.png").convert("RGBA")
        light = picture.convert("RGB").convert("L")
        low, high = light.getextrema()
        light = light.point(lambda value: DARKEST + (255 - DARKEST) * (value - low) // max(1, high - low))
        Image.merge("RGBA", (light, light, light, picture.getchannel("A"))).save(BURST / f"frame_{frame}.png")


def badge():
    side = SIZE * SHARP
    big = Image.new("RGBA", (side, side))
    draw = ImageDraw.Draw(big)
    circle = lambda inset: (inset * SHARP, inset * SHARP, side - inset * SHARP - 1, side - inset * SHARP - 1)
    for inset, color in RINGS:
        draw.ellipse(circle(inset), fill=color + (255,))
    draw.ellipse(tuple(value + shift * SHARP for value, shift in zip(circle(44), (10, 14, 10, 14))), fill=LIGHT + (255,))
    beetle = Image.open(BEETLE).convert("RGBA")
    x, y, scale = FACE
    beetle = beetle.resize((int(beetle.width * scale * SHARP), int(beetle.height * scale * SHARP)), Image.LANCZOS)
    layer = Image.new("RGBA", big.size)
    layer.alpha_composite(beetle.crop((max(0, -x * SHARP), 0, beetle.width, beetle.height)), (max(0, x * SHARP), y * SHARP))
    inside = Image.new("L", big.size, 0)
    ImageDraw.Draw(inside).ellipse(circle(RINGS[-1][0]), fill=255)
    big.paste(Image.alpha_composite(big, layer), mask=inside)
    big.resize((SIZE, SIZE), Image.LANCZOS).save(BADGE)


if __name__ == "__main__":
    burst()
    badge()
