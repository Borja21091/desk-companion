"""Every animation as a function of phase. All frames face right; the app mirrors them."""
from catdraw import *

PI = np.pi
sin, cos = np.sin, np.cos
KITTEN_SCALE = 0.68


def paw_bits():
    """Markings of a paw: dark points on cats, light feet on dogs."""
    return M_TUX | M_BICOLOUR | (M_BELLY if K["dog"] else M_POINT)


class Ctx:
    """Draws an adult or young cat or dog. Young ones are smaller, with a bigger head, shorter tail and rounder body."""

    def __init__(self, kitten=False, dog=False, ears="floppy"):
        self.kitten, self.dog, self.ears = kitten, dog, ears
        self.b = 1.05 if kitten else 1.0
        self.hs = 1.24 if kitten else 1.0
        self.flap = 0.0          # dog ears
        self.wag = 0.0           # dog tail
        K["dog"] = dog
        set_scale(KITTEN_SCALE if kitten else 1.0)
        self.anchor = {}

    def body(self, c, blobs, axis, **k):
        blobs = [(x, y, r * self.b) for x, y, r in blobs]
        return draw_body(c, blobs, axis, **k)

    def leg(self, c, root, foot, bend=0, **k):
        return draw_leg(c, root, foot, bend, r=self.b, L=1.14 if self.dog else 1.0, **k)

    def limb(self, c, pts, radii, *a, **k):
        return limb(c, pts, radii, *a, r=self.b, **k)

    def tail(self, c, pts, r0=5.0, r1=3.6, **k):
        if self.kitten or self.dog:
            p0 = np.array(pts[0], float)
            low = max(y for _, y in pts)
            pts = [tuple(p0 + (np.array(p, float) - p0) * (.74 if self.kitten else .78)) for p in pts]
            if low > GROUND - 8:  # tails that lie on the ground stay on it
                d = low - max(y for _, y in pts)
                pts = [(x, y + d * min(1, i)) for i, (x, y) in enumerate(pts)]
            if self.kitten and not self.dog:
                r1 *= .72
            if self.dog:
                r0, r1 = r0 * .92, r1 * .95
                pts = [(x + self.wag * 2.6 * j, y - abs(self.wag) * .4 * j) for j, (x, y) in enumerate(pts)]
        draw_tail(c, pts, r0=r0, r1=r1, **k)

    def head(self, c, x, y, scale=1.0, lift=4.0, **k):
        if self.kitten:
            x, y = x + 1, y - lift
        if self.dog:
            import dogdraw
            h = dogdraw.draw_head(c, x, y, kitten=self.kitten, scale=scale * self.hs, ear_type=self.ears, flap=k.pop("flap", self.flap), **k)
        else:
            h = draw_head(c, x, y, kitten=self.kitten, scale=scale * self.hs, **k)
        self.anchor.update(head=[int(round(v)) for v in to_pixel(x, y)], tilt=round(float(k.get("tilt", 0)), 3),
                           mouth=[int(round(v)) for v in to_pixel(*h["mouth"])])

    def neck(self, c, mask, p, deg, half=14.0):
        draw_neck_addons(c, mask, p, np.radians(deg), half)


def four(k, hip, chest, head, legs, tail, dy=0, neck_deg=-58, mid=None, headkw=None, neck_off=(8, -7), gz=0):
    """Four-legged side view. legs: far rear, far front, near rear, near front as (x, y) paws."""
    c = Canvas()
    hx, hy = hip
    cx, cy = chest
    m = mid or ((hx + cx) / 2, (hy + cy) / 2 + 2)
    rad = (14.5, 15, 13, 11)
    if k.dog:  # longer legs, deep chest, narrow waist, higher head
        hy, cy, m = hy - 5, cy - 5, (m[0], m[1] - 7)
        tail = [(x, y - 6) for x, y in tail]
        head = (head[0] + 1, head[1] - 8)
        rad = (13.5, 16, 11.5, 11)
    k.tail(c, tail)
    k.leg(c, (hx + 5, hy + 7), legs[0], -.9, dim=1, rear=True, seed=2)
    k.leg(c, (cx + 7, cy + 7), legs[1], .4, dim=1, seed=4)
    nk = (cx + neck_off[0], cy + neck_off[1])
    sd = k.body(c, [(hx, hy, rad[0]), (cx, cy, rad[1]), (m[0], m[1], rad[2]), (nk[0], nk[1], rad[3])], ((hx, hy + 1), (cx + 2, cy), 15))
    k.leg(c, (hx - 2, hy + 6), legs[2], -.9, rear=True, seed=1)
    k.leg(c, (cx + 1, cy + 8), legs[3], .4, seed=3)
    k.neck(c, sd < 0, (nk[0], nk[1] + 2), neck_deg)
    k.head(c, *head, **(headkw or {}))
    return c.finish(floor=True)


def base_tail(sway=0.0, up=0.0, dy=0.0):
    """dy lowers the root with the hips; the tip follows by half."""
    h = dy * .5
    return [(48, 84 + dy), (36, 82 + dy - up), (28 + sway * 2, 68 + dy * .8), (32 + sway * 5, 50 + h - up), (27 + sway * 9, 40 + h - up)]


G = GROUND


def idle(k, i, n):
    p = 2 * PI * i / n
    b = round(0.8 * sin(p))
    eyes = {5: "closed"}.get(i, "open")
    return four(k, (59, 88 + b * .5), (96, 87 + b), (114, 63 + b), [(67, G - 2), (109, G - 2), (54, G), (97, G)],
                base_tail(.5 * sin(p), b), headkw=dict(eyes=eyes))


def lookaround(k, i, n):
    yaw = [.25, 0, -.35, -.6, -.6, -.2, .2, .5, .6, .4][i]
    eyes = "closed" if i in (2, 8) else "open"
    return four(k, (59, 88), (96, 87), (114 + yaw * 2, 63 - (i in (3, 4, 7, 8))), [(67, G - 2), (109, G - 2), (54, G), (97, G)],
                base_tail(.5 * sin(i)), headkw=dict(yaw=yaw, eyes=eyes, look=(np.sign(yaw) * .5, -.3), ears=.0))


def step(p, amp, lift, duty=.6):
    """Paw path: stance moves backwards on the ground, swing lifts early and reaches forwards."""
    q = (p / (2 * PI)) % 1
    if q < duty:
        return amp * (1 - 2 * q / duty), 0
    q = (q - duty) / (1 - duty)
    e = q * q * (3 - 2 * q)
    return amp * (-1 + 2 * e), -lift * sin(PI * q ** .8)


def walk(k, i, n):
    p = 2 * PI * i / n
    f = lambda x, y, ph, a, l: (lambda s: (x + s[0], y + s[1]))(step(p + ph * 2 * PI, a, l))
    legs = [f(64, G - 2, .5, 11, 7), f(107, G - 2, .75, 10, 8), f(56, G, 0, 11, 7), f(99, G, .25, 10, 8)]
    hb, cb = 1.4 * sin(2 * p + .6), 1.4 * sin(2 * p - .9)
    return four(k, (59, 88 + hb), (96, 87 + cb), (114 + .8 * cos(2 * p), 64 + 1.2 * sin(2 * p - 1.7)), legs,
                [(48, 84 + hb), (36, 80), (27 + sin(p), 68), (25 + 3 * sin(p - .6), 52), (19 + 6 * sin(p - 1.2), 43)],
                mid=(77, 90 + .8 * sin(2 * p + 2.5)), headkw=dict(tilt=.05 * sin(2 * p - 1)))


def run(k, i, n):
    """Gallop: hind pair pushes, body stretches, front pair lands, body gathers."""
    p = 2 * PI * i / n
    ext = cos(p)                       # +1 stretched, -1 gathered
    rise = -5 + 3.5 * cos(2 * p + .4)
    tilt = 4 * sin(p)
    hip = (60 - 4 * ext, 89 + rise + tilt)
    chest = (95 + 5 * ext, 88 + rise - tilt)

    def paw(x, y, ph, amp):
        sx, sy = step(p + ph * 2 * PI, amp, 15, .38)
        return (x + sx, min(G, y + sy))
    legs = [paw(64, G - 2, .62, 21), paw(106, G - 2, .12, 22), paw(57, G, .70, 21), paw(99, G, .04, 22)]
    return four(k, hip, chest, (chest[0] + 19, chest[1] - 18 + 1.5 * sin(p)), legs,
                [(hip[0] - 12, hip[1] - 4), (hip[0] - 23, hip[1] - 9), (26, 74 + rise - 5 * sin(p)), (15, 68 + rise + 7 * sin(p - .7))],
                headkw=dict(tilt=.07 * sin(p), ears=.35, look=(.5, 0)), mid=((hip[0] + chest[0]) / 2, (hip[1] + chest[1]) / 2 + 1 - 5 * max(0, -ext)))


def sit_base(k, b=0.0, head=(98, 60), headkw=None, tail=None, paw=None, lean=0, far_paw=None, tail_front=True):
    c = Canvas()
    tail = tail or [(56, 110), (46, 115), (38, 112), (34, 104)]
    if not tail_front:
        k.tail(c, tail)
    k.leg(c, (95 + lean, 92), far_paw or (100, G - 2), .25, dim=1, seed=4)
    sd = k.body(c, [(68, 103, 15.5), (89 + lean, 84 + b, 14), (77 + lean * .5, 93 + b, 14), (95 + lean, 76 + b, 11.5)],
                ((66, 106), (93 + lean, 80 + b), 15))
    # haunch and rear paw
    foot = ellipse(80, G - 4.2, 10, 4.6)
    hs = smin(ellipse(68, 106, 14.5 * k.b, 13.2, -.3), foot, 3)
    mk = body_marks((66, 106), (93, 80), 15)
    mk &= np.uint8(255 - M_BELLY)
    mk[foot < 1] |= paw_bits()
    c.fur(hs, shade(hs, 13, 0, .03), mk, crease=(XX > 66))
    for tx in (84, 87.5):
        toe(c, tx, G - 2.6, hs < -.5)
    k.leg(c, (91 + lean, 93 + b), paw or (93, G), .25 if paw is None else .6, seed=3)
    if tail_front:
        k.tail(c, tail)
    k.neck(c, sd < 0, (95 + lean, 80 + b), -78)
    k.head(c, head[0] + lean, head[1] + b - (3 if k.dog else 0), **(headkw or {}))
    return c.finish(floor=True)


def sit(k, i, n):
    p = 2 * PI * i / n
    b = round(.8 * sin(p))
    flick = 5 * max(0, sin(p * 2))
    return sit_base(k, b, headkw=dict(eyes="closed" if i == 4 else "open"),
                    tail=[(56, 110), (46, 115), (38, 111 - flick * .4), (33 - flick * .4, 103 - flick)])


def sitdown(k, i, n):
    if i == n - 1:
        return sit_base(k)
    q = (i + 1) / n
    return four(k, (60 + 6 * q, 88 + 12 * q), (96 - 4 * q, 87 - 1 * q), (114 - 12 * q, 63 - 2 * q),
                [(67 + 6 * q, G - 2), (107 - 4 * q, G - 2), (56 + 14 * q, G), (96 - 2 * q, G)],
                [(48 + 6 * q, 86 + 18 * q), (38, 84 + 24 * q), (30, 72 + 34 * q), (30, 58 + 42 * q)])


def groom(k, i, n):
    p = 2 * PI * i / n
    up = 2.2 * sin(p)
    return sit_base(k, 0, head=(101, 64 + up), paw=(112, 88 - up),
                    headkw=dict(tilt=.22 + .05 * sin(p), eyes="closed", mouth="lick" if sin(p) < .4 else "closed", pitch=.25, yaw=.35))


def washface(k, i, n):
    p = 2 * PI * i / n
    x, y = 112 + 2 * cos(p), 72 + 9 * sin(p)
    c = sit_base(k, 0, head=(99, 62), headkw=dict(tilt=.18 + .04 * sin(p), eyes="closed", yaw=.3))
    # raised paw in front of the cheek
    sd, t = capsule((97, 93), (x, y + 6), 6.2, 5.2)
    sd = smin(sd, ellipse(x, y + 2, 5.6, 6.4), 3)
    mk = np.zeros((H, W), np.uint8)
    mk[sin(t * 14) > .4] |= M_TABBY
    mk[t > .75] |= M_TUX
    mk[t > .3] |= M_BICOLOUR | M_POINT
    c.fur(sd, shade(sd, 8), mk)
    return c.finish()


def stretch(k, i, n):
    q = [0, .4, .8, 1, 1, 1, .6, .2][i]
    shake = [0, 0, 0, .6, -.6, .6, 0, 0][i]
    head = (114 + 2 * q, 63 + 26 * q)
    return four(k, (59 - 2 * q, 88 - 4 * q), (96 - 2 * q, 87 + 13 * q), head,
                [(64, G - 2), (109 + 20 * q, G - 2), (52, G), (97 + 24 * q, G)],
                base_tail(shake + .4 * q, 6 * q), neck_deg=-58 + 25 * q, neck_off=(8, -7 + 2 * q), mid=(77 - 2 * q, 90 + 2 * q),
                headkw=dict(eyes="closed" if q > .7 else "half" if q > .3 else "open", mouth="open" if q == 1 else "closed",
                            tilt=-.1 * q, ears=.5 * q))


def yawn(k, i, n):
    q = [0, .4, .8, 1, 1, .6, .2][i]
    return sit_base(k, 0, head=(98, 60 - 2 * q), headkw=dict(tilt=-.16 * q, eyes="closed" if q > .3 else "half", ears=.5 * q,
                                                            mouth="open" if q < .9 and q > .3 else "lick" if q == 1 else "closed", pitch=-.25 * q))


def loaf_base(k, b, headkw, head=(102, 84)):
    if k.dog:
        import poses_dog
        return poses_dog.sphinx(k, b, headkw, head)
    c = Canvas()
    sd = ellipse(76, 103 + b * .4, 35 * k.b ** .5, 17.5 - b * .5)
    sd = smin(sd, circle(96, 99 + b * .5, 15 * k.b), 10)
    sd = np.maximum(sd, YY - G - 1)
    c.fur(sd, shade(sd, 15), body_marks((52, 103), (101, 100), 17))
    hs = np.maximum(ellipse(57, 107, 15.5, 13.5), YY - G - 1)
    c.fur(hs, shade(hs, 12, 0, .03), body_marks((52, 103), (101, 100), 17), crease=(XX > 58))
    k.tail(c, [(43, 111), (38, 115), (52, 116.5), (70, 115.5), (84, 116)], r0=4.4, r1=3.2)
    ch = ellipse(104, G - 4.2, 9, 4.4)
    mk = body_marks((52, 103), (101, 100), 17) | np.uint8(paw_bits())
    mk &= np.uint8(255 - M_BELLY - M_TABBY)
    c.fur(ch, shade(ch, 7), mk)
    for tx in (108, 111):
        toe(c, tx, G - 2.8, ch < -.5)
    k.neck(c, sd < 0, (101, 99 + b), -85, 15)
    k.head(c, head[0], head[1] + b, **headkw)
    return c.finish(floor=True)


def loaf(k, i, n):
    p = 2 * PI * i / n
    return loaf_base(k, round(sin(p)), dict(eyes="closed" if i in (3, 4) else "half", yaw=.2))


def liedown(k, i, n):
    q = [.35, .7, 1][min(i, 2)]
    if i == n - 1:
        return loaf_base(k, 0, dict(eyes="open"))
    return sit_base(k, 3 + 9 * q, head=(99 + 2 * q, 60 + 6 * q), headkw=dict(eyes="half"))


def jump(k, i, n):
    q = i / (n - 1)
    if i < 2:  # crouch
        d = [5, 9][i]
        return four(k, (58, 91 + d), (93, 90 + d), (111, 70 + d), [(67, G - 2), (106, G - 2), (56, G), (95, G)], base_tail(-.4, 0, d),
                    headkw=dict(tilt=-.12, pitch=-.4, look=(.3, -.7)))
    r = (i - 1) / (n - 2)
    return four(k, (60 - 2 * r, 92 - 4 * r), (95, 78 - 2 * r), (113, 57), [(44 - 4 * r, G - 4 - 4 * r), (119, 93 - 4 * r), (40 - 6 * r, G - 6 * r), (117, 98 - 6 * r)],
                [(48, 92), (36, 96), (26, 100), (17, 96)], headkw=dict(tilt=-.2, pitch=-.3, look=(.4, -.7), ears=.2))


def fall(k, i, n):
    s = sin(2 * PI * i / n)
    return four(k, (59, 82), (95, 86), (113, 68), [(62 + s, 110), (115 + s, 113), (48 - s, 111), (107 - s, 115)],
                [(48, 76), (38, 64), (36 + 4 * s, 48), (30 + 6 * s, 36)], headkw=dict(tilt=.12, eyes="wide", pitch=.25, look=(.2, .6)))


def land(k, i, n):
    d = [9, 12, 6, 2][i]
    return four(k, (59, 88 + d), (95, 87 + d), (113, 65 + d), [(68, G - 2), (109, G - 2), (54, G), (98, G)], base_tail(.3, 0, d),
                headkw=dict(eyes="closed" if i < 2 else "open", tilt=.05, ears=.3))


def climb(k, i, n):
    """Climbing a wall on the right side; the wall is at x = 112."""
    p = 2 * PI * i / n
    c = Canvas()
    a, sway = sin(p), 1.5 * sin(p)
    lift = lambda ph: 3.5 * max(0, cos(p + ph))          # moving paws leave the wall
    k.tail(c, [(72, 108), (62, 113), (56 + 3 * sin(p - .5), 106), (50 + 6 * sin(p - 1), 94)])

    def front(x, y, py, ph, **kw):
        px = 108 - lift(ph)
        k.limb(c, [(x, y), (x + 5, y + 5 + (py - y) * .25), (px - 6, py + 5), (px, py)], (7.4, 6, 4.8, 4.4), paw_ang=-1.15 + .1 * lift(ph), **kw)

    def rear(x, y, py, ph, **kw):
        px = 108 - lift(ph)
        k.limb(c, [(x, y), (x + 13, y - 5 + (py - y) * .35), (px - 9, py + 1 + (py - y) * .1), (px, py)], (9.4, 8, 5, 4.4), paw_ang=-.95 + .1 * lift(ph), **kw)
    front(95, 70, 51 - 8 * a, 0, dim=1, seed=4)
    rear(90, 102, 101 + 7 * a, PI, dim=1, seed=2)
    sd = k.body(c, [(84 - sway, 99, 14.5), (89 + sway, 68, 15), (85, 84, 13.5), (88 + sway, 59, 11)], ((84, 102), (89, 64), 15))
    front(91 + sway, 73, 60 + 8 * a, PI, seed=3)
    rear(85 - sway, 103, 109 - 7 * a, 0, seed=1)
    k.neck(c, sd < 0, (88 + sway, 61), -88)
    k.head(c, 88 + sway, 46, tilt=-.10 + .05 * a, pitch=-.45, yaw=.45, look=(.3, -.6))
    return c.finish()


def stalk(k, i, n):
    p = 2 * PI * i / n
    f = lambda x, y, ph: (lambda s: (x + s[0], y + s[1]))(step(p + ph, 5, 3))
    w = 1.2 * sin(2 * p)
    return four(k, (58, 97 - w), (96, 101), (116, 90), [f(66, G - 2, PI), f(112, G - 2, PI * .5), f(55, G, 0), f(103, G, PI * 1.5)],
                [(47, 98), (36, 104), (24, 106), (14, 103 + 3 * sin(p))], neck_deg=-30, neck_off=(9, -3),
                headkw=dict(eyes="wide", tilt=.04, pitch=.1, look=(.4, 0), ears=.25))


def wiggle(k, i, n):
    s = [-1, 1][i % 2]
    return four(k, (58 + s * 1.6, 94), (96, 103), (116, 91), [(66, G - 2), (112, G - 2), (54, G), (104, G)],
                [(47 + s, 92), (36, 92), (26 + 3 * s, 86), (18 + 6 * s, 78)], neck_deg=-30, neck_off=(9, -3),
                headkw=dict(eyes="wide", pitch=.1, look=(.4, 0), ears=.2))


def pounce(k, i, n):
    if i == 0:
        return four(k, (56, 98), (92, 98), (111, 80), [(66, G - 2), (106, G - 2), (54, G), (96, G)], base_tail(-.6, 0, 12), headkw=dict(eyes="wide", look=(.4, 0)))
    if i < 4:
        r = (i - 1) / 2
        return four(k, (58, 86 - 8 * sin(r * PI)), (96, 80 + 10 * r), (116, 62 + 16 * r),
                    [(44 + 8 * r, G - 8), (122, 92 + 18 * r), (38 + 10 * r, G - 6), (124, 98 + 18 * r)],
                    [(46, 82), (35, 78), (25, 70), (18, 60)], headkw=dict(eyes="wide", tilt=.1 + .1 * r, pitch=.2, look=(.3, .4)))
    return four(k, (60, 92), (97, 99), (117, 84), [(66, G - 2), (117, G - 2), (54, G), (113, G)], base_tail(.6), headkw=dict(eyes="sly", tilt=.1, pitch=.3, look=(.2, .5)))


def play(k, i, n):
    p = 2 * PI * i / n
    paw = (116 + 5 * cos(p), 96 + 12 * sin(p))
    return sit_base(k, 0, head=(99 + sin(p), 63 + sin(p)), paw=paw,
                    headkw=dict(eyes="wide", tilt=.1 + .06 * sin(p), yaw=.45, pitch=.25, look=(.5, .5)),
                    tail=[(56, 110), (46, 115), (37, 110), (32 + 5 * sin(p), 100)])


def eat(k, i, n):
    b = [0, 2, 3, 1, 2, 3][i]
    return four(k, (58, 90), (94, 96), (114, 93 + b * .7), [(66, G - 2), (108, G - 2), (54, G), (97, G)],
                [(47, 88), (37, 94), (28, 100), (20, 98)], neck_deg=-35, neck_off=(9, -3),
                headkw=dict(tilt=.22, pitch=.3, eyes="half" if i % 3 else "closed", mouth="open" if i % 2 else "closed"))


def petted(k, i, n):
    s = sin(2 * PI * i / n)
    return sit_base(k, round(s * .6), head=(98 + s * 2, 61 + abs(s)), headkw=dict(tilt=.10 * s, eyes="happy", ears=.3, pitch=-.1),
                    tail=[(56, 110), (44, 108), (37, 96), (40 + 4 * s, 82), (34 + 6 * s, 74)])


def speak(k, i, n):
    return sit_base(k, 0, head=(98, 60 - (i in (1, 2))), headkw=dict(mouth="meow" if i in (1, 2) else "closed", eyes="half" if i in (1, 2) else "open", tilt=-.06))


def wave(k, i, n):
    p = 2 * PI * i / n
    return sit_base(k, 0, headkw=dict(eyes="happy" if i > 1 else "open"), paw=(118 + 3 * cos(p), 80 + 5 * sin(p)))


def held(k, i, n):
    p = 2 * PI * i / n
    s, s2 = sin(p), sin(p - .9)
    c = Canvas()
    X0, sw = 80, 3 * s
    k.tail(c, [(X0 + sw, 104), (X0 + 12 + sw, 111), (X0 + 20 + sw * 2, 105), (X0 + 24 + s2 * 8, 94)])
    for side in (1, -1):
        k.limb(c, [(X0 + side * 8 + sw, 99), (X0 + side * 13 + sw, 107), (X0 + side * 10 + s2 * 4, 115), (X0 + side * 10 + s2 * 6, 121)],
               (9, 7, 5, 4.5), paw_ang=1.4 - side * .25, seed=1 + (side > 0), paw=(6.2, 4.6))
    sd = k.body(c, [(X0 + sw, 96, 15), (X0, 70, 13), (X0 + sw * .5, 84, 14), (X0, 58, 10)], ((X0 + sw, 100), (X0, 62), 15), front=True)
    for side in (1, -1):
        k.limb(c, [(X0 + side * 9, 68), (X0 + side * 15, 76), (X0 + side * 14 + s2 * 2, 85), (X0 + side * 11 + s2 * 4, 91)],
               (7, 6, 4.8, 4.4), paw_ang=1.5 + side * .25, seed=3 + (side > 0), paw=(5.8, 4.4))
    k.neck(c, sd < 0, (X0, 61), -90)
    k.head(c, X0, 43, yaw=0, eyes="wide" if i < 2 else "open", ears=.2, pitch=.1, tilt=.03 * s)
    return c.finish()


def peek(k, i, n):
    """Head and paws above an edge at the ground line; everything below the edge is cut."""
    up = [6, 18, 32, 46, 46, 46, 46, 46][i]
    yaw = [0, 0, 0, 0, -.5, -.5, .5, .5][i]
    c = Canvas()
    y = G + 28 - up - (7 if k.dog else 0)
    sd = smin(ellipse(80, y + 30, 22, 20), circle(80, y + 16, 12), 8)
    c.fur(sd, shade(sd, 14), body_marks((80, y + 50), (80, y + 12), 22, True))
    k.neck(c, sd < 0, (80, y + 17), -90)
    k.head(c, 80, y, yaw=yaw, eyes="closed" if i == 6 else "wide" if i in (3, 4) else "open", look=(yaw, 0))
    if up >= 18:
        for side in (-1, 1):
            px, py = 80 + side * 25, G - 2 + max(0, 34 - up)
            p = ellipse(px, py, 7.5, 6.5)
            mk = np.full((H, W), paw_bits(), np.uint8)
            c.fur(p, shade(p, 7), mk)
            for off in (-2.2, 2.2):
                toe(c, px + off, py + 1, p < -1, 2)
    return c.finish(clip_below=G)


# ---- over a corner: the window's corner is at x = CORNER; paws hang below the ground line ------------------------
CORNER = 104


def corner_x(kitten):
    return round(W / 2 + (CORNER - W / 2) * (KITTEN_SCALE if kitten else 1))


def hang(k, c, x, y, drop, swing, seed, dim=0, reach=10, rear=False):
    """Limb that goes over the corner and hangs down, outside the window."""
    swing = swing + 4
    w = (8.6, 7, 5, 4.4) if rear else (7, 5.8, 4.8, 4.3)
    k.limb(c, [(x, y), (x + reach, y + 1), (x + reach + 3 + swing * .5, y + drop * .55), (x + reach + 2 + swing, y + drop)], w,
           paw_ang=1.45 - swing * .05, seed=seed, dim=dim, paw=(6.2, 4.6), crease_from=.2)


def corner_sit(k, i, n):
    """Sits on the corner like on a bench: hind legs hang and swing, front paws hold the edge."""
    p = 2 * PI * i / n
    c = Canvas()
    b = round(.7 * sin(p))
    k.tail(c, [(74, 112), (63, 116), (53, 114), (46 - 2 * sin(p), 106 + 3 * sin(p))])
    hang(k, c, 94, 111, 22, 4 * sin(p + 2.2), 2, dim=1, reach=15, rear=True)
    k.limb(c, [(102, 92 + b), (101, 102), (104, 110), (105, 114)], (7, 5.8, 4.7, 4.4), dim=1, seed=4)
    sd = k.body(c, [(86, 106, 15.5), (99, 84 + b, 14), (92, 94 + b, 14), (102, 76 + b, 11.5)], ((85, 110), (102, 80 + b), 15))
    hang(k, c, 87, 112, 23, 4 * sin(p), 1, reach=19, rear=True)
    k.limb(c, [(98, 93 + b), (95, 102), (97, 110), (97, 114)], (7.2, 5.9, 4.8, 4.4), seed=3)
    k.neck(c, sd < 0, (102, 80 + b), -78)
    k.head(c, 105, 60 + b, eyes="closed" if i == n - 2 else "open", tilt=.06 * sin(p), look=(.2, .3))
    return c.finish()


def front_hang(k, c, x, y, reach, drop, swing, seed, dim=0):
    """Front leg of a lying cat: upper arm down to the elbow on the edge, slim forearm over it, wrist and paw droop."""
    swing = swing * (1.2 if swing > 0 else .2) + 1.2      # the window's side stops the inward swing
    ex, ey = x + 5, y + 9                                   # elbow, resting on the edge
    over = (x + reach, y + 9.5)                             # where the forearm bends over the corner
    wrist = (x + reach + 5.5 + swing * .55, y + 9 + drop * .55)
    tip = (x + reach + 6.5 + swing, y + 9 + drop)
    k.limb(c, [(x, y), (ex, ey), over, wrist, tip], (7.0, 5.2, 4.6, 4.0, 3.9), paw_ang=1.75 - swing * .06, seed=seed, dim=dim,
           paw=(6.0, 4.5), crease_from=.10)


def corner_body(k, c, b, p, swing=3.0, up=0.0):
    """Lying along the edge, chest at the corner. The hind leg is folded on top, so only front legs hang. up: raised chest."""
    cx, cy = 92, 102 - up + b * .5
    ax = ((42, 105), (cx + 2, cy), 16)
    front_hang(k, c, cx + 7, cy + 1 + up, 12, 22, swing * sin(p + 1.8), 4, dim=1)
    sd = np.maximum(smin(ellipse(64, 106 + b * .4, 33, 14.5 - b * .4), circle(cx, cy, 14.5 * k.b), 9), YY - G - 1)
    c.fur(sd, shade(sd, 14), body_marks(*ax))
    # folded hind leg: haunch and a hind paw that lies on the edge
    hs = np.maximum(smin(ellipse(47, 107, 15, 13, -.2), ellipse(62, G - 4.2, 10.5, 4.4), 3), YY - G - 1)
    mk = body_marks(*ax) & np.uint8(255 - M_BELLY)
    mk[ellipse(64, G - 4.2, 9, 5) < 1] |= paw_bits()
    c.fur(hs, shade(hs, 12, 0, .03), mk, crease=(XX > 46))
    for tx in (67, 70.5):
        toe(c, tx, G - 2.8, hs < -.5, 1.5)
    k.tail(c, [(34, 110), (27, 114), (19, 113), (13, 106 + 4 * sin(p))], r0=4.6, r1=3.4)
    front_hang(k, c, cx - 1, cy + 2 + up, 13, 25, swing * sin(p), 3)
    k.neck(c, sd < 0, (cx + 3, cy - 5), -75, 15)


def corner_lie(k, i, n):
    p = 2 * PI * i / n
    c = Canvas()
    b = round(sin(p))
    corner_body(k, c, b, p, up=3)
    k.head(c, 95, 78 + b, eyes="closed" if i == 5 else "half" if i in (4, 6) else "open", tilt=.05 * sin(p), pitch=.15, yaw=.35, look=(.2, .4))
    return c.finish()


def corner_watch(k, i, n):
    """Looks down and bats with the front paws."""
    p = 2 * PI * i / n
    c = Canvas()
    corner_body(k, c, 0, p, swing=7, up=2)
    k.head(c, 98, 82 + .6 * sin(p), eyes="wide", tilt=.18 + .06 * sin(p), pitch=.4, yaw=.45, look=(.3, .8))
    return c.finish()


def corner_sleep(k, i, n):
    p = 2 * PI * i / n
    c = Canvas()
    b = .8 * sin(p)
    corner_body(k, c, round(b), p, swing=.9)
    k.head(c, 96, 94 + b, eyes="closed", tilt=.20, pitch=.25, yaw=.3, ears=.2, lift=3)
    return c.finish()


# ---- sleeping poses and ways to get there -------------------------------------------------------------------------
def curl(k, b=0.0, eyes="closed", head=(101, 101), tilt=.16, up=0.0, pitch=.25):
    """up: 0 curled flat, 1 body raised as in the loaf."""
    c = Canvas()
    ax = ((44, 104), (104, 104), 17)
    sd = np.maximum(ellipse(76, 104.5 - b * .7 - up * 1.5, 37 - 2 * up, 16.5 + b * .8 + up), YY - G - 1)
    c.fur(sd, shade(sd, 15), body_marks(*ax))
    hs = np.maximum(ellipse(57, 108, 17, 12.5 + b * .4), YY - G - 1)
    c.fur(hs, shade(hs, 12, 0, .03), body_marks(*ax), crease=(XX > 58))
    k.neck(c, sd < 0, (96, 100), -20 - 60 * up, 15)
    if up > .4:
        k.tail(c, [(44, 110), (47, 114), (62, 114.5), (78, 114), (90, 113.5)])
    k.head(c, head[0], head[1], tilt=tilt, eyes=eyes, yaw=.1, pitch=pitch, ears=.15, scale=.97)
    if up <= .4:
        k.tail(c, [(44, 110), (47, 114), (62, 114.5), (80, 114), (94, 113.5)])
    return c.finish(floor=True)


def side_pose(k, b=0.0, eyes="closed", head=(107, 106), tilt=.42, twitch=0.0):
    """Flat on the side, legs stretched out to the front."""
    c = Canvas()
    ax = ((46, 106), (98, 106), 14)
    k.tail(c, [(40, 112), (28, 115), (18, 112), (12, 106)])
    k.limb(c, [(54, 108), (64, 106), (74, 110), (84 + twitch, 113)], (9, 7, 5, 4.4), dim=1, seed=2, paw_ang=.1)
    k.limb(c, [(90, 108), (101, 108), (110, 112), (118, 113.5)], (7, 6, 4.8, 4.4), dim=1, seed=4, paw_ang=.1)
    sd = np.maximum(smin(ellipse(68, 107 - b * .6, 31, 12.5 + b * .7), circle(92, 106 - b * .4, 13.5 * k.b), 8), YY - G - 1)
    c.fur(sd, shade(sd, 14), body_marks(*ax))
    hs = np.maximum(ellipse(52, 109, 15, 11), YY - G - 1)
    c.fur(hs, shade(hs, 11, 0, .03), body_marks(*ax), crease=(XX > 52) & (YY < 112))
    k.neck(c, sd < 0, (97, 104), -10, 15)
    k.head(c, head[0], head[1], tilt=tilt, eyes=eyes, yaw=.2, pitch=.2, ears=.1, scale=.97, lift=3)
    k.limb(c, [(54, 112), (66, 111), (74, 114), (82 - twitch, 116.4)], (8, 6.5, 5, 4.3), seed=1, paw_ang=.05, paw=(6.6, 3.8), crease_from=.1)
    k.limb(c, [(86, 113), (94, 113), (101, 115), (106, 116.4)], (6.4, 5.4, 4.6, 4.2), seed=3, paw_ang=.05, paw=(6.6, 3.8), crease_from=.1)
    return c.finish(floor=True)


def back_pose(k, b=0.0, wave_=0.0, eyes="closed"):
    """Belly up, paws folded in the air."""
    c = Canvas()
    k.tail(c, [(40, 113), (28, 115), (19, 112), (13, 105)])
    k.limb(c, [(60, 102), (52, 92), (60, 86), (62 + wave_, 80)], (9, 7, 5, 4.4), dim=1, seed=2, paw_ang=-1.1)
    k.limb(c, [(93, 100), (98, 88), (92, 80), (97 + wave_, 79)], (6.6, 5.6, 4.6, 4.2), dim=1, seed=4, paw_ang=.5)
    ax = ((100, 107), (44, 107), 14)  # reversed axis puts the belly on top
    sd = np.maximum(smin(ellipse(68, 106 - b * .5, 31, 13.5 + b * .7), circle(90, 106, 13.5 * k.b), 8), YY - G - 1)
    c.fur(sd, shade(sd, 14), body_marks(*ax))
    k.neck(c, sd < 0, (99, 107), 0, 14)
    k.limb(c, [(52, 106), (42, 94), (48, 87), (49 - wave_, 81)], (9.4, 7.4, 5, 4.4), seed=1, paw_ang=-1.3, crease_from=.15)
    k.limb(c, [(84, 103), (89, 92), (83, 84), (88 - wave_, 83)], (6.8, 5.6, 4.6, 4.2), seed=3, paw_ang=.5, crease_from=.15)
    k.head(c, 111, 101, tilt=2.6, eyes=eyes, yaw=-.1, pitch=-.1, ears=-.1, scale=.95, lift=1.5)
    return c.finish(floor=True)


def sleep(k, i, n):
    return curl(k, sin(2 * PI * i / n))


def sleep_side(k, i, n):
    return side_pose(k, sin(2 * PI * i / n), twitch=2 if i == 5 else 0)


def sleep_back(k, i, n):
    p = 2 * PI * i / n
    return back_pose(k, sin(p), .8 * sin(p))


def sleep_loaf(k, i, n):
    p = 2 * PI * i / n
    return loaf_base(k, round(sin(p)), dict(eyes="closed", tilt=.08 + .02 * sin(p), pitch=.3, ears=.15), head=(103, 94))


def flip(k, c):
    mirror(c)
    for q in ("head", "mouth"):
        k.anchor[q][0] = W - k.anchor[q][0]
    return c


def stand_turn(k, i, flipped=False, crouch=0.0, eyes="half", pitch=.35):
    """One shuffling step on the spot."""
    f = [(0, 0), (4, -5), (5, 0), (1, -3)][i % 4]
    c = four(k, (62, 89 + crouch), (92, 89 + crouch), (108, 67 + crouch * 1.3), [(68 - f[0], G - 2), (103 + f[0], G - 2 + f[1]), (58 + f[0], G + f[1]), (94 - f[0], G)],
             [(52, 86 + crouch), (42, 84), (35, 74), (36, 62)], headkw=dict(eyes=eyes, pitch=pitch, tilt=.08, yaw=.35))
    return flip(k, c) if flipped else c


def side_turn(k, q, flipped=False, eyes="half", pitch=.35, away=False, st=0):
    """Side view foreshortened by q (0 side, 1 nearly end-on). away: turning its back to the viewer."""
    s = 1 - q
    hip, chest = (80 - 18 * s, 89), (80 + 12 * s, 89)
    up = [0, -4][st % 2]
    if away:   # the rear comes towards the viewer, so the head is drawn first
        c = Canvas()
        k.head(c, 80 + 26 * s, 68, eyes=eyes, pitch=pitch, yaw=.9, back=q > .4, tilt=.04)
        for x, y, rear, sd_ in ((chest[0] + 6, G - 3, False, 4), (chest[0] - 4, G - 2 + up, False, 3)):
            k.leg(c, (x, 96), (x + 1, y), rear=rear, seed=sd_, dim=1)
        sd = k.body(c, [(hip[0], 91, 15.5), (chest[0], 89, 14), (80 - 3 * s, 91, 14)], ((hip[0] - 2, 90), (chest[0] + 4, 88), 15))
        collar_only(k, c, sd < 0, (chest[0] + 6 * s, 81), -75)
        for x, y, sd_ in ((hip[0] + 8 - 6 * s, G - 1, 2), (hip[0] - 5 - 2 * s, G + up * (st % 2), 1)):
            k.leg(c, (x, 96), (x - 1, y), rear=True, seed=sd_)
        k.tail(c, [(hip[0] - 8 * s, 86), (hip[0] - 14 * s, 78), (hip[0] - 15 * s + 2, 66), (hip[0] - 11 * s - 3, 55)])
        c = c.finish(floor=True)
    else:
        c = four(k, hip, chest, (80 + 27 * s, 67 + q * 2), [(80 - 11 * s + 3, G - 3), (80 + 18 * s + 5 * q, G - 2), (80 - 22 * s - 4 * q, G - 1 + up), (80 + 12 * s - 5 * q, G)],
                 [(hip[0] - 9 * s, 86), (hip[0] - 18 * s, 82), (hip[0] - 24 * s, 72), (hip[0] - 21 * s, 60)], neck_off=(8 * s, -7),
                 headkw=dict(eyes=eyes, pitch=pitch, tilt=.06 * s, yaw=.35 * s + .1))
    return flip(k, c) if flipped else c


def front_turn(k, yaw=0.0, eyes="half", pitch=.35, st=0):
    """Facing the viewer; yaw -1..1 is the last part of the turn. The hips show on the other side."""
    c = Canvas()
    a = abs(yaw)
    f = 1 if yaw >= 0 else -1
    off = -9 * a * f
    k.tail(c, [(80 + off * 1.4, 92), (80 + off * 2.2 - 3, 82), (80 + off * 2.6 - 2, 70), (80 + off * 2.2 + 3, 60)])
    for side in (1, -1):
        x = 80 + off + side * 9
        k.limb(c, [(x, 100), (x + side * 2, 108), (x + side, 113), (x + side, 115)], (8, 6.5, 5, 4.4), dim=1, seed=1 + side, paw=(5.6, 4.2), toes=False)
    sd = k.body(c, [(80 + off, 93, 15.5), (80 + off * .4, 98, 15), (80 - off * .3, 86, 14)], ((80 + off, 110), (80 - off * .3, 80), 16), front=True)
    up = [0, -3][st % 2]
    for side in (1, -1):
        x = 80 - off * .3 + side * 7
        y = G - 4 + (up if side == f else 0)
        k.limb(c, [(x, 98), (x + side, 106), (x, y - 4), (x - side * .5, y - .5)], (6.6, 5.6, 4.8, 4.4), seed=3 + side, paw=(5.6, 4.2), paw_at=(x, y))
    k.neck(c, sd < 0, (80 - off * .4, 88), -90)
    k.head(c, 80 - off * .8, 70, eyes=eyes, yaw=.3 * yaw, pitch=pitch)
    return c.finish(floor=True)


def collar_only(k, c, mask, p, deg):
    """Neck add-ons from behind: only the band shows."""
    k.neck(c, mask, p, deg)
    for nm in ("bell", "tag", "bowtie", "bandana"):
        c.layers[nm] = c.layers["collar"].copy()


def back_turn(k, yaw=0.0, st=0):
    """Seen from behind; yaw -1..1 is towards the side view."""
    c = Canvas()
    a = abs(yaw)
    f = 1 if yaw >= 0 else -1
    off = 8 * a * f
    k.head(c, 80 + off * 1.2, 68, yaw=.4 * yaw, back=True)
    for side in (1, -1):
        x = 80 + off + side * 7
        k.limb(c, [(x, 99), (x, 106), (x, 112), (x, 114)], (6.6, 5.6, 4.8, 4.4), dim=1, seed=3 + side, paw=(5.4, 4), toes=False)
    sd = k.body(c, [(80 - off * .3, 94, 17), (80 + off * .7, 85, 14), (80 - off * .3, 99, 16)], ((80 - off * .3, 112), (80 + off, 78), 17))
    collar_only(k, c, sd < 0, (80 + off, 79), -90)
    up = [0, -3][st % 2]
    for side in (1, -1):
        x = 80 - off * .3 + side * 10
        y = G - 4 + (up if side == f else 0)
        k.limb(c, [(x, 99), (x + side * 3, 106), (x + side, y - 4), (x, y - .5)], (9, 7.5, 5.2, 4.5), seed=1 + side, paw=(6, 4.2), paw_at=(x, y), toes=False)
    k.tail(c, [(80 - off * .4, 92), (80 - off * .6, 80), (80 - off * .4 + 5, 69), (80 - off * .4 + 1, 59)])
    return c.finish(floor=True)


def turn_frames(eyes, pitch):
    """Right view to left view, past the viewer."""
    kw = dict(eyes=eyes, pitch=pitch)
    return [lambda k: side_turn(k, .18, st=1, **kw), lambda k: side_turn(k, .38, **kw), lambda k: side_turn(k, .60, st=1, **kw),
            lambda k: front_turn(k, .75, st=1, **kw), lambda k: front_turn(k, .38, **kw), lambda k: front_turn(k, 0, st=1, **kw),
            lambda k: front_turn(k, -.38, **kw), lambda k: front_turn(k, -.75, st=1, **kw), lambda k: side_turn(k, .60, True, **kw),
            lambda k: side_turn(k, .38, True, st=1, **kw), lambda k: side_turn(k, .18, True, **kw)]


def turn_away_frames():
    """Left view to right view, with the back to the viewer."""
    return [lambda k: side_turn(k, .18, True, away=True, st=1), lambda k: side_turn(k, .38, True, away=True), lambda k: side_turn(k, .60, True, away=True, st=1),
            lambda k: back_turn(k, -.75), lambda k: back_turn(k, -.38, st=1), lambda k: back_turn(k, 0), lambda k: back_turn(k, .38, st=1),
            lambda k: back_turn(k, .75), lambda k: side_turn(k, .60, away=True, st=1), lambda k: side_turn(k, .38, away=True), lambda k: side_turn(k, .18, away=True, st=1)]


def turn(k, i, n):
    """Turns around; the last frame faces left, so the app mirrors the next animation."""
    return turn_frames("open", .05)[i](k)


_CIRCLE = ([lambda k, j=j: stand_turn(k, j) for j in range(3)] + turn_frames("half", .35) + [lambda k, j=j: stand_turn(k, j, True) for j in range(3)]
           + turn_away_frames() + [lambda k, j=j: stand_turn(k, j) for j in range(2)])


def bed_circle(k, i, n):
    """Turns once all the way around, sinks and curls up."""
    if i < len(_CIRCLE):
        return _CIRCLE[i](k)
    q = i - len(_CIRCLE)
    if q == 0:
        return stand_turn(k, 0, False, 6)
    if q == 1:
        return loaf_base(k, 0, dict(eyes="half", pitch=.2), head=(102, 86))
    return curl(k, 0, "half" if q < 4 else "closed", head=(101, [90, 95, 99, 101][min(q - 2, 3)]), up=max(0, .9 - (q - 2) * .4), tilt=.05 * min(q, 3))


def bed_knead(k, i, n):
    """Kneads with alternating front paws, then settles."""
    if i < 16:
        p = 2 * PI * i / 8
        up = lambda s: 6 * max(0, sin(p + s))
        return four(k, (62, 98), (92, 94), (109, 75 + sin(2 * p)), [(70, G - 2), (106 + 1.5 * cos(p), G - 2 - up(0)), (60, G), (99 - 1.5 * cos(p), G - up(PI))],
                    [(50, 96), (40, 92), (33, 82), (34 + 3 * sin(p), 70)], headkw=dict(eyes="happy", pitch=.3, tilt=.06 * sin(p)))
    q = i - 16
    if q == 0:
        return loaf_base(k, 0, dict(eyes="happy"), head=(102, 86))
    return curl(k, 0, "closed", head=(101, [92, 97, 101, 101][min(q - 1, 3)]), up=[.8, .4, 0, 0][min(q - 1, 3)])


def bed_flop(k, i, n):
    """Stands, sways, leans and drops on its side."""
    if i < 4:
        j = [0, 1, .4, 2][i]
        return four(k, (60, 89 + j), (95, 89 + j), (112, 67 + j * 2), [(67, G - 2), (106, G - 2), (56, G), (97, G)], base_tail(.2 * j), headkw=dict(eyes="half" if i < 3 else "closed", tilt=.06 * j))
    if i < 6:
        j = i - 4
        return four(k, (60, 93 + 4 * j), (94, 96 + 5 * j), (112, 77 + 9 * j), [(72, G - 2), (112, G - 2), (62, G), (104, G)],
                    [(48, 92 + 3 * j), (38, 98 + 3 * j), (28, 102 + 3 * j), (20, 98 + 5 * j)], headkw=dict(eyes="closed", tilt=.2 + .1 * j))
    if i == 6:
        return side_pose(k, 2, "closed", head=(107, 99), tilt=.35)
    return side_pose(k, [-1.5, .8, 0, 0, 0][min(i - 7, 4)], "closed" if i not in (9, 10) else "half")


def bed_doze(k, i, n):
    """Fights sleep: the head sinks, jerks up, sinks again, then gives in."""
    y = [86, 87, 89, 92, 95, 97, 84, 85, 87, 90, 93, 96, 97][min(i, 12)]
    if i <= 12:
        e = "wide" if i == 6 else "open" if i == 7 else "half" if i in (0, 1, 2, 8, 9) else "closed"
        return loaf_base(k, 0, dict(eyes=e, tilt=.012 * (y - 85), pitch=.02 * (y - 85)), head=(102, y - 2))
    return loaf_base(k, 0, dict(eyes="closed", tilt=.08, pitch=.3, ears=.15), head=(103, 94))


def bed_roll(k, i, n):
    """Yawns lying down, rolls over and ends belly up."""
    if i < 5:
        q = [.2, .7, 1, 1, .4][i]
        return loaf_base(k, 0, dict(eyes="closed" if q > .3 else "half", mouth="lick" if q == 1 else "open" if q > .3 else "closed", tilt=-.12 * q, pitch=-.2 * q, ears=.4 * q), head=(102, 85 - 2 * q))
    if i < 8:
        return side_pose(k, 0, "half" if i == 5 else "closed", head=(107, 102 + (i - 5) * 2), tilt=.35)
    return back_pose(k, 0, [3, -2, 1, 0][min(i - 8, 3)], "half" if i == 8 else "closed")


def wake(k, i, n):
    if i < 4:
        return curl(k, 0, ["closed", "half", "closed", "half"][i], head=(101, [101, 100, 99, 96][i]))
    if i < 6:
        return loaf_base(k, 0, dict(eyes=["half", "open"][i - 4]), head=(102, 85))
    return yawn(k, i - 6, 7)


# ---- tricks and furniture -----------------------------------------------------------------------------------------
def rollover(k, i, n):
    """Lies down, rolls over the back with the paws in the air, and gets up."""
    def low(head=(102, 86)):
        if k.dog:
            import poses_dog
            return poses_dog.sphinx(k, 0, dict(eyes="open", mouth="pant"), head=head)
        return loaf_base(k, 0, dict(eyes="open"), head=head)
    if i < 2 or i in (11, 12):
        return low()
    if i in (2, 3):
        return side_pose(k, 0, "open", head=(107, 100 + 4 * (i - 2)), tilt=.3, twitch=2 * (i - 2))
    if i in (9, 10):
        return side_pose(k, 0, "happy", head=(107, 104 - 4 * (i - 9)), tilt=.3)
    if i < 9:
        return back_pose(k, 0, [-4, 4, -3, 3, 0][i - 4], "happy" if i in (6, 7) else "open")
    return sit_base(k, headkw=dict(eyes="happy" if i == n - 1 else "open"))


def scratch(k, i, n):
    """Stands upright on the hind legs and claws a post; the post is at x = 112."""
    p = 2 * PI * i / n
    c = Canvas()
    a = sin(p)
    k.tail(c, [(70, 108), (60, 114), (50, 112 + a), (42, 103 + 3 * a)])

    def front(x, y, py, **kw):
        k.limb(c, [(x, y), (x + 6, y + 2 + (py - y) * .25), (102, py + 5), (108, py)], (7.4, 6, 4.8, 4.4), paw_ang=-1.1, **kw)
    front(95, 70, 56 + 8 * a, dim=1, seed=4)
    k.leg(c, (86, 99), (95, G - 2), -.9, dim=1, rear=True, seed=2)
    sd = k.body(c, [(78, 98, 15), (89, 69 + a, 14.5), (83, 84, 13.5), (91, 60 + a, 11)], ((77, 101), (90, 65), 15))
    k.leg(c, (78, 102), (85, G), -.9, rear=True, seed=1)
    front(92, 73, 62 - 8 * a, seed=3)
    k.neck(c, sd < 0, (91, 62 + a), -84)
    k.head(c, 92, 47 + a, tilt=-.12 + .05 * a, pitch=-.3, yaw=.45, eyes="happy" if i in (2, 3, 6) else "open", look=(.4, -.4))
    return c.finish(floor=True)


def tap(k, i, n):
    """Sits and taps the front paws in turn, as if typing along."""
    p = 2 * PI * i / n
    up, up2 = max(0, sin(p)), max(0, -sin(p))
    return sit_base(k, 0, head=(99, 62 + abs(sin(p))), headkw=dict(look=(.4, .7), pitch=.2, tilt=.05 * sin(p)),
                    paw=(94 + 3 * up, G - 9 * up), far_paw=(101 + 3 * up2, G - 2 - 9 * up2))


# ---- parachute: hangs from the lines with both front paws up; the canopy is a prop (art/props.py) --------------------
CHUTE_GRIP = (19, 30)  # the paws hold the lines at x = 80 +- 19, y = 30


def chute(k, i, n):
    """Hangs below a parachute: front paws up holding the lines, hind legs and tail dangling and swaying."""
    p = 2 * PI * i / n
    s, s2 = sin(p), sin(p - .9)
    c = Canvas()
    X0, sw = 80, 2.5 * s
    gx, gy = CHUTE_GRIP
    k.tail(c, [(X0 + sw, 106), (X0 + 10 + sw, 113), (X0 + 17 + sw * 2, 110), (X0 + 21 + s2 * 6, 101)])
    for side in (1, -1):
        k.limb(c, [(X0 + side * 8 + sw, 99), (X0 + side * 11 + sw, 107), (X0 + side * 9 + s2 * 3, 114), (X0 + side * 9 + s2 * 4, 119)],
               (9, 7, 5, 4.5), paw_ang=1.45 - side * .2, seed=1 + (side > 0), paw=(6.2, 4.6))
    sd = k.body(c, [(X0 + sw, 95, 15), (X0, 70, 13), (X0 + sw * .5, 83, 14), (X0, 59, 10)], ((X0 + sw, 99), (X0, 62), 15), front=True)
    for side in (1, -1):  # arms reach up beside the head to the lines
        k.limb(c, [(X0 + side * 10, 66), (X0 + side * 17, 56), (X0 + side * (gx + 1), 44), (X0 + side * gx, gy + 3)],
               (7, 6, 4.8, 4.4), paw_ang=-1.57 + side * .15, seed=3 + (side > 0), paw=(5.6, 4.4))
    k.neck(c, sd < 0, (X0, 60), -90)
    k.head(c, X0, 44, yaw=0, eyes="happy" if i in (3, 4) else "open", ears=.15, pitch=-.15, tilt=.04 * s, mouth="pant" if k.dog else "closed")
    return c.finish()


# name: (function, frames, frame time in ms, loops)
ANIMATIONS = {
    "idle": (idle, 8, 180, True), "look": (lookaround, 10, 220, False), "walk": (walk, 12, 70, True), "run": (run, 10, 50, True),
    "turn": (turn, 11, 60, False), "sitdown": (sitdown, 4, 90, False), "sit": (sit, 8, 200, True), "groom": (groom, 8, 120, True), "washface": (washface, 8, 110, True),
    "stretch": (stretch, 8, 180, False), "yawn": (yawn, 7, 170, False), "liedown": (liedown, 4, 110, False), "loaf": (loaf, 8, 280, True),
    "sleep": (sleep, 8, 320, True), "sleep_side": (sleep_side, 8, 320, True), "sleep_back": (sleep_back, 8, 320, True),
    "sleep_loaf": (sleep_loaf, 8, 320, True), "bed_circle": (bed_circle, len(_CIRCLE) + 8, 120, False), "bed_knead": (bed_knead, 21, 120, False),
    "bed_flop": (bed_flop, 13, 150, False), "bed_doze": (bed_doze, 15, 260, False), "bed_roll": (bed_roll, 13, 170, False), "wake": (wake, 13, 200, False),
    "corner_sit": (corner_sit, 10, 150, True), "corner_lie": (corner_lie, 10, 190, True), "corner_watch": (corner_watch, 8, 100, True),
    "corner_sleep": (corner_sleep, 8, 320, True),
    "jump": (jump, 6, 70, False), "fall": (fall, 4, 80, True), "land": (land, 4, 80, False),
    "climb": (climb, 8, 90, True), "stalk": (stalk, 8, 110, True), "wiggle": (wiggle, 6, 70, True), "pounce": (pounce, 5, 80, False),
    "play": (play, 8, 80, True), "eat": (eat, 6, 130, True), "petted": (petted, 8, 110, True), "speak": (speak, 4, 150, False),
    "wave": (wave, 6, 110, True), "held": (held, 8, 130, True), "peek": (peek, 8, 200, False),
    "rollover": (rollover, 15, 110, False), "chute": (chute, 8, 160, True), "scratch": (scratch, 8, 90, True), "tap": (tap, 8, 60, True),
}


def render(name, i, kitten=False, dog=False, ears="floppy"):
    fn, n, _, _ = animations(dog)[name]
    k = Ctx(kitten, dog, ears)
    c = fn(k, i, n)
    c.anchor = k.anchor
    c.dog = dog
    return c


def animations(dog=False):
    if not dog:
        return ANIMATIONS
    import poses_dog
    return poses_dog.ANIMATIONS
