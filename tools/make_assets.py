"""Builds the app's image assets: logo crop, icon, and the seigaiha header background."""
import sys
from pathlib import Path
from PIL import Image, ImageDraw

root = Path(__file__).resolve().parent.parent / "Assets"
src = Path(sys.argv[1]) if len(sys.argv) > 1 else root / "source.jpg"

im = Image.open(src).convert("RGB")
w, h = im.size
side = min(w, h - 23)
logo = im.crop((0, h - side, side, h))  # drop the cut-off credit strip along the top
logo.resize((384, 384), Image.LANCZOS).save(root / "logo.png")
logo.resize((256, 256), Image.LANCZOS).save(
    root / "app.ico", sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)]
)

# Seigaiha (overlapping wave scales), drawn at 2x for crisp scaling.
BG = (143, 63, 58)
LINE = (128, 52, 48)
W, H = 880, 380
r = 34
pat = Image.new("RGB", (W, H), BG)
d = ImageDraw.Draw(pat)
rows = int(H / (r / 2)) + 4
for row in range(-2, rows):
    cy = row * r / 2
    off = r if row % 2 else 0
    for col in range(-2, int(W / (2 * r)) + 3):
        cx = col * 2 * r + off
        for k, rad in enumerate(range(r, 0, -7)):
            box = (cx - rad, cy - rad, cx + rad, cy + rad)
            d.ellipse(box, fill=BG, outline=LINE, width=3)
pat.save(root / "header_bg.png")
print("assets written to", root)
