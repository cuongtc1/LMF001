"""Bring the Seedling's three pictures to one scale, one middle and one floor line for the duel, and draw its tired face
(eyes squeezed shut) on the idle picture. Run from the repo root: python tools/art/prepare_seedling_art.py"""
import os
import shutil

import cv2
import numpy as np

SOURCE = 'assets/monsters/chapter_01/corrupted_seedling/'
OUT = 'assets/monsters/combat_test/seedling/'
SIZE = (620, 500)  # the canvas: the body stands in the middle of the bottom edge
LINE = (52, 22, 44)
MOUTH = (110, 90, 200)

# name: scale to the idle picture, x of the body's middle and y of its floor in the scaled picture
POSES = {'idle': (1, 177, 433), 'windup': (1 / 0.93, 278, 518), 'healed': (1, 180, 451)}


def place(picture, scale, middle, floor):
    picture = cv2.resize(picture, None, fx=scale, fy=scale, interpolation=cv2.INTER_AREA if scale < 1 else cv2.INTER_CUBIC)
    move = np.float32([[1, 0, SIZE[0] / 2 - middle], [0, 1, SIZE[1] - floor]])
    return cv2.warpAffine(picture, move, SIZE)


def tired(picture):
    """The angry eyes and mouth are painted over with the skin around them."""
    face = np.zeros(picture.shape[:2], np.uint8)
    cv2.fillPoly(face, [np.int32([(29, 238), (62, 262), (60, 322), (19, 322)])], 255)
    cv2.fillPoly(face, [np.int32([(100, 252), (176, 232), (174, 325), (102, 325)])], 255)
    cv2.rectangle(face, (52, 302), (96, 334), 255, -1)
    skin = cv2.inpaint(picture[..., :3], face, 7, cv2.INPAINT_TELEA)
    soft = cv2.GaussianBlur(skin, (0, 0), 6)
    skin[face > 0] = soft[face > 0]
    big = cv2.resize(skin, None, fx=4, fy=4, interpolation=cv2.INTER_CUBIC)
    for points in ([(24, 262), (52, 284), (24, 306)], [(160, 258), (116, 284), (160, 310)]):
        cv2.polylines(big, [np.int32(points) * 4], False, LINE, 28, cv2.LINE_AA)
    cv2.ellipse(big, (76 * 4, 322 * 4), (14 * 4, 17 * 4), 0, 0, 360, LINE, -1, cv2.LINE_AA)
    cv2.ellipse(big, (76 * 4, 330 * 4), (9 * 4, 7 * 4), 0, 0, 360, MOUTH, -1, cv2.LINE_AA)
    return np.dstack([cv2.resize(big, picture.shape[1::-1], interpolation=cv2.INTER_AREA), picture[..., 3]])


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    pictures = {name: cv2.imread(f'{SOURCE}{name}.png', cv2.IMREAD_UNCHANGED) for name in POSES}
    for name, pose in POSES.items():
        cv2.imwrite(f'{OUT}{name}.png', place(pictures[name], *pose))
    cv2.imwrite(f'{OUT}tired.png', place(tired(pictures['idle']), *POSES['idle']))
    shutil.copy(f'{SOURCE}seed.png', f'{OUT}seed.png')
