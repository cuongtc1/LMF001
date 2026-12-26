"""Draws the small food pictures of the food run: the bowl is cut from an amulet icon, the ingredients are simple shapes.

Run from the project root: python tools/art/prepare_food_icons.py
"""
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw

SOURCE = Path("assets/ui/icons/amulets/second_helping.png")
TARGET = Path("assets/ui/icons/food")
SIZE = 160
SCALE = 8  # everything is drawn this much larger and then scaled down, for soft edges
CROP = (30, 40, 162, 175)
LINE = (92, 44, 30, 255)

BOWL = [(112, 600), (125, 560), (170, 520), (242, 478), (240, 440), (290, 355), (380, 308), (436, 296), (436, 250), (480, 240),
        (535, 285), (622, 298), (622, 345), (695, 378), (752, 435), (770, 470), (850, 498), (920, 550), (942, 610), (922, 720),
        (868, 835), (800, 912), (704, 958), (694, 985), (640, 1026), (415, 1040), (340, 990), (336, 960), (245, 905), (160, 810), (118, 690)]


def bowl():
    big = Image.open(SOURCE).convert("RGBA").crop(CROP).resize(((CROP[2] - CROP[0]) * SCALE, (CROP[3] - CROP[1]) * SCALE), Image.LANCZOS)
    mask = Image.new("L", big.size, 0)
    ImageDraw.Draw(mask).polygon(BOWL, fill=255)
    # the light paper of the amulet that is still inside the polygon goes too
    paper = Image.new("RGB", big.size, (255, 0, 255))
    paper.paste(big.convert("RGB"), mask=mask)
    for x in range(0, big.width, 6):
        column = [y for y in range(big.height) if mask.getpixel((x, y))]
        for y in ((column[0], column[-1]) if column else ()):
            red, green, blue = paper.getpixel((x, y))
            if red > 225 and green > 205 and blue > 170:
                ImageDraw.floodfill(paper, (x, y), (255, 0, 255), thresh=60)
    gone = Image.new("RGB", big.size, (255, 0, 255))
    keep = ImageChops.difference(paper, gone).convert("L").point(lambda value: 255 if value > 4 else 0)
    big.putalpha(ImageChops.multiply(keep, mask))
    return big


def plain_bowl(soup, edge):
    """The same bowl without the rice: the soup covers it, the back rim is drawn again."""
    big = bowl()
    clear = Image.new("L", big.size, 255)
    draw = ImageDraw.Draw(clear)
    draw.rectangle((0, 0, big.width, 600), fill=0)
    big.putalpha(ImageChops.multiply(big.getchannel("A"), clear))
    draw = ImageDraw.Draw(big)
    draw.ellipse((112, 455, 940, 775), fill=(52, 24, 38, 255))
    draw.ellipse((130, 473, 922, 762), fill=(112, 200, 250, 255))
    draw.ellipse((165, 498, 887, 742), fill=(36, 84, 160, 255))
    draw.ellipse((180, 530, 872, 740), fill=edge)
    draw.ellipse((196, 540, 856, 726), fill=soup)
    front = bowl()
    lower = Image.new("L", big.size, 0)
    ImageDraw.Draw(lower).polygon([(100, 640), (200, 700), (330, 745), (525, 765), (720, 745), (860, 700), (950, 640), (950, 1060), (100, 1060)], fill=255)
    big.paste(front, mask=ImageChops.multiply(lower, front.getchannel("A")))
    return big


def mushroom(draw, x, y, size, line=14):
    """Brown cap, so nobody takes it for the creature."""
    half = size / 2
    draw.rounded_rectangle((x - half * 0.38, y - size * 0.1, x + half * 0.38, y + size * 0.52), radius=size * 0.14, fill=(255, 240, 214, 255), outline=LINE, width=line)
    draw.pieslice((x - half, y - size * 0.55, x + half, y + size * 0.55), 180, 360, fill=(200, 122, 66, 255), outline=LINE, width=line)
    draw.rounded_rectangle((x - half, y - size * 0.07, x + half, y + size * 0.08), radius=size * 0.07, fill=(232, 170, 110, 255), outline=LINE, width=line)
    draw.ellipse((x - half * 0.62, y - size * 0.4, x - half * 0.1, y - size * 0.2), fill=(240, 184, 130, 255))


def pepper(big, x, y, size, angle=0, line=14):
    """A red chili, the ember of the fire beetle: circles along a bent line, thinner toward the tip."""
    part = Image.new("RGBA", (int(size * 2), int(size * 2)), (0, 0, 0, 0))
    draw = ImageDraw.Draw(part)
    c = size
    spots = []
    for step in range(61):
        share = step / 60
        spots.append((c + size * (0.16 * share - 0.42 * share * share), c + size * (share * 0.95 - 0.35), size * (0.25 * (1 - share) ** 0.7 + 0.03)))
    stem = [(c, c - size * 0.5), (c + size * 0.12, c - size * 0.8)]
    draw.line(stem, fill=LINE, width=int(size * 0.1 + line * 2))
    for grow, color in ((line, LINE), (0, (236, 66, 44, 255))):
        for px, py, radius in spots:
            draw.ellipse((px - radius - grow, py - radius - grow, px + radius + grow, py + radius + grow), fill=color)
    draw.line([(px + radius * 0.4, py) for px, py, radius in spots[6:34]], fill=(255, 170, 120, 255), width=int(size * 0.07))
    draw.line(stem, fill=(96, 170, 60, 255), width=int(size * 0.1))
    draw.rounded_rectangle((c - size * 0.24, c - size * 0.62, c + size * 0.24, c - size * 0.42), radius=size * 0.1, fill=(96, 170, 60, 255), outline=LINE, width=line)
    part = part.rotate(angle, Image.BICUBIC)
    big.alpha_composite(part, (int(x - size), int(y - size)))


def save(big, name, box=None):
    big = big.crop(box or big.getbbox())
    side = max(big.size)
    square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    square.alpha_composite(big, ((side - big.width) // 2, side - big.height))
    square.resize((SIZE, SIZE), Image.LANCZOS).save(TARGET / f"{name}.png")


def main():
    TARGET.mkdir(parents=True, exist_ok=True)
    one = Image.new("RGBA", (1000, 1000), (0, 0, 0, 0))
    mushroom(ImageDraw.Draw(one), 500, 500, 760, 30)
    save(one, "mushroom")
    one = Image.new("RGBA", (1000, 1000), (0, 0, 0, 0))
    pepper(one, 500, 500, 500, 15, 24)
    save(one, "pepper")

    save(plain_bowl((255, 232, 170, 255), (226, 160, 74, 255)), "bowl")

    dish = plain_bowl((255, 232, 170, 255), (226, 160, 74, 255))
    draw = ImageDraw.Draw(dish)
    for x, y, size in ((345, 500, 270), (700, 505, 260), (525, 470, 350)):
        mushroom(draw, x, y, size, 16)
    save(dish, "roast_mushrooms")

    dish = plain_bowl((255, 214, 120, 255), (214, 120, 50, 255))
    for x, y, size, angle in ((350, 470, 270, 28), (700, 470, 270, -28), (525, 430, 320, 0)):
        pepper(dish, x, y, size, angle + 180, 15)
    save(dish, "hot_skewer")

    dish = plain_bowl((238, 104, 66, 255), (176, 52, 34, 255))
    mushroom(ImageDraw.Draw(dish), 385, 500, 320, 16)
    pepper(dish, 660, 460, 300, 160, 15)
    save(dish, "spicy_stew")


if __name__ == "__main__":
    main()
