"""Dog versions of the actions. Poses that a dog shares with a cat come from poses.py, which draws the dog's head, legs and tail;
the motions here are the dog's own."""
import poses as Q
from poses import *
import dogdraw as D


def wagging(k, i, n, speed=2, amount=1.0):
    k.wag = amount * sin(2 * PI * speed * i / n)


DT = [(46, 84), (38, 78), (35, 68), (40, 58)]      # raised tail


def stand(k, tail=None, hd=(0, 0), legs=None, headkw=None, b=0.0, hip=0.0):
    return four(k, (59, 88 + hip), (96, 87 + b), (114 + hd[0], 63 + b + hd[1]), legs or [(67, G - 2), (108, G - 2), (54, G), (97, G)], tail or DT, headkw=headkw or {})


def idle(k, i, n):
    """Pants and wags."""
    wagging(k, i, n, 2)
    p = 2 * PI * i / n
    return stand(k, b=.8 * sin(2 * p), headkw=dict(mouth="pant" if i % 2 else "open", eyes="closed" if i == 6 else "open"))


def look(k, i, n):
    """Tilts the head to one side and to the other."""
    t = [0, .18, .32, .32, .32, .1, -.16, -.3, -.3, -.1][i]
    return stand(k, hd=(t * 3, -abs(t) * 3), headkw=dict(tilt=t, yaw=.25 - t * .3, ears=.0, eyes="wide" if abs(t) > .25 else "open", look=(.2, -.3)))


def walk(k, i, n):
    """Trot: diagonal legs move together."""
    p = 2 * PI * i / n
    f = lambda x, y, ph, a, l: (lambda s: (x + s[0], y + s[1]))(step(p + ph * 2 * PI, a, l, .55))
    bob = -2.2 * abs(sin(p)) + 1
    k.flap = .25 * sin(2 * p)
    k.wag = .5 * sin(p)
    legs = [f(65, G - 2, .5, 12, 9), f(107, G - 2, 0, 12, 10), f(57, G, 0, 12, 9), f(98, G, .5, 12, 10)]
    return four(k, (59, 88 + bob), (96, 87 + bob), (114, 63 + bob * .6 + .8 * sin(2 * p + 1)), legs, DT, headkw=dict(tilt=.03 * sin(2 * p), mouth="pant" if i % 4 < 2 else "open"))


def run(k, i, n):
    """Wide gallop, ears flying, tongue out."""
    p = 2 * PI * i / n
    ext = cos(p)
    rise, tilt = -7 + 5 * cos(2 * p + .4), 5 * sin(p)
    hip, chest = (60 - 5 * ext, 89 + rise + tilt), (95 + 6 * ext, 88 + rise - tilt)
    k.flap = .55 + .45 * sin(p + .8)

    def paw(x, y, ph, amp):
        sx, sy = step(p + ph * 2 * PI, amp, 17, .34)
        return (x + sx, min(G, y + sy))
    legs = [paw(64, G - 2, .62, 25), paw(106, G - 2, .12, 25), paw(57, G, .70, 25), paw(99, G, .04, 25)]
    return four(k, hip, chest, (chest[0] + 19, chest[1] - 18 + 2 * sin(p)), legs, [(hip[0] - 12, hip[1] - 4), (hip[0] - 22, hip[1] - 10), (27, 72 + rise), (18, 64 + rise + 6 * sin(p))],
                headkw=dict(tilt=.08 * sin(p), mouth="pant", look=(.4, 0)), mid=((hip[0] + chest[0]) / 2, (hip[1] + chest[1]) / 2 + 1 - 6 * max(0, -ext)))


def sit(k, i, n):
    """Sits and sweeps the floor with the tail."""
    w = sin(4 * PI * i / n)
    return sit_base(k, round(.8 * sin(4 * PI * i / n)), headkw=dict(mouth="pant" if i % 2 else "open", eyes="closed" if i == 5 else "open"),
                    tail=[(56, 110), (46, 115), (37, 113 - 2 * abs(w)), (32 + 6 * w, 107 - 4 * w)])


def sphinx(k, b, headkw, head=(102, 84)):
    """Lies with the front legs stretched forwards; low heads rest on the paws."""
    c = Canvas()
    ax = ((48, 104), (98, 101), 16)
    k.tail(c, [(40, 112), (31, 115), (23, 113), (17, 108)])
    k.limb(c, [(98, 104), (101, 113), (112, 115), (122, 114.5)], (7, 5.8, 4.8, 4.4), dim=1, seed=4, paw_ang=.05)
    sd = np.maximum(smin(ellipse(68, 105 + b * .4, 31, 15 - b * .4), circle(93, 100 + b * .5, 15 * k.b), 10), YY - G - 1)
    c.fur(sd, shade(sd, 15), body_marks(*ax))
    hs = np.maximum(smin(ellipse(54, 107, 15, 13), ellipse(70, G - 4, 10, 4.4), 3), YY - G - 1)
    c.fur(hs, shade(hs, 12, 0, .03), body_marks(*ax), crease=(XX > 54))
    k.limb(c, [(91, 105), (92, 114), (104, 116), (115, 116.4)], (7.4, 6, 4.9, 4.4), seed=3, paw_ang=.03, crease_from=.15)
    k.neck(c, sd < 0, (98, 95 + b), -75, 15)
    hk = dict(headkw)
    x, y = head
    if y >= 92:                               # chin on the paws
        x, y = x + 4, y + 4
    else:
        y -= 5
    k.head(c, x, y + b, **hk)
    return c.finish(floor=True)


def loaf(k, i, n):
    wagging(k, i, n, 1, .6)
    p = 2 * PI * i / n
    return sphinx(k, round(sin(p)), dict(eyes="closed" if i == 3 else "open", mouth="pant" if i % 2 else "open", yaw=.25))


def groom(k, i, n):
    """Lies and licks a front paw."""
    s = sin(4 * PI * i / n)
    return sphinx(k, 0, dict(tilt=.30, eyes="closed", mouth="lick" if s > -.2 else "closed", pitch=.3, yaw=.4), head=(105, 91 + .9 * s))


def washface(k, i, n):
    """Scratches behind the ear with a hind leg."""
    s = sin(2 * PI * (i % 2) / 2 + .8)
    c = Canvas()
    k.tail(c, [(58, 110), (48, 115), (39, 114), (32, 109)])
    k.leg(c, (96, 92), (103, G - 2), dim=1, seed=4)
    sd = k.body(c, [(70, 104, 15), (89, 86, 14.5), (79, 95, 13.5), (92, 78, 11.5)], ((68, 107), (92, 82), 15))
    k.leg(c, (91, 94), (94, G), seed=3)
    k.neck(c, sd < 0, (92, 82), -85)
    k.head(c, 93, 62, tilt=-.32 + .03 * s, eyes="closed", yaw=.3, mouth="closed", flap=.35 * s)
    up = 4 * s
    k.limb(c, [(72, 108), (90, 103 + up * .3), (77, 89 + up * .6), (76, 76 + up)], (10, 7.6, 5, 4.5), seed=1, paw_ang=-1.25, crease_from=.1)
    return c.finish(floor=True)


def stretch(k, i, n):
    """Long bow with the tail up."""
    q = [0, .4, .8, 1, 1, 1, .6, .2][i]
    k.wag = q * sin(i * 2.2)
    return four(k, (59 - 2 * q, 88 - 3 * q), (96 - 2 * q, 87 + 17 * q), (114 + 4 * q, 63 + 28 * q), [(64, G - 2), (109 + 21 * q, G - 2), (52, G), (97 + 25 * q, G)], [(47, 84 - 4 * q), (39, 76), (36, 66), (40, 57)],
                neck_deg=-58 + 25 * q, neck_off=(8, -7 + 2 * q), mid=(77 - 2 * q, 90 + 3 * q), headkw=dict(eyes="closed" if q > .7 else "open", mouth="open" if q > .7 else "closed", tilt=-.12 * q, flap=.2 * q))


def yawn(k, i, n):
    q = [0, .4, .8, 1, 1, .6, .2][i]
    return sit_base(k, 0, head=(98, 60 - 2 * q), headkw=dict(tilt=-.2 * q, eyes="closed" if q > .3 else "half", mouth="meow" if q > .7 else "pant" if q > .3 else "closed", pitch=-.4 * q, flap=.2 * q))


def speak(k, i, n):
    """Barks twice."""
    o = [0, 1, 0, 1, 0, 0][i]
    return stand(k, b=-1.5 * o, hd=(2 * o, -2 * o), headkw=dict(mouth="meow" if o else "closed", eyes="open", tilt=-.12 * o, flap=.35 * o, pitch=-.15 * o))


def stalk(k, i, n):
    """Sniffs along the ground."""
    p = 2 * PI * i / n
    f = lambda x, y, ph: (lambda s: (x + s[0], y + s[1]))(step(p + ph, 7, 5))
    wagging(k, i, n, 2, .7)
    sn = .9 * sin(3 * p)
    return four(k, (58, 89), (94, 95), (115, 104 + sn), [f(66, G - 2, PI), f(107, G - 2, PI * .5), f(55, G, 0), f(98, G, PI * 1.5)], DT, neck_deg=-20, neck_off=(9, 0),
                headkw=dict(tilt=.28, pitch=.35, eyes="half", look=(.2, .6), flap=.1 * sn))


def wiggle(k, i, n):
    """Play bow: rump up, chest down, fast tail."""
    s = [-1, 1][i % 2]
    k.wag = 1.5 * s
    return four(k, (58 + s, 85), (95, 105), (116, 89 + s * .6), [(65, G - 2), (124, G - 2), (53, G), (118, G)], [(47, 82), (40, 74), (37, 64), (42, 55)], neck_deg=-35, neck_off=(9, -3), mid=(77, 93),
                headkw=dict(eyes="wide", mouth="pant", look=(.3, -.2), flap=.15 * s))


def pounce(k, i, n):
    """Bounces up and lands on the front paws."""
    if i == 0:
        return wiggle(k, 0, 6)
    if i < 4:
        r = (i - 1) / 2
        k.flap = .9 - .5 * r
        return four(k, (58, 84 - 8 * sin(r * PI)), (95, 74 + 14 * r), (115, 54 + 20 * r), [(54 + 6 * r, G - 4), (118, 84 + 26 * r), (46 + 8 * r, G - 2), (112, 90 + 26 * r)],
                    DT, headkw=dict(eyes="wide", tilt=-.1 + .25 * r, mouth="open", look=(.3, .5)))
    k.wag = 1
    return four(k, (59, 85), (96, 101), (116, 88), [(66, G - 2), (119, G - 2), (54, G), (113, G)], DT, headkw=dict(eyes="open", mouth="pant", tilt=.12, pitch=.2))


def play(k, i, n):
    """Shakes the head with something in the mouth."""
    s = sin(4 * PI * i / n)
    k.wag = s
    return four(k, (59, 87), (95, 94), (113 + 2 * s, 76 + abs(s)), [(67, G - 2), (112, G - 2), (54, G), (102, G)], DT, headkw=dict(tilt=.34 * s, yaw=.2 + .5 * s, eyes="sly", flap=.8 * s, pitch=.2))


def eat(k, i, n):
    """Eats fast with a wagging tail."""
    k.wag = [1, -1][i % 2]
    b = [0, 3, 1, 4, 0, 3][i]
    return four(k, (58, 89), (94, 95), (114, 97 + b), [(66, G - 2), (108, G - 2), (54, G), (97, G)], DT, neck_deg=-35, neck_off=(9, -2), headkw=dict(tilt=.25, pitch=.35, eyes="half", mouth="open" if i % 2 else "closed", flap=.12 * (i % 2)))


def petted(k, i, n):
    """Leans in, tongue out, hind foot thumping, tail sweeping."""
    s = sin(2 * PI * i / n)
    w = sin(6 * PI * i / n)
    return sit_base(k, 0, head=(98 + 2 * s, 61 + abs(s)), headkw=dict(tilt=-.18 + .06 * s, eyes="happy", mouth="pant", ears=.2, flap=.1 * s),
                    tail=[(56, 110), (46, 113), (37, 107), (33 + 7 * w, 98)])


def wave(k, i, n):
    """Gives a paw."""
    p = 2 * PI * i / n
    return sit_base(k, 0, headkw=dict(eyes="open", mouth="pant", tilt=.08), paw=(114 + sin(p), 97 + 3 * sin(p)))


def climb(k, i, n):
    """Hangs on with the front paws and paddles with the hind legs."""
    p = 2 * PI * i / n
    c = Canvas()
    s = sin(p)
    k.wag = .6 * s
    k.tail(c, [(72, 108), (64, 104), (58, 96), (58, 86)])
    k.limb(c, [(95, 70), (102, 60), (108, 54), (112, 52)], (7.4, 6, 4.8, 4.4), dim=1, seed=4, paw_ang=-.2)
    k.limb(c, [(90, 102), (103, 101 + 6 * s), (97, 111 + 5 * s), (104 + 3 * cos(p), 117 + 5 * s)], (9.4, 7.8, 5, 4.5), dim=1, seed=2, paw_ang=.3)
    sd = k.body(c, [(84, 99, 14), (89, 69, 16), (85, 84, 12), (89, 59, 11)], ((84, 102), (89, 64), 15))
    k.limb(c, [(91, 74), (101, 68), (107, 61), (112, 58)], (7.6, 6.2, 4.9, 4.4), seed=3, paw_ang=-.2)
    k.limb(c, [(85, 104), (99, 103 - 6 * s), (92, 113 - 5 * s), (100 - 3 * cos(p), 119 - 5 * s)], (9.6, 8, 5.2, 4.5), seed=1, paw_ang=.3)
    k.neck(c, sd < 0, (89, 61), -88)
    k.head(c, 89, 44, tilt=-.12 + .04 * s, pitch=-.4, yaw=.4, look=(.3, -.6), mouth="pant", flap=.15 * s)
    return c.finish()


def fall(k, i, n):
    s = sin(2 * PI * i / n)
    k.flap = .8 + .2 * s
    return four(k, (59, 84), (95, 86), (113, 66), [(63 + 4 * s, 114), (114 - 4 * s, 114), (49 - 4 * s, 115), (106 + 4 * s, 116)], [(47, 76), (40, 66), (38 + 3 * s, 54), (36 + 5 * s, 46)],
                headkw=dict(tilt=.1, eyes="wide", pitch=.2, look=(.2, .5), mouth="open"))


def corner_sit(k, i, n):
    """Sits upright at the corner, front paws on the very edge, tail sweeping; it looks down the side."""
    p = 2 * PI * i / n
    c = Canvas()
    b = round(.7 * sin(p))
    w = sin(2 * p)
    k.tail(c, [(62, 110), (52, 115), (43, 113 - 2 * abs(w)), (38 + 6 * w, 106 - 3 * w)])
    front_hang(k, c, 103, 97 + b, 10, 20, 2 + 1.5 * sin(p), 4, dim=1)
    sd = k.body(c, [(74, 103, 15.5), (95, 84 + b, 14.5), (84, 93 + b, 14), (100, 76 + b, 11.5)], ((72, 106), (99, 80 + b), 15))
    foot = ellipse(86, G - 4.2, 10, 4.6)
    hs = smin(ellipse(74, 106, 14.5 * k.b, 13.2, -.3), foot, 3)
    mk = body_marks((72, 106), (99, 80), 15)
    mk[foot < 1] |= paw_bits()
    c.fur(hs, shade(hs, 13, 0, .03), mk, crease=(XX > 72))
    for tx in (90, 93.5):
        toe(c, tx, G - 2.6, hs < -.5)
    k.leg(c, (97, 93 + b), (99, G), seed=3)
    k.neck(c, sd < 0, (101, 80 + b), -78)
    k.head(c, 104, 57 + b, eyes="closed" if i == n - 2 else "open", tilt=.10 + .05 * sin(p), pitch=.2, yaw=.4, look=(.3, .6), mouth="pant" if i % 2 else "open")
    return c.finish()


def corner_watch(k, i, n):
    """Looks down and barks."""
    p = 2 * PI * i / n
    o = i in (2, 3, 6)
    c = Canvas()
    k.wag = sin(2 * p)
    corner_body(k, c, 0, p, swing=2, up=3)
    k.head(c, 98 + o, 79 - o, eyes="open", tilt=.16 - .1 * o, pitch=.3, yaw=.45, look=(.3, .7), mouth="meow" if o else "closed", flap=.3 * o)
    return c.finish()


def sleep_side(k, i, n):
    """Runs in a dream."""
    p = 2 * PI * i / n
    return side_pose(k, sin(p), twitch=4 * sin(3 * p) if i in (3, 4, 5, 6) else 0)


def sleep_back(k, i, n):
    """Belly up, paws kicking now and then."""
    p = 2 * PI * i / n
    return back_pose(k, sin(p), 3 * sin(4 * p) if i in (4, 5, 6) else .6 * sin(p))


def sleep_loaf(k, i, n):
    p = 2 * PI * i / n
    return sphinx(k, round(sin(p)), dict(eyes="closed", tilt=.06, pitch=.3), head=(104, 95))


def bed_knead(k, i, n):
    """Digs in the bed, then lies down."""
    if i < 16:
        p = 2 * PI * i / 4
        a, b = sin(p), -sin(p)
        k.wag = .8 * sin(p / 2)
        return four(k, (60, 88), (94, 98), (112, 88 + a), [(68, G - 2), (112 + 6 * a, G - 2 - 5 * max(0, cos(p))), (56, G), (106 + 6 * b, G - 5 * max(0, -cos(p)))], DT,
                    neck_deg=-35, headkw=dict(tilt=.2, pitch=.35, eyes="open", look=(.2, .7), flap=.15 * a))
    q = i - 16
    if q == 0:
        return sphinx(k, 0, dict(eyes="open", mouth="closed"))
    return curl(k, 0, "half" if q < 3 else "closed", head=(101, [92, 97, 101, 101][min(q - 1, 3)]), up=[.8, .4, 0, 0][min(q - 1, 3)])


def bed_flop(k, i, n):
    """Circles the head, sighs and drops."""
    if i < 4:
        t = [.1, -.1, .12, .2][i]
        return stand(k, hd=(0, 2 * i), headkw=dict(eyes="half", tilt=t, mouth="open" if i == 1 else "closed"))
    if i < 6:
        j = i - 4
        return sphinx(k, 0, dict(eyes="half", tilt=.1 + .15 * j, mouth="closed"), head=(103, 84 + 5 * j))
    if i == 6:
        return side_pose(k, 2, "closed", head=(107, 100), tilt=.35)
    return side_pose(k, [-1.5, .8, 0, 0, 0][min(i - 7, 4)], "closed" if i != 10 else "half")


def wake(k, i, n):
    """Lifts the head, stands up and shakes the whole body."""
    if i < 3:
        return curl(k, 0, ["closed", "half", "half"][i], head=(101, [101, 99, 96][i]))
    if i < 5:
        return sphinx(k, 0, dict(eyes=["half", "open"][i - 3]))
    if i < 11:
        s = [1, -1][i % 2]
        k.wag = 1.2 * s
        return stand(k, b=s, hip=-s, hd=(2 * s, 1), headkw=dict(tilt=.3 * s, eyes="closed", yaw=.25 + .3 * s, flap=.9))
    return stand(k, headkw=dict(mouth="pant" if i == 12 else "closed"))


ANIMATIONS = dict(Q.ANIMATIONS)
_own = {"idle": (idle, 8, 150, True), "look": (look, 10, 200, False), "walk": (walk, 12, 60, True), "run": (run, 10, 48, True), "sit": (sit, 8, 150, True),
        "groom": (groom, 8, 120, True), "washface": (washface, 8, 65, True), "stretch": (stretch, 8, 170, False), "yawn": (yawn, 7, 170, False), "loaf": (loaf, 8, 220, True),
        "sleep_side": (sleep_side, 12, 160, True), "sleep_back": (sleep_back, 8, 280, True), "sleep_loaf": (sleep_loaf, 8, 320, True), "bed_knead": (bed_knead, 21, 100, False),
        "bed_flop": (bed_flop, 13, 150, False), "wake": (wake, 13, 110, False), "corner_sit": (corner_sit, 10, 150, True), "corner_watch": (corner_watch, 8, 140, True), "fall": (fall, 4, 80, True), "climb": (climb, 8, 70, True),
        "stalk": (stalk, 8, 100, True), "wiggle": (wiggle, 6, 90, True), "pounce": (pounce, 5, 90, False), "play": (play, 8, 70, True), "eat": (eat, 6, 110, True),
        "petted": (petted, 12, 90, True), "speak": (speak, 6, 110, False), "wave": (wave, 6, 120, True)}
ANIMATIONS.update(_own)
