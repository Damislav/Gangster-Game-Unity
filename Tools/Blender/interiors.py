"""Ground-floor furniture for the eight enterable properties, seen through the roof cutaway.

Rooms are 14.5 m wide and 10.6 m deep. The street door is at x = 0, z = 0.
"""
import math
from kit import *

FLOOR = .135        # top of the raised floor slab


class Furniture:
    """Period pieces placed with a position and a yaw in degrees."""

    def __init__(self, mesh, rng):
        self.m, self.rng = mesh, rng

    def at(self, x, z, yaw=0, y=0):
        b = turn("y", yaw)
        return b, lambda px, py, pz: V(x, y, z) + b @ V(px, py, pz)

    def chair(self, x, z, yaw):
        b, at = self.at(x, z, yaw)
        self.m.box("TimberDark", at(0, .45, 0), (.4, .05, .4), b)
        for sx in (-1, 1):
            for sz in (-1, 1):
                self.m.bar("TimberDark", at(sx * .17, 0, sz * .17), at(sx * .16, .92 if sz > 0 else .45, sz * .17), .035)
        self.m.box("TimberDark", at(0, .8, .17), (.36, .22, .03), b)

    def table(self, x, z, cloth, r=.55):
        m = self.m
        m.lathe("Timber", V(x, 0, z), [(.28, 0), (.26, .04), (.05, .1), (.05, .7)], segments=12)
        m.lathe(cloth, V(x, .70, z), [(r, -.16), (r + .01, .05), (.01, .055)], segments=20)
        # A candle in a brass holder.
        m.lathe("Brass", V(x, .755, z), [(.055, 0), (.06, .012), (.022, .018), (.026, .05), (.02, .05)], segments=14)
        m.lathe("LinenWhite", V(x, .80, z), [(.015, 0), (.015, .10), (.002, .102)], segments=10)
        m.ball("LampWarm", V(x, .925, z), (.018, .042, .018), 8, 6)
        for k in range(4):
            a = math.pi / 2 * k + .78
            self.chair(x + math.cos(a) * (r + .34), z + math.sin(a) * (r + .34), 90 - math.degrees(a))

    def crate(self, x, y, z, s=(.9, .6, .7), yaw=0, fill=None):
        m, (w, h, d) = self.m, s
        b, at = self.at(x, z, yaw, y)
        m.box("Timber", at(0, h / 2, 0), (w * .94, h * .94, d * .94), b)
        for sx in (-1, 1):
            for yy in (.07, h - .07):
                m.box("TimberDark", at(0, yy, sx * d / 2), (w, .1, .04), b)
            m.box("TimberDark", at(sx * w / 2, h / 2, 0), (.04, h, .1), b)
            for sz in (-1, 1):
                m.box("TimberDark", at(sx * (w / 2 - .05), h / 2, sz * d / 2), (.1, h, .05), b)
        if fill:
            for _ in range(22):
                m.ball(fill, at(self.rng.uniform(-w * .4, w * .4), h + .03, self.rng.uniform(-d * .4, d * .4)), (.11, .11, .11), 7, 5)

    def barrel(self, x, y, z, r=.36, h=.95):
        self.m.lathe("Timber", V(x, y, z), [(r * .84, 0), (r, h * .3), (r * 1.03, h * .5), (r, h * .7), (r * .84, h)], segments=16)
        for k in (.1, .3, .7, .9):
            rr = r * (.89 if k in (.1, .9) else 1.0) + .012
            self.m.lathe("Iron", V(x, y + h * k, z), [(rr, -.025), (rr, .025)], segments=16)

    def counter(self, x, z, w):
        m = self.m
        m.box("TimberDark", (x, .5, z), (w, 1.0, .6))
        m.box("Timber", (x, 1.05, z), (w + .12, .08, .78), None, .02)
        m.box("Brass", (x, .16, z - .42), (w, .04, .04))
        n = max(2, int(w / .8))
        for i in range(n):
            m.box("Timber", (x - w / 2 + .4 + i * (w - .8) / (n - 1), .52, z - .305), (.58, .62, .03), None, .012)

    def bottles(self, x, z, w, rows=3, base=1.2):
        for r in range(rows):
            y = base + r * .42
            self.m.box("Timber", (x, y, z), (w, .04, .3))
            t = x - w / 2 + .1
            while t < x + w / 2 - .06:
                h = self.rng.uniform(.22, .33)
                self.m.lathe(self.rng.choice(["BottleGreen", "BottleAmber", "BottleAmber", "BottleClear"]),
                             V(t, y + .02, z + self.rng.uniform(-.05, .05)), [(.04, 0), (.042, h * .6), (.015, h * .78), (.015, h)], segments=8)
                t += self.rng.uniform(.09, .15)

    def desk(self, x, z, yaw=0):
        m = self.m
        b, at = self.at(x, z, yaw)
        for s in (-1, 1):
            m.box("TimberDark", at(s * .68, .38, 0), (.46, .76, .78), b, .015)
        m.box("Timber", at(0, .79, 0), (1.95, .07, .95), b, .02)
        m.box("Baize", at(0, .83, 0), (1.2, .012, .55), b)
        m.lathe("Brass", at(.65, .83, .1), [(.09, 0), (.02, .03), (.015, .33)], segments=10)
        m.tube("BottleGreen", at(.48, 1.18, .1), at(.82, 1.18, .1), .065, segments=10)
        m.box("LampWarm", at(.65, 1.11, .1), (.3, .02, .06), b)
        m.box("LinenWhite", at(-.3, .84, 0), (.21, .015, .29), b)

    def bed(self, x, z, yaw=0):
        m = self.m
        b, at = self.at(x, z, yaw)
        m.box("LinenWhite", at(0, .56, 0), (.86, .2, 1.95), b, .05)
        m.box("LinenBlue", at(0, .63, -.3), (.9, .13, 1.2), b, .04)
        m.box("LinenWhite", at(0, .71, .75), (.6, .13, .36), b, .05)
        for sx in (-1, 1):
            for sz in (-1, 1):
                m.tube("EnamelWhite", at(sx * .43, 0, sz * .98), at(sx * .43, 1.15 if sz > 0 else .85, sz * .98), .022, segments=8)
        for yy in (.75, 1.12):
            m.bar("EnamelWhite", at(-.43, yy, .98), at(.43, yy, .98), .03)

    def sofa(self, x, z, facing):
        m = self.m
        m.box("Leather", (x, .28, z), (.95, .36, 2.3), None, .05)
        m.box("Leather", (x - facing * .42, .62, z), (.28, .75, 2.3), None, .08)
        for e in (-1, 1):
            m.box("Leather", (x, .45, z + e * 1.1), (.95, .5, .22), None, .06)

    def sacks(self, x, z, n):
        for i in range(n):
            self.m.box("Burlap", (x + (i % 2) * .65, .17 + .26 * (i // 2), z + self.rng.uniform(-.08, .08)), (.88, .28, .5),
                       turn("y", self.rng.uniform(-12, 12)), .09)

    def rug(self, x, z, w, d):
        self.m.box("CarpetRed", (x, .008, z), (w, .016, d))
        self.m.box("CarpetGold", (x, .011, z), (w * .88, .016, d * .84))
        self.m.box("CarpetRed", (x, .014, z), (w * .82, .016, d * .75))


def compound(m, o, rng):
    """The Don's office: desk, leather sofas, bookcase and vault."""
    o.rug(0, 5.2, 5.4, 3.6)
    o.desk(0, 7.4)
    o.chair(0, 8.4, 0), o.chair(-.7, 6.2, 180), o.chair(.7, 6.2, 180)
    o.sofa(-5.6, 5.2, 1), o.sofa(5.6, 5.2, -1)
    m.box("Iron", (-6.1, .7, 9.6), (1.0, 1.4, .9), None, .04)
    m.lathe("Brass", (-6.1, .8, 9.13), [(.16, 0), (.16, .04), (.04, .05), (.04, .12)], (0, 0, -1), 14)
    o.bottles(5.4, 10.2, 2.2)
    m.box("TimberDark", (-1.96, 1.15, 10.4), (3.3, 2.3, .2))
    for r in range(4):
        m.box("Timber", (-1.96, .2 + r * .55, 10.2), (3.3, .04, .36))
        for i in range(34):
            h = rng.uniform(.26, .4)
            m.box(rng.choice(["GoodsRed", "GoodsGreen", "GoodsAmber", "TimberDark", "LinenBlue"]), (-3.5 + i * .093, .22 + r * .55 + h / 2, 10.16), (.07, h, .22))


def distillery(m, o, rng):
    """Copper pot stills, worm tubs, grain sacks and the night's barrels."""
    for x in (-4.6, -1.2):
        m.lathe("Brick", (x, 0, 7.6), [(1.15, 0), (1.15, .7), (1.02, .7)], segments=22)
        m.lathe("Copper", (x, .7, 7.6), [(1.0, 0), (1.08, .5), (.98, 1.05), (.62, 1.45), (.28, 1.7), (.22, 2.1), (.3, 2.2), (.12, 2.38)], segments=26)
        m.pipe("Copper", [V(x, 3.0, 7.6), V(x + .5, 3.15, 7.6), V(x + 1.3, 2.9, 7.6), V(x + 1.6, 1.9, 7.6)], [.11, .1, .08, .06], 10)
        m.lathe("Timber", (x + 1.62, 0, 7.6), [(.42, 0), (.46, 1.9)], segments=16)
        for k in range(9):
            m.lathe("Brass", V(x + math.cos(k * .7) * 1.07, 1.2, 7.6 + math.sin(k * .7) * 1.07), [(.03, -.02), (.03, .02)], segments=6)
    for i in range(14):
        o.barrel(3.0 + (i % 5) * .82, 0 if i < 10 else .97, 9.6 - (i // 5) * .85 + (.85 if i >= 10 else 0))
    o.crate(-6, 0, 2.6, yaw=-6), o.crate(-5, 0, 2.6, yaw=4), o.crate(-5.5, .6, 2.6, yaw=5)
    o.sacks(5.0, 3.0, 6)


def grocery(m, o, rng):
    """Marble counter, scales, salami on hooks and bins of produce."""
    o.counter(0, 8.3, 5.2)
    o.bottles(0, 10.25, 12.5, 4, .7)
    for s in (-1, 1):
        for i, g in enumerate(("GoodsRed", "GoodsGreen", "GoodsAmber", "GoodsCream")):
            o.crate(s * 5.9, .35, 2.2 + i * 1.3, (1.0, .35, .95), 0, g)
            m.box("TimberDark", (s * 5.9, .17, 2.2 + i * 1.3), (1.0, .34, 1.0))
    m.bar("Iron", V(-2.6, 2.62, 8.6), V(2.6, 2.62, 8.6), .03)
    for i in range(9):
        m.lathe("GoodsRed" if i % 3 else "GoodsCream", (-2.2 + i * .55, 2.1, 8.6), [(.02, 0), (.06, .05), (.07, .4), (.02, .5)], segments=9)
    o.barrel(-2.6, 0, 3.6), o.barrel(-1.8, 0, 3.2), o.crate(2.3, 0, 3.4, fill="GoodsAmber")
    m.lathe("Brass", (1.5, 1.09, 8.3), [(.2, 0), (.04, .05), (.03, .4), (.24, .42), (.24, .45)], segments=14)


def speakeasy(m, o, rng):
    """Bar, velvet stage, baby grand and candlelit tables."""
    o.rug(3.4, 4.2, 6.2, 4.6)
    o.counter(-4.3, 8.5, 4.6)
    o.bottles(-4.3, 10.25, 4.6, 4, 1.0)
    for i in range(5):
        m.lathe("Brass", (-6.2 + i * .95, 0, 7.6), [(.2, 0), (.03, .04), (.03, .66)], segments=12)
        m.lathe("Leather", (-6.2 + i * .95, .66, 7.6), [(.17, 0), (.19, .05), (.15, .1)], segments=12)
    m.box("TimberDark", (4.0, .15, 9.0), (5.4, .3, 2.6), None, .03)
    for k in range(22):
        z = 10.2 + .06 * math.sin(k * 2.1)
        m.tube("Velvet", (1.4 + k * .25, .3, z), (1.4 + k * .25, 3.2, z), .14, segments=8)
    m.box("Lacquer", (5.4, .95, 9.2), (1.5, .4, 1.2), None, .04)
    m.box("LinenWhite", (5.4, .86, 8.52), (1.2, .03, .16))
    for sx in (-.65, .65):
        m.tube("Lacquer", (5.4 + sx, .3, 9.4), (5.4 + sx, .8, 9.4), .05)
    m.tube("Chrome", (3.0, .3, 8.4), (3.0, 1.75, 8.4), .016)
    m.ball("Chrome", (3.0, 1.8, 8.4), (.11, .15, .11), 10, 6)
    for x, z in ((.6, 5.3), (3.1, 5.8), (5.6, 5.2), (1.9, 3.0), (4.6, 2.7), (-2.8, 4.6), (-5.4, 3.6)):
        o.table(x, z, "Velvet", .48)


def restaurant(m, o, rng):
    """Checked tablecloths, a brick oven and a wine bar. The sit-down happens here."""
    for x in (-5.4, -2.7, 0, 2.7, 5.4):
        for z in (2.6, 5.3):
            o.table(x, z, "Checker")
    o.counter(4.2, 8.8, 4.4)
    o.bottles(4.2, 10.25, 4.4, 4, 1.0)
    m.box("Brick", (-4.6, 1.2, 9.4), (3.0, 2.4, 1.8))
    m.box("LampWarm", (-4.6, 1.05, 8.48), (.9, .45, .03))
    m.box("Limestone", (-4.6, .78, 8.35), (1.7, .1, .4), None, .02)
    for i in range(6):
        o.barrel(-1.6 + i * .5, 0, 10.0, .22, .6)


def warehouse(m, o, rng):
    """Stacked freight, barrels and sacks around a loading aisle."""
    for i in range(26):
        o.crate(-6.1 + (i % 9) * 1.15, (i // 9) * .72, 9.5, (1.05, .72, .95), rng.uniform(-3, 3))
    for i in range(12):
        o.crate(-6.1 + (i % 2) * 1.2, (i // 8) * .72, 2.6 + (i // 2 % 4) * 1.3, (1.05, .72, .95), rng.uniform(-4, 4))
    for i in range(12):
        o.barrel(4.6 + (i % 3) * .8, 0 if i < 9 else .97, 3.4 + (i // 3 % 3) * .85)
    o.sacks(1.4, 4.4, 8)


def precinct(m, o, rng):
    """Booking desk, detectives' desks and two holding cells."""
    o.counter(0, 7.2, 5.0)
    for x in (-4.8, 4.8):
        o.desk(x, 3.6)
        o.chair(x, 4.5, 0)
    for x in (-5.2, 5.2):
        for k in range(19):
            m.tube("Iron", (x - 1.8 + k * .2, 0, 8.2), (x - 1.8 + k * .2, 2.6, 8.2), .016, segments=6)
        for y in (.1, 1.3, 2.6):
            m.box("Iron", (x, y, 8.2), (3.7, .07, .05))
        m.box("Timber", (x, .48, 10.0), (2.6, .08, .6))
    for s in (-1, 1):
        m.box("LinenBlue", (s * 2.1, 2.1, 10.4), (1.1, 1.7, .03))


def hospital(m, o, rng):
    """Two rows of iron beds, a nurse's desk and the dispensary."""
    for i in range(5):
        o.bed(-5.6 + i * 2.8, 8.9)
        m.box("EnamelWhite", (-4.5 + i * 2.6, .35, 9.6), (.45, .7, .42), None, .02)
    for i in range(2):
        o.bed(-5.6 + i * 2.8, 4.2, 180)
    o.desk(4.2, 4.0)
    o.chair(4.2, 4.9, 0)
    m.box("EnamelWhite", (6.6, 1.0, 5.5), (.5, 2.0, 1.4), None, .02)
    m.lathe("Chrome", (1.2, 0, 4.6), [(.25, 0), (.02, .04), (.015, 1.9), (.12, 1.92), (.12, 1.94)], segments=12)


ROOMS = {"Compound": compound, "Distillery": distillery, "Grocery": grocery, "Speakeasy": speakeasy,
         "Restaurant": restaurant, "Warehouse": warehouse, "Precinct": precinct, "Hospital": hospital}


def furnish(m, kind, rng):
    """Add the furniture, then raise it onto the floor slab."""
    first = len(m.verts)
    ROOMS[kind](m, Furniture(m, rng), rng)
    for i in range(first, len(m.verts)):
        m.verts[i] = m.verts[i] + V(0, FLOOR, 0)
