"""Colouring used for the preview sheets. The app uses the same rules (src/DeskCompanion.Core/Sprites/Compositor.cs)."""
import colorsys
import numpy as np
from PIL import Image
import catdraw as C
from catdraw import S


def hexrgb(h):
    return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5))


def ramp(h):
    """Five colours from one base colour: outline, then fur shades 0-3. Shadows shift towards blue, lights to yellow."""
    r, g, b = (v / 255 for v in hexrgb(h))
    hh, l, s = colorsys.rgb_to_hls(r, g, b)
    def mk(dl, dh, ds):
        tgt = 0.70 if dl < 0 else 0.13
        d = ((tgt - hh + 0.5) % 1) - 0.5
        ll = max(0.05, min(0.985, l * (1 + dl) if dl < 0 else l + (1 - l) * dl))
        # pale coats get neutral lilac shadows; strong coats keep their hue and lose a little saturation
        rgb = np.array(colorsys.hls_to_rgb((hh + d * dh) % 1, ll, max(0, min(1, s * (1 + ds)))))
        if dl < 0 and l > 0.6:
            lilac = np.array(colorsys.hls_to_rgb(0.69, ll, 0.16))
            rgb = rgb + (lilac - rgb) * min(0.75, (l - 0.6) * 2.2)
        return tuple(int(round(v * 255)) for v in rgb)
    if l < 0.22:  # dark coats: lift the lights so that the form stays readable
        def md(al, dh):
            d = ((0.66 - hh + 0.5) % 1) - 0.5
            return tuple(int(round(v * 255)) for v in colorsys.hls_to_rgb((hh + d * dh) % 1, max(.03, min(.9, l + al)), s))
        return [md(-0.10, .1), md(-0.05, .1), md(0.0, .05), md(0.06, .05), md(0.13, .1)]
    return [mk(-0.72, .07, -.15), mk(-0.34, .07, -.12), mk(-0.16, .035, -.08), mk(0, 0, 0), mk(0.28, .05, 0)]


WHITE = "#eeeae4"
DOG_COATS = {
    "golden": dict(kind="light", base="#d9a45a", belly="#f0d6a4"),
    "black": dict(kind="solid", base="#2d2c35"),
    "chocolate": dict(kind="solid", base="#6d4630"),
    "black and tan": dict(kind="light", base="#2f2c33", belly="#b8742f"),
    "tricolour": dict(kind="tri", base="#c47f3c", pattern="#2f2c33", white=WHITE),
    "collie": dict(kind="bicolour", base="#2f2c35", white=WHITE),
    "saddle": dict(kind="saddle", base="#c28b4e", pattern="#34302f"),
    "spotted": dict(kind="spots", base=WHITE, pattern="#2f2c33"),
    "brindle": dict(kind="brindle", base="#a5763f", pattern="#4a3324"),
    "merle": dict(kind="merle", base="#a3abb8", pattern="#4a4f5c"),
    "red and white": dict(kind="white", base="#b5652e", white=WHITE),
    "masked fawn": dict(kind="mask", base="#d3ac78", pattern="#3a312d"),
}
COATS = {
    "orange tabby": dict(kind="tabby", base="#e0913f", pattern="#b4601f", belly="#f3cf9c"),
    "grey tabby": dict(kind="tabby", base="#9a9ca3", pattern="#55575f", belly="#cfcfd2"),
    "black": dict(kind="solid", base="#2d2c35"),
    "white": dict(kind="solid", base=WHITE),
    "blue-grey": dict(kind="solid", base="#7f8ba0"),
    "tuxedo": dict(kind="tuxedo", base="#2d2c35", white=WHITE),
    "bicolour": dict(kind="bicolour", base="#8f6f52", white=WHITE),
    "calico": dict(kind="calico", base=WHITE, pattern="#d98434", second="#35323a"),
    "tortoiseshell": dict(kind="tortie", base="#3a3136", pattern="#b5672c"),
    "colourpoint": dict(kind="point", base="#eaddc8", pattern="#5a4436"),
}


def colour(frame, coat, eyes=("#7fbf3f", "#7fbf3f"), addons=(), acol=("#c8324a", "#f2c230"), lens="#1d2233"):
    slot, mark = frame.slot, frame.mark
    out = np.zeros((C.H, C.W, 4), np.uint8)
    base = np.zeros((C.H, C.W), int)  # 0 base, 1 pattern, 2 second, 3 white, 4 belly
    bit = lambda b: (mark & b) > 0
    k = coat["kind"]
    if getattr(frame, "dog", False):
        import dogdraw as D
        for kind, region, b in (("light", 4, D.D_LIGHT), ("tri", 1, D.D_SADDLE), ("tri", 3, D.D_WHITE), ("bicolour", 3, D.D_BICOLOUR), ("saddle", 1, D.D_SADDLE), ("saddle", 1, D.D_MASK),
                                ("spots", 1, D.D_SPOTS), ("brindle", 1, D.D_BRINDLE), ("merle", 1, D.D_MERLE), ("white", 3, D.D_WHITE), ("mask", 1, D.D_MASK)):
            if k == kind:
                base[bit(b)] = region
    elif k == "tabby":
        base[bit(C.M_BELLY)] = 4
        base[bit(C.M_TABBY)] = 1
    elif k == "tuxedo":
        base[bit(C.M_TUX)] = 3
    elif k == "bicolour":
        base[bit(C.M_BICOLOUR)] = 3
    elif k == "calico":
        base[bit(C.M_CALICO_ORANGE)] = 1
        base[bit(C.M_CALICO_BLACK)] = 2
    elif k == "tortie":
        base[bit(C.M_TORTIE)] = 1
    elif k == "point":
        base[bit(C.M_POINT)] = 1
    ramps = [ramp(coat["base"]), ramp(coat.get("pattern", coat["base"])), ramp(coat.get("second", coat["base"])),
             ramp(coat.get("white", WHITE)), ramp(coat.get("belly", coat["base"]))]
    R = np.array(ramps)  # [5 regions][5 shades]
    for i, nm in enumerate(("fur0", "fur1", "fur2", "fur3")):
        m = slot == S[nm]
        out[m, :3] = R[base[m], i + 1]
    m = slot == S["outline"]
    out[m, :3] = R[base[m], 0]
    m = slot == S["crease"]
    out[m, :3] = ((R[base[m], 0] + R[base[m], 1]) // 2)
    fixed = dict(ear0="#b9686c", ear1="#e2999a", nose0="#b25a62", nose1="#e08a8f", pad="#d98a90", whisker="#f4f1ea", pupil="#14121a",
                 glint="#ffffff", mouth="#4a2630", lid="#1d1820", tongue="#ea8893", rim="#ffffff", lens=lens, lensglint="#e8f2ff")
    if getattr(frame, "dog", False):
        fixed.update(nose0="#1b191f", nose1="#3d3944", mouth="#2c1a20", pad="#c9606c")
    for nm, h in fixed.items():
        out[slot == S[nm], :3] = hexrgb(h)
    for nm, e in (("irisL", eyes[0]), ("irisR", eyes[1])):
        q = ramp(e)
        out[slot == S[nm + "0"], :3] = q[2]
        out[slot == S[nm + "1"], :3] = q[4]
    out[slot > 0, 3] = 255
    out[slot == S["whisker"], 3] = 225
    for name in addons:
        a, b = (ramp(h) for h in C.FIXED.get(name, acol))
        l = frame.layers.get(name)
        if l is None:
            continue
        t = dict(a0=a[1], a1=a[3], a2=a[4], b0=b[1], b1=b[3], b2=b[4], aline=a[0], lens=hexrgb(lens), lensglint=hexrgb("#e8f2ff"))
        for nm, col in t.items():
            mm = l == S[nm]
            out[mm, :3] = col
            out[mm, 3] = 255
    return Image.fromarray(out, "RGBA")


def sheet(images, cols, scale=2, bg="#6d8a9c"):
    w, h = images[0].size
    rows = (len(images) + cols - 1) // cols
    im = Image.new("RGBA", (cols * w, rows * h), bg)
    for i, f in enumerate(images):
        im.alpha_composite(f, ((i % cols) * w, (i // cols) * h))
    return im.resize((im.width * scale, im.height * scale), Image.NEAREST)
