"""Drawing engine for the cat: shapes are signed distance fields, shaded and quantised to palette slots.

Every frame holds two byte planes:
  slot  what a pixel is (fur shade 0-3, outline, iris, nose, ...). Colours are chosen later by the app.
  mark  eight marking bits (see M_*), drawn in body-part coordinates so that markings follow the animation.
Add-ons are extra slot planes, one per add-on, already occluded by the parts in front of them.
"""
import numpy as np

W, H, GROUND = 160, 160, 120  # 40 px below the ground line for paws that hang over a corner
YY, XX = np.mgrid[0:H, 0:W].astype(float)
XX += 0.5
YY += 0.5
PX, PY = XX.copy(), YY.copy()  # pixel coordinates; XX and YY are drawing coordinates, see set_scale
K = dict(s=1.0, dog=False)


def set_scale(s):
    """Draws the whole cat smaller around the middle of the ground line. Outlines stay one pixel wide."""
    K["s"] = s
    XX[:] = W / 2 + (PX - W / 2) / s
    YY[:] = GROUND + (PY - GROUND) / s


def to_pixel(x, y):
    return W / 2 + (x - W / 2) * K["s"], GROUND + (y - GROUND) * K["s"]

SLOTS = ["none", "outline", "fur0", "fur1", "fur2", "fur3", "ear0", "ear1", "nose0", "nose1", "pad", "whisker",
         "irisL0", "irisL1", "irisR0", "irisR1", "pupil", "glint", "mouth", "crease", "lid", "tongue", "rim",
         "a0", "a1", "a2", "b0", "b1", "b2", "aline", "lens", "lensglint"]
S = {n: i for i, n in enumerate(SLOTS)}
M_TABBY, M_TUX, M_BICOLOUR, M_CALICO_ORANGE, M_CALICO_BLACK, M_TORTIE, M_POINT, M_BELLY = (1 << i for i in range(8))
LIGHT = np.array([-0.45, -0.72, 0.53])
LIGHT = LIGHT / np.linalg.norm(LIGHT)


# ---- distance fields -------------------------------------------------------------------------------------------
def circle(x, y, r, X=None, Y=None):
    X, Y = (XX, YY) if X is None else (X, Y)
    return np.hypot(X - x, Y - y) - r


def ellipse(x, y, rx, ry, ang=0.0, X=None, Y=None):
    X, Y = (XX, YY) if X is None else (X, Y)
    c, s = np.cos(ang), np.sin(ang)
    dx, dy = X - x, Y - y
    px, py = (c * dx + s * dy) / rx, (-s * dx + c * dy) / ry
    k = np.hypot(px, py)
    g = np.hypot(px / rx, py / ry) + 1e-9
    return np.where(k < 1e-6, -min(rx, ry), k * (k - 1) / g)


def capsule(a, b, ra, rb, X=None, Y=None):
    """Tapered capsule; returns (distance, position along it 0-1)."""
    X, Y = (XX, YY) if X is None else (X, Y)
    ax, ay = a
    bx, by = b
    vx, vy = bx - ax, by - ay
    t = np.clip(((X - ax) * vx + (Y - ay) * vy) / (vx * vx + vy * vy + 1e-9), 0, 1)
    return np.hypot(X - ax - t * vx, Y - ay - t * vy) - (ra + (rb - ra) * t), t


def polygon(pts, X=None, Y=None):
    X, Y = (XX, YY) if X is None else (X, Y)
    pts = np.array(pts, float)
    d = np.full(X.shape, 1e9)
    inside = np.zeros(X.shape, bool)
    for i in range(len(pts)):
        (ax, ay), (bx, by) = pts[i], pts[i - 1]
        d = np.minimum(d, capsule((ax, ay), (bx, by), 0, 0, X, Y)[0])
        cross = ((ay > Y) != (by > Y)) & (X < (bx - ax) * (Y - ay) / (by - ay + 1e-12) + ax)
        inside ^= cross
    return np.where(inside, -d, d)


def smin(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b * (1 - h) + a * h - k * h * (1 - h)


def noise(u, v, seed):
    """Smooth value noise, roughly 0-1."""
    rng = np.random.RandomState(seed)
    g = rng.rand(32, 32)
    iu, iv = np.floor(u).astype(int), np.floor(v).astype(int)
    fu, fv = u - iu, v - iv
    fu, fv = fu * fu * (3 - 2 * fu), fv * fv * (3 - 2 * fv)
    q = lambda a, b: g[a % 32, b % 32]
    return (q(iu, iv) * (1 - fu) + q(iu + 1, iv) * fu) * (1 - fv) + (q(iu, iv + 1) * (1 - fu) + q(iu + 1, iv + 1) * fu) * fv


def spline(pts, n=26):
    """Catmull-Rom through the points."""
    p = np.array(pts, float)
    p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    out = []
    segs = len(p) - 3
    for i in range(n):
        s = i / (n - 1) * segs
        k = min(int(s), segs - 1)
        t = s - k
        a, b, c, d = p[k:k + 4]
        out.append(0.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (-a + 3 * b - 3 * c + d) * t ** 3))
    return np.array(out)


def shade(sd, R, dim=0, bias=0.0):
    """Quantised fur shade 0-3 from a rounded height field built on the distance field."""
    d = np.clip(-sd, 0, R)
    h = np.sqrt(np.maximum(0, R * R - (R - d) ** 2))
    gy, gx = np.gradient(h * K["s"])
    n = np.sqrt(gx * gx + gy * gy + 1)
    l = (-gx * LIGHT[0] - gy * LIGHT[1] + LIGHT[2]) / n
    l = l + (noise(XX / 2.2, YY / 2.2, 5) - 0.5) * 0.10 + bias
    q = np.select([l < 0.12, l < 0.50, l < 0.86], [0, 1, 2], 3) - dim
    return np.clip(q, 0, 3)


def erode(m):
    p = np.pad(m, 1)
    return m & p[:-2, 1:-1] & p[2:, 1:-1] & p[1:-1, :-2] & p[1:-1, 2:]


def patches(u, v, seed, thr, scale):
    return noise(u * scale + seed * 1.7, v * scale + seed * 0.9, seed) > thr


class Canvas:
    def __init__(self):
        self.slot = np.zeros((H, W), np.uint8)
        self.mark = np.zeros((H, W), np.uint8)
        self.whisk = np.zeros((H, W), bool)
        self.layers = {}

    def fur(self, sd, sh, marks, crease=None):
        m = sd < 0
        under = self.slot > 0
        edge = m & ~erode(m) & under
        self.slot[m] = (S["fur0"] + sh)[m]
        self.mark[m] = marks[m]
        if crease is None:
            crease = np.ones_like(m)
        e = edge & crease
        self.slot[e] = S["crease"]
        for l in self.layers.values():
            l[m] = 0

    def put(self, mask, slot, mark=0):
        self.slot[mask] = S[slot] if isinstance(slot, str) else slot[mask]
        if isinstance(mark, np.ndarray):
            self.mark[mask] = mark[mask]
        for l in self.layers.values():
            l[mask] = 0

    def layer(self, name):
        return self.layers.setdefault(name, np.zeros((H, W), np.uint8))

    def addon(self, name, sd, ramp="a", R=5, outline=True, flat=None):
        m = sd < 0
        l = self.layer(name)
        if flat:
            l[m] = S[flat]
        else:
            sh = np.clip(shade(sd, R) - 0, 0, 3)
            l[m] = (S[ramp + "0"] + np.minimum(2, np.maximum(0, sh - 1)))[m]
        if outline:
            l[m & ~erode(m)] = S["aline"]

    def finish(self, clip_below=None, floor=False):
        """clip_below hides what is behind an edge; floor flattens the cat on the ground line."""
        if floor:
            cut = PY > GROUND + 1
            self.slot[cut] = 0
            self.whisk[cut] = False
            for l in self.layers.values():
                l[cut] = 0
        if clip_below is not None:
            cut = PY > clip_below
            self.slot[cut] = 0
            self.whisk[cut] = False
            for l in self.layers.values():
                l[cut] = 0
        solid = self.slot > 0
        p = np.pad(solid, 1)
        inner = p[:-2, 1:-1] & p[2:, 1:-1] & p[1:-1, :-2] & p[1:-1, 2:]
        if clip_below is not None:  # no outline along the clipping edge
            row = int(clip_below) - 1
            inner[row] |= p[row, 1:-1] & solid[row]
        self.slot[solid & ~inner] = S["outline"]
        w = self.whisk & ~(self.slot > 0)
        self.slot[w] = S["whisker"]
        self.mark[self.slot == 0] = 0
        return self


def mirror(c):
    for nm in ("slot", "mark", "whisk"):
        setattr(c, nm, getattr(c, nm)[:, ::-1].copy())
    c.layers = {k: v[:, ::-1].copy() for k, v in c.layers.items()}
    out = c.slot.copy()
    for q in "01":
        out[c.slot == S["irisL" + q]] = S["irisR" + q]
        out[c.slot == S["irisR" + q]] = S["irisL" + q]
    c.slot = out
    return c


# ---- cat parts -------------------------------------------------------------------------------------------------
def ik(root, foot, l1, l2, bend):
    root, foot = np.array(root, float), np.array(foot, float)
    v = foot - root
    d = np.hypot(*v)
    d2 = np.clip(d, abs(l1 - l2) + 0.1, l1 + l2 - 0.1)
    a = (l1 * l1 - l2 * l2 + d2 * d2) / (2 * d2)
    h = np.sqrt(max(0, l1 * l1 - a * a))
    u = v / (d + 1e-9)
    perp = np.array([u[1], -u[0]])  # +bend = towards +x when the leg points down
    return root + u * a + perp * h * bend


def toe(c, x, y, mask, h=1.7):
    m = (np.abs(XX - x) < 0.58 / K["s"]) & (np.abs(YY - y) < h) & mask
    c.slot[m] = S["crease"]


def limb(c, pts, radii, paw_ang=0.0, dim=0, seed=1, crease_from=0.35, paw=(6.8, 4.2), paw_at=None, toes=True, r=1.0):
    """A curved limb through the points, ending in a paw."""
    p = spline(pts, 16)
    n = len(p) - 1
    sd, t = np.full((H, W), 1e9), np.zeros((H, W))
    rr = np.interp(np.linspace(0, 1, n + 1), np.linspace(0, 1, len(radii)), radii) * r
    for i in range(n):
        d, tt = capsule(p[i], p[i + 1], rr[i], rr[i + 1])
        t = np.where(d < sd, (i + tt) / n, t)
        sd = np.minimum(sd, d)
    ca, sa = np.cos(paw_ang), np.sin(paw_ang)
    px, py = paw_at if paw_at is not None else (p[-1][0] + 2.2 * ca, p[-1][1] + 2.2 * sa)
    dp = ellipse(px, py, paw[0] * r, paw[1] * r ** .5, paw_ang)
    t = np.where(dp < sd + 1.0, 1.0, t * 0.9)
    sd = smin(sd, dp, 2.5)
    root = pts[0]
    mk = np.zeros((H, W), np.uint8)
    wob = noise(XX / 5, YY / 5, seed) * 1.2
    mk[(np.sin(t * 19 + wob) > 0.45) & (t < 0.9) & (t > 0.12)] |= M_TABBY
    mk[t > 0.80 + 0.06 * (wob - 0.6)] |= M_TUX
    mk[t > 0.30 + 0.1 * (wob - 0.6)] |= M_BICOLOUR
    mk[t > 0.55 + 0.1 * (wob - 0.6)] |= M_POINT
    mk[patches(XX / 18 - root[0] / 18, t, seed + 20, 0.64, 2.4) & (t < .85)] |= M_CALICO_ORANGE
    mk[patches(XX / 18 - root[0] / 18, t, seed + 31, 0.72, 2.4) & (t < .85)] |= M_CALICO_BLACK
    mk[patches(XX / 9 - root[0] / 9, t * 2, seed + 40, 0.52, 2.2)] |= M_TORTIE
    if K["dog"]:
        import dogdraw
        mk = dogdraw.limb_marks(t, root, seed)
    c.fur(sd, shade(sd, 8, dim), mk, crease=t > crease_from)
    if toes:
        for off in (1.2, 4.4):
            for q in np.linspace(-0.2, 2.2, 5):  # short line across the front of the paw
                tx, ty = px + off * ca - q * sa, py + off * sa + q * ca
                m = (np.abs(XX - tx) < .55 / K["s"]) & (np.abs(YY - ty) < .55 / K["s"]) & (sd < -0.8)
                c.slot[m] = S["crease"]
    return sd


def draw_leg(c, root, foot, bend=0, dim=0, rear=False, seed=1, paw_ang=None, l1=0, l2=0, crease_from=0.35, r=1.0, lift=None, L=1.0):
    """Standing or stepping leg. Hind legs: knee forwards, hock backwards. Front legs: elbow backwards, flexible wrist."""
    fx, fy = float(foot[0]), float(foot[1])
    lift = np.clip(GROUND - 2 - fy, 0, 9) if lift is None else lift
    dx = fx - root[0]
    if paw_ang is None:
        paw_ang = lift * (0.085 if dx < 4 else -0.02)
    base = (fx - 1.2 * np.cos(paw_ang), fy - 3.8 - 1.2 * np.sin(paw_ang))
    if rear:
        th = np.clip(0.50 + 0.038 * dx, -0.75, 1.15) + lift * 0.03
        hock = (base[0] - 8.5 * L * np.sin(th), base[1] - 8.5 * L * np.cos(th))
        knee = ik(root, hock, 10.5 * L, 10.5 * L, 1)
        limb(c, [root, knee, hock, base], (9.2, 7.6, 4.6, 4.3), paw_ang, dim, seed, crease_from, r=r,
             paw_at=(fx + 1.5 * np.cos(paw_ang), fy - 3.6 + 1.5 * np.sin(paw_ang)))
    else:
        ph = np.clip(-0.015 * dx, -.3, .5) + lift * 0.10
        wrist = (base[0] + 5.5 * L * np.sin(ph), base[1] - 5.5 * L * np.cos(ph))
        elbow = ik(root, wrist, 9.2 * L, 9.2 * L, -0.8)
        limb(c, [root, elbow, wrist, base], (7.4, 5.9, 4.7, 4.4), paw_ang, dim, seed, crease_from, r=r,
             paw_at=(fx + 1.5 * np.cos(paw_ang), fy - 3.6 + 1.5 * np.sin(paw_ang)))
    return foot


def draw_tail(c, pts, dim=0, r0=5.0, r1=3.6, seed=3):
    p = spline(pts)
    sd = np.full((H, W), 1e9)
    t = np.zeros((H, W))
    n = len(p) - 1
    for i in range(n):
        f0, f1 = i / n, (i + 1) / n
        rr = lambda f: r0 + (r1 - r0) * f + (1.9 if K["dog"] else 0.9) * np.sin(np.pi * f)
        d, tt = capsule(p[i], p[i + 1], rr(f0), rr(f1))
        t = np.where(d < sd, f0 + tt * (f1 - f0), t)
        sd = np.minimum(sd, d)
    mk = np.zeros((H, W), np.uint8)
    mk[(np.sin(t * 30) > 0.35) | (t > 0.9)] |= M_TABBY
    mk[t > 0.86] |= M_TUX | M_BICOLOUR
    mk[:] |= M_POINT
    mk[(t < 0.45)] |= M_CALICO_BLACK
    mk[(t >= 0.45) & (t < 0.8)] |= M_CALICO_ORANGE
    mk[np.sin(t * 17 + noise(XX / 4, YY / 4, seed) * 3) > 0.1] |= M_TORTIE
    if K["dog"]:
        import dogdraw
        mk = dogdraw.tail_marks(t, seed)
    c.fur(sd, shade(sd, 6, dim), mk, crease=t > 0.04)


def body_marks(hip, chest, r, front=False):
    hip, chest = np.array(hip, float), np.array(chest, float)
    a = chest - hip
    L = np.hypot(*a)
    a = a / L
    n = np.array([-a[1], a[0]])
    u = ((XX - hip[0]) * a[0] + (YY - hip[1]) * a[1]) / L
    v = ((XX - hip[0]) * n[0] + (YY - hip[1]) * n[1]) / r
    if K["dog"]:
        import dogdraw
        return dogdraw.body_marks(u, v, front)
    mk = np.zeros((H, W), np.uint8)
    wob = noise(u * 4, v * 3, 11) * 1.8
    if front:
        av = np.abs(v)
        mk[(np.sin(u * 22 + wob) > 0.4) & (av > 0.55)] |= M_TABBY
        mk[av < 0.5] |= M_BELLY
        mk[(av < 0.62) & (u > 0.3)] |= M_TUX
        mk[av < 0.85] |= M_BICOLOUR
    else:
        mk[(np.sin(u * 23 + wob + v * 1.4) > 0.35) & (v < 0.55) & (v > -0.75)] |= M_TABBY
        mk[(v <= -0.68) & (u < 0.95)] |= M_TABBY
        mk[v > 0.55] |= M_BELLY
        mk[(v > 0.62 + 0.12 * (wob - .9)) | ((u > 0.98) & (v > -0.1 + 0.2 * (wob - .9)))] |= M_TUX
        mk[(v > 0.10 + 0.35 * (wob - .9)) | (u > 0.92 + 0.1 * (wob - .9))] |= M_BICOLOUR
    mk[patches(u, v * .5, 21, 0.56, 2.6)] |= M_CALICO_ORANGE
    mk[patches(u + .4, v * .5, 34, 0.62, 2.6)] |= M_CALICO_BLACK
    mk[noise(u * 6, v * 3, 44) * .65 + noise(u * 15, v * 8, 45) * .35 > 0.52] |= M_TORTIE
    return mk


def draw_body(c, blobs, axis, k=14, dim=0, front=False, crease=None, R=15):
    sd = None
    for b in blobs:
        d = ellipse(*b) if len(b) >= 4 else circle(*b)
        sd = d if sd is None else smin(sd, d, k)
    r = max(b[2] for b in blobs[:2])
    mk = body_marks(axis[0], axis[1], axis[2] if len(axis) > 2 else r, front)
    c.fur(sd, shade(sd, R, dim), mk, crease)
    return sd


def draw_blob(c, sd, axis, R=13, crease=None, dim=0, bias=0):
    """Extra fur volume (haunch, shoulder) that carries body markings."""
    c.fur(sd, shade(sd, R, dim, bias), body_marks(*axis), crease)


# ---- head ------------------------------------------------------------------------------------------------------
def draw_head(c, x, y, tilt=0.0, yaw=0.25, eyes="open", look=(0, 0), mouth="closed", ears=0.0, kitten=False, scale=1.0,
              pitch=0.0, back=False):
    """tilt: radians, positive = nose down to the right. yaw: -1..1 turn. back: seen from behind, no face. pitch: features shift down (+) or up (-)."""
    ca, sa = np.cos(tilt), np.sin(tilt)
    X = (ca * (XX - x) + sa * (YY - y)) / scale
    Y = (-sa * (XX - x) + ca * (YY - y)) / scale
    fx, fy = yaw * 5.5, pitch * 5
    w = 20.5
    lw = max(1.0, 1.0 / (scale * K["s"]))  # keeps thin lines one pixel wide on small heads
    earh, earw = (3.0, 0.92) if kitten else (0.0, 1.0)
    # ears (far ear first)
    for side in (1, -1):
        ex = side * 11.5 + fx * 0.45
        spread = ears * 5 * side
        tip = (ex + side * 4.5 + spread, -26.5 + earh + abs(ears) * 7)
        a, b = (ex - side * 7.0 * earw, -11.5), (ex + side * 7.6 * earw, -6.5)
        sd = polygon([a, tip, b], X, Y) - 1.6
        mk = np.zeros((H, W), np.uint8)
        mk[:] = M_POINT
        mk[Y < -22 + earh] |= M_TABBY
        mk[:] |= (M_CALICO_ORANGE if side > 0 else M_CALICO_BLACK)
        if side > 0:
            mk[:] |= M_TORTIE
        c.fur(sd, shade(sd, 6, 0), mk, crease=Y < -16)
        inn = polygon([(ex - side * 3.6, -11), (tip[0] - side * 0.6, tip[1] + 5.5), (ex + side * 4.2, -9)], X, Y)
        if back:
            continue
        c.put(inn < 0, np.where(X * side > ex * side + 1.5, S["ear1"], S["ear0"]).astype(np.uint8))
        # fur tuft in front of the ear opening
        for q in (0.0, 2.4):
            tuft, _ = capsule((ex - side * (3.2 - q), -10), (ex - side * (0.4 - q), -16 + q), 1.0, 0.3, X, Y)
            c.put((tuft < 0) & (inn < 1.5), "fur3", mk)
    # skull and cheeks
    sd = ellipse(0, -1.5, w - 1.0, 17.5, 0, X, Y)
    cheek = 11.0 if kitten else 10.5
    for side in (1, -1):
        sd = smin(sd, ellipse(side * (w - 11.5) + fx * .25, 5.0, cheek, 9.5, 0, X, Y), 5)
    sd = smin(sd, ellipse(fx * 1.1, 8.0, 9.5, 8.0, 0, X, Y), 4)
    # cheek fur: small saw teeth on the silhouette
    ang = np.arctan2(Y, X)
    tooth = np.where((Y > 3) & (Y < 13) & (np.abs(X) > 12), np.abs(np.sin(Y * 1.15)) * 1.3, 0)
    sd = (sd - tooth) * scale
    mk = np.zeros((H, W), np.uint8)
    U, V = X - fx, Y - fy
    # tabby: forehead "M", crown stripes, cheek bars
    au = np.abs(U)
    mk[(np.abs(au - 2.6 - (V + 8) * -0.12) < 1.0) & (V < -6) & (V > -17)] |= M_TABBY
    mk[(np.abs(au - 8.0 + (V + 8) * 0.25) < 1.2) & (V < -8) & (V > -18)] |= M_TABBY
    mk[(np.abs(V + 6.4 - np.abs(au - 5.3) * 0.75) < 0.9) & (au < 8.2) & (au > 2.0)] |= M_TABBY
    for q in (2.0, 7.0):
        mk[(np.abs(V - q - (au - 12) * 0.20) < 1.1) & (au > 12.5)] |= M_TABBY
    muzzle = ellipse(0, 8.2, 9.5, 7.0, 0, U, V) < 0
    mk[muzzle | ((au < 1.6 + (V + 9) * 0.16) & (V > -9))] |= M_TUX
    mk[muzzle | ((au < 2.5 + (V + 14) * 0.36) & (V > -14)) | (V > 9)] |= M_BICOLOUR
    mk[ellipse(0, 3.0, 13.5, 12.5, 0, U, V) < noise(X / 3, Y / 3, 8) * 2] |= M_POINT
    mk[ellipse(0, 9.0, 8.5, 6.0, 0, U, V) < 0] |= M_BELLY
    mk[(U > 2.5 + np.sin(V * .5) * 1.5) & (V < 4)] |= M_CALICO_ORANGE
    mk[(U < -3.5 + np.sin(V * .6) * 1.5) & (V < 1)] |= M_CALICO_BLACK
    mk[(U > 0) ^ (noise(X / 4, Y / 4, 46) > 0.62)] |= M_TORTIE
    c.fur(sd, shade(sd, 17, 0, 0.04), mk, crease=YY > y + 2)
    hm = sd < -0.5
    if back:
        back_of_head(c, X, Y, fx, sd, mk)
        head_addons(c, X, Y, U, V, fx, yaw, sd, 0, lw)
        for nm in ("glasses", "sunglasses"):
            c.layers[nm][:] = 0
        return dict(x=x, y=y, tilt=tilt, mouth=(x, y + 8))

    # muzzle pads: lighter bulge
    pads = np.minimum(ellipse(-3.8, 9.4, 5.2, 4.2, 0, U, V), ellipse(3.8, 9.4, 5.2, 4.2, 0, U, V))
    c.put((pads < 0) & hm & (c.slot >= S["fur0"]) & (c.slot <= S["fur2"]), "fur3")

    # eyes
    EY = 1.2 if kitten else -0.5
    big = 1.12 if kitten else 1.0
    for side, nm in ((-1, "L"), (1, "R")):
        sq = 1.0 - 0.22 * yaw * side if yaw * side > 0 else 1.0 - 0.06 * abs(yaw)
        ex = side * 8.4
        u, v = (U - ex) / sq, V - EY
        if eyes in ("closed", "happy"):
            s = 1 if eyes == "closed" else -1
            arc = np.abs(v - s * (2.2 - u * u * 0.11)) < 0.95 * lw
            c.put(arc & (np.abs(u) < 5.4) & hm, "lid")
            continue
        ry = {"open": 5.8, "wide": 6.6, "half": 5.8, "sly": 5.8}[eyes] * big
        rx = (5.6 if eyes != "wide" else 6.0) * big
        slant = side * u * 0.12
        e = ellipse(0, 0, rx, ry, 0, u, v - slant)
        lidcut = {"half": -0.4, "sly": -1.8}.get(eyes, -99)
        op = (e < 0) & (v - slant > lidcut) & hm
        c.put((e < 1.1) & (v - slant > lidcut - 1.2) & hm, "lid")
        c.put(op, np.where(v > 0.5, S["iris" + nm + "1"], S["iris" + nm + "0"]).astype(np.uint8))
        lx, ly = look
        prx = {"open": 2.5, "wide": 4.3, "half": 2.1, "sly": 1.6}[eyes] * big * (1.25 if kitten else 1)
        pu = ellipse(lx * 1.6, ly * 1.4, prx, ry - 1.2, 0, u, v) < 0
        c.put(pu & op, "pupil")
        g1 = (np.abs(u + 1.6 - lx) < 1.3 * lw) & (np.abs(v + 2.4 - ly) < 1.3 * lw)
        g2 = (np.abs(u - 1.9 - lx) < 0.7 * lw) & (np.abs(v - 2.4 - ly) < 0.7 * lw)
        c.put((g1 | g2) & op, "glint")

    # nose and mouth
    nose = polygon([(-2.9, 5.2), (2.9, 5.2), (0, 8.2)], U, V) - 0.5
    c.put((nose < 0) & hm, np.where(V > 6.3, S["nose0"], S["nose1"]).astype(np.uint8))
    stem = (np.abs(U) < 0.55 * lw) & (V > 8) & (V < 10.2)
    for side in (-1, 1):
        stem |= (np.abs(np.hypot(U - side * 2.5, V - 9.6) - 2.4) < 0.6 * lw) & (V > 10)
    c.put(stem & hm, "mouth")
    if mouth in ("open", "meow", "lick"):
        mo = ellipse(0, 12.6, 2.7, 2.6 if mouth == "open" else 3.4, 0, U, V)
        c.put((mo < 0) & hm & (V > 10.9), "mouth")
        c.put((ellipse(0, 14.2, 1.9, 1.6, 0, U, V) < 0) & hm & (V > 12), "tongue")
        if mouth == "lick":
            c.put((ellipse(0, 13.8, 2.0, 2.6, 0, U, V) < 0), "tongue")
    # whisker dots and whiskers
    for side in (-1, 1):
        for (du, dv) in ((4.6, 8.6), (6.4, 9.8), (4.4, 10.8)):
            c.put((np.abs(U - side * du) < .55 * lw) & (np.abs(V - dv) < .55 * lw) & hm, "crease")
        for k, (dy0, dy1) in enumerate(((8.4, 5.6), (9.8, 9.6), (11.2, 13.8))):
            length = 27.0 - (2.5 if side * yaw > 0 else 0)
            q = (side * U - 7.5) / (length - 7.5)
            line = (q > 0) & (q < 1) & (np.abs(V - (dy0 + (dy1 - dy0) * np.clip(q, 0, 1) ** 1.4)) < 0.5 * lw)
            c.whisk |= line
            c.put(line & (sd < 0) & (c.slot >= S["fur0"]) & (c.slot <= S["fur3"]) & (q > .25), "whisker")

    head_addons(c, X, Y, U, V, fx, yaw, sd, 1.4 if kitten else -0.2, lw)
    return dict(x=x, y=y, tilt=tilt, mouth=(x + (fx * ca - (11 + fy) * sa) * scale, y + (fx * sa + (11 + fy) * ca) * scale))


def back_of_head(c, X, Y, fx, sd, mk):
    """Replaces the face markings by stripes and patches for the back of the head."""
    m = np.zeros((H, W), np.uint8)
    m[(np.sin((X - fx * .3) * 1.05) > .45) & (Y < 6)] |= M_TABBY
    m[(X > 2) & (Y < 8)] |= M_CALICO_BLACK
    m[(X < -4) & (Y < 5)] |= M_CALICO_ORANGE
    m[(X > 0) ^ (noise(X / 4, Y / 4, 46) > 0.62)] |= M_TORTIE
    m[Y > 12] |= M_BICOLOUR
    fur = (sd < 0) & (c.slot >= S["fur0"]) & (c.slot <= S["fur3"])
    c.mark[fur] = m[fur]


def head_addons(c, X, Y, U, V, fx, yaw, sd, EY, lw):
    # round glasses
    def lens_shape(side, rx, ry, p):
        sq = 1.0 - 0.18 * yaw * side if yaw * side > 0 else 1.0
        u, v = np.abs((U - side * 8.6) / sq), np.abs(V - EY)
        return ((u / rx) ** p + (v / ry) ** p) ** (1 / p) * min(rx, ry) - min(rx, ry)
    for name, rx, ry, p in (("glasses", 8.0, 7.6, 2.2), ("sunglasses", 8.2, 6.2, 3.0)):
        l = c.layer(name)
        frame = np.zeros((H, W), bool)
        for side in (-1, 1):
            s = lens_shape(side, rx, ry, p)
            if name == "sunglasses":
                l[s < 0] = S["lens"]
                g = (s < -1.5) & (np.abs((U - side * 8.6) + (V - EY) + 3.2) < 1.0)
                l[g] = S["lensglint"]
            else:
                g = (s < -1.8) & (np.abs((U - side * 8.6) + (V - EY) + 5.6) < 0.8)
                l[g] = S["lensglint"]
            frame |= np.abs(s) < 0.9 * lw
        frame |= (np.abs(U) < 1.8) & (np.abs(V - EY + 1.6) < 0.9)
        for side in (-1, 1):
            frame |= (side * U > 15.6) & (np.abs(V - EY + 1.5) < 0.9) & (sd < 0)
        l[frame] = S["a1"]
        l[frame & (V < EY - 2)] = S["a2"]
        l[frame & (V > EY + 4)] = S["a0"]
    hx = fx * 0.55
    # party hat
    cone = polygon([(hx - 8.5, -13.0), (hx + 8.5, -13.0), (hx + 0.5, -35)], X, Y) - 0.8
    c.addon("partyhat", cone, "a", 8)
    l = c.layer("partyhat")
    stripe = (cone < -1) & (np.sin((Y + X * 0.35) * 0.95) > 0.35)
    l[stripe] = S["b1"]
    pom = circle(hx + 0.5, -36, 3.4, X, Y)
    c.addon("partyhat", pom, "b", 4)
    # beanie
    bean = np.maximum(ellipse(hx, -12, 14.5, 14.0, 0, X, Y), Y + 11.5)
    c.addon("beanie", bean, "a", 10)
    band = ((np.abs(X - hx) / 15.2) ** 4 + (np.abs(Y + 12.2) / 3.4) ** 4) ** .25 * 3.4 - 3.4
    c.addon("beanie", band, "b", 4)
    l = c.layer("beanie")
    l[(band < -1) & (np.mod(np.floor(X), 3) == 0)] = S["b0"]
    l[(bean < -1) & (band > 0) & (np.mod(np.floor(X - hx), 5) == 0)] = S["a0"]
    c.addon("beanie", circle(hx, -27, 3.8, X, Y), "b", 5)
    # top hat
    crown = np.maximum(np.abs(X - hx) - 8.5 - (-(Y + 14)) * 0.05, np.maximum(-(Y + 33), Y + 14))
    c.addon("tophat", crown, "a", 9)
    l = c.layer("tophat")
    l[(crown < -0.9) & (Y > -19) & (Y < -15)] = S["b1"]
    brim = ellipse(hx, -13.6, 15.5, 2.9, 0, X, Y)
    c.addon("tophat", brim, "a", 3)
    # Santa hat (fixed colours): the tip falls to the back
    hat = polygon([(hx - 13, -13.5), (hx + 13, -13.5), (hx + 6, -27), (hx - 5, -32), (hx - 17, -25), (hx - 19, -17), (hx - 14, -21)], X, Y) - 1.0
    c.addon("santahat", hat, "a", 9)
    c.addon("santahat", circle(hx - 18, -15, 4.2, X, Y), "b", 5)
    c.addon("santahat", ((np.abs(X - hx) / 15.4) ** 4 + (np.abs(Y + 12.6) / 3.6) ** 4) ** .25 * 3.6 - 3.6, "b", 4)
    # pumpkin worn as a hat (fixed colours)
    c.addon("pumpkin", np.minimum(capsule((hx, -29), (hx + 3, -34), 2.2, 1.8, X, Y)[0], ellipse(hx - 5, -30, 4.6, 2.2, .4, X, Y)), "b", 4)
    gourd = np.maximum(ellipse(hx, -20, 16, 11, 0, X, Y), Y + 11)
    c.addon("pumpkin", gourd, "a", 10)
    l = c.layer("pumpkin")
    for q in (-.72, -.28, .28, .72):  # ribs
        l[(gourd < -1) & (np.abs(X - hx - q * 15 * np.sqrt(np.clip(1 - ((Y + 20) / 11) ** 2, 0, 1))) < .7)] = S["a0"]
    # flower behind the near ear
    for k in range(5):
        a = k * 2 * np.pi / 5 + 0.3
        c.addon("flower", circle(-9 + hx + 4.2 * np.cos(a), -15 + 4.2 * np.sin(a), 3.5, X, Y), "a", 4)
    c.addon("flower", circle(-9 + hx, -15, 2.5, X, Y), "b", 3)


def draw_neck_addons(c, body_mask, p, axis_ang, half=14.0):
    """Collar family around the neck. p: centre of the collar; axis_ang: direction from chest to head (radians)."""
    ux, uy = np.cos(axis_ang), np.sin(axis_ang)
    al = (XX - p[0]) * ux + (YY - p[1]) * uy
    pe = -(XX - p[0]) * uy + (YY - p[1]) * ux
    al = al - pe * pe * 0.018  # curve: the sides rise towards the head
    band = np.where(body_mask, np.maximum(np.abs(al) - 2.7, np.abs(pe) - half), 9)
    front = (p[0] - ux * 1.0, p[1] - uy * 1.0)
    for name in ("collar", "bell", "tag"):
        c.addon(name, band, "a", 4)
        l = c.layer(name)
        l[(band < -1.2) & (np.mod(np.floor(pe), 6) == 0)] = S["a0"]
    bx, by = front[0] - ux * 1.5 + 1, front[1] + 6.6
    c.addon("bell", circle(bx, by, 4.1), "b", 5)
    l = c.layer("bell")
    l[(np.abs(YY - by - 0.8) < .5) & (np.abs(XX - bx) < 3)] = S["b0"]
    l[(np.abs(YY - by - 2.2) < 1) & (np.abs(XX - bx) < .9)] = S["aline"]
    tag = np.minimum(circle(bx - 1.6, by - .6, 2.9), circle(bx + 1.6, by - .6, 2.9))
    tag = np.minimum(tag, polygon([(bx - 4.2, by + .4), (bx + 4.2, by + .4), (bx, by + 5.6)]))
    c.addon("tag", tag, "b", 5)
    l = c.layer("tag")
    l[(np.abs(YY - by - 0.5) < .6) & (np.abs(XX - bx) < 1.6)] = S["b0"]
    for side in (-1, 1):
        wing = polygon([(front[0], front[1]), (front[0] + side * 10, front[1] - 5.5), (front[0] + side * 10, front[1] + 5.5)]) - 1.2
        c.addon("bowtie", wing, "a", 5)
    c.addon("bowtie", ((np.abs(XX - front[0]) / 3.2) ** 3 + (np.abs(YY - front[1]) / 3.6) ** 3) ** (1 / 3) * 3.2 - 3.2, "b", 4)
    px, py = -uy, ux
    tri = polygon([(p[0] + px * 13 + ux * 3, p[1] + py * 13 + uy * 3), (p[0] - px * 13 + ux * 3, p[1] - py * 13 + uy * 3),
                   (p[0] - ux * 6, p[1] - uy * 2 + 17)])
    tri = np.where(body_mask, np.maximum(tri, -1e9), 9)
    c.addon("bandana", np.minimum(tri, band), "a", 9)
    l = c.layer("bandana")
    dots = (np.mod(np.floor(XX), 6) < 2) & (np.mod(np.floor(YY) + (np.floor(XX / 6) % 2) * 3, 6) < 2)
    l[(tri < -1.6) & dots] = S["b2"]


ADDONS = ["collar", "bell", "tag", "bowtie", "bandana", "glasses", "sunglasses", "partyhat", "beanie", "tophat", "flower", "santahat", "pumpkin"]
# Add-ons with their own colours (main, detail); the others use the colours chosen by the user.
FIXED = {"santahat": ("#c62f3f", "#f4f1ea"), "pumpkin": ("#e2801f", "#4f7a34")}
