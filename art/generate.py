"""Generates the sprite data for the app and the preview images.

  python3 art/generate.py            everything
  python3 art/generate.py --preview  preview images only

Output: src/DeskCompanion.Core/Assets/<set>.bin + .json for each set, props.bin + .json; art/out/*.png, *.gif
"""
import json
import os
import struct
import sys
import zlib
from multiprocessing import Pool
import numpy as np
from PIL import Image, ImageDraw
import catdraw as C
import poses as Q
import preview as P
import props

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "out")
ASSETS = os.path.join(HERE, "..", "src", "DeskCompanion.Core", "Assets")


# set name: (young, dog, ear type)
SETS = {"cat": (False, False, ""), "kitten": (True, False, ""),
        "dog_floppy": (False, True, "floppy"), "dog_pointed": (False, True, "pointed"),
        "puppy_floppy": (True, True, "floppy"), "puppy_pointed": (True, True, "pointed")}


def is_young(name):
    return SETS[name][0]


def age_of(name):
    return "young" if is_young(name) else "adult"


def is_dog(name):
    return SETS[name][1]


def anims(name):
    return Q.animations(is_dog(name))


def render_set(name):
    y, d, e = SETS[name]
    return {n: [Q.render(n, i, y, d, e) for i in range(a[1])] for n, a in anims(name).items()}


def tint(name, frame, coat, addons=()):
    if is_dog(name):
        return P.colour(frame, P.DOG_COATS[coat], eyes=("#8a5a2c", "#8a5a2c"), addons=addons)
    return P.colour(frame, P.COATS[coat], addons=addons)


def check(sets):
    """Every frame: content present, slots valid, nothing touches the frame edge, all add-ons present."""
    bad = []
    for age, frames in sets.items():
        for n, fr in frames.items():
            for i, f in enumerate(fr):
                tag = f"{age}/{n}/{i}"
                if (f.slot > 0).sum() < (20 if n == "peek" else 600):
                    bad.append(tag + " nearly empty")
                if f.slot.max() >= len(C.SLOTS):
                    bad.append(tag + " bad slot")
                planes = {"cat": f.slot, **f.layers}
                for pn, p in planes.items():
                    if p[0].any() or p[-1].any() or p[:, 0].any() or p[:, -1].any():
                        bad.append(f"{tag} {pn} touches the edge")
                for a in C.ADDONS:
                    if a not in f.layers:
                        bad.append(f"{tag} lacks {a}")
                if "head" not in f.anchor:
                    bad.append(tag + " has no head anchor")
    return bad


def export(sets):
    os.makedirs(ASSETS, exist_ok=True)
    for age, frames in sets.items():
        blob, offsets = bytearray(), []
        meta = dict(width=C.W, height=C.H, ground=C.GROUND, slots=C.SLOTS, addons=C.ADDONS, corner=Q.corner_x(is_young(age)), species="dog" if is_dog(age) else "cat", age=age_of(age), offsets=offsets, animations=[])
        for n, fr in frames.items():
            _, cnt, ms, loop = anims(age)[n]
            meta["animations"].append(dict(name=n, frames=cnt, ms=ms, loop=loop, anchors=[dict(
                head=f.anchor["head"], mouth=f.anchor["mouth"], tilt=f.anchor["tilt"]) for f in fr]))
            for f in fr:  # each frame is packed on its own, so the app unpacks only what it shows
                offsets.append(len(blob))
                blob += zlib.compress(b"".join(p.tobytes() for p in [f.slot, f.mark] + [f.layers[a] for a in C.ADDONS]), 9)
        offsets.append(len(blob))
        write(age, blob, meta)
    blob = bytearray()
    meta = dict(props=[], beds=[], bedWidth=props.BED_W, bedHeight=props.BED_H, bedSeat={a: props.bed_seat(a) for a in props.BED_SCALE},
                chute=dict(width=props.CHUTE_W, height=props.CHUTE_H, frames=props.CHUTE_FRAMES, gripY=Q.CHUTE_GRIP[1]))
    for n, (fn, cnt, ms) in props.PROPS.items():
        ims = [fn(i) for i in range(cnt)]
        meta["props"].append(dict(name=n, frames=cnt, ms=ms, width=ims[0].width, height=ims[0].height))
        for im in ims:
            blob += im.tobytes()
    for n, fn in props.BEDS.items():  # for each age two slot planes, back then front
        meta["beds"].append(n)
        for a in ("adult", "young"):
            blob += fn(0, a).tobytes() + fn(1, a).tobytes()
    for i in range(props.CHUTE_FRAMES):  # parachute canopy, slot planes, after the beds
        blob += props.chute_canopy(i).tobytes()
    write("props", zlib.compress(bytes(blob), 9), meta)


def write(name, blob, meta):
    open(os.path.join(ASSETS, name + ".bin"), "wb").write(bytes(blob))
    json.dump(meta, open(os.path.join(ASSETS, name + ".json"), "w"), separators=(",", ":"))
    print(f"{name}: {len(blob) / 1e6:.2f} MB")


def golden(sets):
    """Reference renderings for the tests of the app's compositor: raw RGBA, 160x160."""
    d = os.path.join(HERE, "..", "tests", "DeskCompanion.Core.Tests", "Golden")
    os.makedirs(d, exist_ok=True)
    cases = [("cat", "idle", 0, c, []) for c in P.COATS] + [("dog_floppy", "idle", 0, c, []) for c in P.DOG_COATS]
    cases += [("kitten", "sit", 0, "bicolour", [a]) for a in C.ADDONS] + [("puppy_pointed", "held", 1, "golden", ["sunglasses", "bandana", "tophat"])]
    blob, meta = bytearray(), []
    for s, n, i, c, ad in cases:
        blob += tint(s, sets[s][n][i], c, ad).tobytes()
        meta.append(dict(set=s, animation=n, frame=i, coat=c, addons=ad, dog=is_dog(s)))
    open(os.path.join(d, "golden.bin"), "wb").write(zlib.compress(bytes(blob), 9))
    coats = {k: {"cat": P.COATS, "dog": P.DOG_COATS}[k] for k in ("cat", "dog")}
    json.dump(dict(cases=meta, coats=coats), open(os.path.join(d, "golden.json"), "w"), indent=0)


def gif(path, ims, ms, scale=3, bg="#6d8a9c"):
    fr = []
    for im in ims:
        b = Image.new("RGBA", im.size, bg)
        b.alpha_composite(im)
        fr.append(b.resize((b.width * scale, b.height * scale), Image.NEAREST).convert("RGB"))
    pal = Image.new("RGB", (fr[0].width, fr[0].height * len(fr)))
    for i, f in enumerate(fr):
        pal.paste(f, (0, i * f.height))
    pal = pal.quantize(128)
    fr = [f.quantize(palette=pal, dither=Image.NONE) for f in fr]
    fr[0].save(path, save_all=True, append_images=fr[1:], duration=ms, loop=0)


def label(im, texts, cols, cell):
    d = ImageDraw.Draw(im)
    for i, t in enumerate(texts):
        d.text(((i % cols) * cell[0] + 6, (i // cols) * cell[1] + 4), t, fill="#ffffff")
    return im


def bed_like(sl, cols):
    """Colours a slot plane with the add-on colours, like the app does for beds and the parachute."""
    out = np.zeros(sl.shape + (4,), np.uint8)
    ra, rb = P.ramp(cols[0]), P.ramp(cols[1])
    for nm, col in dict(a0=ra[1], a1=ra[3], a2=ra[4], b0=rb[1], b1=rb[3], b2=rb[4], aline=ra[0]).items():
        out[sl == C.S[nm], :3] = col
        out[sl == C.S[nm], 3] = 255
    return Image.fromarray(out, "RGBA")


def bed_image(name, part, cols, age):
    sl = props.BEDS[name](part, age)
    out = np.zeros(sl.shape + (4,), np.uint8)
    ra, rb = P.ramp(cols[0]), P.ramp(cols[1])
    for nm, col in dict(a0=ra[1], a1=ra[3], a2=ra[4], b0=rb[1], b1=rb[3], b2=rb[4], aline=ra[0]).items():
        out[sl == C.S[nm], :3] = col
        out[sl == C.S[nm], 3] = 255
    return Image.fromarray(out, "RGBA")


BEDCOL = {"cushion": ("#6f86b8", "#efe6d6"), "basket": ("#b98a52", "#c9596b")}


def in_bed(img, bed, age):
    """Cat on a bed standing on the ground line."""
    out = Image.new("RGBA", (C.W, C.H))
    y = C.GROUND - props.BED_H + 1
    out.alpha_composite(bed_image(bed, 0, BEDCOL[bed], age), (0, y))
    out.alpha_composite(img.crop((0, props.bed_seat(age), C.W, C.H)), (0, 0))
    out.alpha_composite(bed_image(bed, 1, BEDCOL[bed], age), (0, y))
    return out


def on_corner(img, kitten=False):
    out = Image.new("RGBA", (C.W, C.H))
    d = ImageDraw.Draw(out)
    d.rectangle((0, C.GROUND + 1, Q.corner_x(kitten), C.H), fill="#e3e6ea", outline="#8a8f98")
    out.alpha_composite(img)
    return out


def on_wall(img):
    out = Image.new("RGBA", (C.W, C.H))
    ImageDraw.Draw(out).rectangle((112, 0, C.W, C.H), fill="#e3e6ea", outline="#8a8f98")
    out.alpha_composite(img)
    return out


GROUPS = {
    "1_moving": ["walk", "run", "turn", "stalk", "wiggle", "pounce", "jump", "fall", "land", "climb"],
    "2_resting": ["idle", "look", "sitdown", "sit", "groom", "washface", "stretch", "yawn", "loaf"],
    "3_going_to_sleep": ["bed_circle", "bed_knead", "bed_flop", "bed_doze", "bed_roll", "wake"],
    "4_sleeping": ["sleep", "sleep_side", "sleep_back", "sleep_loaf"],
    "5_corner": ["corner_sit", "corner_lie", "corner_watch", "corner_sleep"],
    "6_interaction": ["play", "eat", "petted", "speak", "wave", "held", "peek", "liedown"],
    "7_tricks": ["rollover", "scratch", "tap", "chute"],
}


def scene(name, n, im, k=0):
    """Puts the cat or dog where the action happens."""
    if n.startswith("corner"):
        return on_corner(im, is_young(name))
    if n == "climb":
        return on_wall(im)
    if n == "chute":
        out = Image.new("RGBA", (C.W, C.H + 48))
        can = bed_like(props.chute_canopy(min(k // 1, 6) if False else 4), ("#c8324a", "#f2c230"))
        sc = Q.KITTEN_SCALE if is_young(name) else 1
        can = can.resize((round(can.width * sc), round(can.height * sc)), Image.NEAREST)
        grip = C.GROUND + (Q.CHUTE_GRIP[1] - C.GROUND) * sc
        out.alpha_composite(can, (C.W // 2 - can.width // 2, round(48 + grip - can.height + 1)))
        out.alpha_composite(im, (0, 48))
        return out.crop((0, 0, C.W, C.H))  # previews keep the frame size
    if n == "scratch":
        out = Image.new("RGBA", (C.W, C.H))
        s = props.post(0)
        out.alpha_composite(s, (round(C.W / 2 + 32 * (Q.KITTEN_SCALE if is_young(name) else 1)) - 22, C.GROUND + 1 - s.height))
        out.alpha_composite(im)
        return out
    if n.startswith(("bed_", "sleep", "wake")):
        return in_bed(im, "cushion" if k % 2 == 0 else "basket", age_of(name))
    return im


def group_gif(sets, out, items, scale=2, secs=4.8, dt=40):
    """items: (set name, animation)."""
    cols = 3 if len(items) > 4 else 2
    cache, frames = {}, []
    texts = [n + ("" if s in ("cat",) else f" ({s.split('_')[0]})") for s, n in items]
    for t in range(int(secs * 1000 / dt)):
        ims = []
        for k, (s, n) in enumerate(items):
            _, cnt, ms, loop = anims(s)[n]
            tot = cnt if loop else cnt + max(2, int(700 / ms))
            i = min(int(t * dt / ms) % tot, cnt - 1)
            if (k, i) not in cache:
                coats = list(P.DOG_COATS if is_dog(s) else P.COATS)
                cache[k, i] = scene(s, n, tint(s, sets[s][n][i], coats[(k * 5 + 1) % len(coats)], ["bell"] if k % 3 == 1 else []), k)
            ims.append(cache[k, i])
        frames.append(label(P.sheet(ims, cols, scale), texts, cols, (C.W * scale, C.H * scale)))
    gif(os.path.join(OUT, out + ".gif"), frames, dt, 1)


def previews(sets):
    for f in os.listdir(OUT) if os.path.isdir(OUT) else []:
        os.remove(os.path.join(OUT, f))
    os.makedirs(OUT, exist_ok=True)
    for a in sets:
        rows, coats = [], list(P.DOG_COATS if is_dog(a) else P.COATS)
        for k, (n, fr) in enumerate(sets[a].items()):
            cs = [tint(a, f, coats[k % len(coats)]) for f in fr]
            for q in range(0, len(cs), 12):
                rows += (cs[q:q + 12] + [Image.new("RGBA", (C.W, C.H))] * 12)[:12]
        P.sheet(rows, 12, 1).save(os.path.join(OUT, f"frames_{a}.png"))
    for sp, coats, ss in (("cat", P.COATS, ("cat", "kitten")), ("dog", P.DOG_COATS, ("dog_floppy", "puppy_pointed"))):
        ims, names = [], []
        for c in coats:
            for a in ss:
                for n in ("idle", "sit"):
                    ims.append(tint(a, sets[a][n][0], c))
                    names.append(c if (a, n) == (ss[0], "idle") else "")
        label(P.sheet(ims, 8, 2), names, 8, (C.W * 2, C.H * 2)).save(os.path.join(OUT, f"coats_{sp}.png"))
        ims, names = [], []
        for a in C.ADDONS:
            for s, n, i, c in ((ss[0], "idle", 0, list(coats)[0]), (ss[1], "sit", 0, list(coats)[5]), (ss[0], "sleep_side", 0, list(coats)[2])):
                ims.append(tint(s, sets[s][n][i], c, [a]))
                names.append(a if n == "idle" else "")
        label(P.sheet(ims, 6, 2), names, 6, (C.W * 2, C.H * 2)).save(os.path.join(OUT, f"addons_{sp}.png"))
    ims = [tint(s, sets[s][n][1], c) for s, c in (("cat", "grey tabby"), ("kitten", "orange tabby"), ("dog_floppy", "golden"), ("puppy_floppy", "tricolour"), ("dog_pointed", "saddle"), ("puppy_pointed", "red and white")) for n in ("idle", "sit")]
    P.sheet(ims, 4, 3).save(os.path.join(OUT, "species.png"))
    ims = []
    for s, coats in (("cat", P.COATS), ("kitten", P.COATS), ("dog_floppy", P.DOG_COATS), ("puppy_pointed", P.DOG_COATS)):
        for k, n in enumerate(("sleep", "sleep_side", "sleep_back", "corner_sit", "corner_lie", "corner_sleep")):
            ims.append(scene(s, n, tint(s, sets[s][n][1], list(coats)[(k * 2 + 1) % len(coats)]), k))
    P.sheet(ims, 6, 2).save(os.path.join(OUT, "beds_corners.png"))
    for who, alt in (("cat", "cat"), ("dog_floppy", "dog_pointed")):
        for g, names in GROUPS.items():
            group_gif(sets, f"{who.split('_')[0]}_{g}", [(who if k % 2 == 0 else alt, n) for k, n in enumerate(names)], secs=8 if g.startswith("3") else 4.8)
    group_gif(sets, "kitten", [("kitten", n) for n in ("walk", "turn", "pounce", "bed_circle", "bed_flop", "sleep", "corner_sit", "corner_lie", "corner_sleep")], secs=8)
    group_gif(sets, "puppy", [(("puppy_floppy", "puppy_pointed")[k % 2], n) for k, n in enumerate(("walk", "run", "wiggle", "washface", "bed_knead", "sleep_side", "petted", "corner_lie", "wake"))], secs=6)


if __name__ == "__main__":
    with Pool() as pool:
        sets = dict(zip(SETS, pool.map(render_set, SETS)))
    bad = check(sets)
    for b in bad:
        print("PROBLEM", b)
    previews(sets)
    if "--preview" not in sys.argv:
        export(sets)
        golden(sets)
    sys.exit(1 if bad else 0)
