"""Paints head_hurt.png (eyes shut tight, small open mouth) over a copy of head.png. No new picture is needed from anyone.
Run from the project root: python tools/art/paint_hurt_face.py"""
import cv2
import numpy as np

FOLDER = 'art_source/characters/lumi/skins/little_knight/'
ZOOM = 4
SKIN_AT = (222, 262)
INK = (38, 28, 74)


def main():
    head = cv2.imread(FOLDER + 'head.png', cv2.IMREAD_UNCHANGED)
    alpha = head[..., 3].copy()
    skin = head[SKIN_AT[1], SKIN_AT[0], :3].astype(np.float32)
    height, width = alpha.shape
    cover = np.zeros((height, width), np.uint8)
    cv2.ellipse(cover, (150, 232), (74, 60), 0, 0, 360, 255, -1)
    cv2.rectangle(cover, (252, 168), (303, 280), 255, -1)
    cv2.rectangle(cover, (206, 288), (260, 318), 255, -1)
    cover = cv2.GaussianBlur(cover, (0, 0), 3).astype(np.float32)[..., None] / 255
    color = head[..., :3].astype(np.float32) * (1 - cover) + skin * cover

    big = cv2.resize(color, None, fx=ZOOM, fy=ZOOM, interpolation=cv2.INTER_CUBIC).clip(0, 255).astype(np.uint8)
    p = lambda *points: [np.array([(int(x * ZOOM), int(y * ZOOM)) for x, y in points], np.int32)]
    cv2.ellipse(big, (int(140 * ZOOM), int(282 * ZOOM)), (26 * ZOOM, 11 * ZOOM), 0, 0, 360, (196, 190, 250), -1, cv2.LINE_AA)
    cv2.polylines(big, p((112, 206), (178, 238), (116, 262)), False, INK, 11 * ZOOM, cv2.LINE_AA)
    cv2.polylines(big, p((298, 200), (262, 229), (296, 252)), False, INK, 9 * ZOOM, cv2.LINE_AA)
    cv2.ellipse(big, (int(233 * ZOOM), int(304 * ZOOM)), (15 * ZOOM, 13 * ZOOM), 0, 0, 360, INK, -1, cv2.LINE_AA)
    cv2.ellipse(big, (int(233 * ZOOM), int(307 * ZOOM)), (10 * ZOOM, 7 * ZOOM), 0, 0, 360, (120, 110, 235), -1, cv2.LINE_AA)
    color = cv2.resize(big, (width, height), interpolation=cv2.INTER_AREA)
    cv2.imwrite(FOLDER + 'head_hurt.png', np.dstack([color, alpha]))


if __name__ == '__main__':
    main()
