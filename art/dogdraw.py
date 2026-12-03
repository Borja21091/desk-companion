"""Dog head and dog markings. Dogs reuse the eight marking bits with their own meaning (D_*)."""
import catdraw as C
from catdraw import *

D_BRINDLE, D_WHITE, D_BICOLOUR, D_SPOTS, D_SADDLE, D_MERLE, D_MASK, D_LIGHT = (1 << i for i in range(8))


def dots(a, b, seed, cell=8.5, density=.62):
    """Round spots of different sizes; a and b are in pixels along the body part."""
    rng = np.random.RandomState(seed + 70)
    jx, jy, rad, on = rng.rand(16, 16), rng.rand(16, 16), rng.rand(16, 16), rng.rand(16, 16)
    out = np.zeros(a.shape, bool)
    ia, ib = np.floor(a / cell).astype(int), np.floor(b / cell).astype(int)
    for di in (-1, 0, 1):
        for dj in (-1, 0, 1):
            i, j = (ia + di) % 16, (ib + dj) % 16
            cx, cy = (ia + di + .2 + .6 * jx[i, j]) * cell, (ib + dj + .2 + .6 * jy[i, j]) * cell
            out |= (np.hypot(a - cx, b - cy) < 1.5 + 2.3 * rad[i, j]) & (on[i, j] < density)
    return out


def merle(u, v, seed):
    return noise(u * 6, v * 3, seed + 50) * .6 + noise(u * 17, v * 9, seed + 51) * .4 > 0.54


def limb_marks(t, root, seed):
    mk = np.zeros((H, W), np.uint8)
    wob = noise(XX / 5, YY / 5, seed) * 1.2
    mk[np.sin(t * 30 + XX * .5 + wob * 2) > 0.5] |= D_BRINDLE
    mk[t > 0.62 + 0.1 * (wob - .6)] |= D_WHITE
    mk[t > 0.25 + 0.1 * (wob - .6)] |= D_BICOLOUR
    mk[t > 0.48 + 0.08 * (wob - .6)] |= D_LIGHT
    mk[dots(XX - root[0], t * 30, seed, 8, .6)] |= D_SPOTS
    mk[merle((XX - root[0]) / 40, t, seed)] |= D_MERLE
    return mk


def body_marks(u, v, front):
    mk = np.zeros((H, W), np.uint8)
    wob = noise(u * 4, v * 3, 11) * 1.8
    mk[(np.sin(u * 34 + wob * 2 + v * 2.2) > 0.45) & (np.abs(v) < .8)] |= D_BRINDLE
    if front:
        av = np.abs(v)
        mk[(av < .55) & (u > .25)] |= D_WHITE
        mk[av < .85] |= D_BICOLOUR
        mk[(av < .5)] |= D_LIGHT
        mk[av > .8] |= D_SADDLE
    else:
        mk[(v > 0.55 + 0.12 * (wob - .9)) | ((u > 0.92) & (v > -0.1 + 0.2 * (wob - .9)))] |= D_WHITE
        mk[(v > 0.15 + 0.3 * (wob - .9)) | (u > 0.86 + 0.1 * (wob - .9))] |= D_BICOLOUR
        mk[(v > 0.62) | ((u > 1.02) & (v > .15))] |= D_LIGHT
        mk[(v < 0.12 + 0.22 * (wob - .9)) & (u < 0.95 + .1 * (wob - .9))] |= D_SADDLE
    mk[dots(u * 37, v * 15, 3)] |= D_SPOTS
    mk[merle(u, v, 4)] |= D_MERLE
    return mk


def tail_marks(t, seed):
    mk = np.zeros((H, W), np.uint8)
    mk[np.sin(t * 26) > .4] |= D_BRINDLE
    mk[t > .62] |= D_WHITE | D_BICOLOUR
    mk[t < .62] |= D_SADDLE
    mk[(t > .3) & (t < .42)] |= D_SPOTS
    mk[np.sin(t * 15) > .2] |= D_MERLE
    return mk


def draw_head(c, x, y, tilt=0.0, yaw=0.25, eyes="open", look=(0, 0), mouth="closed", ears=0.0, kitten=False, scale=1.0,
              pitch=0.0, back=False, ear_type="floppy", flap=0.0):
    """Same parameters as the cat head. flap: -1..1 moves hanging ears out (+) or in (-)."""
    ca, sa = np.cos(tilt), np.sin(tilt)
    X = (ca * (XX - x) + sa * (YY - y)) / scale
    Y = (-sa * (XX - x) + ca * (YY - y)) / scale
    fx, fy = yaw * 5.5, pitch * 5
    lw = max(1.0, 1.0 / (scale * C.K["s"]))
    U, V = X - fx, Y - fy
    long = 1.6 if ear_type == "pointed" and not kitten else 0.0
    au = np.abs(U)

    def ear_marks(side):
        mk = np.full((H, W), D_MASK | D_SADDLE * (ear_type == "pointed"), np.uint8)
        mk[np.sin(Y * 1.1) > .4] |= D_BRINDLE
        mk[merle(X / 30, Y / 30, 7)] |= D_MERLE
        if side < 0 or ear_type == "floppy":
            mk[:] |= D_SPOTS
        return mk

    def pointed(side):
        ex = side * 11.0 + fx * .4
        tip = (ex + side * (3.5 + ears * 6), -28 + abs(ears) * 8 + (3 if kitten else 0))
        sd = polygon([(ex - side * 7.2, -12), tip, (ex + side * 7.4, -5)], X, Y) - 2.2
        c.fur(sd, shade(sd, 6), ear_marks(side), crease=Y < -15)
        if not back:
            inn = polygon([(ex - side * 3.4, -11), (tip[0], tip[1] + 6), (ex + side * 4, -8)], X, Y)
            c.put(inn < 0, np.where(X * side > ex * side + 1.5, S["ear1"], S["ear0"]).astype(np.uint8))

    def floppy(side):
        out = flap * side * 6 + ears * side * 2
        rise = -abs(flap) * 5
        big = 1.1 if kitten else 1.0
        p0 = (side * 12.5 + fx * .4, -13.5)
        p1 = (side * 18.5 + fx * .3 + out * .5, -8 + rise * .6)
        p2 = (side * 19.0 + fx * .2 + out, 2.5 * big + rise)
        p3 = (side * 16.5 + fx * .2 + out * 1.2, 9.5 * big + rise * 1.6)
        sd = np.full((H, W), 1e9)
        pts = spline([p0, p1, p2, p3], 12)
        rr = np.interp(np.linspace(0, 1, 12), [0, .4, .75, 1], [3.6, 5.0, 5.8, 4.6])
        for q in range(11):
            sd = np.minimum(sd, capsule(pts[q], pts[q + 1], rr[q], rr[q + 1], X, Y)[0])
        c.fur(sd * scale, shade(sd, 6), ear_marks(side))

    if ear_type == "pointed":
        pointed(1)
        pointed(-1)
    # skull
    sd = ellipse(0, -3, 17.0, 15.0, 0, X, Y)
    for side in (1, -1):
        sd = smin(sd, ellipse(side * 8 + fx * .3, 4, 10.5 if not kitten else 11.2, 10, 0, X, Y), 5)
    sd = smin(sd, ellipse(fx * 1.25, 9 + long + fy * .5, 10 - long * .3, 9 + long * .5, 0, X, Y), 4) * scale
    mk = np.zeros((H, W), np.uint8)
    mk[(np.sin(V * .9 + au * .55) > .5) & (V < 6)] |= D_BRINDLE
    muzzle = ellipse(fx * .35, 9.5, 11.0, 8.4, 0, U, V)
    mk[(muzzle < 0) | (au < 1.4 + np.clip(-V - 2, 0, 20) * .05 + np.clip(V + 2, 0, 9) * .5)] |= D_WHITE
    mk[(muzzle < 1) | (au < 3.2 + np.clip(V + 12, 0, 30) * .12)] |= D_BICOLOUR
    mk[(muzzle < .5) | (np.abs(U) < 13) & (V > 2 + np.abs(U) * .15) & (muzzle < 2)] |= D_MASK
    mk[(muzzle < -.5) | (np.hypot(au - 6.6, V + 8.6) < 2.2)] |= D_LIGHT
    mk[(dots(X, Y, 9, 9, .55) & (V < 3) & (muzzle > 1)) | (ellipse(-8, -4, 8, 9, 0, U, V) < 0)] |= D_SPOTS
    mk[merle(X / 36, Y / 36, 8)] |= D_MERLE
    c.fur(sd, shade(sd, 16, 0, .04), mk, crease=YY > y + 2)
    hm = sd < -0.5
    if back:
        bm = np.zeros((H, W), np.uint8)
        bm[np.sin(X * .8 + Y * .3) > .5] |= D_BRINDLE
        bm[merle(X / 36, Y / 36, 8)] |= D_MERLE
        bm[dots(X, Y, 12, 9)] |= D_SPOTS
        bm[Y > 10] |= D_WHITE | D_BICOLOUR
        bm[Y < 12] |= D_SADDLE
        f = (sd < 0) & (c.slot >= S["fur0"]) & (c.slot <= S["fur3"])
        c.mark[f] = bm[f]
    else:
        # muzzle as its own volume
        m2 = ellipse(fx * .35, 9.0 + long, 10.2 - long * .6, 7.8 + long * .5, 0, U, V) * scale
        sh = np.clip(shade(m2, 9, 0, .06), 1, 3)
        msk = (m2 < 0) & hm
        c.slot[msk] = (S["fur0"] + sh)[msk]
        rim = msk & ~erode(m2 < 0) & (V < 5)
        c.slot[rim & (au > 6)] = S["fur1"]
        # eyes
        EY = -3.2 if not kitten else -1.8
        for side, nm in ((-1, "L"), (1, "R")):
            sq = 1.0 - 0.20 * yaw * side if yaw * side > 0 else 1.0
            u, v = (U - side * 7.4) / sq, V - EY
            if eyes in ("closed", "happy"):
                s = 1 if eyes == "closed" else -1
                c.put((np.abs(v - s * (1.8 - u * u * 0.11)) < 0.9 * lw) & (np.abs(u) < 4.4) & hm, "lid")
                continue
            r0 = {"open": 4.5, "wide": 5.2, "half": 4.5, "sly": 4.5}[eyes] * (1.15 if kitten else 1)
            e = ellipse(0, 0, r0 * .96, r0, 0, u, v)
            cut = {"half": -0.6, "sly": -1.4}.get(eyes, -99)
            op = (e < 0) & (v > cut) & hm
            c.put((e < 1.0) & (v > cut - 1.1) & hm, "lid")
            c.put(op, np.where(v > 0.6, S["iris" + nm + "1"], S["iris" + nm + "0"]).astype(np.uint8))
            lx, ly = look
            c.put((np.hypot(u - lx * 1.1, v - ly) < r0 * .62) & op, "pupil")
            c.put((np.abs(u + 1.3 - lx) < 1.05 * lw) & (np.abs(v + 1.6 - ly) < 1.05 * lw) & op, "glint")
        # mouth
        MX = fx * .35
        uu = U - MX
        jaw = {"closed": 0, "lick": 1.5, "pant": 3.0, "open": 4.5, "meow": 5.0}[mouth]
        if jaw > 0:
            j = ellipse(0, 15.5 + jaw * .5, 6.2, 3.4 + jaw * .55, 0, uu, V) * scale
            under = np.zeros((H, W), np.uint8) | np.uint8(D_WHITE | D_BICOLOUR | D_LIGHT)
            lower = (j < 0) & (V > 13.5)
            c.put(lower, np.full((H, W), S["fur1"], np.uint8), under)
            mo = ellipse(0, 14.8 + jaw * .35, 5.0, 2.0 + jaw * .45, 0, uu, V)
            c.put((mo < 0) & (V > 13.0), "mouth")
            tl = {"lick": 2, "pant": 5.5, "open": 2, "meow": 1.0}[mouth]
            tg, _ = capsule((1.0, 15.5), (1.4, 15.8 + tl), 2.7, 2.5, uu, V)
            c.put((tg < 0) & (V > 14.0), "tongue")
            c.put((np.abs(uu - 1.1) < .5 * lw) & (tg < -1) & (V > 15), "pad")
        stem = (np.abs(uu) < 0.6 * lw) & (V > 7.5) & (V < 12.5)
        for side in (-1, 1):
            stem |= (np.abs(np.hypot(uu - side * 3.9, V - 11.2) - 3.8) < 0.65 * lw) & (V > 11.6)
        c.put(stem & ((m2 < 1.0) | hm), "mouth")
        nose = ellipse(0, 4.6, 4.7, 3.4, 0, uu, V)
        c.put((nose < 0) & hm, np.where(V > 4.4, S["nose0"], S["nose1"]).astype(np.uint8))
        c.put((np.abs(uu + 1.4) < 1.2 * lw) & (np.abs(V - 2.9) < .6 * lw) & hm, "glint")
        for side in (-1, 1):
            for du, dv in ((5.0, 9.6), (7.0, 11.0)):
                c.put((np.abs(uu - side * du) < .55 * lw) & (np.abs(V - dv) < .55 * lw) & hm, "crease")
    if ear_type == "floppy":
        order = (1, -1) if yaw >= 0 else (-1, 1)
        for side in order:
            floppy(side)
    head_addons(c, X, Y, U, V, fx, yaw, sd, -3.0 if not kitten else -1.6, lw)
    if back:
        for nm in ("glasses", "sunglasses"):
            c.layers[nm][:] = 0
    return dict(x=x, y=y, tilt=tilt, mouth=(x + (fx * 1.3 * ca - (13 + fy) * sa) * scale, y + (fx * 1.3 * sa + (13 + fy) * ca) * scale))
