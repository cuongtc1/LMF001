"""Paints Lumi's extra faces over copies of head.png, and the sword as it looks when it stands in the ground.
No new picture is needed from anyone. Run from the project root: python tools/art/paint_faces.py"""
import cv2
import numpy as np

FOLDER = 'art_source/characters/lumi/skins/little_knight/'
ZOOM = 4
SKIN_AT = (222, 262)
INK = (38, 28, 74)
BLUSH = (196, 190, 250)
BLADE_IN_GROUND = 0.17  # share of the sword picture that is under the ground


def points(*places):
    return [np.array([(int(x * ZOOM), int(y * ZOOM)) for x, y in places], np.int32)]


def line(big, thick, *places):
    cv2.polylines(big, points(*places), False, INK, int(thick * ZOOM), cv2.LINE_AA)


def spot(big, x, y, rx, ry, color, start=0, end=360):
    cv2.ellipse(big, (int(x * ZOOM), int(y * ZOOM)), (int(rx * ZOOM), int(ry * ZOOM)), 0, start, end, color, -1, cv2.LINE_AA)


def lid(big, x, y, rx, ry, start, end, thick):
    cv2.ellipse(big, (int(x * ZOOM), int(y * ZOOM)), (int(rx * ZOOM), int(ry * ZOOM)), 0, start, end, INK, int(thick * ZOOM), cv2.LINE_AA)


def hurt(big):
    """Eyes shut tight, small open mouth."""
    spot(big, 140, 282, 26, 11, BLUSH)
    line(big, 11, (112, 206), (178, 238), (116, 262))
    line(big, 9, (298, 200), (262, 229), (296, 252))
    spot(big, 233, 304, 15, 13, INK)
    spot(big, 233, 307, 10, 7, (120, 110, 235))


def happy(big):
    """Laughing eyes, big open smile."""
    spot(big, 138, 280, 26, 11, BLUSH)
    lid(big, 150, 250, 35, 34, 190, 350, 10)
    lid(big, 280, 243, 17, 30, 190, 350, 9)
    spot(big, 233, 292, 24, 26, INK, 0, 180)
    spot(big, 233, 296, 18, 18, (96, 84, 196), 0, 180)
    spot(big, 234, 312, 12, 6, (150, 140, 245))


def calm(big):
    """Eyes closed softly, the small smile of the usual face stays."""
    spot(big, 138, 280, 24, 10, BLUSH)
    lid(big, 150, 222, 36, 24, 15, 165, 9)
    line(big, 6, (117, 232), (104, 236))
    line(big, 6, (123, 239), (112, 247))
    lid(big, 280, 218, 17, 21, 15, 165, 8)


def paint(head, name, draw, keep_mouth=False):
    alpha = head[..., 3]
    height, width = alpha.shape
    skin = head[SKIN_AT[1], SKIN_AT[0], :3].astype(np.float32)
    cover = np.zeros((height, width), np.uint8)
    cv2.ellipse(cover, (150, 232), (74, 60), 0, 0, 360, 255, -1)
    cv2.rectangle(cover, (252, 168), (303, 280), 255, -1)
    if not keep_mouth:
        cv2.rectangle(cover, (206, 288), (260, 318), 255, -1)
    cover = cv2.GaussianBlur(cover, (0, 0), 3).astype(np.float32)[..., None] / 255
    color = head[..., :3].astype(np.float32) * (1 - cover) + skin * cover
    big = cv2.resize(color, None, fx=ZOOM, fy=ZOOM, interpolation=cv2.INTER_CUBIC).clip(0, 255).astype(np.uint8)
    draw(big)
    color = cv2.resize(big, (width, height), interpolation=cv2.INTER_AREA)
    cv2.imwrite(FOLDER + name, np.dstack([color, alpha]))


def stick_in_ground():
    """The sword without its point; the cut is a little uneven, like earth. The picture keeps its size, so it fits the same place."""
    sword = cv2.imread(FOLDER + 'weapon_sword.png', cv2.IMREAD_UNCHANGED)
    height, width = sword.shape[:2]
    for x in range(width):
        edge = height * BLADE_IN_GROUND + 9 * np.sin(x / 11) + 5 * np.sin(x / 4.3)
        sword[:int(edge), x] = 0
    cv2.imwrite(FOLDER + 'weapon_stuck.png', sword)


def main():
    head = cv2.imread(FOLDER + 'head.png', cv2.IMREAD_UNCHANGED)
    paint(head, 'head_hurt.png', hurt)
    paint(head, 'head_happy.png', happy)
    paint(head, 'head_calm.png', calm, keep_mouth=True)
    stick_in_ground()


if __name__ == '__main__':
    main()
