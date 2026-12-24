"""Cars of the families: sedan, coupe and limousine of 1931 with a hollow cabin, seats, hinged doors and loose parts.

Run through vehicles.py:
    blender -b --factory-startup --python Tools/Blender/vehicles.py -- export "Family sedan" "Family coupe" "Family limousine"
    blender -b --factory-startup --python Tools/Blender/vehicles.py -- review "Family sedan" out.jpg [open|cut|wreck|dented|lod1|lod2]

Every part is an object of its own with the pivot where the part turns: doors at the hinge, wheels at the hub, the bonnet at the
cowl, the steering wheel at its centre. The level of detail follows a '~': 'Door FL~0' is the close one, 'Door FL~1' the middle one,
and 'Far~2' is the whole car in one mesh. CarKit.cs in Unity reads these names. Empty objects are places: seats, door handles, lamps.
"""
import math
import random
import numpy as np
from kit import *
from vehicles import WHEEL_R, ease, ring, wheel

TRACK = .77                                             # half the distance between the wheels of one axle
FLOOR, SILL, DOOR_LOW, DOOR_TOP, RAIL = .47, .44, .545, 1.68, 1.72
WIN_LOW, WIN_TOP = 1.15, 1.60
SKIN = .045                                             # thickness of doors and body panels
SEAT = .76                                              # height of the cushion under a sitting person

SPECS = {
    "sedan": dict(front=1.58, rear=-1.42, nose=2.02, doors={"F": (-.085, .595), "R": (-.86, -.155)}, corner=-1.45, back=-1.93, quarter=(-1.38, -.97),
                  seats=(-.12, -1.33), upper="Lacquer", roof="Fabric", plate="7N 8421", bumper=-2.32),
    "coupe": dict(front=1.58, rear=-1.42, nose=2.02, doors={"F": (-.215, .595)}, corner=-1.45, back=-1.98, quarter=None, cabin=(-.50, -.80),
                  seats=(-.12,), upper="Lacquer", roof="Fabric", plate="3K 6107", bumper=-2.32),
    "limousine": dict(front=1.84, rear=-1.72, nose=2.32, doors={"F": (-.085, .595), "R": (-.97, -.155)}, corner=-1.62, back=-2.03, quarter=(-1.55, -1.08),
                      seats=(-.12, -1.46), upper="Lacquer2", roof="Lacquer2", plate="1A 100", bumper=-2.62),
}


class Car:
    """Measurements of one model at one level of detail."""

    def __init__(self, style, level):
        self.style, self.level = style, level
        self.__dict__.update(SPECS[style])
        self.cowl = .92
        n = self.nose
        self.wide = [(-9, .735), (-.9, .735), (.2, .74), (.62, .705), (self.cowl, .625), (n - .52, .465), (n, .375)]
        self.belt = [(-9, 1.09), (.2, 1.10), (self.cowl, 1.10), (n - .52, 1.075), (n, 1.05)]
        if style == "coupe":
            self.belt = [(-2.05, .80), (-1.5, .95), (-.95, 1.075), (-.7, 1.09), (.2, 1.10), (self.cowl, 1.10), (n - .52, 1.075), (n, 1.05)]

    def seg(self, close, mid, far):
        """A number of segments for this level."""
        return (close, mid, far)[self.level]

    def x(self, z, y):
        """Half width of the outer skin: straight sides, a soft shoulder at the waist, windows leaning inward."""
        w, h = ease(self.wide, z), ease(self.belt, z)
        if z < -.95:                                    # room for the rear wheels
            w -= .07 * min(1, (-.95 - z) / .3) * max(0, min(1, (.92 - y) / .14))
        if y <= h - .02:
            return float(np.interp(y, [SILL, .58, h - .10, h - .035, h - .02], [w * .955, w, w, w * .975, w * .965]))
        base = min(w * .965, .715)
        return base - .075 * (y - h) / (RAIL - 1.09)

    def section(self, z):
        """Half outline of bonnet and scuttle from the lower edge to the ridge."""
        w, h = ease(self.wide, z), ease(self.belt, z)
        hood = max(0, min(1, (z - self.cowl) / .12))
        top, dome = w * (1 - .10 * (1 - hood) - .22 * hood), .05 + .045 * hood
        return [(w, .60), (w, .77), (w * .995, h - .09), (w * .965, h - .03), (top * .92, h + dome * .22), (top * .80, h + dome * .55),
                (top * .45, h + dome * .9), (top * .02, h + dome)]


# ---------------------------------------------------------------- skins
def steps(a, b, longest):
    n = max(1, int(math.ceil(abs(b - a) / longest - 1e-6)))
    return [a + (b - a) * i / n for i in range(n + 1)]


def skin(m, material, pts, out, skip=(), flip=False):
    """Smooth surface through a grid of points. 'out' gives the outward direction at a point. Cells in 'skip' stay open."""
    pts = np.asarray(pts, float)
    rows, cols = pts.shape[:2]
    base = len(m.verts)
    m.verts.extend(list(pts.reshape(-1, 3)))
    along = np.cumsum([0] + [np.linalg.norm(pts[i + 1, cols // 2] - pts[i, cols // 2]) for i in range(rows - 1)])
    girth = np.cumsum([0] + [np.linalg.norm(pts[rows // 2, j + 1] - pts[rows // 2, j]) for j in range(cols - 1)])
    s = m.slot(material)
    for i in range(rows - 1):
        for j in range(cols - 1):
            if (i, j) in skip:
                continue
            q = [(i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)]
            p = [pts[a] for a in q]
            n = np.cross(p[2] - p[0], p[3] - p[1])
            if np.linalg.norm(n) < 1e-9:
                continue
            o = out(sum(p) / 4) * (-1 if flip else 1)
            if np.dot(n, o) > 0:                        # mirrored on export, see kit.Mesh.face
                q = q[::-1]
            m.faces.append(tuple(base + a * cols + b for a, b in q))
            m.uvs.append([(girth[b], along[a]) for a, b in q])
            m.mats.append(s)


def shell(m, outside, inside, pts, inner, out, skip=(), edge=None):
    """A panel with thickness: outer skin, lining, and closed edges round every opening."""
    pts, inner = np.asarray(pts, float), np.asarray(inner, float)
    skin(m, outside, pts, out, skip)
    skin(m, inside, inner, out, skip, True)
    rows, cols = pts.shape[:2]
    kept = {(i, j) for i in range(rows - 1) for j in range(cols - 1)} - set(skip)
    for i, j in kept:
        c = (pts[i, j] + pts[i + 1, j + 1]) / 2
        for ni, nj, a, b in ((i - 1, j, (i, j), (i, j + 1)), (i + 1, j, (i + 1, j), (i + 1, j + 1)), (i, j - 1, (i, j), (i + 1, j)), (i, j + 1, (i, j + 1), (i + 1, j + 1))):
            if (ni, nj) in kept:
                continue
            mid = (pts[a] + pts[b]) / 2
            t, o = unit(pts[b] - pts[a]), out(mid)
            away = mid - c
            away = away - t * np.dot(away, t) - o * np.dot(away, o) / max(1e-9, np.dot(o, o))
            m.face(edge or outside, [pts[a], pts[b], inner[b], inner[a]], away)


def side(m, car, s, outside, inside, zs, ys, skip=(), thick=SKIN, recess=0.0):
    """Flat stretch of the body side between given depths and heights."""
    pts = [[V(s * (car.x(z, y) - recess), y, z) for z in zs] for y in ys]
    inner = [[V(s * (car.x(z, y) - recess - thick), y, z) for z in zs] for y in ys]
    shell(m, outside, inside, pts, inner, lambda p: V(s, 0, 0), skip)


def heights(car, low, high):
    """Rows of a side panel, close together at the waist where the surface bends."""
    rows = [low, .58, .72, .86, .99, 1.055, 1.075, 1.09, WIN_LOW, 1.30, 1.45, WIN_TOP, high] if car.level == 0 else [low, .58, .99, 1.055, 1.09, WIN_LOW, WIN_TOP, high]
    return [low] + [r for r in rows[1:-1] if low + .012 < r < high - .012] + [high]


def pane(m, corners):
    m.face("CabinGlass", corners, V(0, 0, 1))


def moulding(m, car, s, zs, material="Chrome"):
    m.pipe(material, [V(s * (car.x(z, ease(car.belt, z) - .085) + .006), ease(car.belt, z) - .085, z) for z in zs], .0105, car.seg(6, 4, 3))


# ---------------------------------------------------------------- doors
def door(car, s, row):
    """One door: panel with window frame, trim, handles and hinges. Hung on the post between the seats."""
    z0, z1 = car.doors[row]
    name = "Door " + row + ("L" if s < 0 else "R")
    m, g = Mesh(name), Mesh(name + " glass")
    frame = .055
    zs = [z0] + steps(z0 + frame, z1 - frame, car.seg(.16, .3, .9)) + [z1]
    ys = heights(car, DOOR_LOW, DOOR_TOP)
    window = {(i, j) for i in range(len(ys) - 1) for j in range(1, len(zs) - 2) if WIN_LOW - .001 < ys[i] and ys[i + 1] < WIN_TOP + .001}
    belt = next(i for i, y in enumerate(ys) if y >= 1.09)
    if car.upper == "Lacquer":
        side(m, car, s, "Lacquer", "Fabric", zs, ys, window)
    else:
        side(m, car, s, "Lacquer", "Fabric", zs, ys[:belt + 1])
        side(m, car, s, car.upper, "Fabric", zs, ys[belt:], {(i - belt, j) for i, j in window})
    a, b = z0 + frame, z1 - frame
    q = lambda z, y, d: V(s * (car.x(z, y) - d), y, z)
    pane(g, [q(a, WIN_LOW, .024), q(b, WIN_LOW, .024), q(b, WIN_TOP, .024), q(a, WIN_TOP, .024)])
    loop = [q(a, WIN_LOW, -.002), q(b, WIN_LOW, -.002), q(b, WIN_TOP, -.002), q(a, WIN_TOP, -.002), q(a, WIN_LOW, -.002)]
    if car.level < 2:
        m.pipe("Chrome", loop, .007, car.seg(5, 3, 3))
    moulding(m, car, s, steps(z0 + .004, z1 - .004, .2))
    # The hinge is on the middle post: front doors open like a cupboard, rear doors the usual way.
    hinge, free = (z0, z1) if row == "F" else (z1, z0)
    inward = 1 if free > hinge else -1
    grip = V(s * (car.x(free, .955) + .030), .955, free - inward * .085)
    if car.level < 2:
        m.lathe("Chrome", grip - V(s * .034, 0, 0), [(.022, 0), (.022, .006), (.010, .010), (.010, .034)], (s, 0, 0), car.seg(12, 6, 4))
        m.bar("Chrome", grip + V(0, 0, inward * .012), grip - V(0, 0, inward * .105), .017, .013, .004)
        for y in (.68, 1.0, 1.62):
            m.tube("Chrome", V(s * (car.x(hinge, y) + .006), y - .035, hinge + inward * .004), V(s * (car.x(hinge, y) + .006), y + .035, hinge + inward * .004), .009, segments=car.seg(8, 5, 4))
    if car.level == 0:                                  # trim: arm rest, pull strap, winder and a pocket
        x = lambda z, y: s * (car.x(z, y) - SKIN)
        mid = (z0 + z1) / 2
        m.box("Leather", (x(mid, .92) - s * .022, .92, mid - inward * .04), (.05, .045, .34), None, .014)
        m.box("Leather", (x(mid, .73) - s * .006, .73, mid), (.012, .17, abs(z1 - z0) - .16), None, .005)
        m.lathe("Chrome", (x(mid, 1.02), 1.02, mid - inward * .16), [(.02, 0), (.02, .014), (.008, .018)], (-s, 0, 0), 10)
        m.bar("Chrome", (x(mid, 1.02) - s * .02, 1.02, mid - inward * .16), (x(mid, 1.02) - s * .024, 1.075, mid - inward * .13), .012, .008)
    pivot = V(s * (car.x(hinge, .9) + .004), 0, hinge)
    m.pivot = g.pivot = pivot
    m.grip = grip
    return m, g


# ---------------------------------------------------------------- body
def cowl(m, car, s):
    """Side of the scuttle in front of the front door, and the triangle under the windscreen pillar."""
    z1 = car.doors["F"][1]
    side(m, car, s, "Lacquer", "Leather", [z1 + .008, .70, .80, car.cowl + .012], heights(car, SILL, 1.055) + [1.075, 1.09])
    rows = [1.09, WIN_LOW, 1.30, 1.45, WIN_TOP, RAIL]
    post = lambda y: max(z1 + .014, .785 - .17 * (y - 1.09) / (RAIL - 1.09))
    zs = lambda y: [z1 + .008, post(y)]
    pts = [[V(s * car.x(min(z, .62), y), y, z) for z in zs(y)] for y in rows]
    shell(m, car.upper, "Fabric", pts, [[p - V(s * SKIN, 0, 0) for p in r] for r in pts], lambda p: V(s, 0, 0))


def scuttle(m, car):
    """Top of the body between windscreen and bonnet."""
    pts, low = [], []
    for z in (.70, .78, .86, car.cowl + .012):
        half = car.section(z)[3:]
        row = [V(-x, y, z) for x, y in half] + [V(x, y, z) for x, y in reversed(half)]
        pts.append(row)
        low.append([p * V(.97, 1, 1) - V(0, .025, 0) for p in row])
    shell(m, "Lacquer", "Leather", pts, low, lambda p: V(0, 1, 0))


def windscreen(m, g, car):
    """Upright screen in two lights, with chrome frame, pillars and a small visor."""
    low, top = V(.625, 1.145, .772), V(.565, 1.655, .640)
    n = V(0, .25, 1)
    mir = lambda p: p * V(-1, 1, 1)
    for s in (-1, 1):
        k = V(s, 1, 1)
        pane(g, [V(s * .008, low[1], low[2]), low * k, top * k, V(s * .008, top[1], top[2])])
        m.bar(car.upper, V(s * .662, 1.08, .782), V(s * .600, RAIL, .622), .052, .040, .008)
    m.pipe("Chrome", [mir(low), low, top, mir(top), mir(low)], .013, car.seg(6, 4, 3))
    m.bar("Chrome", V(0, low[1], low[2]), V(0, top[1], top[2]), .018)
    m.box(car.upper, (0, 1.692, .630), (1.21, .070, .040), turn("x", -14), .008)
    m.box("Fabric", (0, 1.700, .592), (1.18, .05, .03))
    m.box(car.upper, (0, 1.112, .765), (1.30, .05, .05), turn("x", -14), .01)
    if car.level == 0:
        for s in (-1, 1):                               # wipers hang from the frame
            m.bar("Iron", V(s * .30, 1.65, .665), V(s * .37, 1.40, .728), .008, .006)
        m.bar("Chrome", V(0, 1.60, .60), V(0, 1.63, .625), .008)
        m.box("Chrome", (0, 1.575, .590), (.16, .05, .012), None, .004)     # mirror


def outline(car, y, corner, back):
    """Plan of the rear body at one height from the door on the left round the back to the door on the right."""
    start = min(z0 for z0, _ in car.doors.values()) - .008
    zs = [start]
    if car.quarter and corner == car.corner:
        zs += [car.quarter[1]] + steps(car.quarter[1], car.quarter[0], car.seg(.2, .5, .9))[1:]
    zs += [corner] if corner < zs[-1] - .01 else []
    left = [V(-car.x(z, y), y, z) for z in zs]
    x0 = car.x(corner, y)
    n = car.seg(9, 5, 3)
    e = .62
    angles = [math.pi / 2 * i / n for i in range(1, n)]
    for x in (.27, .135):                               # columns at the edges of the rear window
        angles.append(math.acos((x / x0) ** (1 / e)))
    for a in sorted(angles):
        left.append(V(-x0 * math.cos(a) ** e, y, corner - (corner - back) * math.sin(a) ** e))
    pts = left + [V(0, y, back)] + [p * V(-1, 1, 1) for p in reversed(left)]
    return pts, len(zs) - 1, len(zs) + sum(a < math.acos((.27 / x0) ** (1 / e)) - 1e-6 for a in angles)


def tub(m, glasses, car, ys, corner, backs, material, window, lining="Fabric"):
    """Rear body in one piece round both quarters, with cut-outs for the quarter lights and the rear window."""
    pts, inner = [], []
    for y in ys:
        row, last, hole = outline(car, y, corner, float(np.interp(y, *backs)))
        pts.append(row)
        c = V(0, y, corner + .3)
        inner.append([p + unit((c - p) * V(1, 0, .55)) * SKIN if p[2] < corner - .001 else p * V(1 - SKIN / abs(p[0]), 1, 1) for p in row])
    pts, inner = np.array(pts), np.array(inner)
    cols = pts.shape[1]
    skip = set()
    for i in range(len(ys) - 1):
        mid = (ys[i] + ys[i + 1]) / 2
        if window and 1.27 < mid < 1.56:
            skip |= {(i, j) for j in range(hole, cols - 1 - hole)}
        if car.quarter and window and WIN_LOW < mid < WIN_TOP:
            first = 1
            count = len(steps(car.quarter[1], car.quarter[0], car.seg(.2, .5, .9))) - 1
            skip |= {(i, j) for j in range(first, first + count)} | {(i, cols - 2 - j) for j in range(first, first + count)}
    shell(m, material, lining, pts, inner, lambda p: (p - V(0, p[1], corner + .3)) * V(1, 1, 1) if p[2] < corner else V(p[0], 0, 0), skip)
    if not window:
        return
    r0, r1 = [i for i, y in enumerate(ys) if abs(y - 1.27) < .004][0], [i for i, y in enumerate(ys) if abs(y - 1.56) < .004][0]
    mix = lambda i, j: pts[i, j] * .5 + inner[i, j] * .5
    for j in range(hole, cols - 1 - hole):
        pane(glasses["Glass rear"], [mix(r0, j), mix(r0, j + 1), mix(r1, j + 1), mix(r1, j)])
    if not car.quarter:
        return
    w0, w1 = [i for i, y in enumerate(ys) if abs(y - WIN_LOW) < .004][0], [i for i, y in enumerate(ys) if abs(y - WIN_TOP) < .004][0]
    for s, key in ((-1, "Glass QL"), (1, "Glass QR")):
        q = lambda z, y, d: V(s * (car.x(z, y) - d), y, z)
        a, b = car.quarter
        pane(glasses[key], [q(a, WIN_LOW, .024), q(b, WIN_LOW, .024), q(b, WIN_TOP, .024), q(a, WIN_TOP, .024)])
        if car.level < 2:
            m.pipe("Chrome", [q(a, WIN_LOW, -.002), q(b, WIN_LOW, -.002), q(b, WIN_TOP, -.002), q(a, WIN_TOP, -.002), q(a, WIN_LOW, -.002)], .007, car.seg(5, 3, 3))


def rear_body(m, glasses, car):
    low = heights(car, SILL, 1.055) + [1.075, 1.09]
    high = [1.09, WIN_LOW, 1.27, 1.42, 1.56, WIN_TOP, 1.66, RAIL + .01]
    b = car.back
    if car.style == "coupe":
        deck(m, car)
        tub(m, glasses, car, high, car.cabin[0], ([1.09, RAIL], [car.cabin[1], car.cabin[1] + .10]), car.upper, True)
        bulk = [[V(x, y, car.cabin[1] + .035 + (y - SILL) * .02) for x in (-.63, 0, .63)] for y in (SILL, 1.07)]
        shell(m, "Fabric", "Fabric", bulk, [[p - V(0, 0, .03) for p in r] for r in bulk], lambda p: V(0, 0, 1))
        for s in (-1, 1):                               # landau irons on the padded quarters
            q = lambda z, y: V(s * (car.x(z, y) + .014), y, z)
            m.pipe("Chrome", [q(-.28, 1.60), q(-.36, 1.50), q(-.38, 1.40), q(-.36, 1.30), q(-.30, 1.21)], .009, car.seg(6, 4, 3))
        return
    backs = ([SILL, .60, .80, 1.0, 1.09, 1.4, RAIL], [b + .16, b + .05, b - .02, b, b + .03, b + .06, b + .14])
    tub(m, glasses, car, low, car.corner, backs, "Lacquer", False)
    tub(m, glasses, car, high, car.corner, backs, car.upper, True)


def deck(m, car):
    """Coupe tail: sides that fall away to the bumper and a rounded back. The lid is a part of its own."""
    zs = [car.doors["F"][0] - .008, -.40, -.60] + steps(-.80, -1.75, car.seg(.12, .25, .5))
    top = lambda z: ease(car.belt, z)
    tail = [(-1.75, 1), (-1.86, .93), (-1.94, .80), (-1.98, .62)]
    for s in (-1, 1):
        pts, inner = [], []
        for k in np.linspace(0, 1, car.seg(9, 5, 3)):
            row = []
            for z, share in [(z, 1) for z in zs] + tail[1:]:
                h = top(z) - .02
                y = SILL + (h - SILL) * k
                row.append(V(s * car.x(max(z, -1.75), min(y, top(max(z, -1.75)) - .021)) * share, y, z + .10 * (1 - min(1, (y - SILL) / .3)) * (z < -1.5)))
            pts.append(row)
            inner.append([p * V(.95, 1, 1) + V(0, 0, .03 * (p[2] < -1.8)) for p in row])
        shell(m, "Lacquer", "Iron", pts, inner, lambda p: V(s, 0, -.9 if p[2] < -1.8 else 0))
        # Shoulder between the side and the lid.
        shoulder(m, car, s, [z for z in zs if z < -.55] + [z for z, _ in tail[1:]], dict(tail))
    back = [[V(x, y if y < .75 else crown(car, abs(x), -1.98, .62) - .004, -1.98 + .10 * (1 - min(1, (y - SILL) / .3)) - .02 * (1 - abs(x) / .46)) for x in np.linspace(-.46, .46, 9)] for y in (SILL, .52, .62, .72, .80)]
    shell(m, "Lacquer", "Iron", back, [[p + V(0, 0, .03) for p in r] for r in back], lambda p: V(0, 0, -1))


LID = .46                                               # half width of the boot lid


def crown(car, x, z, share=1.0):
    """Height of the tail deck."""
    return ease(car.belt, z) - .02 + .075 * (1 - (x / max(.2, car.x(max(z, -1.75), .6) * share)) ** 2)


def shoulder(m, car, s, zs, shares):
    pts = []
    for z in zs:
        share = shares.get(z, 1)
        edge = car.x(max(z, -1.75), min(ease(car.belt, max(z, -1.75)) - .021, 1.0)) * share
        inner = min(LID, edge * .8)
        pts.append([V(s * (inner + (edge - inner) * t), crown(car, inner + (edge - inner) * t, z, share), z) for t in (0, .35, .7, 1)])
    shell(m, "Lacquer", "Iron", pts, [[p - V(0, .03, 0) for p in r] for r in pts], lambda p: V(0, 1, 0))


def boot(car):
    """The loose part at the back: a boot lid on the coupe, a spare wheel on the sedan, a travelling trunk on the limousine."""
    m = Mesh("Boot")
    if car.style == "coupe":
        zs = steps(-.83, -1.90, car.seg(.12, .25, .5)) + [-1.975]
        pts = [[V(x, crown(car, abs(x), z, .62 if z < -1.96 else .8 if z < -1.88 else 1) + .004, z) for x in np.linspace(-LID + .006, LID - .006, car.seg(9, 5, 3))] for z in zs]
        shell(m, "Lacquer", "Iron", pts, [[p - V(0, .028, 0) for p in r] for r in pts], lambda p: V(0, 1, 0))
        if car.level < 2:
            m.bar("Chrome", V(-.06, .905, -1.80), V(.06, .905, -1.80), .02, .014, .004)
        m.pivot = V(0, 1.08, -.84)
        return m
    z = car.back - .04
    if car.style == "limousine":
        m.box("Leather", (0, .86, z - .20), (.98, .46, .34), None, .035)
        m.box("Leather", (0, 1.10, z - .20), (1.0, .06, .36), None, .02)
        for x in (-.32, .32):
            m.box("Timber", (x, .87, z - .20), (.05, .53, .365), None, .006)
            m.box("Brass", (x, .98, z - .385), (.06, .08, .012), None, .004)
        for x in (-.46, .46):
            m.box("Brass", (x, .66, z - .36), (.07, .07, .05), None, .01)
        m.pivot = V(0, .62, z)
        return m
    n = car.seg(30, 18, 12)
    m.lathe("Rubber", (0, .84, z - .09), [(.22, .075), (.32, .085), (.36, .04), (.36, -.04), (.32, -.085)], (0, 0, 1), n)
    m.lathe("Whitewall", (0, .84, z - .177), [(.315, 0), (.24, -.006), (.22, 0)], (0, 0, 1), n, (False, False))
    m.lathe("Lacquer", (0, .84, z - .165), [(.22, 0), (.17, -.03), (.02, -.045)], (0, 0, 1), n)
    m.lathe("Chrome", (0, .84, z - .205), [(.07, .01), (.06, -.012), (.01, -.02)], (0, 0, 1), car.seg(16, 10, 6))
    m.pivot = V(0, .84, z)
    return m


def roof(m, car):
    """Crowned roof skin with a headliner, high enough for a hat."""
    front = .655
    if car.style == "coupe":
        corner, back = car.cabin[0], car.cabin[1] + .10
    else:
        corner, back = car.corner, car.back + .14
    outer, inner = [], []
    n = car.seg(22, 11, 6)
    for i in range(n + 1):
        t = i / n
        z = back - .022 + (front - back + .022) * (1 - (1 - t) ** 1.0 if i else 0)
        d = max(0, (corner - z) / (corner - back + .022))
        side_x = car.x(max(z, corner), RAIL) + .014
        w = side_x * max(.46, max(0, 1 - min(1, d) ** (1 / .62 + .35)) ** .62)      # blunt at the back
        rise = .150 * max(.0, 1 - abs(2 * t - .96) ** 3.6)
        half = [(1, 0), (1.0, .018), (.965, .030 + rise * .26), (.87, .032 + rise * .60), (.67, .034 + rise * .86), (.36, .036 + rise * .97), (.0, .036 + rise)]
        row = [V(-w * a, RAIL + b, z) for a, b in half] + [V(w * a, RAIL + b, z) for a, b in reversed(half[:-1])]
        outer.append(row)
        inner.append([p * V(.962, 1, 1) - V(0, .024, 0) for p in row])
    shell(m, car.roof, "Fabric", outer, inner, lambda p: V(p[0] * .4, 1, 0))
    m.face(car.roof, outer[0], V(0, 0, -1))             # closes the blunt end above the rear window
    rim = [r[0] for r in outer]
    if car.level < 2:
        for s in (-1, 1):
            m.pipe(car.upper, [p * V(s, 1, 1) + V(0, .004, 0) for p in rim[1:]], .011, car.seg(6, 4, 3))


def wing(m, car, s, zc, front):
    """Clamshell mudguard with a crowned top, closed towards the bonnet."""
    x0, x1 = s * .60, s * .965
    if front:
        path = [(-.86, .33), (-.70, .40), (-.52, .56), (-.34, .74), (-.12, .86), (.10, .885), (.30, .83), (.46, .70), (.55, .54), (.575, .42)]
    else:
        path = [(.80, .33), (.66, .40), (.50, .56), (.33, .735), (.12, .85), (-.10, .875), (-.31, .81), (-.47, .67), (-.565, .50), (-.60, .38)]
    if car.level == 0:                                  # rounder bow close to the camera
        path = smooth(path, 2)
    elif car.level == 2:
        path = path[::2] + path[-1:]
    rings, d = [], x1 - x0
    for i, (dz, y) in enumerate(path):
        t = i / (len(path) - 1)
        crown_y = .055 * math.sin(math.pi * min(1, .15 + t * .9))
        lip = .045 + .05 * math.sin(math.pi * t)
        outer = [(x0, 0), (x0 + d * .25, crown_y * .8), (x0 + d * .55, crown_y), (x0 + d * .82, crown_y * .55), (x1, -lip * .35), (x1 + s * .012, -lip)]
        inner = [(x1 - s * .012, -lip + .006), (x1 - s * .03, -lip * .35 - .02), (x0 + d * .55, crown_y - .03), (x0, -.028)]
        rings.append([V(x, y + dy, zc + dz) for x, dy in outer + inner])
    m.loft("Lacquer", rings)
    if front:                                           # apron between mudguard and bonnet
        top = [[V(s * (ease(car.wide, zc + dz) - .02), max(.60, y - .02), zc + dz), V(x0 + s * .01, y - .004, zc + dz)] for dz, y in path if zc + dz < car.nose + .02]
        shell(m, "Lacquer", "Iron", top, [[p - V(0, .012, 0) for p in r] for r in top], lambda p: V(0, 1, 0))


def smooth(path, passes):
    for _ in range(passes - 1):
        out = [path[0]]
        for (a, b), (c, d) in zip(path, path[1:]):
            out += [(a * .75 + c * .25, b * .75 + d * .25), (a * .25 + c * .75, b * .25 + d * .75)]
        path = out + [path[-1]]
    return path


def underbody(m, car):
    r0, r1 = car.rear + .80, car.front - .86
    for s in (-1, 1):
        m.bar("Iron", V(s * .47, .40, car.bumper + .2), V(s * .42, .40, car.nose + .18), .07, .12)
        m.box("Iron", (s * .815, .335, (r0 + r1) / 2), (.33, .045, r1 - r0 + .04), None, .012)
        m.box("Rubber", (s * .815, .362, (r0 + r1) / 2), (.29, .012, r1 - r0 - .02))
        m.box("Chrome", (s * .984, .345, (r0 + r1) / 2), (.012, .03, r1 - r0))
        m.face("Lacquer", [V(s * .66, .355, r0), V(s * .66, .355, r1), V(s * (car.x(.3, SILL) + .002), SILL + .01, r1), V(s * (car.x(-.6, SILL) + .002), SILL + .01, r0)], V(s, .3, 0))
        ends = sorted(v for pair in car.doors.values() for v in pair)
        side(m, car, s, "Lacquer", "Leather", steps(ends[0] - .008, ends[-1] + .008, car.seg(.2, .5, .9)), [SILL, .50, DOOR_LOW - .006])
        side(m, car, s, car.upper, "Fabric", steps(ends[0] - .008, ends[-1] + .008, car.seg(.2, .5, .9)), [DOOR_TOP + .006, RAIL + .01])
        if len(car.doors) == 2:                         # middle post carries all four hinges
            side(m, car, s, car.upper, "Fabric", [-.152, -.088], [DOOR_LOW - .01, .8, 1.09, 1.4, DOOR_TOP + .01], thick=.05, recess=.007)
        wing(m, car, s, car.front, True)
        wing(m, car, s, car.rear, False)
    rear = car.cabin[1] if car.style == "coupe" else car.back + .22
    m.box("Leather", (0, FLOOR - .015, (.56 - .95) / 2), (1.29, .03, 1.51))
    m.box("Leather", (0, FLOOR - .015, .74), (1.14, .03, .36))
    m.box("Leather", (0, FLOOR - .015, (rear - .95) / 2), (1.16, .03, abs(rear + .95)))
    m.tube("Iron", (.40, .30, -1.0), (.40, .30, car.bumper + .04), .026, segments=car.seg(10, 6, 4))
    for z in (car.front, car.rear):                     # axles, seen under the car and when a wheel is gone
        m.bar("Iron", V(-TRACK + .06, WHEEL_R, z), V(TRACK - .06, WHEEL_R, z), .06, .06)
    m.ball("Iron", (0, WHEEL_R, car.rear), (.26, .28, .24), 10, 6)


def nose(m, heads, tails, car):
    """Radiator, lamps and horns. The lenses are parts of their own, so the game can switch them."""
    n = car.nose
    half = [(.30, .50), (.335, .60), (.345, .84), (.33, 1.02), (.25, 1.12), (.12, 1.165), (.01, 1.18)]
    m.loft("Chrome", [ring(half, n - .06), ring(half, n + .05), ring([(x * .93, .5 + (y - .5) * .95 + .008) for x, y in half], n + .075)])
    m.box("Iron", (0, .80, n + .078), (.58, .54, .008))
    every = car.seg(1, 2, 4)
    for k in range(-9, 10, every):
        top = 1.115 - abs(k) ** 2.2 * .0012
        m.box("Chrome", (k * .031, (.53 + top) / 2, n + .082), (.010 * every, top - .53, .022))
    if car.level < 2:
        m.lathe("Chrome", (0, 1.18, n), [(.035, 0), (.04, .02), (.02, .05), (.012, .10)], segments=car.seg(12, 6, 4))
        if car.style == "limousine":                    # a flying figure on the big car
            m.ball("Chrome", (0, 1.315, n - .01), (.035, .06, .05), 8, 6)
            for s in (-1, 1):
                m.bar("Chrome", V(s * .01, 1.31, n - .01), V(s * .07, 1.35, n - .10), .012, .035)
        else:
            m.box("Chrome", (0, 1.305, n - .02), (.010, .06, .13), None, .004)
    m.bar("Chrome", V(-.62, .86, n - .06), V(.62, .86, n - .06), .028)
    for s in (-1, 1):
        r, at, k = .15 if car.style == "limousine" else .135, V(s * .50, .935, n + .02), car.seg(22, 14, 8)
        m.lathe("Chrome", at, [(.02, -.2), (r * .55, -.17), (r * .9, -.08), (r, 0), (r * 1.06, .02), (r * 1.04, .035), (r * .94, .035)], (0, 0, 1), k, (True, False))
        heads.lathe("Headlamp", at, [(r * .94, .03), (r * .6, .05), (.01, .06)], (0, 0, 1), k, (False, True))
        if car.level < 2:
            m.lathe("Chrome", (s * .715, .905, car.front + .06), [(.02, -.1), (.04, -.05), (.045, 0)], (0, 0, 1), car.seg(12, 6, 4))
            heads.lathe("Headlamp", (s * .715, .905, car.front + .06), [(.042, 0), (.005, .015)], (0, 0, 1), car.seg(12, 6, 4))
            m.lathe("Chrome", (s * .29, .74, n + .02), [(.018, 0), (.022, .12), (.06, .20), (.064, .205)], (0, 0, 1), car.seg(14, 7, 4), (True, False))
        tz = car.rear - .61
        m.lathe("Chrome", (s * .74, .70, tz), [(.02, .1), (.05, .05), (.055, 0)], (0, 0, 1), car.seg(14, 8, 5))
        tails.lathe("TailLamp", (s * .74, .70, tz), [(.052, 0), (.03, -.015), (.004, -.02)], (0, 0, 1), car.seg(14, 8, 5))
    if car.style == "limousine" and car.level < 2:      # side-mounted spares in the front mudguards
        for s in (-1, 1):
            c = V(s * .80, .70, car.front - .72)
            m.lathe("Rubber", c, [(.24, -.07), (.33, -.08), (.36, -.035), (.36, .035), (.33, .08), (.24, .07)], (s, 0, 0), car.seg(28, 14, 8))
            m.lathe("Whitewall", c + V(s * .079, 0, 0), [(.32, 0), (.25, .005), (.235, 0)], (s, 0, 0), car.seg(28, 14, 8), (False, False))
            m.lathe("Lacquer", c + V(s * .06, 0, 0), [(.24, 0), (.20, .02), (.02, .03)], (s, 0, 0), car.seg(28, 14, 8))


def bumper(car, back):
    m = Mesh("Bumper rear" if back else "Bumper front")
    z0, d = (car.bumper, -1) if back else (car.nose + .28, 1)
    for y in (.40, .49):
        m.pipe("Chrome", [V(x, y, z0 - d * (abs(x) / .88) ** 3 * .14) for x in (-.88, -.7, -.45, 0, .45, .7, .88)], .024, car.seg(8, 5, 3), .5)
    for s in (-1, 1):
        m.bar("Iron", V(s * .42, .42, z0 - d * .32), V(s * .42, .44, z0 - d * .02), .05, .03)
    y = .60 if back else .40
    m.box("Plate", (0, y, z0 + d * .035), (.34, .13, .012))
    if car.level == 0:
        m.text("Gilt", Frame(V(0, 0, z0 + d * .042), V(-d, 0, 0), V(0, 0, d)), car.plate, 0, y, .075, .004, fit=.28)
    m.pivot = V(0, .44, z0 - d * .1)
    return m


def bonnet(car):
    m = Mesh("Bonnet")
    pts = []
    for z in steps(car.cowl + .02, car.nose - .065, car.seg(.10, .25, .6)):
        half = car.section(z)
        pts.append([V(-x, y, z) for x, y in half] + [V(x, y, z) for x, y in reversed(half)])
    pts = np.array(pts)
    shell(m, "Lacquer", "Iron", pts, pts * V(.965, 1, 1) - V(0, .018, 0), lambda p: V(p[0], max(0, p[1] - 1.02) * 6, 0))
    if car.level < 2:
        n = car.seg(13, 7, 0)
        for s in (-1, 1):
            for k in range(n):
                z = car.cowl + .16 + k * (car.nose - car.cowl - .33) / (n - 1)
                m.box("Lacquer", (s * (ease(car.wide, z) + .006), .80, z), (.022, .30, .030), turn("y", -s * 13), .008)
            moulding(m, car, s, steps(car.cowl + .03, car.nose - .08, .3))
            m.bar("Chrome", V(s * (ease(car.wide, car.nose - .35) + .012), .63, car.nose - .42), V(s * (ease(car.wide, car.nose - .3) + .012), .63, car.nose - .32), .02, .012)
    m.pipe("Chrome", [V(0, ease(car.belt, z) + .098, z) for z in (car.cowl + .04, 1.3, car.nose - .3, car.nose - .08)], .009, car.seg(6, 4, 3))
    m.pivot = V(0, 1.18, car.cowl + .02)
    return m


def engine(m, car):
    """Straight eight under the bonnet. Seen when the bonnet has flown off."""
    if car.level == 2:
        return
    c, l = (car.cowl + car.nose) / 2 + .02, car.nose - car.cowl - .32
    m.box("Iron", (0, .72, c), (.34, .42, l), None, .03)
    m.box("Iron", (0, .96, c), (.24, .10, l - .06), None, .02)
    m.box("Brass", (-.22, .90, c), (.12, .10, .22), None, .02)
    for k in range(car.seg(8, 4, 0)):
        z = c - l / 2 + .1 + k * (l - .2) / (car.seg(8, 4, 1) - 1)
        m.tube("EnamelWhite", (0, 1.0, z), (0, 1.045, z), .012, segments=6)
        m.pipe("Iron", [V(.17, .88, z), V(.26, .84, z), V(.27, .70, z - .03)], .022, 6)
    m.lathe("Iron", (0, .86, car.nose - .17), [(.05, 0), (.05, .04)], (0, 0, 1), 10)
    m.box("Iron", (0, .76, car.cowl + .005), (1.18, .62, .02))


def cabin(m, car):
    """Floor boards, dashboard and benches at measured heights."""
    m.box("Rubber", (0, .60, .80), (1.16, .02, .36), turn("x", -48))                       # toe board
    m.box("TimberDark", (0, 1.055, .705), (1.24, .13, .035), None, .012)
    if car.level == 0:
        m.box("Chrome", (-.10, 1.055, .684), (.44, .095, .008), None, .003)
        for x in (-.24, -.10, .04):
            m.lathe("EnamelWhite", (x, 1.055, .681), [(.036, 0), (.002, -.002)], (0, 0, -1), 14)
        m.box("TimberDark", (.38, 1.055, .684), (.30, .09, .008), None, .003)
        for x in (-.44, -.34, -.24):                    # pedals
            m.box("Rubber", (x, .635, .725), (.055, .085, .012), turn("x", -48), .003)
        m.pipe("Iron", [V(-.02, .47, .50), V(-.02, .66, .44), V(-.03, .80, .34)], .010, 6)
        m.ball("Rubber", (-.03, .81, .335), (.045, .045, .045), 10, 6)
    m.bar("Iron", V(-.34, 1.17, .47), V(-.34, .72, .86), .035)
    for k, z in enumerate(car.seats):
        bench(m, car, z, k)


def bench(m, car, hip, row):
    """A bench whose cushion is SEAT high under the hips. The cushion ends short of the knees."""
    half = .615 if row == 0 else .60
    bevel = .035 if car.level == 0 else 0
    parts = car.seg(2, 1, 1)
    for k in range(parts):
        w = half * 2 / parts
        x = -half + w * (k + .5)
        m.box("Leather", (x, SEAT - .075, hip + .13), (w - .008, .15, .52), turn("x", -3), bevel)
        m.box("Leather", (x, SEAT + .26, hip - .215), (w - .008, .60, .13), turn("x", 9), bevel)
    m.box("Fabric", (0, (FLOOR + SEAT - .13) / 2, hip + .10), (half * 2 - .06, SEAT - .13 - FLOOR, .44))
    if row == 0:
        m.box("Fabric", (0, SEAT + .22, hip - .292), (half * 2 - .02, .66, .03), turn("x", 9))
        if car.level == 0 and len(car.seats) > 1:       # robe rail for the back seat
            m.pipe("Chrome", [V(-.45, .98, hip - .305), V(-.44, .99, hip - .335), V(.44, .99, hip - .335), V(.45, .98, hip - .305)], .008, 6)


def steering():
    m = Mesh("Steering wheel")
    hub = V(-.34, 1.195, .425)
    tilt = turn("x", -49)                           # square to the column
    n = 28
    m.pipe("Rubber", [hub + tilt @ V(math.cos(a) * .195, 0, math.sin(a) * .195) for a in (2 * math.pi * k / n for k in range(n + 1))], .0125, 8)
    for a in (math.pi / 2, math.pi * 7 / 6, math.pi * 11 / 6):
        m.bar("TimberDark", hub - tilt @ V(0, .02, 0), hub + tilt @ V(math.cos(a) * .19, 0, math.sin(a) * .19), .018, .010)
    m.lathe("Iron", hub - tilt @ V(0, .03, 0), [(.03, 0), (.034, .02), (.02, .04)], tilt @ V(0, 1, 0), 14)
    m.pivot = hub
    return m


def road_wheel(car, label, s, z):
    if car.level == 0:
        w = wheel("Wheel " + label, s)
    else:
        w, r, n = Mesh("Wheel " + label), WHEEL_R, car.seg(0, 20, 12)
        w.lathe("Rubber", (0, 0, 0), [(r - .105, -.072), (r - .02, -.08), (r, -.03), (r, .03), (r - .02, .08), (r - .105, .072)], (1, 0, 0), n, (False, False))
        for e in (-1, 1):
            w.lathe("Whitewall", (e * .078, 0, 0), [(r - .098, 0), (r - .048, e * .004)], (1, 0, 0), n, (False, False))
        w.lathe("Chrome", (0, 0, 0), [(r - .1, -.07), (r - .13, -.06), (r - .13, .06), (r - .1, .07)], (1, 0, 0), n, (False, False))
        for i in range(12 if car.level == 1 else 0):
            a = math.pi * i / 6
            w.bar("Chrome", V(s * .05, 0, 0), V(0, math.sin(a) * (r - .13), math.cos(a) * (r - .13)), .011)
        if car.level == 2:
            w.lathe("Iron", (0, 0, 0), [(r - .12, 0), (.01, s * .04)], (1, 0, 0), n, (False, False))
        w.lathe("Chrome", (s * .02, 0, 0), [(.06, 0), (.07, s * .07), (.01, s * .105)], (1, 0, 0), 10)
    w.pivot = V(s * TRACK, WHEEL_R, z)
    return w


# ---------------------------------------------------------------- the whole car
def build(style, level):
    """All parts at one level of detail."""
    car = Car(style, level)
    m = Mesh("Body")
    glasses = {k: Mesh(k) for k in ["Glass front", "Glass rear"] + (["Glass QL", "Glass QR"] if car.quarter else [])}
    for s in (-1, 1):
        cowl(m, car, s)
        end = min(z0 for z0, _ in car.doors.values()) - .012
        stop = car.corner if style != "coupe" else -1.72
        moulding(m, car, s, steps(end, stop, .2))
        moulding(m, car, s, [car.doors["F"][1] + .012, .8, car.cowl + .008])
    scuttle(m, car)
    windscreen(m, glasses["Glass front"], car)
    rear_body(m, glasses, car)
    roof(m, car)
    underbody(m, car)
    heads, tails = Mesh("Lens head"), Mesh("Lens tail")
    nose(m, heads, tails, car)
    engine(m, car)
    cabin(m, car)
    parts = [m, bonnet(car), boot(car), bumper(car, False), bumper(car, True)] + [heads, tails] + list(glasses.values())
    for g in glasses.values():
        g.pivot = np.mean(g.verts, 0)
    if level < 2:
        parts.append(steering())
    for row in car.doors:
        for s in (-1, 1):
            parts += door(car, s, row)
    for label, s, z in (("FL", -1, car.front), ("FR", 1, car.front), ("RL", -1, car.rear), ("RR", 1, car.rear)):
        parts.append(road_wheel(car, label, s, z))
    return car, parts


def far(style):
    """Everything in one mesh for the overhead view."""
    car, parts = build(style, 2)
    m = Mesh("Far~2")
    for p in parts:
        # Wheels are modelled round their hub, all other parts in place.
        m.merge(p, None, p.pivot if p.name.startswith("Wheel") else (0, 0, 0))
    return m


def crush(m, strength, seed, heat=0.0):
    """Dents: smooth waves that push the sheet metal inward, sharper towards the corners. 'heat' lets the roof sag and buckle."""
    rnd = random.Random(seed)
    waves = [(np.array([rnd.uniform(-1, 1) for _ in range(3)]) * rnd.uniform(3, 9), rnd.uniform(0, 6.28), rnd.uniform(.3, 1)) for _ in range(9)]
    blows = [(V(rnd.choice((-1, 1)) * rnd.uniform(.5, .95), rnd.uniform(.55, 1.05), rnd.uniform(-2, 2)), rnd.uniform(.22, .42)) for _ in range(9)]
    for i, p in enumerate(m.verts):
        c = V(p[0] * .55, max(.75, min(1.3, p[1])), p[2] * .9)
        inward = unit(c - p)
        d = sum(math.sin(float(np.dot(k, p)) + a) * w for k, a, w in waves) / 5
        push = max(0, d) * .5
        for at, r in blows:
            push += 1.5 * max(0, 1 - np.linalg.norm(p - at) / r) ** 1.3
        q = p + inward * push * strength
        if heat and p[1] > 1.0:
            t = (p[1] - 1.0) / .9
            q[1] -= heat * t * (.5 + .5 * math.sin(p[2] * 2.3 + 1) * math.cos(p[0] * 3)) * (1 - min(1, abs(p[0])) * .6)
            q[0] += heat * .25 * t * math.sin(p[2] * 4)
        m.verts[i] = q
    return m


def make_family(style):
    """Every object of the model file."""
    out = []
    for level in (0, 1):
        car, parts = build(style, level)
        for p in parts:
            p.name += f"~{level}"
            out.append(p)
        for name, strength, heat in (("Body dented", .045, 0), ("Body wreck", .21, .24)):
            m = Mesh(f"{name}~{level}")
            m.merge(parts[0])
            out.append(crush(m, strength, 11, heat))
    out.append(far(style))
    wreck = crush(far(style), .21, 11, .24)
    wreck.name = "Far wreck~2"
    out.append(wreck)
    return out


def settle(parts, opened=()):
    """Blender objects with their pivots. 'opened' swings doors by degrees for a review picture."""
    out = []
    for p in parts:
        pivot = np.asarray(getattr(p, "pivot", (0, 0, 0)), float)
        if not p.name.startswith("Wheel"):
            p.verts = [v - pivot for v in p.verts]
        ob = p.build(40)
        ob.location = (-pivot[0], -pivot[2], pivot[1])
        if opened and p.name.startswith("Door"):
            left, front = p.name[6] == "L", p.name[5] == "F"
            ob.rotation_euler[2] = math.radians((1 if left == front else -1) * opened[0])
        out.append(ob)
    return out


def export_family(name):
    style = name.split()[-1]
    objects = settle(make_family(style))
    for spot, at in places(style).items():
        ob = bpy.data.objects.new(spot, None)
        ob.location = (-at[0], -at[2], at[1])
        bpy.context.scene.collection.objects.link(ob)
        objects.append(ob)
    export(name, objects, "Vehicles")
    print("triangles", name, {o.name: sum(len(f.vertices) - 2 for f in o.data.polygons) for o in objects if o.data and o.name.startswith(("Body~", "Far", "Door FL", "Wheel FL"))})


def dummy():
    """A person of 1.8 m with a hat on every seat, only for review pictures."""
    def at(m, seat, wheel):
        s = V(seat[0], seat[1], seat[2])
        hip, neck = s + V(0, .10, 0), s + V(0, .60, -.10)
        m.ball("Dummy", s + V(0, .10, -.02), (.36, .22, .26), 12, 8)
        m.pipe("Dummy", [hip, s + V(0, .35, -.07), neck], [.14, .16, .10], 12)
        m.ball("Dummy", s + V(0, .80, -.08), (.17, .25, .21), 14, 10)
        m.tube("Dummy", s + V(0, .86, -.08), s + V(0, .985, -.09), .10, .085)
        m.tube("Dummy", s + V(0, .865, -.08), s + V(0, .875, -.08), .155)
        for k in (-1, 1):
            knee, foot = s + V(k * .13, .17, .43), V(s[0] + k * .12, FLOOR + .09, s[2] + .72)
            m.pipe("Dummy", [hip + V(k * .09, -.01, 0), knee, foot], [.085, .06, .045], 10)
            m.box("Dummy", foot + V(0, -.05, .07), (.09, .07, .27))
            hand = V(-.34 + k * .17, 1.26, .42) if wheel else s + V(k * .13, .28, .34)
            m.pipe("Dummy", [neck + V(k * .17, -.05, 0), s + V(k * .27, .28, .06), hand], [.055, .045, .035], 8)
    return at


def review_family(name, path, mode="", *_):
    """Pictures for the desk: closed, open doors, cut in half lengthwise, dented, wrecked, or a lower level of detail."""
    style = name.split()[-1]
    if mode == "lod2":
        parts = [far(style)]
    elif mode == "wreck":
        parts = [p for p in make_family(style) if p.name in ("Body wreck~0",) or p.name.startswith("Wheel R") and p.name.endswith("~0")]
    elif mode == "dented":
        parts = [p for p in make_family(style) if p.name.endswith("~0") and p.name not in ("Body~0", "Body wreck~0")]
    else:
        _, parts = build(style, 1 if mode == "lod1" else 0)
    people = Mesh("People")
    if mode in ("open", "cut", "top"):
        put = dummy()
        for k, v in places(style).items():
            if k.startswith("Seat"):
                put(people, v, k == "Seat 0")
    if mode == "cut":                                   # leave out everything on the near side
        parts = [p for p in parts if not (p.name[-1] == "R" or p.name.endswith("R glass"))]
        for p in parts:
            keep = [i for i, f in enumerate(p.faces) if p.name.startswith("Wheel") or np.mean([p.verts[v][0] for v in f]) < .30]
            p.faces, p.uvs, p.mats = [p.faces[i] for i in keep], [p.uvs[i] for i in keep], [p.mats[i] for i in keep]
    if mode == "top":
        for p in parts:
            keep = [i for i, f in enumerate(p.faces) if np.mean([p.verts[v][1] for v in f]) < 1.62]
            p.faces, p.uvs, p.mats = [p.faces[i] for i in keep], [p.uvs[i] for i in keep], [p.mats[i] for i in keep]
    settle(parts + ([people] if people.verts else []), (72,) if mode in ("open", "top") else ())
    LOOK.update({"Dummy": (.35, .12, .10, .7, 0), "Leather": (.20, .09, .05, .5, 0), "Fabric": (.32, .27, .20, .9, 0), "TimberDark": (.15, .07, .03, .35, 0),
                 "Lacquer": (.05, .012, .016, .12, 0), "Lacquer2": (.012, .011, .010, .12, 0), "Brass": (.8, .5, .2, .25, 1), "EnamelWhite": (.8, .8, .75, .2, 0),
                 "Headlamp": (.8, .75, .6, .1, 0), "TailLamp": (.5, .02, .01, .1, 0), "CabinGlass": (.02, .03, .03, .02, 0)})
    glass = bpy.data.materials.get("CabinGlass")
    eyes = {"cut": ((6.2, 1.5, .3), (0, .95, -.1), 50), "top": ((-2.6, 4.4, 2.2), (0, .9, -.3), 40), "open": ((-4.6, 2.2, 3.0), (0, .9, -.1), 42)}
    e, t, lens = eyes.get(mode, ((-3.7, 1.9, -5.2), (0, .85, 0), 42) if path.endswith("b.jpg") else ((3.9, 1.75, 5.6), (0, .85, .1), 42))
    if mode == "side" or path.endswith("s.jpg"):
        e, t, lens = (7.5, 1.3, 0), (0, .95, 0), 48
    if glass:
        for ob in list(bpy.data.objects):               # clear panes are left out, so the cabin can be judged
            if ob.type == "MESH" and [m.name for m in ob.data.materials] == ["CabinGlass"] and mode in ("cut", "top", "open"):
                bpy.data.objects.remove(ob)
    review(path, e, t, lens, (1200, 760), 48, (48, 215 if e[0] > 0 else 150), 4.5)


def places(style):
    """Named points in car space: where people sit and stand, what they hold, where light and smoke come from."""
    car, parts = build(style, 1)
    spots = {}
    for i, (x, row) in enumerate(((-.34, 0), (.34, 0), (.32, 1), (-.32, 1))):
        if row < len(car.seats):
            spots[f"Seat {i}"] = V(x, SEAT, car.seats[row])
    for p in parts:
        if hasattr(p, "grip"):
            spots["Grip " + p.name[5:]] = p.grip
    for s, side_name in ((-1, "L"), (1, "R")):
        spots["Headlamp " + side_name] = V(s * .50, .935, car.nose + .08)
        spots["Taillamp " + side_name] = V(s * .74, .70, car.rear - .64)
    spots["Exhaust"] = V(.40, .30, car.bumper + .02)
    spots["Engine"] = V(0, 1.02, (car.cowl + car.nose) / 2)
    return spots
