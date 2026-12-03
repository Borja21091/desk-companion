"""Toys, treats and small particles. Frames are 32x32 and use fixed colours: (name, frames, ms)."""
import numpy as np
from PIL import Image, ImageDraw


def _img(size=32):
    im = Image.new("RGBA", (size, size))
    return im, ImageDraw.Draw(im)


def yarn(i):
    im, d = _img()
    d.ellipse((4, 7, 27, 30), fill="#c8475f", outline="#5a1626")
    d.pieslice((5, 8, 26, 29), 20, 130, fill="#a8324a")
    import math
    a = i * math.pi / 4
    for off in (-7, -3, 1, 5):
        pts = []
        for t in range(-10, 11):
            x, y = t, off + (t * t) * 0.03 * (1 if off < 0 else -1)
            if x * x + y * y < 110:
                pts.append((15.5 + x * math.cos(a) - y * math.sin(a), 18.5 + x * math.sin(a) + y * math.cos(a)))
        if len(pts) > 1:
            d.line(pts, fill="#e98aa0" if off < 0 else "#7d2136")
    return im


def fish(i):
    im, d = _img()
    d.polygon([(4, 20), (4, 29), (11, 25)], fill="#c78a4a", outline="#5b3716")
    d.ellipse((8, 18, 27, 31), fill="#d9a05c", outline="#5b3716")
    d.line((11, 22, 22, 20), fill="#f0c88c")
    d.point([(23, 23), (23, 24)], fill="#3a210c")
    for x in (13, 16, 19):
        d.arc((x - 3, 22, x + 2, 28), 300, 60, fill="#a8713a")
    if i:
        d.rectangle((27 - i * 8, 14, 31, 31), fill=(0, 0, 0, 0))
    return im


def bone(i):
    im, d = _img()
    cut = 28 - i * 8
    for x in (5, 23):
        for y in (21, 25):
            d.ellipse((x - 1, y - 1, x + 5, y + 5), fill="#efe6d2", outline="#6d5c40")
    d.rectangle((8, 23, 24, 27), fill="#efe6d2")
    d.line((8, 22, 24, 22), fill="#6d5c40")
    d.line((8, 28, 24, 28), fill="#6d5c40")
    if i:
        d.rectangle((cut, 14, 31, 31), fill=(0, 0, 0, 0))
    return im


def ball(i):
    import math
    im, d = _img()
    d.ellipse((7, 11, 25, 29), fill="#c9d94a", outline="#55611a")
    d.pieslice((8, 12, 24, 28), 20, 130, fill="#a9ba38")
    a = i * math.pi / 4
    for s in (-1, 1):
        pts = []
        for t in range(-9, 10):
            x, y = t, s * (3 + t * t * .06)
            if x * x + y * y < 64:
                pts.append((16 + x * math.cos(a) - y * math.sin(a), 20 + x * math.sin(a) + y * math.cos(a)))
        d.line(pts, fill="#f7f9e6")
    return im


def heart(i):
    im, d = _img()
    y = 10 - i
    for x in (11, 17):
        d.ellipse((x - 4, y, x + 4, y + 8), fill="#e8506e")
    d.polygon([(7, y + 6), (21, y + 6), (14, y + 14)], fill="#e8506e")
    d.line((10, y + 2, 11, y + 2), fill="#ffd0da")
    return im


def zzz(i):
    im, d = _img()
    for k, (x, y, s) in enumerate(((6, 22, 4), (13, 13, 6), (21, 3, 8))):
        if k <= i % 4:
            for o, c in ((1, "#2a3558"), (0, "#eef3ff")):
                d.line([(x + o, y + o), (x + s + o, y + o), (x + o, y + s + o), (x + s + o, y + s + o)], fill=c)
    return im


def poof(i):
    im, d = _img(64)
    import math
    for k in range(7):
        a = k * 2 * math.pi / 7 + .4
        r = 6 + i * 4.5
        s = max(1, 11 - i * 2)
        x, y = 32 + r * math.cos(a), 34 + r * .75 * math.sin(a)
        d.ellipse((x - s, y - s, x + s, y + s), fill="#f1eef4", outline="#b7b2c6")
    return im


def box(i):
    """Cardboard box: 0 back part (drawn behind the cat), 1 front part."""
    im = Image.new("RGBA", (112, 64))
    d = ImageDraw.Draw(im)
    if i == 0:
        d.polygon([(10, 22), (102, 22), (94, 10), (18, 10)], fill="#7b5430", outline="#3f2813")
        d.polygon([(10, 22), (18, 10), (6, 6), (0, 18)], fill="#b98450", outline="#3f2813")
        d.polygon([(102, 22), (94, 10), (106, 6), (111, 18)], fill="#a8733f", outline="#3f2813")
    else:
        d.rectangle((10, 22, 102, 62), fill="#c08b56", outline="#3f2813")
        d.rectangle((11, 54, 101, 61), fill="#a87544")
        d.line((11, 23, 101, 23), fill="#dcae7c")
        d.rectangle((48, 23, 64, 61), fill="#d8b98c")
        d.line((48, 23, 48, 61), fill="#b59468")
        d.line((64, 23, 64, 61), fill="#b59468")
        d.polygon([(22, 40), (28, 34), (34, 40)], outline="#6b4522")
        d.line((28, 34, 28, 48), fill="#6b4522")
    return im


def post(i):
    """Scratching post with sisal rope; its left side is clawed."""
    im = Image.new("RGBA", (64, 100))
    d = ImageDraw.Draw(im)
    d.rectangle((6, 90, 57, 99), fill="#8c6b4a", outline="#3f2813")
    d.line((7, 91, 56, 91), fill="#b08a62")
    d.rectangle((22, 12, 41, 90), fill="#cfae7a", outline="#4b3516")
    for y in range(14, 90, 4):
        d.line((23, y + 1, 40, y - 1), fill="#a98650")
        d.line((23, y + 2, 40, y), fill="#e3c896")
    for x, y, n in ((24, 34, 7), (27, 40, 6), (24, 52, 6), (28, 24, 5)):  # claw marks
        d.line((x, y, x + 1, y + n), fill="#7d5d2e")
    d.ellipse((14, 2, 49, 16), fill="#6f86b8", outline="#2d3a5c")
    d.line((20, 6, 36, 4), fill="#9db0da")
    return im


def note(i):
    """Small envelope, carried in the mouth."""
    im, d = _img()
    d.rectangle((6, 12, 26, 26), fill="#f7f2e4", outline="#5a5244")
    d.line((6, 12, 16, 20, 26, 12), fill="#5a5244")
    d.ellipse((14, 18, 18, 22), fill="#c8475f")
    return im


def laser(i):
    """Red dot."""
    im = Image.new("RGBA", (24, 24))
    d = ImageDraw.Draw(im)
    r = 8 + i % 2
    d.ellipse((12 - r, 12 - r, 11 + r, 11 + r), fill=(255, 40, 40, 70))
    d.ellipse((7, 7, 16, 16), fill=(255, 30, 30, 170))
    d.ellipse((9, 9, 14, 14), fill="#ff5a5a")
    d.rectangle((11, 10, 12, 12), fill="#ffe1e1")
    return im


def star(i):
    im, d = _img()
    import math
    r = (4, 7, 9, 10, 8, 4)[i]
    pts = [(16 + (r if q % 2 == 0 else r * .42) * math.sin(q * math.pi / 5 + i * .15), 16 - (r if q % 2 == 0 else r * .42) * math.cos(q * math.pi / 5 + i * .15)) for q in range(10)]
    d.polygon(pts, fill="#f7cf3c", outline="#8a6410")
    return im


def _bubble(draw):
    def fn(i):
        im = Image.new("RGBA", (34, 34))
        d = ImageDraw.Draw(im)
        y = (6, 3, 1, 0)[min(i, 3)] if i < 4 else i % 2
        d.polygon([(12, y + 22), (20, y + 22), (16, y + 29)], fill="#ffffff", outline="#3c4358")
        d.rounded_rectangle((2, y + 1, 30, y + 23), 8, fill="#ffffff", outline="#3c4358")
        d.line((13, y + 23, 19, y + 23), fill="#ffffff")
        draw(d, 16, y + 12, im)
        return im
    return fn


def _icon(src, dx=0, dy=0):
    def draw(d, x, y, im):
        s = src(0)
        s = s.crop(s.getbbox())
        k = 15 / max(s.size)
        if k < 1:
            s = s.resize((max(1, round(s.width * k)), max(1, round(s.height * k))), Image.NEAREST)
        im.alpha_composite(s, (x - s.width // 2 + dx, y - s.height // 2 + dy))
    return draw


def _alert(d, x, y, im):
    d.polygon([(x - 2, y - 8), (x + 2, y - 8), (x + 1, y + 2), (x - 1, y + 2)], fill="#d8453f")
    d.rectangle((x - 1, y + 5, x + 1, y + 7), fill="#d8453f")


def _question(d, x, y, im):
    d.arc((x - 5, y - 8, x + 5, y + 2), 180, 90, fill="#3f6fc0", width=3)
    d.line((x, y + 1, x, y + 3), fill="#3f6fc0", width=2)
    d.rectangle((x - 1, y + 6, x + 1, y + 8), fill="#3f6fc0")


def _clock(d, x, y, im):
    d.ellipse((x - 8, y - 8, x + 8, y + 8), fill="#f4efe0", outline="#3c4358")
    d.line((x, y, x, y - 5), fill="#3c4358")
    d.line((x, y, x + 4, y + 2), fill="#c8475f")


def _cup(d, x, y, im):
    d.arc((x + 2, y - 3, x + 9, y + 5), 270, 90, fill="#5b3716", width=2)
    d.rectangle((x - 7, y - 4, x + 4, y + 7), fill="#d9a05c", outline="#5b3716")
    for q in (-4, 0):
        d.line((x + q, y - 9, x + q, y - 6), fill="#9aa3b5")


def _sleep(d, x, y, im):
    for a, b, s in ((-8, 1, 5), (0, -7, 7)):
        d.line([(x + a, y + b), (x + a + s, y + b), (x + a, y + b + s), (x + a + s, y + b + s)], fill="#4a5a94", width=1)
        d.line([(x + a, y + b + 1), (x + a + s, y + b + 1)], fill="#4a5a94")


def _notes(d, x, y, im):
    d.line((x - 3, y - 7, x - 3, y + 5), fill="#3c4358")
    d.line((x + 5, y - 8, x + 5, y + 3), fill="#3c4358")
    d.line((x - 3, y - 7, x + 5, y - 8), fill="#3c4358", width=2)
    d.ellipse((x - 8, y + 3, x - 3, y + 7), fill="#3c4358")
    d.ellipse((x, y + 1, x + 5, y + 5), fill="#3c4358")


BED_SCALE = {"adult": 1.0, "young": 0.72}


def bed_seat(age):
    return round(BED_SEAT * BED_SCALE[age])


def _slots(fn, age):
    import catdraw as C
    yy, xx = np.mgrid[0:48, 0:160].astype(float) + .5
    s = BED_SCALE[age]  # beds fit the sleeping cat: 135 px wide for adults, 97 px for kittens
    xx = 80 + (xx - 80) / (s * 0.9)
    yy = 47 + (yy - 47) / s
    out = np.zeros((48, 160), np.uint8)

    def put(mask, name, line=True):
        out[mask] = C.S[name]
        if line:
            out[mask & ~C.erode(mask)] = C.S["aline"]
    fn(xx, yy, put, out, C)
    return out


def cushion(i, age="adult"):
    """Round donut bed."""
    def draw(x, y, put, out, C):
        e = lambda cx, cy, rx, ry: ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 < 1
        if i == 0:
            put(e(80, 26, 70, 19), "a1")
            put(e(80, 23, 64, 13) & ~e(80, 27, 64, 13), "a2", False)
            put(e(80, 30, 56, 13), "b0")
            put(e(80, 32, 52, 11), "b1", False)
        else:
            rim = (((x - 80) / 72) ** 2 + ((y - 34) / 13) ** 2 < 1) & (y > 33 + 4 * (1 - ((x - 80) / 72) ** 2))
            rim |= e(16, 32, 11, 12) | e(144, 32, 11, 12)
            rim &= y < 47
            put(rim, "a1")
            core = rim & C.erode(rim)
            out[core & (y > 42)] = C.S["a0"]
            out[core & (y < 39.5) & (y > 36) & (np.abs(x - 80) < 50)] = C.S["a2"]
            out[core & (y < 28) & ((x < 18) | (x > 138))] = C.S["a2"]
            for sx in range(24, 140, 16):  # seams
                out[core & (np.abs(x - sx - (y - 38) * .25) < .6 / BED_SCALE[age]) & (y > 38)] = C.S["a0"]
    return _slots(draw, age)


def basket(i, age="adult"):
    """Wicker basket with a blanket."""
    def draw(x, y, put, out, C):
        e = lambda cx, cy, rx, ry: ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 < 1
        if i == 0:
            put(e(80, 24, 70, 17), "a0")
            put(e(80, 29, 62, 14), "b0")
            put(e(80, 31, 58, 12), "b1", False)
        else:
            w = 70 - (y - 26) * .35
            body = (np.abs(x - 80) < w) & (y > 30 + 5 * (1 - ((x - 80) / 70) ** 2)) & (y < 47)
            put(body, "a1")
            core = body & C.erode(body)
            weave = (np.floor(x / 5) + np.floor(y / 3)) % 2 == 0
            out[core & weave] = C.S["a0"]
            out[core & weave & (np.mod(y, 3) < 1)] = C.S["a2"]
            lip = (np.abs(x - 80) < 72) & (np.abs(y - (30.5 + 5 * (1 - ((x - 80) / 70) ** 2))) < 2.6)
            put(lip, "a2")
            out[lip & C.erode(lip) & (np.mod(np.floor(x + y), 6) < 2)] = C.S["a1"]
            cloth = (np.abs(x - 112) < 14) & (y > 28) & (y < 43 - np.abs(x - 112) * .3)
            put(cloth, "b1")
            out[cloth & C.erode(cloth) & (np.mod(np.floor(x), 7) < 2)] = C.S["b2"]
    return _slots(draw, age)


PROPS = {"yarn": (yarn, 8, 60), "treat": (fish, 4, 400), "bone": (bone, 4, 400), "ball": (ball, 8, 60), "heart": (heart, 6, 110), "zzz": (zzz, 4, 450), "poof": (poof, 6, 60), "box": (box, 2, 0),
         "post": (post, 1, 0), "note": (note, 1, 0), "laser": (laser, 2, 120), "star": (star, 6, 90)}
# Mood bubbles: the first four frames rise, then the bubble bobs.
for _name, _draw in (("alert", _alert), ("question", _question), ("heart", _icon(heart)), ("treat", _icon(fish)), ("bone", _icon(bone)), ("ball", _icon(ball)), ("yarn", _icon(yarn)),
                     ("sleep", _sleep), ("clock", _clock), ("cup", _cup), ("star", _icon(lambda i: star(3))), ("music", _notes), ("note", _icon(note))):
    PROPS["bubble_" + _name] = (_bubble(_draw), 6, 90)
# Beds use palette slots (colours chosen by the user): (function, frames); frame 0 behind the cat, 1 in front of it.
def chute_canopy(i):
    """Parachute canopy and lines, as palette slots (main and detail colour of the add-ons): 0 packed, 1 opening,
    2 open, 3-6 open and billowing. The lines end at the paws: x = W/2 +- 19, at the bottom row."""
    import catdraw as C
    import poses as Q
    W, H = CHUTE_W, CHUTE_H
    yy, xx = np.mgrid[0:H, 0:W].astype(float) + .5
    out = np.zeros((H, W), np.uint8)
    gx, cx, bottom = Q.CHUTE_GRIP[0], W / 2, H - 1
    if i == 0:
        open_, wob = .18, 0
    elif i == 1:
        open_, wob = .55, 0
    else:
        open_, wob = 1.0, [0, 1, 0, -1, 0][(i - 2) % 5]
    rx, ry, top = 46 * open_ + 4, 26 * min(1, .4 + open_), 4 + (1 - open_) * 30
    base = top + ry
    dome = (((xx - cx) / rx) ** 2 + ((yy - base) / ry) ** 2 < 1) & (yy < base + 2 - 3 * np.cos((xx - cx) / rx * 4 * np.pi) * (open_ > .9) - wob * ((xx - cx) / rx))
    gore = np.floor((np.arctan2(xx - cx, base + 20 - yy) + 1.6) / .4).astype(int) % 2 == 0
    out[dome & gore] = C.S["a1"]
    out[dome & ~gore] = C.S["b1"]
    shade = dome & (yy > base - ry * .35)
    out[shade & gore] = C.S["a0"]
    out[shade & ~gore] = C.S["b0"]
    out[dome & (yy < top + ry * .3) & (np.abs(xx - cx) < rx * .5)] = C.S["a2"]
    out[dome & ~C.erode(dome)] = C.S["aline"]
    # lines from the rim to the paws
    for side in (-1, 1):
        for frac in (.35, .7, .98):
            x0, y0 = cx + side * rx * frac, base + 1
            x1, y1 = cx + side * gx, bottom
            for t in np.linspace(0, 1, 160):
                x, y = int(round(x0 + (x1 - x0) * t)), int(round(y0 + (y1 - y0) * t))
                if 0 <= x < W and 0 <= y < H and out[y, x] == 0:
                    out[y, x] = C.S["aline"]
    return out


CHUTE_W, CHUTE_H, CHUTE_FRAMES = 112, 72, 7

BEDS = {"cushion": cushion, "basket": basket}
BED_W, BED_H, BED_SEAT = 160, 48, 12  # the cat lies BED_SEAT px above the bottom
