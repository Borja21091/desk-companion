"""Turns the scenes of tools/Showcase into GIFs and a contact sheet for checking.

  python3 tools/showcase_gif.py <folder> [out folder, default docs/images]
"""
import json
import os
import sys
import numpy as np
from PIL import Image

src = sys.argv[1]
out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(os.path.dirname(__file__), "..", "docs", "images")
os.makedirs(out, exist_ok=True)

def stills(name):
    """A sheet of still pictures with a label under each, in rows of six."""
    from PIL import ImageDraw, ImageFont
    m = json.load(open(os.path.join(src, name + ".stills.json")))
    n, size = len(m["labels"]), m["size"]
    raw = np.fromfile(os.path.join(src, name + ".stills"), np.uint8).reshape(n, size, size, 4)
    try:
        font = ImageFont.truetype("DejaVuSans.ttf", 15)
    except OSError:
        font = ImageFont.load_default()
    cell_w, cell_h, cols = 150, 150, 6
    rows = (n + cols - 1) // cols
    sheet = Image.new("RGBA", (cols * cell_w, rows * cell_h), (0, 0, 0, 0))
    d = ImageDraw.Draw(sheet)
    for i in range(n):
        im = Image.fromarray(raw[i], "RGBA")
        im = im.crop(im.getbbox())
        im.thumbnail((cell_w - 10, cell_h - 34), Image.NEAREST)
        x, y = (i % cols) * cell_w, (i // cols) * cell_h
        sheet.alpha_composite(im, (x + (cell_w - im.width) // 2, y + cell_h - 30 - im.height))
        label = m["labels"][i]
        tw = d.textlength(label, font=font)
        d.text((x + (cell_w - tw) / 2, y + cell_h - 24), label, fill=(120, 128, 140, 255), font=font)
    sheet.save(os.path.join(out, name + ".png"), optimize=True)
    print(f"{name}.png")


for f in sorted(os.listdir(src)):
    if f.endswith(".stills.json"):
        stills(f[:-len(".stills.json")])
        continue
    if not f.endswith(".json"):
        continue
    name = f[:-5]
    m = json.load(open(os.path.join(src, f)))
    w, h, n = m["width"], m["height"], m["frames"]
    raw = np.fromfile(os.path.join(src, name + ".rgba"), np.uint8).reshape(n, h, w, 4)[..., :3]
    frames = [Image.fromarray(fr) for fr in raw]
    # one palette for the whole clip keeps colours steady between frames
    step = max(1, n // 12)
    strip = Image.new("RGB", (w, h * len(frames[::step])))
    for i, fr in enumerate(frames[::step]):
        strip.paste(fr, (0, i * h))
    pal = strip.quantize(255, method=Image.Quantize.MEDIANCUT)
    q = [fr.quantize(palette=pal, dither=Image.Dither.NONE) for fr in frames]
    path = os.path.join(out, name + ".gif")
    q[0].save(path, save_all=True, append_images=q[1:], duration=m["ms"], loop=0, optimize=True, disposal=1)
    sheet = Image.new("RGB", (w * 4, h * 2))
    for i in range(8):
        sheet.paste(frames[min(n - 1, i * n // 8)], ((i % 4) * w, (i // 4) * h))
    sheet.save(os.path.join(src, name + "_sheet.png"))
    print(f"{name}.gif {os.path.getsize(path) / 1e6:.2f} MB")
