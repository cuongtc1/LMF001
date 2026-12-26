"""Cut the poses of the combat test monsters (round 95) from two ver13 sheets the producer already picked, and copy the
stand-in fighter's strips from its unpacked zip. Run from the repo root:
python tools/art/prepare_combat_test_art.py [folder of CharacterPack-Version1/Character-Weapon]
The fighter is third-party art that may not be shared again: assets/third_party/ is ignored by git."""
import os
import shutil
import sys

import cv2
import numpy as np

from prepare_prototype_art import PICS, cut_white, inside_outline, rgb, save

SHEETS = PICS + 'ver13/C/'
OUT = 'assets/monsters/combat_test/'
STARS_BELOW = 110  # the stars of the dizzy beetle end above this row
FIGHTER = 'assets/third_party/character_pack/'

# name: (left, right, x of the body's middle) in sheet pixels; every pose keeps one scale and one floor line
MUSHROOM = {'idle': (10, 322, 165), 'swell': (328, 715, 527), 'burst': (722, 1192, 962), 'healed': (1196, 1520, 1358)}
BEETLE = {'idle': (14, 380, 195), 'windup': (400, 767, 605), 'charge': (786, 1213, 965), 'broken': (1231, 1583, 1405), 'healed': (1602, 1968, 1785)}


def cut(sheet, left, right, middle, top, floor):
    """One pose on a canvas whose middle is the body's middle and whose bottom is the floor."""
    piece = cut_white(sheet[top:floor, left:right])
    half = max(middle - left, right - middle)
    out = np.zeros((floor - top, half * 2, 4), np.uint8)
    start = half - (middle - left)
    out[:, start:start + piece.shape[1]] = piece
    return out


def monsters():
    sheet = rgb(SHEETS + 'C2/ver13_C2_32.png')
    for name, (left, right, middle) in MUSHROOM.items():
        save(cut(sheet, left, right, middle, 272, 704), f'{OUT}mushroom/{name}.png')
    # the "ouch" face without its spore clouds is the broken pose
    body = sheet[372:700, 812:1112]
    # the flames hide parts of the cap's outline: closed by hand so the inside can be found
    closed = body.copy()
    for start, end in (((36, 137), (112, 77)), ((198, 75), (228, 94)), ((244, 125), (266, 152))):
        cv2.line(closed, start, end, (40, 20, 50), 3)
    ouch = inside_outline(np.dstack([closed, np.full(body.shape[:2], 255, np.uint8)]), dark=110, close=7)
    canvas = np.zeros((704 - 272, body.shape[1], 4), np.uint8)
    canvas[372 - 272:700 - 272] = ouch
    save(canvas, f'{OUT}mushroom/broken.png')
    sheet = rgb(SHEETS + 'C3/ver13_C3_17.png')
    for name, (left, right, middle) in BEETLE.items():
        save(cut(sheet, left, right, middle, 222, 547), f'{OUT}beetle/{name}.png')


def toppled():
    """The dizzy beetle without its stars: on its back they would circle under the floor."""
    dizzy = cv2.imread(f'{OUT}beetle/broken.png', cv2.IMREAD_UNCHANGED)
    count, parts, stats, _ = cv2.connectedComponentsWithStats((dizzy[..., 3] > 0).astype(np.uint8), connectivity=8)
    for part in range(1, count):
        left, top, width, height, _ = stats[part]
        yellow = dizzy[parts == part][:, 2].mean() > 200 and dizzy[parts == part][:, 0].mean() < 170
        if yellow and top + height < STARS_BELOW:
            dizzy[parts == part] = 0
    cv2.imwrite(f'{OUT}beetle/toppled.png', dizzy)


def fighter(folder):
    os.makedirs(FIGHTER, exist_ok=True)
    for name in os.listdir(folder):
        if name.endswith('.png'):
            shutil.copy(os.path.join(folder, name), FIGHTER + name)


if __name__ == '__main__':
    monsters()
    toppled()
    if len(sys.argv) > 1:
        fighter(sys.argv[1])
