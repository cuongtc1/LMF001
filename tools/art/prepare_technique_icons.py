"""Makes the pictures of the sword techniques from skill icons of the old run. To swap one for a real drawing, put a file
with the same name into the target folder and drop its line here.

Run from the project root: python tools/art/prepare_technique_icons.py
"""
from pathlib import Path

from PIL import Image

SKILLS = Path("assets/ui/icons/skills")
TARGET = Path("assets/ui/icons/techniques")
PICTURES = {"dash_cut": ("skewer", 0), "air_cut": ("skewer", -90), "answer_cut": ("jam_spread", 0), "heavy_cut": ("tenderizer", 0)}

if __name__ == "__main__":
    TARGET.mkdir(parents=True, exist_ok=True)
    for name, (source, turn) in PICTURES.items():
        Image.open(SKILLS / f"{source}.png").convert("RGBA").rotate(turn).save(TARGET / f"{name}.png")
