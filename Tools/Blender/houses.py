"""The mixed houses of Little Italy: saloons, lofts, brownstones, a cinema, a casino and everything between them.

    blender -b --factory-startup --python Tools/Blender/houses.py -- build [names...]

Facades sit on z = 0 and face -z, buildings end at z = 11, like every model of the kit. A street lot is 7.4 m wide and a lot
between two corners 5.7 m. The street door is always in the middle, because people walk in and out there.
Every house is one short function that lists its parts, so a new type is a few lines at the end of this file.
"""
import math
import os
import random
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from facades import *
import signs

LOT, INFILL = 7.4, 5.7
UP = V(0, 1, 0)


class House:
    """One building at one level of detail. paint renames material slots, so houses share parts but not colours."""

    def __init__(self, name, width, lod, seed, corner="", paint=None):
        self.m, self.name, self.W, self.D, self.lod, self.corner = Mesh(f"{name}_LOD{lod}"), name, width, DEPTH, lod, corner
        self.rng, self.seed, self.paint = random.Random(seed), seed, paint or {}
        w, d = width, DEPTH
        self.front, self.back = Frame(V(0, 0, 0), V(1, 0, 0), V(0, 0, -1)), Frame(V(0, 0, d), V(-1, 0, 0), V(0, 0, 1))
        self.left, self.right = Frame(V(-w / 2, 0, d / 2), V(0, 0, -1), V(-1, 0, 0)), Frame(V(w / 2, 0, d / 2), V(0, 0, 1), V(1, 0, 0))
        self.bev = 0 if lod else .018
        self.holes = {}

    # ------------------------------------------------------------------ walls and windows
    def dressed(self):
        """Street walls: the front, and the free side of a corner house."""
        return [(self.front, self.W)] + [(f, self.D) for key, f in (("l", self.left), ("r", self.right)) if key in self.corner]

    def windows(self, f, us, v, w=1.02, h=1.95, kind="sash", style="flat", lit=.4):
        """A row of openings. kind: sash, panes (factory glass), blind (bricked up) or void (filled by other parts)."""
        self.holes.setdefault(id(f), []).extend((u, v, w, h, kind, style, lit) for u in us)

    def row(self, f, n, span=None, shift=0.0):
        """Centres of n equal bays."""
        span = span or (self.W if f in (self.front, self.back) else self.D)
        return [shift - span / 2 + span * (i + .5) / n for i in range(n)]

    def wall(self, f, y0, y1, material="Brick", reveal=.2, span=None):
        """Close a wall round its openings and fit the windows."""
        m, lod = self.m, self.lod
        span = span or (self.W if f in (self.front, self.back) else self.D)
        level = lod if f in [s[0] for s in self.dressed()] else max(lod, 1)
        mine = [q for q in self.holes.get(id(f), []) if y0 <= q[1] <= y1]
        cut = [q[:4] for q in mine if lod < 2 or q[4] == "void"]
        wall(m, f, material, -span / 2, span / 2, y0, y1, cut, reveal)
        for u, v, w, h, kind, style, share in mine:
            lit = self.rng.random() < share
            depth = -.15 if lod < 2 else .03
            if kind == "void":
                continue
            if kind == "blind":
                m.quad(material, f.p(u, v, -.09 if lod < 2 else .01), f.r * w, UP * h, f.n)
            elif kind == "panes":
                self.factory(f, u, v, w, h, depth, lit)
            elif lod > 1:
                pane(m, f, u, v, w, h, depth, self.rng, lit)
            else:
                sash(m, f, u, v, w, h, self.rng, level, lit)
            if style and lod < 2:
                lintel(m, f, u, v, w, h, style, level)

    def factory(self, f, u, v, w, h, d, lit):
        """Steel window with many small panes. Wide openings take several cells, so panes keep their size."""
        n = max(1, round(w / 2.2))
        for i in range(n):
            r, c = divmod(self.rng.randrange(8, 16) if lit else self.rng.randrange(0, 8), 4)
            a, b, e = u - w / 2 + w * i / n, u - w / 2 + w * (i + 1) / n, .002
            wide = min(1, w / n / 2.2)
            self.m.face("Panes", [f.p(a, v - h / 2, d), f.p(b, v - h / 2, d), f.p(b, v + h / 2, d), f.p(a, v + h / 2, d)], f.n,
                        [(c / 4 + e, r / 4 + e), ((c + wide) / 4 - e, r / 4 + e), ((c + wide) / 4 - e, (r + 1) / 4 - e), (c / 4 + e, (r + 1) / 4 - e)])
            if i and self.lod < 2:
                self.m.fbox("Iron", f, a, v, d + .03, (.08, h, .08))

    def bands(self, ys, material="Limestone", height=.2, proud=.03):
        """Stone string courses round the street walls."""
        if self.lod < 2:
            for f, span in self.dressed():
                for y in ys:
                    self.m.fbox(material, f, 0, y, proud, (span + (proud * 2 if self.corner else 0), height, .14), self.bev)

    def quoins(self, y0, y1, material="Limestone"):
        if self.lod > 1:
            return
        for f, span in self.dressed():
            for s in (-1, 1):
                for q in range(int((y1 - y0) / .62)):
                    w = .4 if q % 2 else .3
                    self.m.fbox(material, f, s * (span / 2 - w / 2), y0 + .35 + q * .62, .015, (w, .3, .06))

    def party(self, y0, y1, material="Brick", flues=True):
        """Side walls against the neighbours and the yard wall. Bare brick, flues and a drain pipe."""
        for key, f in (("l", self.left), ("r", self.right)):
            if key in self.corner:
                continue
            self.wall(f, 0, y1, material)
            if flues and self.lod < 2:
                for u in (-self.D * .2, self.D * .22):          # chimney breasts end in the chimneys on the roof
                    self.m.fbox(material, f, u, (y0 + y1) / 2, .0, (1.05, y1 - y0, .05), skip="-y")
        self.wall(self.back, 0, y1, material)
        if self.lod < 1:
            self.m.tube("Iron", self.back.p(self.W * .44, 0, .09), self.back.p(self.W * .44, y1 + .1, .09), .055, segments=8, caps=(False, False))

    def yard(self, floors, base=GROUND, story=STORY, n=None, lit=.35, ground=True):
        """Plain windows to the yard."""
        n = n or max(2, round(self.W / 2.4))
        for k in range(floors):
            self.windows(self.back, self.row(self.back, n), base + story * k + 1.75, .95, 1.75, lit=lit)
        if ground:
            self.windows(self.back, self.row(self.back, n)[1:], 1.9, .95, 1.5, lit=lit)
            self.windows(self.back, self.row(self.back, n)[:1], 1.12, .95, 2.1, "blind", "")

    def ad(self, side, name, y, u=0.0, scale=1.0):
        """An advertisement painted on a side wall. y is the height of its lower edge."""
        f, size = self.left if side == "l" else self.right, signs.ADS[name]
        picture(self.m, f, u, y + size.h * scale / 2, size.w * scale, size.h * scale, .034, name, "WallAds")

    # ------------------------------------------------------------------ tops
    def deck(self, y, finish="Roofing", parapet=.8, front=None, material="Brick", coping="Limestone", back=None):
        """Flat roof inside a parapet with stone coping. front is the height of the street side."""
        m, w, d, t = self.m, self.W, self.D, .25
        m.face(finish, [V(-w / 2, y, 0), V(w / 2, y, 0), V(w / 2, y, d), V(-w / 2, y, d)], UP)
        front, back = parapet if front is None else front, parapet if back is None else back
        for c, s, h in (((0, t / 2), (w, t), front), ((0, d - t / 2), (w, t), back), ((-w / 2 + t / 2, d / 2), (t, d), parapet), ((w / 2 - t / 2, d / 2), (t, d), parapet)):
            if h > 0:
                m.box(material, (c[0], y + h / 2, c[1]), (s[0], h, s[1]), skip="-y")
                m.box(coping, (c[0], y + h + .045, c[1]), (s[0] + .1, .09, s[1] + .1), None, self.bev)

    def corbels(self, y, material="Brick"):
        """Stepped brick table under the parapet of a plain working building."""
        for f, span in self.dressed():
            if self.lod > 1:
                self.m.fbox(material, f, 0, y, .06, (span, .5, .12))
                continue
            self.m.fbox(material, f, 0, y + .28, .07, (span + .14, .2, .14))
            self.m.fbox(material, f, 0, y + .14, .045, (span + .09, .1, .09))
            if not self.lod:
                n = int(span / .42)
                for i in range(n):
                    self.m.fbox(material, f, -span / 2 + span * (i + .5) / n, y - .05, .05, (.2, .3, .1))

    def crown(self, y, material="Cornice"):
        """Pressed-metal cornice on every street wall."""
        for f, span in self.dressed():
            cornice(self.m, f, -span / 2, span / 2, y + .5, self.lod, self.seed)

    def finish(self):
        """Rename the material slots to the colours of this house."""
        renamed = {}
        for slot, index in self.m.slots.items():
            renamed.setdefault(self.paint.get(slot, slot), []).append(index)
        order = {name: i for i, name in enumerate(renamed)}
        lookup = {index: order[name] for name, many in renamed.items() for index in many}
        self.m.mats, self.m.slots = [lookup[k] for k in self.m.mats], order
        return self.m


# ---------------------------------------------------------------------------------- roof furniture
def bulkhead(h, x, z, y, finish="Roofing"):
    """Stair head with a door towards the street."""
    m = h.m
    m.box("Brick", (x, y + 1.15, z), (1.9, 2.3, 2.5), skip="-y")
    m.box(finish, (x, y + 2.35, z), (2.15, .12, 2.75))
    if h.lod < 2:
        m.box("Shopfront", (x, y + 1.0, z - 1.27), (.85, 1.95, .06))


def chimney(h, x, z, y, tall=2.0, pots=2):
    m = h.m
    m.box("Brick", (x, y + tall / 2, z), (.6, tall, 1.0), skip="-y")
    m.box("Limestone", (x, y + tall + .05, z), (.74, .12, 1.14), None, h.bev)
    if not h.lod:
        for i in range(pots):
            m.lathe("Terracotta", (x, y + tall + .1, z + (i - (pots - 1) / 2) * .5), [(.13, 0), (.11, .42), (.14, .45), (.14, .5), (.08, .5)], segments=10)


def stack(h, x, z, y, tall=6.0, r=.62):
    """Round boiler chimney of a works, with iron hoops."""
    seg = 18 if not h.lod else 10 if h.lod < 2 else 7
    h.m.box("Brick", (x, y + .5, z), (r * 2.5, 1.0, r * 2.5), skip="-y")
    h.m.lathe("Brick", (x, y + 1, z), [(r, 0), (r * .74, tall), (r * .92, tall + .12), (r * .92, tall + .42)], segments=seg, caps=(False, False))
    h.m.lathe("Rubber", (x, y + 1 + tall + .3, z), [(r * .8, 0), (r * .7, .01)], segments=seg)
    if h.lod < 1:
        for k in (.25, .55, .82):
            h.m.lathe("Iron", (x, y + 1 + tall * k, z), [(r * (1 - .26 * k) + .02, 0), (r * (1 - .26 * k) + .02, .08)], segments=seg)


def skylight(h, x, z, y, w=1.5, d=2.1):
    """Pitched glass roof light on an iron kerb."""
    m = h.m
    m.box("Iron", (x, y + .2, z), (w, .4, d), skip="-y")
    for s in (-1, 1):
        m.box("Skylight", (x + s * w * .25, y + .40 + w * .11, z), (w * .56, .04, d - .08), turn("z", -s * 24))
    if h.lod < 2:
        m.box("Iron", (x, y + .43 + w * .23, z), (.07, .05, d))


def vents(h, y, n=3):
    if h.lod:
        return
    for _ in range(n):
        x, z = h.rng.uniform(-h.W * .4, h.W * .4), h.rng.uniform(h.D * .15, h.D * .9)
        h.m.lathe("Iron", (x, y, z), [(.09, 0), (.09, .7), (.2, .74), (.2, .8), (.05, .98)], segments=8)


def washing(h, y, lines):
    """Clothes lines between poles. lines are (x0, z0, x1, z1)."""
    if h.lod > 1:
        return
    m = h.m
    for k, (x0, z0, x1, z1) in enumerate(lines):
        a, b = V(x0, y, z0), V(x1, y, z1)
        for p in (a, b):
            m.box("Timber", p + V(0, 1.05, 0), (.08, 2.1, .08), skip="-y")
        length, r = np.linalg.norm(b - a), unit(b - a)
        n = int(length / .85)
        for i in range(n):
            s = (i + .5) / n
            p = a + (b - a) * s + V(0, 1.95 - .16 * math.sin(s * math.pi), 0)
            ww, hh = h.rng.uniform(.4, .78), h.rng.uniform(.5, 1.15)
            for out in (1, -1):
                side = np.cross(r, UP) * out
                m.quad(["LinenWhite", "LinenWhite", "LinenBlue", "LinenWhite", "LinenRed"][(i + k) % 5], p - V(0, hh / 2, 0) + side * .004, r * ww, V(0, hh, 0), side)
        if not h.lod:
            m.bar("Iron", a + V(0, 1.97, 0), b + V(0, 1.97, 0), .012)


def pigeons(h, x, z, y):
    """Timber pigeon loft with a wire flight, a landing board and a few birds."""
    m, lod = h.m, h.lod
    m.box("Timber", (x, y + 1.15, z), (2.4, 1.7, 1.5))
    m.box("Roofing", (x, y + 2.08, z), (2.7, .08, 1.85), turn("x", 9))
    if lod > 1:
        return
    m.box("Iron", (x, y + .15, z), (2.2, .3, 1.3), skip="-y")
    for i in range(4):
        m.box("Rubber", (x - .85 + i * .56, y + 1.45, z - .76), (.26, .3, .03))
    m.box("Timber", (x, y + 1.24, z - .92), (2.3, .04, .34))
    if lod:
        return
    for i in range(9):                                  # wire flight beside the loft
        m.box("Iron", (x + 1.2 + i * .14, y + .95, z - .7), (.012, 1.9, .012))
        m.box("Iron", (x + 1.2 + i * .14, y + .95, z + .7), (.012, 1.9, .012))
    for yy in (.1, 1.0, 1.9):
        for zz in (-.7, .7):
            m.box("Timber", (x + 1.78, y + yy, z + zz), (1.2, .05, .05))
        m.box("Timber", (x + 2.36, y + yy, z), (.05, .05, 1.4))
    for i in range(6):                                  # pigeons, a hand and a half long
        p = V(x + h.rng.uniform(-1.1, 1.0), y + 1.33, z - .95) if i < 3 else V(x + h.rng.uniform(-1.1, 1.1), y + 2.20, z + h.rng.uniform(-.3, .1))
        m.ball(["LinenWhite", "LinenBlue", "Tarpaulin"][i % 3], p, (.12, .13, .24), 7, 4)
        m.ball(["LinenWhite", "LinenBlue", "Tarpaulin"][i % 3], p + V(0, .09, -.10), (.07, .08, .08), 6, 4)


def billboard(h, name, z, y, lift=1.3, x=0.0, back=False):
    """Painted hoarding on a steel frame. It looks down on the street, or on the yard."""
    m, size, s = h.m, signs.SIGNS[name], -1 if back else 1
    f = Frame(V(x, y, z), V(s, 0, 0), V(0, 0, -s))
    m.fbox("Timber", f, 0, lift + size.h / 2, -.05, (size.w + .16, size.h + .16, .08))
    picture(m, f, 0, lift + size.h / 2, size.w, size.h, .0, name)
    n = 4
    for i in range(n):
        u = -size.w * .44 + size.w * .88 * i / (n - 1)
        m.bar("Iron", f.p(u, 0, -.14), f.p(u, lift + size.h, -.14), .09)
        if h.lod < 2:
            m.bar("Iron", f.p(u, 0, -1.7), f.p(u, lift + size.h * .8, -.16), .07)
            m.bar("Iron", f.p(u, .05, -1.7), f.p(u, .05, -.14), .06)
    if h.lod < 1:
        for i in range(3):                              # lamps on arms below the picture
            u = -size.w * .33 + size.w * .33 * i
            m.pipe("Iron", [f.p(u, lift - .05, 0), f.p(u, lift - .2, .4), f.p(u, lift, .75)], .02, 5)
            m.ball("LampWarm", f.p(u, lift + .05, .72), (.14, .12, .14), 7, 4)
        m.fbox("Timber", f, 0, lift - .12, .12, (size.w, .05, .34))     # catwalk of the painters


def letters_on_roof(h, words, z, y, height=1.3, glow="NeonAmber", legs=0.0):
    """Electric letters on a frame above the street."""
    m, f = h.m, Frame(V(0, y, z), V(1, 0, 0), V(0, 0, -1))
    span = h.W * .84
    if h.lod < 2:
        m.text(glow, f, words, 0, 1.0 + height / 2, height, .1, .0, spacing=1.15, font=signs.HEAVY, fit=span)
        for yy in (.8, 1.0 + height + .16):
            m.fbox("Iron", f, 0, yy, -.05, (span, .07, .07))
    else:
        m.fbox(glow, f, 0, 1.0 + height / 2, 0, (span * .9, height * .6, .1))
    for i in range(5):
        u = -span / 2 + span * i / 4
        m.bar("Iron", f.p(u, -legs, -.08), f.p(u, 1.2 + height, -.08), .06)
        if h.lod < 2:
            m.bar("Iron", f.p(u, -legs, -1.2), f.p(u, 1.0 + height * .7, -.1), .05)


def pergola(h, x0, x1, z0, z1, y):
    """Vine frame with tomato pails: the summer room of an Italian roof."""
    m = h.m
    for x in (x0, x1):
        for z in (z0, z1):
            m.box("Timber", (x, y + 1.1, z), (.1, 2.2, .1), skip="-y")
        m.box("Timber", (x, y + 2.22, (z0 + z1) / 2), (.1, .1, z1 - z0 + .5))
    n = 7 if h.lod < 2 else 3
    for i in range(n):
        m.box("Timber", ((x0 + x1) / 2, y + 2.31, z0 + (z1 - z0) * i / (n - 1)), (x1 - x0 + .5, .08, .07))
    rng = random.Random(h.seed + 9)
    for i in range(40 if not h.lod else 12 if h.lod < 2 else 3):         # leaves lie on the slats
        s = .7 if not h.lod else 1.1 if h.lod < 2 else 1.6
        m.ball("GoodsGreen", (rng.uniform(x0, x1), y + 2.37, rng.uniform(z0, z1)), (s, .16, s * rng.uniform(.6, 1)), 6, 4)
    if h.lod:
        return
    for i in range(7):
        p = V(x0 - .5 + (i % 2) * .1, y, z0 + (z1 - z0) * i / 6)
        m.lathe("Terracotta", p, [(.12, 0), (.16, .3)], segments=8)
        m.ball("GoodsGreen", p + V(0, .55, 0), (.36, .6, .36), 6, 4)
        m.ball("GoodsRed", p + V(.12, .5, -.1), (.08, .08, .08), 5, 4)
    m.box("Timber", ((x0 + x1) / 2, y + .72, (z0 + z1) / 2), (1.5, .06, .8))
    for sx in (-.6, .6):
        m.box("TimberDark", ((x0 + x1) / 2 + sx, y + .35, (z0 + z1) / 2), (.07, .7, .6))
        m.box("TimberDark", ((x0 + x1) / 2 + sx, y + .44, (z0 + z1) / 2 + .75), (.42, .05, .36))
        m.box("TimberDark", ((x0 + x1) / 2 + sx, y + .22, (z0 + z1) / 2 + .75), (.34, .42, .28))


def sawtooth(h, y, teeth, x=0.0, width=None, z0=.6, z1=10.4, rise=1.5, finish="Corrugated"):
    """North-light roof: steep glass on the yard side of every tooth, sheet metal towards the street."""
    m, w = h.m, width or h.W - 1.0
    step = (z1 - z0) / teeth
    for k in range(teeth):
        a, b = z0 + step * k, z0 + step * (k + 1)
        ridge = b - .25
        m.face(finish, [V(x - w / 2, y, a), V(x + w / 2, y, a), V(x + w / 2, y + rise, ridge), V(x - w / 2, y + rise, ridge)], V(0, 1, -.4))
        n = 3
        for i in range(n):
            r, c = divmod(h.rng.randrange(8, 16) if h.rng.random() < .6 else h.rng.randrange(0, 8), 4)
            p, q = x - w / 2 + w * i / n, x - w / 2 + w * (i + 1) / n
            m.face("Panes", [V(q, y, b), V(p, y, b), V(p, y + rise, ridge), V(q, y + rise, ridge)], V(0, .2, 1),
                   [(c / 4 + .002, r / 4 + .002), ((c + 1) / 4 - .002, r / 4 + .002), ((c + 1) / 4 - .002, (r + .6) / 4), (c / 4 + .002, (r + .6) / 4)])
        for s in (-1, 1):
            m.face("Brick", [V(x + s * w / 2, y, a), V(x + s * w / 2, y, b), V(x + s * w / 2, y + rise, ridge)], V(s, 0, 0))
        if h.lod < 2:
            m.box("Iron", (x, y + rise + .02, ridge), (w + .1, .08, .16))


def monitor(h, y, z0=1.6, z1=9.6, w=3.7, rise=1.5, x=0.0):
    """Long glazed lantern on a factory roof. From above it reads as one bright strip."""
    m, z, d = h.m, (z0 + z1) / 2, z1 - z0
    m.box("Brick", (x, y + rise / 2, z), (w, rise, d), skip="-y")
    for s in (-1, 1):
        g, n = Frame(V(x + s * w / 2, 0, z), V(0, 0, s), V(s, 0, 0)), 4
        for i in range(n if h.lod < 2 else 0):
            h.factory(g, -d / 2 + d * (i + .5) / n, y + rise * .56, d / n - .22, rise * .7, .02, True)
        m.face("Corrugated", [V(x + s * (w / 2 + .25), y + rise - .06, z0 - .2), V(x + s * (w / 2 + .25), y + rise - .06, z1 + .2), V(x, y + rise + 1.0, z1 + .2), V(x, y + rise + 1.0, z0 - .2)], V(s, 2, 0))
        for i in range(3 if h.lod < 2 else 0):
            m.box("Skylight", (x + s * w * .27, y + rise + .50, z0 + d * (i + .5) / 3), (w * .36, .05, d / 3 - .7), turn("z", -s * 26.5))
    for zz, n in ((z0, -1), (z1, 1)):
        m.face("Brick", [V(x - w / 2, y + rise, zz), V(x + w / 2, y + rise, zz), V(x, y + rise + .94, zz)], V(0, 0, n))
    if h.lod < 2:
        m.box("Iron", (x, y + rise + 1.02, z), (.24, .07, d + .4))


def gable(h, y, rise, finish="Corrugated", z0=.25, z1=10.75, over=.0):
    """Pitched roof with its ridge across the street front."""
    m, w = h.m, h.W / 2 + over
    for s in (-1, 1):
        m.face(finish, [V(s * w, y, z0), V(s * w, y, z1), V(0, y + rise, z1), V(0, y + rise, z0)], V(s, 1.5, 0))
    for z, n in ((z0, -1), (z1, 1)):
        m.face("Brick", [V(-w, y, z), V(w, y, z), V(0, y + rise, z)], V(0, 0, n))
    if h.lod < 2:
        m.box("Iron", (0, y + rise + .03, (z0 + z1) / 2), (.3, .07, z1 - z0))


def vault(h, y, rise, z0, z1, finish="Roofing", inset=.3):
    """Barrel roof of a hall."""
    m, w, n = h.m, h.W / 2 - inset, 12 if not h.lod else 8 if h.lod < 2 else 5
    r = (w * w + rise * rise) / (2 * rise)
    half = math.asin(min(1, w / r))
    pt = [(math.sin(-half + 2 * half * i / n) * r, y + rise - r + math.cos(-half + 2 * half * i / n) * r) for i in range(n + 1)]
    for (ax, ay), (bx, by) in zip(pt, pt[1:]):
        m.face(finish, [V(ax, ay, z0), V(bx, by, z0), V(bx, by, z1), V(ax, ay, z1)], V((ax + bx) / 2, 2, 0))
        for z, s in ((z0, -1), (z1, 1)):
            m.face("Brick", [V(ax, y - .02, z), V(bx, y - .02, z), V(bx, by, z), V(ax, ay, z)], V(0, 0, s))


def mansard(h, y, rise=2.9, slope=1.0, us=(-2.2, 0, 2.2), finish="Slate", lit=.6):
    """Steep slate roof with dormers. The flat above holds chimneys and tanks. Returns its height."""
    m, w, d = h.m, h.W, h.D
    top = y + rise
    for z0, z1, n in ((.08, slope, -1), (d - .08, d - slope, 1)):
        m.face(finish, [V(-w / 2, y, z0), V(w / 2, y, z0), V(w / 2, top, z1), V(-w / 2, top, z1)], V(0, .3, n))
    for s in (-1, 1):                                   # party walls stand a hand above the slates, as the fire law asks
        m.face("Brick", [V(s * w / 2, y, .0), V(s * w / 2, y, d), V(s * w / 2, top + .25, d - slope), V(s * w / 2, top + .25, slope)], V(s, 0, 0))
        m.face("Brick", [V(s * (w / 2 - .22), y, .0), V(s * (w / 2 - .22), y, d), V(s * (w / 2 - .22), top + .25, d - slope), V(s * (w / 2 - .22), top + .25, slope)], V(-s, 0, 0))
        for a, b in ((V(0, y, 0), V(0, top + .25, slope)), (V(0, top + .25, slope), V(0, top + .25, d - slope)), (V(0, top + .25, d - slope), V(0, y, d))):
            x = V(s * (w / 2 - .11), 0, 0)
            m.face("Limestone", [a + x - V(.13, -.02, 0), a + x + V(.13, .02, 0), b + x + V(.13, .02, 0), b + x - V(.13, -.02, 0)], V(0, 1, a[2] + b[2] - d))
    m.face("Roofing", [V(-w / 2, top, slope), V(w / 2, top, slope), V(w / 2, top, d - slope), V(-w / 2, top, d - slope)], UP)
    for z, n in ((slope, -1), (d - slope, 1)):
        m.box("Verdigris", (0, top + .06, z), (w - .44, .16, .18), None, h.bev)
    f = h.front
    for u in us:
        v = y + rise * .47
        if h.lod < 2:
            m.fbox("Cornice", f, u, v, -.42, (1.3, rise * .74, .7))
            sash(m, Frame(f.p(0, 0, .08), f.r, f.n), u, v - .04, .84, rise * .56, h.rng, max(h.lod, 0), h.rng.random() < lit)
            m.fbox("Cornice", f, u, v + rise * .40, -.36, (1.6, .12, .92), h.bev)
            m.face("Cornice", [f.p(u - .8, v + rise * .42, .10), f.p(u + .8, v + rise * .42, .10), f.p(u, v + rise * .58, .10)], f.n)
            for s in (-1, 1):
                m.face(finish, [f.p(u + s * .8, v + rise * .42, .10), f.p(u, v + rise * .58, .10), f.p(u, v + rise * .58, -.95), f.p(u + s * .8, v + rise * .42, -.75)], UP + f.r * s)
        else:
            m.fbox("Cornice", f, u, v, -.35, (1.4, rise * .8, .8))
            pane(m, f, u, v, .84, rise * .56, .06, h.rng, h.rng.random() < lit)
    return top


# ---------------------------------------------------------------------------------- street parts
def home_front(h, plaque=None, base="Limestone", us=None, step=.0):
    """Ground floor with flats only: rusticated stone, high windows and a stone portal in the middle."""
    m, f, lod = h.m, h.front, h.lod
    us = us or [-h.W * .32, h.W * .32]
    for g, span in h.dressed():
        rows = us if g is h.front else h.row(g, 4)
        h.windows(g, rows, 2.25, 1.15, 1.9, style="", lit=.5)
        if g is h.front:
            h.windows(g, [0], 1.3, 1.5, 2.6, "void")
        h.wall(g, 0, GROUND, base)
        m.fbox(base, g, 0, GROUND - .1, .06, (span + .12, .22, .22), h.bev)
        if lod > 1:
            continue
        m.fbox(base, g, -span / 4 - .4 if g is h.front else 0, .45, .05, (span / 2 - .85 if g is h.front else span, .9, .1), h.bev)
        if g is h.front:
            m.fbox(base, g, span / 4 + .4, .45, .05, (span / 2 - .85, .9, .1), h.bev)
        for u in rows:
            m.fbox(base, g, u, 1.24, .06, (1.5, .12, .22), h.bev)
            m.fbox(base, g, u, 3.38, .05, (.24, .42, .16), h.bev)
        if not lod:                                     # iron grilles against burglars
            for u in rows:
                for i in range(8):
                    m.fbox("Iron", g, u - .5 + i / 7, 1.95, .06, (.018, 1.1, .018))
                for v in (1.45, 2.45):
                    m.fbox("Iron", g, u, v, .06, (1.1, .03, .03))
    portal(h, plaque)


def portal(h, plaque=None, w=1.5, high=2.6, u=0.0, stone="Limestone", door="Shopfront"):
    """Stone door case with pilasters, a lintel for the carved name, panelled doors and a lit fanlight."""
    m, f, lod = h.m, h.front, h.lod
    if lod > 1:
        m.quad(door, f.p(u, high / 2, .04), f.r * w, UP * high, f.n)
        return
    for s in (-1, 1):
        m.fbox(stone, f, u + s * (w / 2 + .17), high / 2, .10, (.34, high, .24), h.bev)
        m.fbox(stone, f, u + s * (w / 2 + .17), .2, .13, (.42, .4, .32), h.bev)
        m.fbox(stone, f, u + s * (w / 2 + .17), high - .12, .13, (.42, .2, .32), h.bev)
        m.fbox(door, f, u + s * w / 4, 1.12, -.30, (w / 2 - .02, 2.1, .07), h.bev)
        if not lod:
            for v, hh in ((.6, .75), (1.55, .85)):
                m.fbox(door, f, u + s * w / 4, v, -.255, (w / 2 - .22, hh, .03), .012)
            m.ball("Brass", f.p(u + s * .09, 1.05, -.23), (.06, .06, .06), 7, 5)
    m.fbox(stone, f, u, high + .24, .11, (w + .8, .48, .26), h.bev)
    m.fbox(stone, f, u, high + .54, .20, (w + 1.05, .13, .46), h.bev)
    m.quad("ShopGlow", f.p(u, 2.38, -.29), f.r * w, UP * .42, f.n)
    m.fbox(door, f, u, 2.17, -.28, (w, .07, .08))
    m.fbox(stone, f, u, .07, .06, (w + .1, .14, .7), h.bev)
    if plaque:
        picture(m, f, u, high + .24, min(w + .72, 2.3), .36, .243, plaque)
    if not lod:
        for s in (-1, 1):
            m.fbox("Iron", f, u + s * (w / 2 + .17), 2.05, .26, (.04, .3, .08))
            m.lathe("LampWarm", f.p(u + s * (w / 2 + .17), 1.98, .36), [(.05, 0), (.085, .12), (.085, .28), (.03, .34)], segments=8)


def bar_front(h, sign, glass=True):
    """Saloon: dark panelled wood, high frosted windows, swing doors and two globes."""
    m, lod = h.m, h.lod
    for g, span in h.dressed():
        main = g is h.front
        if lod > 1:
            m.quad("Shopfront", g.p(0, 1.5, .02), g.r * span, UP * 3.0, g.n)
            m.fbox("Shopfront", g, 0, 3.42, .1, (span, 1.16, .3))
            for u in ((-2.3, 2.3) if main else (-3.5, 0, 3.5)):
                pane(m, g, u, 1.95, 2.2, 1.3, .06, h.rng, True)
        else:
            m.fbox("Shopfront", g, 0, 3.42, .06, (span + (.12 if h.corner else 0), .84, .26), h.bev)
            m.fbox("Cornice", g, 0, 3.9, .16, (span + .06, .2, .46), h.bev)
            m.fbox("Cornice", g, 0, 2.95, .1, (span, .1, .34), h.bev)
            bays = [(-span / 2, -1.0), (1.0, span / 2)] if main else [(-span / 2 + span * i / 3, -span / 2 + span * (i + 1) / 3) for i in range(3)]
            for a, b in bays:
                w, c = b - a, (a + b) / 2
                m.quad("Shopfront", g.p(c, .62, .0), g.r * w, UP * 1.24, g.n)
                m.quad("Shopfront", g.p(c, 2.86, .0), g.r * w, UP * .3, g.n)
                n = max(2, round(w / 1.25))
                for i in range(n):
                    u = a + w * (i + .5) / n
                    m.fbox("Shopfront", g, u, .66, .03, (w / n - .22, .74, .06), .02 if not lod else 0)
                    pane(m, g, u, 1.76, w / n, 1.04, -.02, h.rng, True)
                    m.quad("ShopGlow", g.p(u, 2.52, -.02), g.r * (w / n), UP * .42, g.n)
                    m.fbox("Shopfront", g, a + w * i / n, 1.95, .04, (.12, 1.55, .14), h.bev)
                m.fbox("Shopfront", g, b - .06, 1.45, .05, (.16, 2.9, .18), h.bev)
                m.fbox("Shopfront", g, a + .08, 1.45, .05, (.16, 2.9, .18), h.bev)
                m.fbox("Shopfront", g, c, 1.22, .06, (w, .09, .18), h.bev)
                m.fbox("Shopfront", g, c, 2.29, .04, (w, .08, .14), h.bev)
                if not lod:
                    m.fbox("Brass", g, c, .30, .16, (w - .3, .04, .04))
        if main:
            picture(m, g, 0, 3.42, span * .93, .66, .262 if lod > 1 else .2, sign)
    if lod > 1:
        return
    f = h.front
    for s in (-1, 1):                                   # recess, then two swing doors with brass and glass
        m.quad("Shopfront", f.p(s, 1.45, -.25), f.n * .5, UP * 2.9, -f.r * s)
        m.fbox("TimberDark", f, s * .47, 1.12, -.46, (.9, 2.15, .06), h.bev)
        m.fbox("ShopGlow", f, s * .47, 1.52, -.44, (.5, .95, .05))
        if not lod:
            m.fbox("Brass", f, s * .12, 1.05, -.41, (.05, .4, .04))
            m.pipe("Iron", [f.p(s * 1.2, 2.62, .18), f.p(s * 1.2, 2.72, .42), f.p(s * 1.2, 2.55, .52)], .02, 6)
            m.ball("LampWarm", f.p(s * 1.2, 2.40, .52), (.26, .28, .26), 12, 8)
    m.quad("ShopGlow", f.p(0, 2.56, -.45), f.r * 1.9, UP * .68, f.n)
    m.quad("Plaster", f.p(0, 2.9, -.25), f.r * 2, f.n * .5, -UP)
    m.fbox("Limestone", f, 0, .07, -.12, (2.0, .14, .8), h.bev)


def side_shop(h, awning_way=None):
    """Shop windows on the free side of a corner shop."""
    m = h.m
    for g, span in h.dressed()[1:]:
        h.windows(g, [], 0)
        h.wall(g, 0, GROUND, "Brick")
        for u in (-3.4, 0, 3.4):
            if h.lod > 1:
                pane(m, g, u, 1.75, 2.4, 1.9, .05, h.rng, True)
                continue
            m.fbox("Shopfront", g, u, 1.72, .02, (2.8, 2.35, .1), h.bev)
            pane(m, g, u - .64, 1.78, 1.2, 1.95, .085, h.rng, True)
            pane(m, g, u + .64, 1.78, 1.2, 1.95, .085, h.rng, True)
            m.fbox("Cornice", g, u, 2.96, .10, (2.95, .12, .26), h.bev)
            m.fbox("Cornice", g, u, .56, .08, (2.9, .1, .22), h.bev)
        if h.lod < 2:
            m.fbox("Limestone", g, 0, .22, .03, (span, .44, .1), h.bev)
            m.fbox("Cornice", g, 0, 3.9, .1, (span + .1, .2, .3), h.bev)


def gate(h, w, high, u=0.0, wicket=True, wood="Shopfront"):
    """Wide timber gate under a steel beam, with a small door for people."""
    m, f, lod = h.m, h.front, h.lod
    d = -.16 if lod < 2 else .03
    if lod > 1:
        m.quad(wood, f.p(u, high / 2, d), f.r * w, UP * high, f.n)
        return
    m.fbox("Iron", f, u, high + .16, .05, (w + .7, .34, .22), h.bev)
    leaf = w / 2
    for s in (-1, 1):
        m.fbox(wood, f, u + s * leaf / 2, high / 2, d, (leaf - .02, high, .07))
        m.fbox("Limestone", f, u + s * (w / 2 + .16), .45, .10, (.26, .9, .30), h.bev and .05)      # wheel guard
        if lod:
            continue
        n = int(leaf / .2)
        for i in range(n):
            m.fbox(wood, f, u + s * (.08 + (leaf - .1) * i / n + .05), high / 2, d + .045, (.15, high - .12, .02))
        for v in (.45, high - .45):
            m.fbox("Iron", f, u + s * leaf / 2, v, d + .07, (leaf - .1, .09, .03))
        m.bar(wood, f.p(u + s * (leaf - .2), .55, d + .065), f.p(u + s * .7, high - .55, d + .065), .14, .03)
    if wicket:
        m.fbox(wood, f, u, 1.04, d + .06, (.96, 2.05, .07), h.bev)
        m.fbox("Iron", f, u, 2.09, d + .08, (1.04, .06, .06))
        if not lod:
            m.ball("Brass", f.p(u + .36, 1.02, d + .12), (.06, .06, .06), 7, 5)
            m.fbox("ShopGlow", f, u, 1.6, d + .095, (.5, .42, .02))


def canopy(h, y, reach=1.7, w=None, u=0.0, finish="Corrugated"):
    """Sheet-iron rain roof over a loading door, held by two rods."""
    m, f, w = h.m, h.front, w or h.W - .5
    a, b = [f.p(u - w / 2, y, .02), f.p(u + w / 2, y, .02)], [f.p(u + w / 2, y - .45, reach), f.p(u - w / 2, y - .45, reach)]
    m.face(finish, a + b, UP)
    if h.lod > 1:
        return
    m.face(finish, [p - V(0, .03, 0) for p in a + b], -UP)
    m.fbox("Iron", f, u, y - .47, reach, (w, .12, .06))
    for s in (-1, 0, 1):
        m.bar("Iron", f.p(u + s * w * .47, y - .02, .02), f.p(u + s * w * .47, y - .5, reach), .06)
        m.bar("Iron", f.p(u + s * w * .47, y + 1.1, .02), f.p(u + s * w * .47, y - .42, reach * .92), .03)


def hanging(h, name, u, y, reach=.14):
    """Painted board that stands out from the wall and reads from both sides."""
    m, f, size = h.m, h.front, signs.SIGNS[name]
    c = reach + size.w / 2 + .06
    m.fbox("SignBoard", f, u, y + size.h / 2, c, (.09, size.h + .08, size.w + .08))
    for s in (-1, 1):
        n = f.r * s
        picture(m, Frame(f.p(u, 0, c) + n * .047, np.cross(n, UP), n), 0, y + size.h / 2, size.w, size.h, 0, name)
    if h.lod < 2:
        for v in (y + size.h * .15, y + size.h + .02):
            m.fbox("Iron", f, u, v, c * .5, (.045, .045, c))
    if not h.lod:
        m.bar("Iron", f.p(u, y + size.h + .55, 0), f.p(u, y + size.h + .05, c * 1.5), .03)


def fascia(h, name, y, d=.05, u=0.0, lamps=3, scale=1.0):
    """Painted board on the wall under gooseneck lamps."""
    m, f, size = h.m, h.front, signs.SIGNS[name]
    w, hh = size.w * scale, size.h * scale
    if h.lod < 2:
        m.fbox("SignBoard", f, u, y, d, (w + .12, hh + .12, .1), h.bev and .012)
    picture(m, f, u, y, w, hh, d + .054, name)
    if not h.lod:
        for i in range(lamps):
            gooseneck(m, f, u - w / 2 + w * (i + .5) / lamps, y + hh / 2 + .03)


def oriel(h, u, base, floors, w=2.3, reach=.62):
    """Bay of pressed metal over several floors."""
    m, f, lod = h.m, h.front, h.lod
    chamfer = reach
    a, b, c, d = f.p(u - w / 2, 0), f.p(u - w / 2 + chamfer, 0, reach), f.p(u + w / 2 - chamfer, 0, reach), f.p(u + w / 2, 0)
    y0, y1 = base + .35, base + STORY * floors - .1
    for p, q in ((a, b), (b, c), (c, d)):
        span = np.linalg.norm(q - p)
        r = (q - p) / span
        g = Frame((p + q) / 2, r, np.cross(r, UP))
        if np.dot(g.n, f.n) < 0:
            g.n = -g.n
        ww = span - .3 if span > 1 else span - .26
        holes = [(0, base + STORY * k + 1.78, ww, 1.95) for k in range(floors)]
        wall(m, g, "Cornice", -span / 2, span / 2, y0, y1, holes if lod < 2 else [], .1)
        for q4 in holes:
            lit = h.rng.random() < .5
            if lod > 1:
                pane(m, g, *q4, .02, h.rng, lit)
            else:
                pane(m, g, *q4, -.09, h.rng, lit)
                m.fbox("Trim", g, 0, q4[1], -.07, (ww, .05, .04))
                if not lod:
                    for s in (-1, 1):
                        m.fbox("Trim", g, s * (ww / 2 - .025), q4[1], -.07, (.05, 1.95, .05))
                        m.fbox("Trim", g, 0, q4[1] + s * .95, -.07, (ww, .05, .05))
                    m.fbox("Cornice", g, 0, q4[1] - 1.35, .015, (span - .3, .42, .03), .012)
    for y, grow, high in ((y0, .06, .16), (y1, .12, .2)):
        ring = [f.p(u - w / 2 - grow, 0), f.p(u - w / 2 + chamfer - grow * .4, 0, reach + grow), f.p(u + w / 2 - chamfer + grow * .4, 0, reach + grow), f.p(u + w / 2 + grow, 0)]
        lo, hi = [p + V(0, y - high / 2, 0) for p in ring], [p + V(0, y + high / 2, 0) for p in ring]
        for i in range(3):
            m.face("Cornice", [lo[i], lo[i + 1], hi[i + 1], hi[i]], (lo[i] + lo[i + 1]) / 2 - f.p(u, y, -.5))
        m.face("Cornice", hi, UP)
        m.face("Cornice", lo, -UP)


def stoop(h, u, rise=.95, w=1.5, stone="Brownstone", out=1.15):
    """Brownstone steps to the parlour door. They are short, half of the flight lies inside the door case."""
    m, f, lod = h.m, h.front, h.lod
    n = 6
    if lod > 1:
        m.fbox(stone, f, u, rise * .3, out * .4, (w, rise * .6, out * .8))
        return
    deep = .6                                           # how far the flight runs into the wall
    for i in range(n):
        top = rise * (i + 1) / n
        d0 = out - (out + deep) * i / n
        m.fbox(stone, f, u, top / 2, (d0 - deep) / 2, (w, top, d0 + deep), h.bev and .012)
    for s in (-1, 1):                                   # cheek walls and railings
        x = u + s * (w / 2 + .09)
        m.fbox(stone, f, x, .28, out / 2, (.18, .56, out), h.bev)
        m.fbox(stone, f, x, .5, out - .1, (.26, 1.0, .26), h.bev)
        if not lod:
            m.ball("Iron", f.p(x, 1.1, out - .1), (.2, .2, .2), 9, 6)
            m.bar("Iron", f.p(x, 1.02, out - .15), f.p(x, rise + .9, .03), .045)
            for i in range(1, 6):
                t = i / 6
                m.fbox("Iron", f, x, .56 + (rise - .2) * t * .5 + .42, (out - .15) * (1 - t), (.02, .84 - .1 * t, .02))


def life(h, f, us, base, floors, w=1.02):
    """Signs of people on the sills: flowers, bedding in the air, a milk bottle."""
    if h.lod:
        return
    m = h.m
    for k in range(floors):
        for u in us:
            r, sill = h.rng.random(), base + STORY * k + 1.75 - .975
            if r < .16:
                m.fbox("Terracotta", f, u, sill + .09, .16, (w * .8, .16, .18), .01)
                for i in range(6):
                    m.ball(["GoodsGreen", "GoodsRed", "GoodsGreen"][i % 3], f.p(u - w * .33 + i * w * .13, sill + .24, .16 + .02 * (i % 2)), (.17, .2, .17), 6, 4)
            elif r < .30:
                c = ["LinenWhite", "LinenRed", "LinenBlue"][h.rng.randrange(3)]
                for i in range(4):                      # a quilt hangs in soft uneven folds
                    long = .46 + .1 * h.rng.random()
                    m.fbox(c, f, u + w * (-.27 + .18 * i), sill + .03 - long / 2, .185 + .014 * (i % 2), (w * .19, long, .05), .02)
                    m.fbox(c, f, u + w * (-.27 + .18 * i), sill + .05, .06, (w * .19, .07 + .015 * (i % 2), .28), .02)
            elif r < .36:
                m.lathe("LinenWhite", f.p(u + .25, sill + .01, .12), [(.045, 0), (.045, .16), (.02, .2), (.024, .24)], segments=7)


# ---------------------------------------------------------------------------------- the houses
def walkup(name, lod, floors, seed, corner="", width=LOT, paint=None, style="flat", cols=None, ground=None, crown="cornice",
           escape=True, quoin=False, roof=None, finish="Roofing", ads=(), bay=None, parapet=.8, lit=.42):
    """Shop or stone base below, flats above. floors counts the street floor. ground and roof add the parts of one address."""
    h = House(name, width, lod, seed, corner, paint)
    up, top = floors - 1, GROUND + STORY * (floors - 1)
    cols = cols or max(3, round(width / 1.85))
    us = h.row(h.front, cols)
    taken = [] if bay is None else [u for u in us if abs(u - bay) < 1.3]
    for k in range(up):
        h.windows(h.front, [u for u in us if u not in taken], GROUND + STORY * k + 1.75, style=style, lit=lit)
        for g, span in h.dressed()[1:]:
            h.windows(g, h.row(g, 5), GROUND + STORY * k + 1.75, style=style, lit=lit)
    h.yard(up)
    h.party(GROUND, top)
    ground(h)
    for g, _ in h.dressed():
        h.wall(g, GROUND, top)
    h.bands([GROUND + .18] + ([GROUND + STORY * (up - 1) + .18] if up > 1 else []))
    if quoin:
        h.quoins(GROUND, top)
    if crown == "cornice":
        h.crown(top)
    elif crown == "corbel":
        h.corbels(top)
    h.deck(top, finish, parapet)
    if bay is not None:
        oriel(h, bay, GROUND, up)
    if escape and up > 1:
        for u, w in (escape if isinstance(escape, (list, tuple)) else [(0 if cols % 2 else width / cols / 2, min(width * .6, 3.9))]):
            fire_escape(h.m, h.front, u, w, up, GROUND, lod)
    elif up:
        life(h, h.front, [u for u in us if u not in taken], GROUND, up)
    for side, ad, y in ads:
        h.ad(side, ad, y)
    if roof:
        roof(h, top)
    return h.finish()


def shop(sign, way=None):
    """Ground floor: a cast-iron shop with the door in the middle and a painted board."""
    def build(h):
        storefront(h.m, h.front, -h.W / 2, h.W / 2, h.lod, h.rng, None, way or 0, way is not None, door=0, sign=sign)
        side_shop(h)
    return build


def fusco_saloon(lod):
    def roof(h, y):
        bulkhead(h, 1.8, 7.6, y); chimney(h, -3.2, 3.6, y); chimney(h, -3.2, 8.0, y); vents(h, y)
        washing(h, y, [(-2.2, 4.0, 1.4, 5.0), (-2.2, 5.6, .4, 9.6)])
    def ground(h):
        bar_front(h, "Fusco Saloon")
        hanging(h, "Rooms", -3.55, 4.5)
    return walkup("Baxter 60", lod, 3, 601, "r", paint={"Brick": "Brick Oxblood", "Shopfront": "Shopfront Wine", "Cornice": "Cornice Brown", "Trim": "Trim Cream"},
                  style="arch", ground=ground, escape=False, roof=roof, finish="Gravel Red")


def baxter_laundry(lod):
    def roof(h, y):
        stack(h, -2.6, 9.4, y, 3.4, .42); bulkhead(h, 2.3, 8.7, y)
        washing(h, y, [(-3.0, 1.2, 3.0, 1.2), (-3.0, 2.6, 3.0, 2.6), (-3.0, 4.0, 3.0, 4.0), (-3.0, 5.4, 3.0, 5.4), (-3.0, 6.8, 1.0, 6.8)])
        skylight(h, .2, 8.8, y)
    return walkup("Baxter 64", lod, 2, 602, paint={"Brick": "Stucco Cream", "Shopfront": "Shopfront Navy", "Cornice": "Cornice Cream", "Trim": "Trim Navy"},
                  style="flat", ground=shop("Baxter Laundry", 2), escape=False, crown="corbel", roof=roof, finish="Gravel")


def casa_pagano(lod):
    def roof(h, y):
        pigeons(h, 1.2, 4.4, y); bulkhead(h, -1.9, 7.9, y); chimney(h, 3.3, 8.2, y, 2.4); chimney(h, -3.3, 3.2, y, 2.4); vents(h, y)
        washing(h, y, [(-2.6, 1.6, 2.8, 2.0), (.2, 7.4, 2.4, 10.2)])
    return walkup("Baxter 68", lod, 5, 603, paint={"Brick": "Brick", "Cornice": "Cornice", "Shopfront": "Shopfront Black"}, style="hood", quoin=False,
                  ground=lambda h: home_front(h, "Casa Pagano"), roof=roof, finish="Gravel", ads=[("r", "Macaroni", 9.6), ("l", "Rooms", 11.9)])


def loft(name, lod, floors, seed, sign, story=3.9, base=4.4, corner="", width=LOT, paint=None, bays=3, roof=None, finish="Roofing", ads=(), lit=.45, front=1.5, gated=False):
    """Working building: brick piers, wide steel windows, painted name on the brick."""
    h = House(name, width, lod, seed, corner, paint)
    up, top = floors - 1, base + story * (floors - 1)
    for g, span in h.dressed():
        n = bays if g is h.front else 4
        for k in range(up):
            h.windows(g, h.row(g, n), base + story * k + story * .54, span / n - .72, story * .68, "panes", "", lit)
        if g is h.front:
            side = span / n
            h.windows(g, [u for u in h.row(g, n) if abs(u) > .5], 2.05, side - .72, 2.5, "panes", "", .7)
            h.windows(g, [0], 1.5, side - .5 if not gated else 2.6, 3.0, "void")
        else:
            h.windows(g, h.row(g, n), 2.25, span / n - .9, 2.1, "panes", "", .6)
    for k in range(up):
        h.windows(h.back, h.row(h.back, 2), base + story * k + story * .54, 2.2, story * .6, "panes", "flat", lit)
    h.windows(h.back, h.row(h.back, 2), 2.1, 2.0, 2.0, "panes", "flat", .3)
    h.party(base, top, flues=False)
    for g, span in h.dressed():
        h.wall(g, 0, top, reveal=.26)
        n = bays if g is h.front else 4
        if lod < 2:
            for i in range(n + 1):                      # brick piers carry the floors
                u = min(max(-span / 2 + span * i / n, -span / 2 + .3), span / 2 - .3)
                h.m.fbox("Brick", g, u, (top + .1) / 2, .06, (.58, top - .1, .14), skip="-y")
                h.m.fbox("Limestone", g, u, .5, .09, (.66, 1.0, .22), h.bev)
            for k in range(up):
                for u in h.row(g, n):
                    v = base + story * k + story * .20
                    h.m.fbox("Limestone", g, u, v - .06, .06, (span / n - .56, .13, .24), h.bev)
                    h.m.fbox("Iron", g, u, v + story * .68 + .1, .02, (span / n - .6, .2, .1))
            for u in h.row(g, n):
                if g is not h.front or abs(u) > .5:
                    h.m.fbox("Limestone", g, u, .74, .06, (span / n - .56, .13, .24), h.bev)
    f, m = h.front, h.m
    if gated:
        gate(h, 2.5, 2.95)
    elif lod < 2:
        w = width / bays - .5
        for s in (-1, 1):
            m.fbox("Shopfront", f, s * w / 4, 1.12, -.2, (w / 2 - .02, 2.24, .08), h.bev)
            m.fbox("ShopGlow", f, s * w / 4, 1.55, -.17, (w / 2 - .4, .8, .04))
        m.quad("ShopGlow", f.p(0, 2.62, -.2), f.r * w, UP * .7, f.n)
        m.fbox("Iron", f, 0, 2.27, -.18, (w, .08, .1))
        m.fbox("Iron", f, 0, 3.06, .1, (w + .3, .22, .3), h.bev)
        m.fbox("Limestone", f, 0, .07, .0, (w, .14, .6), h.bev)
    else:
        m.quad("Shopfront", f.p(0, 1.5, .02), f.r * 1.9, UP * 3.0, f.n)
    fascia(h, sign, base - .28, .10, scale=min(1, (width - .5) / signs.SIGNS[sign].w))
    h.corbels(top - .1)
    h.deck(top, finish, .7, front=front)
    for side, ad, y in ads:
        h.ad(side, ad, y)
    if roof:
        roof(h, top)
    return h.finish()


def scala_printing(lod):
    def roof(h, y):
        sawtooth(h, y, 3, z0=1.0, z1=10.3, rise=1.7)
    return loft("Baxter 72", lod, 3, 604, "Scala Printing", paint={"Brick": "Brick Ochre", "Shopfront": "Shopfront"}, roof=roof, finish="Roofing", front=1.0)


def longo_grocery(lod):
    def roof(h, y):
        pergola(h, -1.6, 1.8, 4.4, 7.4, y); bulkhead(h, 2.2, 9.2, y); chimney(h, 3.2, 3.0, y); chimney(h, -3.2, 9.4, y); vents(h, y, 2)
    return walkup("Baxter 76", lod, 4, 605, "l", paint={"Brick": "Brick Rose", "Cornice": "Cornice", "Shopfront": "Shopfront"}, style="key", quoin=True,
                  ground=shop("Longo Grocery", 1), roof=roof, finish="Gravel")


def casa_amato(lod):
    def roof(h, y):
        water_tower(h.m, 1.7, y, 7.6, lod); bulkhead(h, -2.0, 7.0, y); chimney(h, 3.2, 3.0, y, 2.4); chimney(h, -3.3, 9.6, y, 2.4)
        washing(h, y, [(-2.8, 1.4, 2.6, 1.8), (-2.8, 2.9, 2.6, 3.3)]); vents(h, y)
    return walkup("Baxter 86", lod, 5, 606, "r", paint={"Brick": "Brick Ochre", "Cornice": "Cornice Brown", "Trim": "Trim Oxblood", "Shopfront": "Shopfront Wine"},
                  style="arch", quoin=True, ground=lambda h: home_front(h, "Casa Amato"), roof=roof, ads=[("l", "Flour", 8.8)])


def cuomo_pool(lod):
    h = House("Baxter 90", LOT, lod, 607, "", {"Brick": "Brick Umber", "Shopfront": "Shopfront", "Cornice": "Cornice Cream", "Trim": "Trim Cream"})
    f, m, top = h.front, h.m, 4.0 + 4.0
    h.windows(f, [-2.35, 0, 2.35], 5.95, 1.95, 2.5, style="arch", lit=.95)
    h.yard(1, 4.2)
    h.party(GROUND, top)
    bar_front(h, "Cuomo Pool Hall")
    h.wall(f, GROUND, top)
    h.bands([GROUND + .18])
    h.quoins(GROUND, top)
    h.crown(top)
    h.deck(top, "Gravel Green")
    hanging(h, "Billiards", 3.55, 4.7)
    billboard(h, "Board Tires", 1.6, top, 1.5)
    skylight(h, -1.7, 6.6, top, 1.7, 2.6); skylight(h, 1.3, 6.6, top, 1.7, 2.6); bulkhead(h, -2.2, 9.5, top); chimney(h, 3.2, 9.2, top); vents(h, top, 2)
    return h.finish()


def brownstone(name, lod, seed, plaque, side=-1, mansarded=True, paint=None, corner="", body="Brownstone", floors=3, sign=None, width=LOT, tank=False):
    """Row house: steps to the parlour door at one side, a street door in the middle, tall parlour windows."""
    h = House(name, width, lod, seed, corner, paint)
    f, m, walls_up = h.front, h.m, floors - (1 if mansarded else 0)
    base, top = 4.3, 4.3 + STORY * (walls_up - 1)
    x = side * width * .305
    others = [-side * width * .30]
    for k in range(walls_up - 1):
        h.windows(f, [x, 0, others[0]], base + STORY * k + 1.75, 1.05, 2.05, style="hood", lit=.5)
    h.windows(f, others, 2.45, 1.15, 2.5, style="hood", lit=.8)
    h.windows(f, [x], .95 + 1.42, 1.25, 2.84, "void")
    h.windows(f, [0], 1.2, 1.1, 2.4, "void")
    h.yard(walls_up - 1, base)
    h.party(GROUND, top)
    h.wall(f, 0, top, body)
    h.bands([base + .02], body, .24, .05)
    if lod < 2:
        m.fbox(body, f, others[0], .35, .05, (width * .36, .7, .12), h.bev)
        for u, high, w in ((x, 3.79, 1.25), (0, 2.4, 1.1)):         # carved door cases
            for s in (-1, 1):
                m.fbox(body, f, u + s * (w / 2 + .14), high / 2 + (.45 if u else 0), .08, (.28, high - (.9 if u else 0), .2), h.bev)
            m.fbox(body, f, u, high + .14, .10, (w + .62, .28, .26), h.bev)
            m.fbox(body, f, u, high + .33, .18, (w + .9, .12, .44), h.bev)
        for s in (-1, 1):
            m.fbox("TimberDark", f, x + s * .31, .95 + 1.1, -.52, (.6, 2.2, .07), h.bev)
            if not lod:
                m.fbox("TimberDark", f, x + s * .31, .95 + .62, -.47, (.4, .7, .03), .012)
                m.fbox("ShopGlow", f, x + s * .31, .95 + 1.6, -.475, (.34, .8, .02))
            for u, w, y0, y1, deep in ((x, 1.25, .95, 3.79, .55), (0, 1.1, 0, 2.4, .3)):
                m.quad(body, f.p(u + s * w / 2, (y0 + y1) / 2, -deep / 2), f.n * deep, UP * (y1 - y0), -f.r * s)
        m.quad("ShopGlow", f.p(x, .95 + 2.5, -.5), f.r * 1.25, UP * .66, f.n)
        m.quad(body, f.p(x, 3.79, -.27), f.r * 1.25, f.n * .55, -UP)
        m.fbox("Shopfront", f, 0, 1.12, -.26, (1.06, 2.24, .07), h.bev)
        m.fbox("ShopGlow", f, 0, 1.6, -.225, (.6, .7, .02))
        m.fbox("Limestone", f, 0, .07, -.02, (1.1, .14, .5), h.bev)
        if not lod:
            m.lathe("LampWarm", f.p(x - side * 1.02, 2.95, .26), [(.05, 0), (.09, .12), (.09, .28), (.03, .34)], segments=8)
            m.fbox("Iron", f, x - side * 1.02, 3.02, .13, (.04, .3, .26))
            for i in range(9):                          # area railing before the basement window
                m.fbox("Iron", f, others[0] - 1.1 + i * .275, .55, .5, (.02, .85, .02))
            for v in (.2, .95):
                m.fbox("Iron", f, others[0], v, .5, (2.25, .04, .04))
    else:
        m.quad("TimberDark", f.p(x, 2.3, .02), f.r * 1.2, UP * 2.8, f.n)
        m.quad("Shopfront", f.p(0, 1.2, .02), f.r * 1.1, UP * 2.4, f.n)
    stoop(h, x, stone=body)
    if sign:
        fascia(h, sign, 3.12, .06, u=.85 * -side, lamps=2, scale=.8)
    elif plaque and lod < 2:
        picture(m, f, 0, 2.54, 1.6, .25, .232, plaque)
    h.crown(top)
    if mansarded:
        y = mansard(h, top, us=(-width * .30, 0, width * .30))
        [chimney(h, e * (width / 2 - .5), z, y, 2.1, 3) for e in (-1, 1) for z in (2.6, 8.2)]; skylight(h, 0, 5.4, y, 1.7, 1.9)
    else:
        h.deck(top, "Slate")
        [chimney(h, e * (width / 2 - .5), z, top, 2.5, 3) for e in (-1, 1) for z in (2.4, 8.6)]
        skylight(h, 0, 5.4, top, 1.9, 1.9); bulkhead(h, 0, 9.0, top)
    life(h, f, [0], base, walls_up - 1)
    return h.finish()


def goldberg_loans(lod):
    def ground(h):
        shop("Goldberg Loans", None)(h)
        f, m = h.front, h.m
        if h.lod < 2:                                   # three golden balls
            m.bar("Iron", f.p(-2.9, 5.0, 0), f.p(-2.9, 5.0, 1.0), .05)
            for du, v in ((-.24, 4.72), (.24, 4.72), (0, 4.38)):
                g = f.p(-2.9 + du * .0, v, .72 + du)
                m.ball("Gilt", g, (.3, .3, .3), 12 if not h.lod else 8, 8 if not h.lod else 5)
                m.bar("Iron", g, V(g[0], 5.0, g[2]), .02)
        if not h.lod:                                   # window bars of a careful man
            for s in (-1, 1):
                for i in range(10):
                    m.fbox("Iron", f, s * (1.0 + i * .26), 1.75, .12, (.02, 2.0, .02))
                for v in (.85, 1.75, 2.65):
                    m.fbox("Iron", f, s * 2.17, v, .12, (2.45, .03, .03))
    def roof(h, y):
        bulkhead(h, 1.9, 8.2, y); chimney(h, -3.2, 3.4, y); chimney(h, -3.2, 8.4, y); vents(h, y)
        billboard(h, "Board Hats", 1.5, y, 1.4)
    return walkup("Baxter 98", lod, 3, 609, paint={"Brick": "Brick Soot", "Shopfront": "Shopfront Navy", "Cornice": "Cornice Cream", "Trim": "Trim Cream"}, style="key",
                  ground=ground, escape=False, bay=None, roof=roof, ads=[("l", "Pills", 6.4)])


def sanna_coal(lod):
    """Yard behind a brick wall: office, heaps under the sky and a timber coal pocket."""
    h = House("Baxter 102", LOT, lod, 610, "l", {"Brick": "Brick Soot", "Shopfront": "Trim Oxblood"})
    f, m, w = h.front, h.m, LOT
    h.windows(f, [0], 1.6, 3.0, 3.2, "void")
    h.windows(f, [2.75], 1.95, 1.0, 1.5, style="flat", lit=1)
    h.windows(h.back, [-1.5, 1.5], 2.0, 1.2, 1.4, "blind", "")
    h.wall(f, 0, 4.5)
    gate(h, 2.9, 3.15)
    for g, span in ((h.left, DEPTH), (h.right, DEPTH), (h.back, w)):
        h.wall(g, 0, 3.6)
        for s in range(5 if g is not h.back else 0):
            if lod < 2:
                m.fbox("Brick", g, -span / 2 + .3 + (span - .6) * s / 4, 1.8, .05, (.5, 3.6, .12), skip="-y")
    for g, span in ((h.left, DEPTH), (h.right, DEPTH), (h.back, w)):      # inner faces of the yard walls
        m.quad("Brick", g.p(0, 1.8, -.25), g.r * span, UP * 3.6, -g.n)
        m.fbox("Limestone", g, 0, 3.64, -.125, (span, .1, .36), h.bev)
    m.quad("Brick", f.p(0, 2.25, -.3), f.r * w, UP * 4.5, -f.n)
    h.corbels(4.2)
    for u, a, b in ((0, 4.6, 6.0), (0, 4.6, 5.4)):
        m.fbox("Brick", f, u, (a + b) / 2 - .05, -.15, (3.6 if b > 5.5 else 5.6, b - a + .1, .3), skip="-y")
        m.fbox("Limestone", f, u, b + .04, -.15, (3.74 if b > 5.5 else 5.74, .09, .42), h.bev)
    m.fbox("Limestone", f, 0, 4.55, -.15, (w + .06, .1, .42), h.bev)
    fascia(h, "Sanna Coal Yard", 4.95, .02, lamps=3, scale=.82)
    m.face("Roofing", [V(-w / 2, .14, .3), V(w / 2, .14, .3), V(w / 2, .14, DEPTH), V(-w / 2, .14, DEPTH)], UP)
    m.box("Brick", (2.35, 1.75, 1.9), (2.6, 3.2, 3.0))              # office with a stove
    m.box("Corrugated", (2.35, 3.45, 1.9), (2.9, .1, 3.3), turn("z", 5))
    chimney(h, 3.2, 2.8, 3.3, 1.8, 1)
    heap = lambda x, z, r, t: m.lathe("Coal", (x, .14, z), [(r, 0), (r * .82, t * .3), (r * .45, t * .75), (r * .12, t)], segments=14 if lod < 2 else 8)
    heap(-2.0, 3.4, 1.55, 1.7); heap(-2.1, 5.9, 1.45, 1.5)
    m.box("Timber", (-2.1, .75, 4.65), (2.9, 1.2, .1)); m.box("Timber", (-2.1, .75, 7.2), (2.9, 1.2, .1))
    x, z = .3, 8.9                                                  # coal pocket on legs with chutes
    for sx in (-3.2, -1.1, 1.1, 3.2):
        for sz in (-1.4, 1.4):
            m.box("Timber", (x + sx, 1.6, z + sz), (.24, 3.2, .24), skip="-y")
    m.box("TimberDark", (x, 4.7, z), (6.8, 3.0, 3.2))
    if lod < 2:
        for i in range(7):
            m.box("Timber", (x - 3.3 + i * 1.1, 4.7, z - 1.66), (.16, 3.0, .1))
        for v in (3.35, 4.7, 6.05):
            m.box("Iron", (x, v, z), (6.94, .1, 3.36))
        for sx in (-2.2, 0, 2.2):
            m.box("Iron", (x + sx, 2.9, z - 2.0), (.7, .06, 1.3), turn("x", -38))
            m.bar("Timber", V(x + sx, .2, z - 1.4), V(x + sx + 1.0, 3.1, z - 1.4), .12)
    m.face("Corrugated", [V(x - 3.7, 6.2, z - 1.95), V(x + 3.7, 6.2, z - 1.95), V(x + 3.7, 7.3, z), V(x - 3.7, 7.3, z)], V(0, 1, -.5))
    m.face("Corrugated", [V(x - 3.7, 6.2, z + 1.95), V(x + 3.7, 6.2, z + 1.95), V(x + 3.7, 7.3, z), V(x - 3.7, 7.3, z)], V(0, 1, .5))
    for s in (-1, 1):
        m.face("TimberDark", [V(x + s * 3.4, 6.2, z - 1.6), V(x + s * 3.4, 6.2, z + 1.6), V(x + s * 3.4, 7.15, z)], V(s, 0, 0))
    return h.finish()


def doyle_saloon(lod):
    def roof(h, y):
        pigeons(h, -1.6, 7.6, y); bulkhead(h, 1.9, 6.6, y); chimney(h, -3.2, 3.2, y, 2.4); chimney(h, 3.2, 3.2, y, 2.4); chimney(h, 3.2, 9.6, y, 2.4); washing(h, y, [(-2.4, 2.0, 2.4, 2.6), (-2.4, 3.8, 2.4, 4.4)])
    def ground(h):
        bar_front(h, "Doyle Saloon")
        hanging(h, "Rooms", 3.55, 4.5)
    return walkup("Mott 59", lod, 4, 621, "l", paint={"Brick": "Brick", "Shopfront": "Shopfront", "Cornice": "Cornice", "Trim": "Trim Cream"}, style="hood", quoin=True,
                  ground=ground, bay=None, roof=roof, finish="Roofing", ads=[("r", "Soda", 7.6)])


def duffy_undertakers(lod):
    h = House("Mott 63", LOT, lod, 622, "", {"Brick": "Brick Umber", "Shopfront": "Shopfront Black", "Trim": "Shopfront Black", "Cornice": "Limestone"})
    f, m, top = h.front, h.m, 4.4 + 3.5
    h.windows(f, [-2.4, 0, 2.4], 6.1, 1.15, 2.2, style="hood", lit=.35)
    h.windows(f, [-2.45, 2.45], 2.0, 1.7, 2.3, "sash", "", lit=1)
    h.windows(f, [0], 1.35, 1.7, 2.7, "void")
    h.yard(1, 4.4)
    h.party(GROUND, top)
    h.wall(f, 0, top, "Limestone", reveal=.3)
    portal(h, None, 1.7, 2.7)
    h.bands([4.45], height=.24)
    if lod < 2:
        for u in (-3.45, -1.25, 1.25, 3.45):            # giant pilasters
            m.fbox("Limestone", f, u, 4.0, .10, (.44, 7.4, .2), h.bev)
            m.fbox("Limestone", f, u, .3, .14, (.56, .6, .3), h.bev)
            m.fbox("Limestone", f, u, 7.75, .14, (.58, .3, .3), h.bev)
        for u in (-2.45, 2.45):
            m.fbox("Limestone", f, u, .78, .06, (1.95, .14, .24), h.bev)
    fascia(h, "Duffy Undertakers", 3.86, .24, lamps=0, scale=.92)
    m.fbox("Limestone", f, 0, top + .1, .16, (LOT + .08, .3, .5), h.bev)
    m.fbox("Limestone", f, 0, top + .32, .24, (LOT + .16, .16, .7), h.bev)
    for z, n in ((.02, 1), (-.34, -1)):                 # pediment
        m.face("Limestone", [f.p(-3.6, top + .4, -z), f.p(3.6, top + .4, -z), f.p(0, top + 1.75, -z)], -f.n * n)
    for s in (-1, 1):
        m.bar("Limestone", f.p(s * 3.85, top + .42, .05), f.p(0, top + 1.88, .05), .22, .62)
    if lod < 2:
        m.lathe("Limestone", f.p(0, top + .92, .02), [(.3, 0), (.3, .06), (.2, .08)], axis=f.n, segments=14)
    m.face("Slate", [V(-LOT / 2, top + .4, .3), V(LOT / 2, top + .4, .3), V(LOT / 2, top + 2.3, 3.4), V(-LOT / 2, top + 2.3, 3.4)], V(0, 1, -.6))
    m.face("Slate", [V(-LOT / 2, top + .3, DEPTH), V(LOT / 2, top + .3, DEPTH), V(LOT / 2, top + 2.3, DEPTH - 3.1), V(-LOT / 2, top + 2.3, DEPTH - 3.1)], V(0, 1, .6))
    m.face("Verdigris", [V(-LOT / 2, top + 2.3, 3.4), V(LOT / 2, top + 2.3, 3.4), V(LOT / 2, top + 2.3, DEPTH - 3.1), V(-LOT / 2, top + 2.3, DEPTH - 3.1)], UP)
    for s in (-1, 1):
        m.face("Brick", [V(s * LOT / 2, top, 0), V(s * LOT / 2, top, DEPTH), V(s * LOT / 2, top + .3, DEPTH), V(s * LOT / 2, top + 2.3, DEPTH - 3.1), V(s * LOT / 2, top + 2.3, 3.4), V(s * LOT / 2, top + .4, .3)], V(s, 0, 0))
    m.box("Verdigris", (0, top + 2.65, 5.6), (2.4, .7, 2.4)); m.box("Skylight", (0, top + 3.05, 5.6), (2.1, .12, 2.1))
    chimney(h, 3.1, 9.0, top + .6, 2.6)
    return h.finish()


def casa_marini(lod):
    def roof(h, y):
        water_tower(h.m, -1.7, y, 7.4, lod); bulkhead(h, 2.0, 7.4, y); chimney(h, 3.3, 3.2, y, 2.4); chimney(h, -3.3, 3.6, y, 2.4); vents(h, y)
        washing(h, y, [(-2.6, 1.5, 2.8, 1.5)])
    return walkup("Mott 67", lod, 5, 623, paint={"Brick": "Brick Rose", "Cornice": "Cornice Brown", "Trim": "Trim Cream", "Shopfront": "Shopfront"}, style="key",
                  cols=4, ground=lambda h: home_front(h, "Casa Marini"), escape=[(1.75, 3.0)], bay=-2.0, roof=roof, ads=[("l", "Cigars", 8.9)])


def rizzi_buttons(lod):
    def roof(h, y):
        stack(h, 2.75, 9.6, y, 5.6); monitor(h, y, 1.3, 8.4, 4.4); bulkhead(h, -2.3, 9.4, y)
    return loft("Mott 71", lod, 4, 624, "Rizzi Button Works", story=3.6, paint={"Brick": "Brick Oxblood", "Shopfront": "Shopfront Wine"}, bays=2 + 1, roof=roof, finish="Gravel")


def mazza_drugs(lod):
    def roof(h, y):
        bulkhead(h, 1.8, 7.8, y); chimney(h, 3.2, 3.2, y); chimney(h, -3.2, 9.4, y); skylight(h, -1.0, 6.8, y); vents(h, y)
        billboard(h, "Board Soda", 1.6, y, 1.5)
    def ground(h):
        shop("Mazza Drugs", 1)(h)
        hanging(h, "Drugs", -3.55, 4.4)
    return walkup("Mott 75", lod, 4, 625, "r", paint={"Brick": "Brick Ochre", "Cornice": "Cornice Cream", "Trim": "Trim Cream", "Shopfront": "Shopfront"}, style="arch",
                  ground=ground, bay=0.0, cols=3, escape=False, roof=roof, finish="Gravel")


def taxpayer(name, lod, seed, sign, corner="", paint=None, way=3, width=LOT, second=None, roofed="Gravel Red"):
    """Single storey with a tall stepped front, put up to pay the taxes until something better comes."""
    h = House(name, width, lod, seed, corner, paint)
    m, f, top = h.m, h.front, 4.3
    h.windows(h.back, h.row(h.back, 2), 2.2, 1.2, 1.3, "panes", "flat", .4)
    h.party(0, top, flues=False)
    storefront(m, f, -width / 2, width / 2, lod, h.rng, None, way, way is not None, door=0, sign=sign)
    side_shop(h)
    for g, _ in h.dressed():
        h.wall(g, GROUND, top)
    h.deck(top, roofed, .55, front=0)
    steps = [(width / 2, 5.35), (width * .32, 5.85), (width * .16, 6.3)]
    for i, (half, y) in enumerate(steps):               # stepped front with stone caps and a brick panel
        low = top if i == 0 else steps[i - 1][1]
        m.fbox("Brick", f, 0, (low + y) / 2, -.15, (half * 2, y - low, .3), skip="-y")
        m.fbox("Limestone", f, 0, y + .045, -.15, (half * 2 + .1, .09, .42), h.bev)
        if i:
            continue
        m.fbox("Limestone", f, 0, top + .55, .012, (width * .62, .62, .03), h.bev and .01)
        if lod < 2:
            m.fbox("Brick", f, 0, top + .55, .02, (width * .62 - .16, .46, .03))
    skylight(h, -1.2, 4.6, top, 1.7, 3.0); skylight(h, 1.5, 4.6, top, 1.7, 3.0)
    chimney(h, width / 2 - .6, 9.4, top, 2.2, 1); vents(h, top, 2)
    if lod < 2:
        m.box("Timber", (-width / 2 + 1.4, top + .45, 9.2), (1.8, .9, 1.4)); m.box("Roofing", (-width / 2 + 1.4, top + .95, 9.2), (2.0, .07, 1.6), turn("x", 6))
    return h.finish()


def sons_of_naples(lod):
    """Art Deco casino: limestone fins that climb over the roof, a bronze door and a marquee of bulbs."""
    h = House("Mott 93", LOT, lod, 628, "", {"Brick": "Brick Umber", "Shopfront": "Black Glass", "Trim": "Shopfront Black", "Cornice": "Limestone"})
    f, m, top = h.front, h.m, 4.7 + 3.7 * 2
    for u, w in ((-2.55, 1.35), (2.55, 1.35), (-.75, .8), (.75, .8)):
        h.windows(f, [u], 4.7 + 3.75, w, 5.6, "void")
    h.windows(f, [0], 1.6, 3.4, 3.2, "void")
    h.yard(2, 4.8, 3.7)
    h.party(GROUND, top, flues=False)
    h.wall(f, 0, top, "Limestone", reveal=.3)
    deep = -.24 if lod < 2 else .02
    for u, w in ((-2.55, 1.35), (2.55, 1.35), (-.75, .8), (.75, .8)):       # tall lit slots with black glass between the floors
        for k in range(2):
            v = 4.7 + 3.7 * k + 1.75
            m.quad("ShopGlow", f.p(u, v + .05, deep), f.r * w, UP * 2.3, f.n)
            m.quad("Black Glass", f.p(u, v + 1.65 if k == 0 else v + 1.6, deep), f.r * w, UP * (1.4 if k == 0 else .85), f.n)
            if lod < 2:
                n = 3 if w > 1 else 2
                for i in range(1, n):
                    m.fbox("Brass", f, u - w / 2 + w * i / n, v + .05, deep + .03, (.035, 2.3, .05))
                for q in (-.55, .35):
                    m.fbox("Brass", f, u, v + q, deep + .03, (w, .035, .05))
                if not lod and k == 0:                  # gilded chevrons
                    for i in range(3):
                        for s in (-1, 1):
                            m.bar("Gilt", f.p(u + s * w * .42, v + 1.3 + i * .28, deep + .02), f.p(u, v + 1.55 + i * .28, deep + .02), .05, .03)
        m.quad("Black Glass", f.p(u, 5.0, deep), f.r * w, UP * 1.0, f.n)
    for u, y, w, d in ((0, top + 2.5, .44, .34), (-1.35, top + 1.9, .44, .28), (1.35, top + 1.9, .44, .28), (-3.45, top + 1.2, .5, .2), (3.45, top + 1.2, .5, .2),
                       (-1.75, top + 1.5, .3, .18), (1.75, top + 1.5, .3, .18)):
        m.fbox("Limestone", f, u, (y + 4.5) / 2, d / 2 - .1, (w, y - 4.5, d + .2), h.bev)
        if lod < 2:
            m.fbox("Gilt", f, u, y + .06, d / 2 - .1, (w * .7, .12, d), h.bev)
    for half, y in ((3.7, top + .8), (1.75, top + 1.3), (.95, top + 1.75)):
        m.fbox("Limestone", f, 0, (y + top) / 2, -.15, (half * 2, y - top, .3), skip="-y")
        m.fbox("Verdigris", f, 0, y + .04, -.15, (half * 2 + .08, .08, .42), h.bev)
    # Entrance: black glass, bronze doors and a canopy with running lights.
    if lod < 2:
        for s in (-1, 1):
            m.fbox("Black Glass", f, s * 2.72, 1.9, .03, (1.9, 3.6, .1), h.bev)
            m.fbox("Brass", f, s * 1.74, 1.6, .07, (.09, 3.2, .12))
            m.quad("Black Glass", f.p(s * 1.7, 1.6, -.4), f.n * .8, UP * 3.2, -f.r * s)
            if not lod:
                m.fbox("SignBoard", f, s * 2.75, 1.75, .10, (1.15, 1.75, .05), .01)
                m.fbox("Brass", f, s * 2.75, 1.75, .09, (1.25, 1.85, .04))
                picture(m, f, s * 2.75, 1.75, 1.05, 1.62, .13, "Club card")
        for i in range(4):
            u = -1.26 + i * .84
            m.fbox("Copper", f, u, 1.15, -.78, (.8, 2.3, .07), h.bev)
            m.fbox("ShopGlow", f, u, 1.35, -.74, (.46, 1.4, .03))
            if not lod:
                m.fbox("Brass", f, u + (.3 if i % 2 == 0 else -.3), 1.1, -.70, (.04, .6, .05))
                for v in (.9, 1.35, 1.8):
                    m.fbox("Copper", f, u, v, -.72, (.46, .04, .03))
        m.quad("ShopGlow", f.p(0, 2.78, -.76), f.r * 3.4, UP * .8, f.n)
        m.quad("Plaster", f.p(0, 3.19, -.4), f.r * 3.4, f.n * .8, -UP)
        m.fbox("Black Glass", f, 0, .07, -.3, (3.4, .14, 1.1), h.bev)
    marquee(h, 3.55, 5.9, 1.55, .72, "Sons of Naples")
    h.deck(top, "Gravel Green", .7, front=0)
    letters_on_roof(h, "CASINO", 1.5, top + 1.6, 1.2, "NeonRed", 1.6)
    m.box("Limestone", (0, top + 1.3, 7.3), (4.2, 2.6, 3.6), skip="-y")     # roof salon under a copper lantern
    m.lathe("Verdigris", (0, top + 2.6, 7.3), [(2.35, 0), (2.2, .4), (1.6, 1.0), (.7, 1.45), (.3, 1.6), (.12, 2.4)], segments=16 if lod < 2 else 8)
    for i in range(4):
        pane(m, Frame(V(0, 0, 5.5), V(1, 0, 0), V(0, 0, -1)), -1.5 + i, top + 1.45, .75, 1.7, .03, h.rng, True)
    return h.finish()


def marquee(h, y, w, reach, high, name=None, side=None):
    """Flat canopy with a lit face, bulbs along its edges and a glowing ceiling."""
    m, f, lod = h.m, h.front, h.lod
    m.fbox("SignBoard", f, 0, y, reach / 2, (w, high, reach), h.bev)
    if name:
        s = signs.SIGNS[name]
        k = min(1, (w - .2) / s.w, (high - .04) / s.h)
        picture(m, f, 0, y, s.w * k, s.h * k, reach + .012, name)
    for s in (-1, 1):
        if side:
            g = Frame(f.p(s * w / 2, 0, reach / 2), np.cross(f.r * s, UP), f.r * s)
            z = signs.SIGNS[side]
            k = min((reach - .2) / z.w, (high - .06) / z.h)
            picture(m, g, 0, y, z.w * k, z.h * k, .012, side)
        if lod < 2:
            m.bar("Iron", f.p(s * w * .42, y + 1.9, 0), f.p(s * w * .42, y + high / 2, reach * .85), .05)
    m.quad("ShopGlow", f.p(0, y - high / 2 - .006, reach / 2), f.r * (w - .3), f.n * (reach - .25), -UP)
    if lod:
        for v in (-1, 1):
            m.fbox("LampWarm", f, 0, y + v * (high / 2 - .02), reach + .02, (w, .05, .03))
        return
    n = int(w / .22)
    for v in (-1, 1):
        for i in range(n + 1):
            m.ball("LampWarm", f.p(-w / 2 + w * i / n, y + v * (high / 2 + .0), reach + .02), (.06, .06, .06), 6, 4)
        for s in (-1, 1):
            for i in range(1, int(reach / .22)):
                m.ball("LampWarm", f.p(s * (w / 2 + .02), y + v * high / 2, i * .22), (.06, .06, .06), 6, 4)


def film_poster(h, u, v, d, sky, w=.98, high=.9):
    """The Midnight Ferry: a steamer under the moon, cut like a cheap lithograph."""
    m, f = h.m, h.front
    m.quad(sky, f.p(u, v, d), f.r * w, UP * high, f.n)
    if h.lod:
        return
    shape = lambda kind, pts, k: m.face(kind, [f.p(u + x, v + y, d + .004 * k) for x, y in pts], f.n)
    shape("EnamelWhite", [(.24 + .15 * math.cos(a), .22 + .15 * math.sin(a)) for a in (i * math.pi / 8 for i in range(16))], 1)
    shape("Iron", [(-.44, -.14), (-.36, -.30), (.32, -.30), (.42, -.14)], 2)
    shape("LinenWhite", [(-.33, -.14), (.30, -.14), (.27, -.02), (-.30, -.02)], 2)
    for x in (-.16, .06):
        shape("Iron", [(x, -.02), (x + .10, -.02), (x + .10, .22), (x, .22)], 3)
        shape("LinenWhite", [(x, .08), (x + .10, .08), (x + .10, .13), (x, .13)], 4)
    for i in range(6):
        shape("Gilt", [(-.26 + i * .09, -.10), (-.22 + i * .09, -.10), (-.22 + i * .09, -.06), (-.26 + i * .09, -.06)], 3)
    shape("Iron", [(-w / 2, -high / 2), (w / 2, -high / 2), (w / 2, -.28), (-w / 2, -.30)], 1)
    for i in range(4):
        shape("LinenWhite", [(-.42 + i * .22, -.36 - .03 * (i % 2)), (-.28 + i * .22, -.36 - .03 * (i % 2)), (-.30 + i * .22, -.345 - .03 * (i % 2)), (-.40 + i * .22, -.345 - .03 * (i % 2))], 3)


def villa_theatre(lod):
    """Cinema: stucco front with a stepped top, marquee, tall sign and a long barrel-roofed hall."""
    h = House("Mott 97", LOT, lod, 629, "", {"Brick": "Brick Umber", "Shopfront": "Shopfront Wine", "Trim": "Trim Cream", "Cornice": "Cornice Cream"})
    f, m, top = h.front, h.m, 8.0
    h.windows(f, [0], 1.7, 4.4, 3.4, "void")
    h.windows(f, [-2.1, 0, 2.1], 6.1, 1.0, 2.0, style="key", lit=.9)
    h.windows(h.back, [-2, 2], 1.3, 1.2, 2.3, "blind", "flat")
    h.party(GROUND, top - .4, flues=False)
    h.wall(f, 0, top, "Stucco Cream", reveal=.3)
    for half, y in ((3.7, 9.1), (2.5, 9.9), (1.5, 10.7)):
        m.fbox("Stucco Cream", f, 0, (top + y) / 2 - .02, -.25, (half * 2, y - top + .04, .5), skip="-y")
        m.fbox("Verdigris", f, 0, y + .05, -.25, (half * 2 + .16, .12, .66), h.bev)
    if lod < 2:
        for u in (-3.4, 3.4, -1.05, 1.05):              # painted pilasters
            m.fbox("Limestone", f, u, 6.3, .07, (.34, 4.2, .16), h.bev)
        for r, k in ((.62, "Gilt"), (.46, "Verdigris"), (.2, "Gilt")):      # sunburst over the middle window
            m.lathe(k, f.p(0, 9.35, .0), [(r, 0), (r, .05 + (.62 - r) * .12)], axis=f.n, segments=20)
        for i in range(11 if not lod else 0):
            a = math.pi * i / 10
            m.bar("Gilt", f.p(math.cos(a) * .68, 9.35 + math.sin(a) * .68, .03), f.p(math.cos(a) * 1.15, 9.35 + math.sin(a) * 1.15, .03), .06, .04)
        for s in (-1, 1):
            m.fbox("Tile", f, s * 2.95, 1.7, .03, (1.45, 3.3, .08), h.bev)
            m.fbox("Shopfront", f, s * 2.95, 1.85, .07, (1.1, 1.7, .06), h.bev and .012)
            picture(m, f, s * 2.95, 2.3, .98, .48, .105, "Now playing side")
            film_poster(h, s * 2.95, 1.5, .102, ["GoodsRed", "Verdigris"][s > 0])
            m.quad("Tile", f.p(s * 2.2, 1.7, -.6), f.n * 1.2, UP * 3.4, -f.r * s)
        for i in range(4):
            u = -1.65 + i * 1.1
            m.fbox("Shopfront", f, u, 1.12, -1.16, (1.04, 2.24, .07), h.bev)
            m.fbox("ShopGlow", f, u, 1.35, -1.12, (.72, 1.4, .03))
            if not lod:
                m.fbox("Brass", f, u, 1.05, -1.08, (.7, .05, .05))
        m.quad("ShopGlow", f.p(0, 2.82, -1.15), f.r * 4.4, UP * 1.16, f.n)
        m.quad("Plaster", f.p(0, 3.39, -.6), f.r * 4.4, f.n * 1.2, -UP)
        m.quad("Checker", f.p(0, .145, -.6), f.r * 4.4, f.n * 1.2, UP)
    else:
        m.quad("ShopGlow", f.p(0, 1.7, .02), f.r * 4.4, UP * 3.4, f.n)
    marquee(h, 3.95, 6.4, 1.9, .92, "Now playing", "Now playing side")
    blade = Frame(f.p(0, 0), f.r, f.n)
    if lod < 2:                                         # tall two-sided name over the marquee
        m.fbox("SignBoard", blade, 0, 7.3, .75, (.26, 5.4, 1.0), h.bev)
        m.fbox("Gilt", blade, 0, 10.08, .75, (.34, .16, 1.1), h.bev)
        for s in (-1, 1):
            n = f.r * s
            g = Frame(f.p(0, 0, .75) + n * .132, np.cross(n, UP), n)
            for i, ch in enumerate("VILLA"):
                m.text("NeonAmber", g, ch, 0, 9.3 - i * 1.0, .66, .03, font=signs.HEAVY)
            for e in (-1, 1):
                m.fbox("NeonRed", g, e * .44, 7.3, .015, (.03, 5.2, .03))
    else:
        m.fbox("NeonAmber", blade, 0, 7.3, .75, (.26, 5.0, .9))
    y = top - .4
    m.face("Gravel", [V(-LOT / 2, y, .3), V(LOT / 2, y, .3), V(LOT / 2, y, DEPTH), V(-LOT / 2, y, DEPTH)], UP)
    for s in (-1, 1):
        m.box("Brick", (s * (LOT / 2 - .13), y + .3, 5.6), (.26, .6, 10.8), skip="-y")
        m.box("Limestone", (s * (LOT / 2 - .13), y + .64, 5.6), (.36, .09, 10.8), None, h.bev)
    vault(h, y, 2.1, 2.4, DEPTH - .15, "Verdigris", .5)
    m.box("Brick", (-2.0, y + 1.1, 1.5), (2.4, 2.2, 1.7), skip="-y"); m.box("Roofing", (-2.0, y + 2.25, 1.5), (2.6, .1, 1.9))
    if lod < 2:
        for z in (4.4, 6.8, 9.2):
            m.lathe("Iron", (0, y + 2.05, z), [(.24, 0), (.24, .5), (.42, .56), (.42, .66), (.1, .9)], segments=10)
    return h.finish()


def brennan_boarding(lod):
    def ground(h):
        home_front(h, None)
        fascia(h, "Brennan Boarding House", 3.62, .10, lamps=3, scale=.72)
        hanging(h, "Rooms", 3.55, 4.5)
    def roof(h, y):
        bulkhead(h, -1.9, 7.6, y); chimney(h, -3.2, 3.0, y); chimney(h, 3.2, 8.6, y); pergola(h, .2, 2.6, 4.0, 6.6, y); vents(h, y, 2)
    return walkup("Mott 101", lod, 4, 630, "r", paint={"Brick": "Stucco Rose", "Cornice": "Cornice Cream", "Trim": "Shopfront", "Shopfront": "Shopfront Navy"}, style="hood",
                  ground=ground, bay=0.0, cols=3, escape=False, roof=roof, finish="Gravel Red", ads=[("l", "Coal", 9.0)])


def gatti_garage(lod):
    """Motor garage with a gate for cars, a show window and a glass monitor on the roof."""
    h = House("Hester 70", INFILL, lod, 641, "", {"Brick": "Brick Rose", "Shopfront": "Shopfront Wine"})
    f, m, top, w = h.front, h.m, 5.6, INFILL
    h.windows(f, [0], 1.75, 3.9, 3.5, "void")
    h.windows(h.back, [-1.4, 1.4], 2.6, 1.9, 2.0, "panes", "flat", .6)
    h.party(0, top, flues=False)
    h.wall(f, 0, top, reveal=.3)
    if lod < 2:                                         # folding doors half glazed, people use the wicket in the middle
        for i in range(4):
            u = -1.47 + i * .98
            m.fbox("Shopfront", f, u, 1.75, -.2, (.95, 3.45, .07), h.bev)
            r, c = divmod(8 + i, 4)
            m.face("Panes", [f.p(u - .38, 1.55, -.155), f.p(u + .38, 1.55, -.155), f.p(u + .38, 3.2, -.155), f.p(u - .38, 3.2, -.155)], f.n,
                   [(c / 4 + .002, r / 4 + .002), (c / 4 + .102, r / 4 + .002), (c / 4 + .102, r / 4 + .20), (c / 4 + .002, r / 4 + .20)])
            if not lod:
                m.fbox("Iron", f, u, .8, -.15, (.8, .06, .03)); m.fbox("Iron", f, u, 1.42, -.15, (.8, .06, .03))
        for s in (-1, 1):
            m.fbox("Limestone", f, s * 2.12, .5, .1, (.3, 1.0, .34), h.bev and .05)
            m.fbox("Brick", f, s * 2.62, top / 2, .06, (.44, top, .16), skip="-y")
        m.fbox("Iron", f, 0, 3.7, .06, (4.6, .4, .24), h.bev)
        if not lod:
            for i in range(9):
                m.lathe("Iron", f.p(-2.0 + i * .5, 3.7, .18), [(.05, 0), (.03, .03)], axis=f.n, segments=6)
    else:
        m.quad("Shopfront", f.p(0, 1.75, .02), f.r * 3.9, UP * 3.5, f.n)
    fascia(h, "Gatti Garage", 4.55, .06, lamps=2)
    for half, y in ((w / 2, 6.0), (1.75, 6.5)):
        m.fbox("Brick", f, 0, (top + y) / 2, -.15, (half * 2, y - top, .3), skip="-y")
        m.fbox("Limestone", f, 0, y + .045, -.15, (half * 2 + .1, .09, .42), h.bev)
    if lod < 2:                                         # a wheel in the gable tells what is sold here
        ring = [f.p(math.cos(t) * .30, 5.85 + math.sin(t) * .30, .05) for t in (k * math.pi / 8 for k in range(17))]
        m.pipe("Rubber", ring, .06, 6)
        for i in range(6):
            a = i * math.pi / 6
            m.bar("Whitewall", f.p(math.cos(a) * .27, 5.85 + math.sin(a) * .27, .04), f.p(-math.cos(a) * .27, 5.85 - math.sin(a) * .27, .04), .03, .02)
    h.deck(top, "Gravel", .4, front=0)
    vault(h, top + .1, 1.75, .8, DEPTH - .35, "Corrugated", .32)                 # arched roof over the hall
    for z in (3.0, 5.6, 8.2):
        for s in (-1, 1):
            m.box("Skylight", (s * .62, top + 1.80, z), (1.1, .05, 1.7), turn("z", -s * 12))
        if lod < 2:
            m.box("Iron", (0, top + 1.93, z), (.09, .07, 1.75))
    return h.finish()


def hester_hats(lod):
    """Hat shop with a workshop above, all glass towards the light, under a slanted studio window."""
    h = House("Hester 92", INFILL, lod, 642, "", {"Brick": "Brick Oxblood", "Shopfront": "Shopfront Black", "Cornice": "Cornice Brown", "Trim": "Trim Cream"})
    f, m, w, top = h.front, h.m, INFILL, GROUND + STORY * 2
    h.windows(f, [0], GROUND + 1.8, 4.6, 2.2, "panes", "", .9)
    h.windows(f, [-1.75, 0, 1.75], GROUND + STORY + 1.75, 1.0, 1.95, style="arch", lit=.5)
    h.yard(2)
    h.party(GROUND, top)
    storefront(m, f, -w / 2, w / 2, lod, h.rng, None, 3, True, door=0, sign="Hester Hat Shop")
    h.wall(f, GROUND, top)
    h.bands([GROUND + .18, GROUND + STORY + .1])
    if lod < 2:
        for u in (-2.45, -.8, .8, 2.45):
            m.fbox("Cornice", f, u, GROUND + 1.8, .05, (.16, 2.5, .2), h.bev)
        m.fbox("Cornice", f, 0, GROUND + 3.0, .1, (5.2, .2, .3), h.bev)
    h.crown(top)
    h.deck(top, "Roofing")
    a, b = V(0, top + .1, 2.2), V(0, top + 2.3, 4.6)                        # studio skylight leans back from the street
    for i in range(3):
        x0, x1 = -2.2 + i * 1.46, -2.2 + (i + 1) * 1.46
        r, c = divmod(8 + i * 2, 4)
        m.face("Panes", [V(x0, a[1], a[2]), V(x1, a[1], a[2]), V(x1, b[1], b[2]), V(x0, b[1], b[2])], V(0, 1, -1),
               [(c / 4 + .002, r / 4 + .002), ((c + .7) / 4, r / 4 + .002), ((c + .7) / 4, (r + 1) / 4 - .002), (c / 4 + .002, (r + 1) / 4 - .002)])
    for s in (-1, 1):
        m.face("Brick", [V(s * 2.2, top, 2.2), V(s * 2.2, top, 8.2), V(s * 2.2, b[1], 8.2), V(s * 2.2, b[1], 4.6), V(s * 2.2, a[1], 2.2)], V(s, 0, 0))
    m.face("Roofing", [V(-2.3, b[1] + .02, 4.6), V(2.3, b[1] + .02, 4.6), V(2.3, b[1] + .02, 8.2), V(-2.3, b[1] + .02, 8.2)], UP)
    m.quad("Brick", V(0, top + 1.15, 8.2), V(4.4, 0, 0), UP * 2.3, V(0, 0, 1))
    chimney(h, 2.45, 9.6, top); vents(h, top, 1)
    hanging(h, "Hats", -2.72, 4.4)
    return h.finish()


def broome_dairy(lod):
    """White glazed dairy with a low floor above and an ice tank on the roof."""
    h = House("Broome 69", INFILL, lod, 643, "", {"Brick": "Brick Ochre", "Shopfront": "Shopfront Navy", "Cornice": "Cornice Cream", "Trim": "Trim Navy"})
    f, m, w, top = h.front, h.m, INFILL, 4.0 + 2.9
    h.windows(f, [-1.7, 0, 1.7], 5.4, 1.1, 1.5, style="key", lit=.5)
    h.windows(h.back, [-1.3, 1.3], 5.4, 1.0, 1.4, lit=.4)
    h.party(GROUND, top)
    storefront(m, f, -w / 2, w / 2, lod, h.rng, None, 2, True, door=0, sign="Broome Dairy")
    h.wall(f, GROUND, top, "Glazed White")
    if lod < 2:
        for s in (-1, 1):
            m.fbox("Trim", f, s * (w / 2 - .14), 5.5, .02, (.28, 2.9, .06))
        m.fbox("Trim", f, 0, 4.25, .02, (w, .16, .06)); m.fbox("Trim", f, 0, 6.6, .02, (w, .12, .06))
    m.fbox("Glazed White", f, 0, top + .4, -.15, (w, .8, .3), skip="-y")
    m.fbox("Glazed White", f, 0, top + 1.05, -.15, (2.6, .5, .3), skip="-y")
    m.fbox("Trim", f, 0, top + .84, -.15, (w + .1, .1, .42), h.bev); m.fbox("Trim", f, 0, top + 1.34, -.15, (2.7, .1, .42), h.bev)
    if lod < 2:                                         # a painted milk can
        m.lathe("EnamelWhite", f.p(0, top + .28, .12), [(.2, 0), (.2, .5), (.1, .66), (.1, .78), (.14, .82)], segments=12)
        m.lathe("Trim", f.p(0, top + .5, .12), [(.205, 0), (.205, .1)], segments=12)
    h.deck(top, "Gravel", .5, front=0)
    m.box("Iron", (-1.0, top + .3, 6.6), (2.7, .6, 2.7), skip="-y")
    m.lathe("Corrugated", (-1.0, top + .6, 6.6), [(1.15, 0), (1.15, 1.9), (.5, 2.3), (.1, 2.36)], segments=18 if lod < 2 else 9)
    bulkhead(h, 1.6, 8.6, top); chimney(h, 2.4, 3.2, top, 2.0, 1); vents(h, top, 2)
    return h.finish()


def warehouse(name, lod, seed, sign, paint=None, storage=True):
    """Two floors of thick brick, iron shutters, a loading gate and a hoist beam under a pitched sheet roof."""
    h = House(name, INFILL, lod, seed, "", paint)
    f, m, w, top = h.front, h.m, INFILL, 4.3 + 3.6
    h.windows(f, [0], 1.6, 2.9, 3.2, "void")
    h.windows(f, [0], 6.0, 1.5, 2.3, "void")
    h.windows(f, [-1.95, 1.95], 6.0, .95, 1.7, "blind", "flat")
    h.windows(h.back, [-1.4, 1.4], 6.0, 1.0, 1.5, "panes", "flat", .3)
    h.party(0, top, flues=False)
    h.wall(f, 0, top, reveal=.3)
    gate(h, 2.8, 3.1)
    if lod < 2:
        for s in (-1, 1):                               # iron shutters and tie-rod stars
            for e in (-1, 1):
                m.fbox("Iron", f, s * 1.95 + e * .24, 6.0, -.02, (.46, 1.68, .05), h.bev and .01)
            for v in (4.45, 7.5):
                m.lathe("Iron", f.p(s * 2.6, v, .0), [(.17, 0), (.05, .06)], axis=f.n, segments=5)
            m.fbox("Shopfront", f, s * .37, 5.97, -.2, (.72, 2.24, .07), h.bev)
            m.quad("Brick", f.p(s * .75, 6.0, -.15), f.n * .3, UP * 2.3, -f.r * s)
        m.fbox("Limestone", f, 0, 4.76, .1, (1.9, .16, .36), h.bev)
        m.fbox("Iron", f, 0, 7.55, .55, (.16, .26, 1.5))                     # hoist beam, rope and hook
        m.lathe("Iron", f.p(-.08, 7.32, 1.1), [(.14, 0), (.14, .16)], axis=f.r, segments=10)
        if not lod:
            m.bar("Burlap", f.p(0, 7.25, 1.1), f.p(0, 5.7, 1.1), .035)
            m.pipe("Iron", [f.p(0, 5.72, 1.1), f.p(0, 5.55, 1.1), f.p(.07, 5.46, 1.1), f.p(.13, 5.55, 1.1)], .022, 6)
    fascia(h, sign, 3.95, .08, lamps=2)
    h.corbels(top - .1)
    m.fbox("Brick", f, 0, top + .1, -.15, (w, .24, .3), skip="-y")
    m.face("Brick", [f.p(-w / 2, top + .22, 0), f.p(w / 2, top + .22, 0), f.p(0, top + 1.95, 0)], f.n)
    m.face("Brick", [f.p(-w / 2, top + .22, -.3), f.p(w / 2, top + .22, -.3), f.p(0, top + 1.95, -.3)], -f.n)
    for s in (-1, 1):
        m.bar("Limestone", f.p(s * w / 2, top + .24, -.15), f.p(0, top + 1.98, -.15), .12, .44)
    m.lathe("Limestone", f.p(0, top + .85, .0), [(.36, 0), (.36, .06)], axis=f.n, segments=16)
    if lod < 2:
        m.lathe("Iron", f.p(0, top + .85, .05), [(.27, 0), (.27, .03)], axis=f.n, segments=16)
    gable(h, top + .1, 1.7, "Corrugated", .3, DEPTH)
    for z in (4.0, 7.6):
        for s in (-1, 1):
            m.box("Skylight", (s * 1.35, top + 1.02, z), (1.2, .05, 1.6), turn("z", -s * 30.8))
    return h.finish()


# ---------------------------------------------------------------------------------- upper floors of the enterable businesses
def shutters(h, f, us, v, w=1.02, high=1.95):
    """Louvred shutters, folded open beside the windows."""
    if h.lod:
        return
    for u in us:
        for s in (-1, 1):
            x = u + s * (w / 2 + .27)
            h.m.fbox("Shutter", f, x, v, .04, (.46, high, .05), .01)
            for i in range(2):
                h.m.fbox("Shutter", f, x, v + (i - .5) * high * .47, .07, (.34, high * .40, .02), .008)


def turret(h, x, z, y0, y1, r=1.55, roof=3.4, rows=()):
    """Eight-sided corner tower with a slate cone. rows are the heights of its windows."""
    m, n = h.m, 8
    pts = [V(x + math.sin(a) * r, 0, z - math.cos(a) * r) for a in ((k + .5) * 2 * math.pi / n for k in range(n))]
    for i in range(n):
        p, q = pts[i], pts[(i + 1) % n]
        out = unit((p + q) / 2 - V(x, 0, z))
        right = unit(np.cross(out, UP))
        g, span = Frame((p + q) / 2, right, out), np.linalg.norm(q - p)
        holes = [(0, v, .74, 1.95) for v in rows]
        wall(m, g, "Brick", -span / 2, span / 2, y0, y1, holes, .14)
        for v in rows:
            sash(m, g, 0, v, .74, 1.95, h.rng, 0, h.rng.random() < .6)
            m.fbox("Limestone", g, 0, v - 1.04, .05, (1.0, .12, .2), .015)
            m.fbox("Limestone", g, 0, v + 1.1, .04, (1.0, .22, .14), .015)
    band = lambda y, a, b, t, k="Limestone": m.lathe(k, (x, y, z), [(a, 0), (b, t)], segments=n)
    m.lathe("Limestone", (x, y0 - .85, z), [(.25, 0), (.9, .35), (r * 1.08, .8), (r * 1.1, .98)], segments=16)
    band(y1 - .12, r * 1.12, r * 1.2, .3, "Cornice")
    m.lathe("Slate", (x, y1 + .16, z), [(r * 1.28, 0), (r * .92, roof * .3), (r * .42, roof * .7), (.05, roof)], segments=16)
    m.lathe("Gilt", (x, y1 + .1 + roof, z), [(.09, 0), (.05, .15), (.13, .3), (.02, .75)], segments=8)


CORNERS = {"Rossi House": "r", "Distillery": "l", "Grocery": "l", "Speakeasy": "r", "Trattoria": "l", "Freight depot": "r", "Precinct": "r", "St. Agnes": "l"}
FINISH = {
    "Rossi House": {"Brick": "Brick Oxblood", "Trim": "Trim Cream"}, "Distillery": {"Brick": "Brick Umber"}, "Grocery": {"Brick": "Brick Ochre", "Cornice": "Cornice"},
    "Speakeasy": {"Brick": "Brick Soot", "Cornice": "Cornice Brown", "Shopfront": "Shopfront Black"}, "Trattoria": {"Brick": "Stucco Rose", "Shutter": "Trim", "Cornice": "Cornice Cream", "Trim": "Trim Cream"},
    "Freight depot": {"Brick": "Brick Rose"}, "Precinct": {"Trim": "Trim Navy"}, "St. Agnes": {"Trim": "Trim Cream"},
}


def crossing_side(h, civic=False):
    """Street face of the ground floor towards the crossing: blind show windows, because the rooms behind it are furnished."""
    m = h.m
    for g, span in h.dressed()[1:]:
        stone = "Limestone" if civic else "Shopfront"
        for u in (-3.5, 0, 3.5):
            m.fbox(stone, g, u, 1.72, .02, (2.5, 2.35, .1), h.bev)
            for s in (-1, 1):
                pane(m, g, u + s * .56, 1.78, 1.04, 1.95, .085, h.rng, h.rng.random() < .7)
            m.fbox("Limestone" if civic else "Cornice", g, u, 2.98, .10, (2.7, .14, .28), h.bev)
            m.fbox("Limestone", g, u, .58, .08, (2.6, .12, .24), h.bev)
        m.fbox("Limestone", g, 0, .22, .03, (span, .44, .1), h.bev)
        m.fbox("Limestone" if civic else "Cornice", g, 0, 3.88, .1, (span + .1, .2, .3), h.bev)


def upstairs(name, seed, width=15.0):
    """Everything above the ground floor of a business. It is one object, so the camera can lift it off the rooms."""
    h = House("Upper", width, 0, seed, CORNERS[name], FINISH[name])
    h.m.name = "Upper"
    UPSTAIRS[name](h)
    h.m.quad("Plaster", V(0, GROUND, DEPTH / 2), V(width, 0, 0), V(0, 0, DEPTH), -UP)
    return h.finish()


def flats(h, floors, cols, style, lit=.45, gap=(), side=4, material="Brick"):
    """Rows of flats on the street walls, plain walls to the neighbours. Returns the window centres and the roof height."""
    top = GROUND + STORY * floors
    us = [u for u in h.row(h.front, cols) if not any(abs(u - g) < 1.3 for g in gap)]
    for k in range(floors):
        h.windows(h.front, us, GROUND + STORY * k + 1.75, style=style, lit=lit)
        h.windows(h.back, h.row(h.back, 5), GROUND + STORY * k + 1.75, .95, 1.75, lit=lit)
        for g, _ in h.dressed()[1:]:
            h.windows(g, h.row(g, side), GROUND + STORY * k + 1.75, style=style, lit=lit)
    for key, g in (("l", h.left), ("r", h.right)):
        h.wall(g, GROUND, top, material)
    h.wall(h.back, GROUND, top, material)
    h.wall(h.front, GROUND, top, material)
    return us, top


def up_rossi(h):
    us, top = flats(h, 2, 7, "hood", .7)
    h.bands([GROUND + .18, GROUND + STORY + .18]); h.quoins(GROUND, top); h.crown(top)
    f, m = h.front, h.m
    m.fbox("Limestone", f, 0, GROUND + .34, .62, (4.6, .18, 1.25), .02)     # balcony over the porch
    for s in (-1, 1):
        m.fbox("Limestone", f, s * 1.9, GROUND + .02, .5, (.26, .5, .8), .02)
        m.fbox("Iron", f, s * 2.24, GROUND + .92, .62, (.04, .05, 1.2))
    for i in range(24):
        m.fbox("Iron", f, -2.24 + i * .195, GROUND + .92, 1.2, (.022, .95, .022))
    for v in (.48, 1.4):
        m.fbox("Iron", f, 0, GROUND + v, 1.2, (4.5, .045, .045))
    y = mansard(h, top, 3.1, 1.15, (-5.4, -2.7, 0, 2.7))
    for g, _ in h.dressed()[1:]:
        for u in (-2.2, 0, 2.2):
            pane(m, g, u, top + 1.5, .8, 1.5, .03, h.rng, h.rng.random() < .6)
            m.fbox("Limestone", g, u, top + 2.36, .04, (1.15, .2, .14), .015); m.fbox("Limestone", g, u, top + .66, .05, (1.1, .12, .18), .015)
    turret(h, 6.5, .95, GROUND + .3, top + 1.5, 1.5, 4.0, (GROUND + 1.75, GROUND + STORY + 1.75))
    for x, z in ((-6.9, 3.4), (-6.9, 8.2), (6.9, 5.2), (6.9, 8.6)):
        chimney(h, x, z, y, 1.8)
    for z in (1.15, DEPTH - 1.15):                      # iron cresting on the ridge
        for i in range(40):
            m.box("Iron", (-7.0 + i * .34, y + .32, z), (.025, .4, .025))
        m.box("Iron", (-.3, y + .42, z), (13.4, .035, .035))
    skylight(h, -2.2, 5.4, y, 1.8, 3.0); bulkhead(h, 2.6, 6.4, y)


def up_distillery(h):
    m, f, top = h.m, h.front, 4.0 + 4.2
    bays = [-5.6, -2.8, 2.8, 5.6]
    h.windows(f, bays, 6.1, 1.7, 2.3, "panes", "arch", .55)
    h.windows(f, [0], 6.0, 1.8, 2.7, "void")
    for g, _ in h.dressed()[1:]:
        h.windows(g, h.row(g, 3), 6.1, 1.7, 2.3, "panes", "arch", .5)
    h.windows(h.back, h.row(h.back, 5), 6.1, 1.5, 1.9, "panes", "flat", .4)
    for g in (f, h.back, h.left, h.right):
        h.wall(g, GROUND, top, reveal=.26)
    for g, span in h.dressed():
        n = 5 if g is f else 3
        for i in range(n + 1):
            u = min(max(-span / 2 + span * i / n, -span / 2 + .3), span / 2 - .3)
            m.fbox("Brick", g, u, (GROUND + top) / 2, .06, (.56, top - GROUND, .14))
        m.fbox("Limestone", g, 0, GROUND + .14, .04, (span, .2, .16), h.bev)
    for s in (-1, 1):                                   # loading door with a hoist
        m.fbox("Shopfront", f, s * .45, 6.0, -.2, (.88, 2.66, .07), .015)
        m.bar("Shopfront", f.p(s * .82, 4.8, -.14), f.p(s * .1, 7.2, -.14), .12, .03)
    m.fbox("Iron", f, 0, 7.75, .7, (.18, .28, 1.9)); m.bar("Burlap", f.p(0, 7.6, 1.4), f.p(0, 6.0, 1.4), .035)
    m.lathe("Iron", f.p(-.09, 7.5, 1.4), [(.15, 0), (.15, .18)], axis=f.r, segments=12)
    h.corbels(top - .1); h.deck(top, "Roofing", .75)
    sawtooth(h, top, 3, x=-2.9, width=8.0, z0=1.0, z1=10.2, rise=1.7)
    stack(h, 5.6, 8.9, top, 7.2, .75); bulkhead(h, 2.6, 8.4, top)
    for z in (5.6, 6.8):                                # copper vapour pipes of the still
        m.tube("Copper", (5.8, top, z), (5.8, top + 1.7, z), .2, segments=12); m.lathe("Copper", (5.8, top + 1.7, z), [(.2, 0), (.34, .1), (.34, .2), (.04, .5)], segments=12)
    h.ad("r", "Cooperage", 5.0) if "r" not in h.corner else h.ad("l", "Cooperage", 5.0)


def up_grocery(h):
    us, top = flats(h, 3, 8, "key", .5, gap=(-1.0, 1.0))
    h.bands([GROUND + .18, GROUND + STORY * 2 + .18]); h.quoins(GROUND, top); h.crown(top); h.deck(top, "Gravel")
    oriel(h, 0, GROUND, 3, 2.7, .7)
    for s in (-1, 1):
        fire_escape(h.m, h.front, s * 4.7, 3.4, 3, GROUND, 0)
    pergola(h, -5.6, -1.6, 3.4, 7.0, top)
    bulkhead(h, .8, 8.6, top); chimney(h, 7.0, 3.2, top); chimney(h, -7.0, 9.4, top); skylight(h, 2.2, 3.6, top); vents(h, top, 4)
    washing(h, top, [(.4, 6.2, 2.6, 6.4)])


def up_speakeasy(h):
    us, top = flats(h, 2, 7, "flat", .55)
    h.bands([GROUND + .18]); h.crown(top); h.deck(top, "Roofing")
    fire_escape(h.m, h.front, -4.3, 3.8, 2, GROUND, 0)
    for u in (us[3], us[5]):                            # two windows stay shuttered, and nobody asks why
        for e in (-1, 1):
            h.m.fbox("Iron", h.front, u + e * .26, GROUND + 1.75, .03, (.5, 1.9, .06), .01)
    skylight(h, -3.0, 5.6, top, 2.2, 4.0); skylight(h, .4, 5.6, top, 2.2, 4.0); bulkhead(h, 4.4, 7.8, top)
    chimney(h, -7.0, 3.4, top); chimney(h, -7.0, 8.4, top); chimney(h, 7.0, 4.0, top); vents(h, top, 3)
    billboard(h, "Board Soda", 1.8, top, 1.4, x=3.4)
    life(h, h.front, us[6:], GROUND, 2)


def up_trattoria(h):
    us, top = flats(h, 2, 6, "arch", .55)
    for k in range(2):
        shutters(h, h.front, us, GROUND + STORY * k + 1.75)
        for g, _ in h.dressed()[1:]:
            shutters(h, g, h.row(g, 4), GROUND + STORY * k + 1.75)
    h.bands([GROUND + .18, GROUND + STORY + .18]); h.crown(top); h.deck(top, "Gravel Red")
    life(h, h.front, us, GROUND, 2)
    m, f = h.m, h.front
    for u in (us[1], us[4]):                            # little balconies
        m.fbox("Limestone", f, u, GROUND + STORY + .62, .42, (2.1, .12, .84), .02)
        for i in range(12):
            m.fbox("Iron", f, u - 1.0 + i * .182, GROUND + STORY + 1.1, .80, (.02, .85, .02))
        m.fbox("Iron", f, u, GROUND + STORY + 1.52, .80, (2.05, .04, .04))
        for s in (-1, 1):
            m.fbox("Iron", f, u + s * 1.02, GROUND + STORY + 1.52, .42, (.04, .04, .8))
    pergola(h, -5.4, .4, 2.6, 6.6, top); bulkhead(h, 3.6, 7.6, top); chimney(h, 7.0, 3.0, top); chimney(h, -7.0, 9.2, top); chimney(h, 7.0, 8.0, top); skylight(h, 3.4, 3.8, top)
    washing(h, top, [(-4.6, 9.0, 1.4, 9.4)])


def up_freight(h):
    m, f, top = h.m, h.front, 6.3
    for g, span, n in ((f, h.W, 5), (h.back, h.W, 5), *((g, DEPTH, 3) for g, _ in h.dressed()[1:])):
        h.windows(g, h.row(g, n), 5.45, span / n - .8, 1.15, "panes", "", .55)
    for g in (f, h.back, h.left, h.right):
        h.wall(g, GROUND, top)
    for g, span in h.dressed():
        n = 5 if g is f else 3
        for i in range(n + 1):
            u = min(max(-span / 2 + span * i / n, -span / 2 + .25), span / 2 - .25)
            m.fbox("Brick", g, u, (GROUND + top) / 2, .05, (.5, top - GROUND, .12))
        m.fbox("Limestone", g, 0, 4.78, .05, (span, .12, .2), h.bev)
    h.corbels(top - .05); h.deck(top, "Roofing", .5, front=.5)
    m.fbox("Brick", f, 0, top + .85, -.15, (6.4, .8, .3)); m.fbox("Limestone", f, 0, top + 1.29, -.15, (6.55, .1, .42), .015)
    canopy(h, 4.66, 2.1, 14.2)
    sawtooth(h, top, 4, width=13.2, z0=.8, z1=10.3, rise=1.6)
    stack(h, -6.4, 9.8, top, 3.2, .42)


def up_precinct(h):
    m, f, top = h.m, h.front, GROUND + 3.8
    us = [-6.0, -4.0, -1.8, 0, 1.8, 4.0, 6.0]
    h.windows(f, us, 5.9, 1.05, 2.2, style="hood", lit=.7)
    for g, _ in h.dressed()[1:]:
        h.windows(g, h.row(g, 4), 5.9, 1.05, 2.2, style="hood", lit=.6)
    h.windows(h.back, h.row(h.back, 5), 5.8, .95, 1.75, lit=.4)
    for g in (f, h.back, h.left, h.right):
        h.wall(g, GROUND, top, "Limestone" if g in [q[0] for q in h.dressed()] else "Brick")
    for u in (-7.2, -2.85, 2.85, 7.2, -.9, .9):
        m.fbox("Limestone", f, u, (GROUND + top) / 2, .10, (.42, top - GROUND, .2), .02)
        m.fbox("Limestone", f, u, top - .16, .14, (.56, .3, .3), .02)
    for g, span in h.dressed():
        m.fbox("Limestone", g, 0, top + .12, .16, (span + .1, .3, .5), .02); m.fbox("Limestone", g, 0, top + .34, .25, (span + .2, .14, .7), .02)
    h.deck(top, "Gravel", .85, material="Limestone")
    m.fbox("Limestone", f, 0, top + 1.3, -.2, (6.6, 1.8, .5)); m.fbox("Limestone", f, 0, top + 2.25, -.18, (6.9, .16, .7), .02)
    for d, n in ((.06, 1), (-.45, -1)):                 # pediment with the station clock
        m.face("Limestone", [f.p(-3.4, top + 2.3, d), f.p(3.4, top + 2.3, d), f.p(0, top + 3.6, d)], f.n * n)
    for s in (-1, 1):
        m.bar("Limestone", f.p(s * 3.6, top + 2.32, -.18), f.p(0, top + 3.7, -.18), .2, .72)
    m.lathe("Limestone", f.p(0, top + 1.32, .05), [(.78, 0), (.78, .08), (.66, .12)], axis=f.n, segments=24)
    m.lathe("EnamelWhite", f.p(0, top + 1.32, .16), [(.62, 0), (.62, .02)], axis=f.n, segments=24)
    for a, l in ((60, .3), (-24, .46)):                 # ten past eight
        t = math.radians(a)
        m.bar("Iron", f.p(0, top + 1.32, .2), f.p(math.sin(t) * l, top + 1.32 + math.cos(t) * l, .2), .05, .02)
    m.tube("Trim", (0, top + 3.4, .8), (0, top + 8.6, .8), .05, segments=8); m.ball("Gilt", (0, top + 8.65, .8), (.18, .18, .18), 8, 6)
    for i in range(5):                                  # flag without a wind, hanging in folds
        m.box(["LinenRed", "LinenWhite"][i % 2], (.12 + i * .11, top + 7.6 - i * .05, .8 + .03 * (i % 2)), (.12, 1.5, .03))
    bulkhead(h, 4.2, 7.0, top); chimney(h, -6.8, 7.6, top); chimney(h, 6.8, 9.0, top); skylight(h, -2.4, 5.6, top, 2.0, 3.6); vents(h, top, 3)
    for i in range(3):
        m.box("Iron", (4.4 - i * .1, top + .5, 3.0 + i * .5), (1.6, 1.0, .12))


def up_hospital(h):
    us, top = flats(h, 3, 9, "flat", .75, material="Limestone")
    m, f = h.m, h.front
    h.bands([GROUND + .18, GROUND + STORY * 2 + .18])
    for u in (-2.45, 2.45, -7.2, 7.2):                  # shallow piers divide the front into three parts
        m.fbox("Limestone", f, u, (GROUND + top) / 2 + .2, .12, (.55, top - GROUND + .4, .24), .02)
    for g, span in h.dressed():
        m.fbox("Limestone", g, 0, top + .1, .14, (span + .1, .3, .46), .02); m.fbox("Limestone", g, 0, top + .32, .22, (span + .2, .14, .64), .02)
    h.deck(top, "Gravel Green", .9, material="Limestone")
    m.fbox("Limestone", f, 0, top + 1.5, -.2, (5.4, 2.2, .5)); m.fbox("Limestone", f, 0, top + 2.66, -.18, (5.7, .16, .7), .02)
    for size in ((.34, 1.3, .1), (1.3, .34, .1)):
        m.fbox("NeonRed", f, 0, top + 1.62, .10, size, .02)
    for i in range(6):                                  # sun room for the patients
        g = Frame(V(0, 0, 4.4), V(1, 0, 0), V(0, 0, -1))
        h.factory(g, -4.0 + i * 1.6, top + 1.4, 1.5, 2.2, .02, True)
    m.box("Limestone", (0, top + 1.3, 6.4), (10.0, 2.6, 3.9), skip="-y"); m.box("Verdigris", (0, top + 2.68, 6.4), (10.4, .16, 4.3))
    bulkhead(h, 6.0, 8.6, top); chimney(h, -6.6, 8.8, top, 2.6); chimney(h, 6.9, 4.0, top, 2.2); vents(h, top, 3)


UPSTAIRS = {"Rossi House": up_rossi, "Distillery": up_distillery, "Grocery": up_grocery, "Speakeasy": up_speakeasy, "Trattoria": up_trattoria,
            "Freight depot": up_freight, "Precinct": up_precinct, "St. Agnes": up_hospital}


# Every model of this file. The first block are the named addresses, the second block fills the side streets.
HOUSES = {
    "Baxter 60": fusco_saloon, "Baxter 64": baxter_laundry, "Baxter 68": casa_pagano, "Baxter 72": scala_printing, "Baxter 76": longo_grocery,
    "Baxter 86": casa_amato, "Baxter 90": cuomo_pool,
    "Baxter 94": lambda lod: brownstone("Baxter 94", lod, 608, None, 1, sign="Baxter Boarding House"),
    "Baxter 98": goldberg_loans, "Baxter 102": sanna_coal,
    "Mott 59": doyle_saloon, "Mott 63": duffy_undertakers, "Mott 67": casa_marini, "Mott 71": rizzi_buttons, "Mott 75": mazza_drugs,
    "Mott 85": lambda lod: taxpayer("Mott 85", lod, 626, "Kowalski Shoe Repair", "l", {"Brick": "Brick Ochre", "Shopfront": "Shopfront Wine", "Cornice": "Cornice Brown"}, 0),
    "Mott 89": lambda lod: brownstone("Mott 89", lod, 627, "Casa Palermo", -1, False, {"Cornice": "Cornice Brown", "Trim": "Trim Cream"}),
    "Mott 93": sons_of_naples, "Mott 97": villa_theatre, "Mott 101": brennan_boarding,
    "Hester 70": gatti_garage, "Hester 92": hester_hats, "Broome 69": broome_dairy,
    "Broome 91": lambda lod: warehouse("Broome 91", lod, 644, "Santoro Warehouse", {"Brick": "Brick Umber", "Shopfront": "Trim Oxblood"}),

    "Row Lunch room": lambda lod: taxpayer("Row Lunch room", lod, 661, "Lunch Room", "", None, 0),
    "Row Laundry": lambda lod: walkup("Row Laundry", lod, 2, 662, style="flat", ground=shop("Hand Laundry", 2), escape=False, crown="corbel", finish="Gravel",
                                      roof=lambda h, y: (bulkhead(h, 2.0, 8.4, y), chimney(h, -3.2, 5.0, y), washing(h, y, [(-2.8, 2.0, 2.6, 2.0), (-2.8, 3.6, 2.6, 3.6)]), skylight(h, -.6, 7.4, y))),
    "Row Brownstone": lambda lod: brownstone("Row Brownstone", lod, 663, None, 1),
    "Row Furniture": lambda lod: walkup("Row Furniture", lod, 4, 664, style="key", ground=shop("Furniture", 3), bay=0.0, cols=3, escape=False, quoin=True,
                                        roof=lambda h, y: (bulkhead(h, 1.8, 7.8, y), chimney(h, -3.2, 3.6, y), chimney(h, 3.2, 3.6, y), pigeons(h, -1.4, 5.0, y))),
    "Row Paper boxes": lambda lod: loft("Row Paper boxes", lod, 3, 665, "Paper Box Factory", finish="Gravel",
                                        roof=lambda h, y: (monitor(h, y, 1.4, 7.4, 3.9), bulkhead(h, 1.9, 9.2, y))),
    "Corner Dry goods": lambda lod: walkup("Corner Dry goods", lod, 3, 666, "lr", style="hood", ground=shop("Dry Goods", 1), escape=False, finish="Gravel Red",
                                           roof=lambda h, y: (bulkhead(h, 1.8, 7.8, y), chimney(h, -3.0, 6.0, y), washing(h, y, [(-2.4, 2.4, 2.4, 2.8)]))),
    "Corner Fish market": lambda lod: taxpayer("Corner Fish market", lod, 667, "Fish Market", "lr", None, 2, roofed="Gravel Green"),
    "Corner Vesuvio": lambda lod: walkup("Corner Vesuvio", lod, 4, 668, "lr", style="arch", ground=shop("Caffe Vesuvio", 0), quoin=True,
                                         roof=lambda h, y: (water_tower(h.m, 1.4, y, 7.4, h.lod), bulkhead(h, -1.8, 6.6, y), chimney(h, 0, 2.6, y))),
    "Infill Express": lambda lod: warehouse("Infill Express", lod, 669, "Express and Moving"),
    "Infill Plumbing": lambda lod: walkup("Infill Plumbing", lod, 2, 670, width=INFILL, style="flat", ground=shop("Plumbing", None), escape=False, crown="corbel", finish="Gravel",
                                          roof=lambda h, y: (skylight(h, -.9, 4.6, y), bulkhead(h, 1.4, 8.6, y), chimney(h, -2.4, 8.6, y))),
}


if __name__ == "__main__":
    job, *rest = sys.argv[sys.argv.index("--") + 1:]
    for name in rest or HOUSES:
        clear()
        export(name, [HOUSES[name](lod) for lod in range(3)], "Buildings")
