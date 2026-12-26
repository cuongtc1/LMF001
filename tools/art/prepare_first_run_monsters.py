"""Put every picture of a first-run monster on one canvas: same height, the body's middle in the middle, feet on the bottom edge.
Run from the repo root: python tools/art/prepare_first_run_monsters.py [folder with the source pictures]"""
import os
import sys

import cv2
import numpy as np

SOURCE = 'art_source/first_run/monsters'
OUT = 'assets/monsters/combat_test'

# x of the body's middle in each picture; flames, arms and cheeks do not count
MIDDLES = {
    'seedling': {'idle': 164, 'windup': 161, 'attack': 161, 'hop': 196, 'broken': 145, 'healed': 130},
    'treant': {'idle': 178, 'guard': 182, 'windup': 180, 'attack': 207, 'broken': 181, 'healed': 166},
}


def centred(picture, middle, width):
    floor = np.where((picture[..., 3] > 200).any(axis=1))[0].max() + 1
    move = np.float32([[1, 0, width / 2 - middle], [0, 1, picture.shape[0] - floor]])
    return cv2.warpAffine(picture, move, (width, picture.shape[0]))


if __name__ == '__main__':
    source = sys.argv[1] if len(sys.argv) > 1 else SOURCE
    for monster, middles in MIDDLES.items():
        pictures = {pose: cv2.imread(f'{source}/{monster}/{pose}.png', cv2.IMREAD_UNCHANGED) for pose in middles}
        height = max(picture.shape[0] for picture in pictures.values())
        width = 2 * max(max(middles[pose], picture.shape[1] - middles[pose]) for pose, picture in pictures.items())
        os.makedirs(f'{OUT}/{monster}', exist_ok=True)
        for pose, picture in pictures.items():
            full = np.zeros((height, picture.shape[1], 4), np.uint8)
            full[height - picture.shape[0]:] = picture
            cv2.imwrite(f'{OUT}/{monster}/{pose}.png', centred(full, middles[pose], width))
