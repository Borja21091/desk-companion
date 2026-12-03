"""App and tray icons: a paw print whose main pad is a heart, on a rounded badge.

  python3 art/icons.py     writes src/DeskCompanion/Assets/app.png, app.ico, app.icns, tray.png
"""
import io
import os
import struct
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(HERE, "..", "src", "DeskCompanion", "Assets")
SS = 4  # supersampling


def heart(x, y):
    """Signed distance-like field of a heart centred at 0, about 1 unit wide (negative inside)."""
    x = np.abs(x)
    y = -y + .1
    # classic implicit heart: (x^2 + y^2 - r)^3 - x^2 y^3 < 0
    a = x * 1.25
    b = y * 1.25
    return (a * a + b * b - .25) ** 3 - a * a * b ** 3


def ellipse(x, y, cx, cy, rx, ry, ang=0.0):
    c, s = np.cos(ang), np.sin(ang)
    u, v = (x - cx) * c + (y - cy) * s, -(x - cx) * s + (y - cy) * c
    return (u / rx) ** 2 + (v / ry) ** 2 - 1


def render(size, badge=True, pad=0.0):
    n = size * SS
    yy, xx = (np.mgrid[0:n, 0:n] + .5) / n * 2 - 1  # -1..1
    img = np.zeros((n, n, 4), float)
    if badge:
        # rounded square ("squircle"), warm gradient from top left to bottom right
        q = (np.abs(xx) / (1 - pad)) ** 5 + (np.abs(yy) / (1 - pad)) ** 5
        inside = q < 1
        t = np.clip((xx + yy) / 4 + .5, 0, 1)[..., None]
        top, bottom = np.array([255, 160, 92]), np.array([226, 70, 112])
        col = top * (1 - t) + bottom * t
        img[inside, :3] = col[inside]
        img[inside, 3] = 255
        # soft light at the top
        glow = inside & (yy < -.2)
        img[glow, :3] += (255 - img[glow, :3]) * np.clip((-.2 - yy[glow]) * .25, 0, .12)[:, None]
    k = .62 if badge else .95
    X, Y = xx / k, yy / k
    paw = heart((X - 0) / 1.0, (Y - .28) / 1.0) < 0
    for cx, cy, rx, ry, a in ((-.62, -.16, .17, .22, -.45), (-.24, -.52, .17, .23, -.12), (.24, -.52, .17, .23, .12), (.62, -.16, .17, .22, .45)):
        paw |= ellipse(X, Y, cx, cy, rx, ry, a) < 0
    if badge:
        shadow = np.roll(np.roll(paw, int(.025 * n), 0), int(.012 * n), 1) & ~paw & (img[..., 3] > 0)
        img[shadow, :3] *= .82
        img[paw, :3] = [255, 250, 246]
        img[paw, 3] = 255
    else:
        img[paw] = [226, 70, 112, 255]
    # downsample with alpha
    img = img.reshape(size, SS, size, SS, 4)
    a = img[..., 3].mean(axis=(1, 3))
    rgb = (img[..., :3] * img[..., 3:4]).sum(axis=(1, 3)) / np.maximum(img[..., 3].sum(axis=(1, 3)), 1e-6)[..., None]
    out = np.dstack([rgb, a]).clip(0, 255).astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def icns(images):
    """Writes an .icns with PNG entries."""
    kinds = {16: b"icp4", 32: b"icp5", 64: b"icp6", 128: b"ic07", 256: b"ic08", 512: b"ic09", 1024: b"ic10"}
    body = b""
    for s, im in images.items():
        buf = io.BytesIO()
        im.save(buf, "PNG")
        data = buf.getvalue()
        body += kinds[s] + struct.pack(">I", len(data) + 8) + data
    return b"icns" + struct.pack(">I", len(body) + 8) + body


if __name__ == "__main__":
    sizes = [16, 24, 32, 48, 64, 128, 256, 512, 1024]
    ims = {s: render(s, pad=.06 if s >= 32 else .0) for s in sizes}
    ims[256].save(os.path.join(ASSETS, "app.png"))
    ims[256].save(os.path.join(ASSETS, "app.ico"), sizes=[(s, s) for s in (16, 24, 32, 48, 64, 128, 256)],
                  append_images=[ims[s] for s in (16, 24, 32, 48, 64, 128)])
    open(os.path.join(ASSETS, "app.icns"), "wb").write(icns({s: ims[s] for s in (16, 32, 64, 128, 256, 512, 1024)}))
    render(64, pad=0).save(os.path.join(ASSETS, "tray.png"))
    sheet = Image.new("RGBA", (256 + 128 + 64 + 32 + 16 + 5 * 12, 256), "#2b2d33")
    x = 0
    for s in (256, 128, 64, 32, 16):
        sheet.alpha_composite(ims[s], (x, 0))
        x += s + 12
    light = Image.new("RGBA", sheet.size, "#f2f2f2")
    both = Image.new("RGBA", (sheet.width, 512))
    both.paste(sheet, (0, 0))
    x = 0
    for s in (256, 128, 64, 32, 16):
        light.alpha_composite(ims[s], (x, 0))
        x += s + 12
    both.paste(light, (0, 256))
    both.save(os.path.join(HERE, "out", "icons.png"))
