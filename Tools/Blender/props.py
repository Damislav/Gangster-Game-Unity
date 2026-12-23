"""Street furniture, the elevated railway, paving and the bridge.

  blender -b --factory-startup --python Tools/Blender/props.py -- export [names...]
  blender -b --factory-startup --python Tools/Blender/props.py -- review "Street lamp" out.jpg
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *

KERB = .135                                 # sidewalk height, the same number the shop floors use
BLOCK = (44 - 10.8, 53.3 - 10.8)            # sidewalk slab size: street pitch minus the roadway
BAY = 44 / 3                                # length of one viaduct span
DECK = 5.6                                  # height of the rail deck above the road


def ring(r, n=12):
    return [(math.cos(2 * math.pi * k / n) * r, math.sin(2 * math.pi * k / n) * r) for k in range(n)]


# ------------------------------------------------------------------------------ street furniture
def lamp():
    """Bishop's crook lamp post. The lantern hangs over the road at x = 1.15."""
    m = Mesh("Street lamp")
    m.lathe("Iron", (0, 0, 0), [(.24, 0), (.24, .10), (.20, .14), (.185, .50), (.20, .56), (.15, .62), (.13, .95), (.145, 1.0), (.10, 1.06),
                                (.075, 2.6), (.09, 2.64), (.09, 2.70), (.062, 2.74), (.05, 4.6), (.07, 4.65), (.05, 4.70)], segments=14)
    for k in range(8):                      # fluted base
        a = 2 * math.pi * k / 8
        m.bar("Iron", V(math.cos(a) * .19, .16, math.sin(a) * .19), V(math.cos(a) * .18, .5, math.sin(a) * .18), .03)
    hook = [V(0, 4.68, 0), V(0, 5.2, 0)] + [V(.56 - math.cos(t) * .56, 5.35 + math.sin(t) * .56, 0) for t in (math.pi * i / 12 for i in range(13))]
    m.pipe("Iron", hook, [.048 - .0013 * i for i in range(len(hook))], 8)
    scroll = [V(.05 + .30 * (1 - i / 22) * math.cos(i * .42) + .16, 5.18 + .22 * (1 - i / 22) * math.sin(i * .42), 0) for i in range(22)]
    m.pipe("Iron", scroll, .016, 6)
    m.lathe("Iron", (1.12, 4.94, 0), [(.03, .42), (.045, .36), (.06, .26), (.19, .18), (.21, .13), (.17, .12)], segments=14)
    m.lathe("LampWarm", (1.12, 4.66, 0), [(.02, 0), (.10, .05), (.155, .16), (.165, .28), (.15, .40)], segments=14)
    return [m]


def signal():
    """Two-lens signal, the New York pattern of the period: no amber. Lens slots are swapped by the traffic script."""
    m = Mesh("Traffic light")
    m.lathe("Iron", (0, 0, 0), [(.17, 0), (.17, .12), (.11, .2), (.07, .34), (.06, 2.5), (.09, 2.54), (.05, 2.6)], segments=12)
    m.box("Iron", (0, 2.98, 0), (.27, .70, .27), None, .03)
    m.lathe("Gilt", (0, 3.33, 0), [(.11, 0), (.08, .05), (.03, .10), (.045, .15), (.005, .22)], segments=10)
    for ax, sg in ((0, 1), (0, -1), (2, 1), (2, -1)):
        n = V(0, 0, 0)
        n[ax] = sg
        # Faces along x show the light for avenue traffic, faces along z for street traffic.
        kind = "Cross" if ax == 0 else "Main"
        for y, colour in ((3.15, "Red"), (2.82, "Green")):
            m.lathe(f"Signal{kind}{colour}", n * .135 + V(0, y, 0), [(.085, 0), (.07, .02), (.03, .035)], n, 12)
            side = np.cross(n, V(0, 1, 0))
            for i in range(6):              # sun visor
                a, b = math.pi * i / 6, math.pi * (i + 1) / 6
                p = lambda t, d: V(0, y, 0) + n * (.13 + d) + side * math.cos(t) * .10 + V(0, math.sin(t) * .10, 0)
                for out in (1, -1):
                    m.face("Iron", [p(a, 0), p(b, 0), p(b, .13), p(a, .13)], (side * math.cos((a + b) / 2) + V(0, math.sin((a + b) / 2), 0)) * out)
    return [m]


def hydrant():
    m = Mesh("Hydrant")
    m.lathe("GoodsRed", (0, 0, 0), [(.16, 0), (.16, .05), (.105, .07), (.10, .48), (.14, .50), (.14, .54), (.12, .60), (.07, .68), (.03, .70), (.03, .76)], segments=14)
    for n, r in ((V(1, 0, 0), .05), (V(-1, 0, 0), .05), (V(0, 0, 1), .07)):
        m.lathe("GoodsRed", V(0, .38, 0) + n * .09, [(r, 0), (r, .07), (r * 1.25, .075), (r * 1.25, .11), (r * .5, .12), (r * .4, .15)], n, 10)
    return [m]


def mailbox():
    m = Mesh("Mailbox")
    for x in (-.21, .21):
        for z in (-.18, .18):
            m.box("Iron", (x, .14, z), (.05, .28, .05))
    prof = [(-.25, .26), (.25, .26), (.25, 1.0)] + [(.25 * math.cos(t), 1.0 + .25 * math.sin(t)) for t in (math.pi * i / 8 for i in range(1, 8))] + [(-.25, 1.0)]
    m.loft("TrainGreen", [[V(s * .27, y, z) for z, y in prof] for s in (-1, 1)])
    m.box("TrainGreen", (0, 1.02, .255), (.42, .16, .03), None, .01)
    m.box("Iron", (0, 1.10, .28), (.36, .025, .05))
    m.text("Gilt", Frame(V(0, 0, .252), V(-1, 0, 0), V(0, 0, 1)), "U.S. MAIL", 0, .78, .06, .006)
    return [m]


def trash():
    m = Mesh("Ash can")
    m.lathe("Chrome", (0, 0, 0), [(.24, .02), (.25, .05), (.255, .30), (.265, .32), (.265, .36), (.26, .38), (.275, .70), (.29, .72)], segments=18)
    m.lathe("Chrome", (.02, .72, .01), [(.30, 0), (.30, .03), (.22, .08), (.06, .11)], (.05, 1, .03), 18)
    for s in (-1, 1):
        m.pipe("Iron", [V(s * .27, .56, -.07), V(s * .33, .55, -.05), V(s * .33, .55, .05), V(s * .27, .56, .07)], .012, 6)
    return [m]


def phone_pole():
    """Telephone pole with a public call box. Witnesses run here, so the box is lit and easy to spot."""
    m = Mesh("Telephone pole")
    m.lathe("TimberDark", (0, 0, 0), [(.16, 0), (.145, 3), (.12, 8.6), (.09, 8.75)], segments=12)
    for y, w in ((8.1, 2.4), (7.4, 1.9)):
        m.box("TimberDark", (0, y, .12), (w, .11, .10))
        for s in (-1, 1):
            m.bar("Iron", V(s * w * .3, y - .02, .13), V(0, y - .55, .12), .03)
            for u in (.46, .32, .18):
                m.lathe("BottleGreen", (s * w * u, y + .055, .12), [(.014, 0), (.014, .05), (.05, .06), (.052, .10), (.03, .15)], segments=8)
    m.lathe("Iron", (-.36, 6.05, 0), [(.20, 0), (.22, .03), (.22, .70), (.19, .76), (.05, .80)], segments=14)
    for y in range(8):                      # climbing spikes
        m.bar("Iron", V(0, 2.9 + y * .42, 0), V((-1) ** y * .28, 2.9 + y * .42, 0), .022)
    m.box("Shopfront", (0, 1.42, .25), (.46, .74, .30), None, .015, "+z")
    m.box("SignBoard", (0, 1.88, .27), (.54, .17, .36), None, .015)
    m.text("Gilt", Frame(V(0, 0, .45), V(-1, 0, 0), V(0, 0, 1)), "TELEPHONE", 0, 1.88, .07, .006, fit=.46)
    m.quad("Shopfront", (0, 1.42, .14), (.42, 0, 0), (0, .70, 0), (0, 0, 1))
    m.box("Iron", (0, 1.40, .20), (.20, .34, .10), None, .015)
    m.lathe("Brass", (0, 1.50, .25), [(.02, 0), (.025, .05), (.05, .08)], (0, 0, 1), 10)
    m.pipe("Iron", [V(-.12, 1.40, .24), V(-.15, 1.25, .28), V(-.14, 1.2, .24)], .012, 6)
    m.lathe("Iron", (-.135, 1.38, .25), [(.035, 0), (.02, .03), (.016, .12), (.03, .15)], segments=8)
    m.box("LampWarm", (0, 1.775, .28), (.30, .025, .12))
    return [m]


def wood_crate(m, at, size, yaw=0, stamp=None):
    b = turn("y", yaw)
    c, s = np.asarray(at, float), np.asarray(size, float)
    m.box("Timber", c, s * .955, b)
    for axis, flip in ((0, 1), (0, -1), (2, 1), (2, -1)):
        n = b[:, axis] * flip
        r = b[:, 2 - axis]
        hw, d = s[2 - axis] / 2, s[axis] / 2
        base = np.stack([r, V(0, 1, 0), n], 1)
        for v in (-1, 1):
            m.box("TimberDark", c + n * (d - .006) + V(0, v * (s[1] / 2 - .045), 0), (hw * 2, .09, .03), base)
            m.box("TimberDark", c + n * (d - .004) + r * v * (hw - .045), (.09, s[1] - .18, .03), base)
        if stamp and flip == 1:
            m.text("SignBoard", Frame(c + n * (d * .955 + .001), -r if np.cross(n, V(0, 1, 0)) @ r < 0 else r, n), stamp, 0, 0, .10, .002, fit=hw * 1.3)


def crates():
    m = Mesh("Crates")
    wood_crate(m, (0, .26, 0), (.74, .52, .56), 6, "OLIVE OIL")
    wood_crate(m, (.72, .22, .08), (.56, .44, .50), -14, "NAPOLI")
    wood_crate(m, (.05, .71, .02), (.52, .38, .44), -9, "FRAGILE")
    return [m]


def cover_crate():
    """Crates one man can lift, stacked to the 1.02 m that stop a bullet in the simulation."""
    m = Mesh("Cover crates")
    wood_crate(m, (-.63, .26, 0), (.60, .52, .50), 3, "SUGAR")
    wood_crate(m, (.01, .26, .03), (.58, .52, .50), -4, "SUGAR")
    wood_crate(m, (.64, .24, -.01), (.56, .48, .48), 5, "LEMONS")
    wood_crate(m, (-.36, .76, .01), (.56, .48, .46), -6, "MACHINE PARTS")
    wood_crate(m, (.30, .74, .02), (.52, .44, .44), 8, "SUGAR")
    return [m]


def barrel(m, at, lying=None):
    prof = [(.23, 0), (.25, .02), (.275, .18), (.30, .42), (.275, .66), (.25, .82), (.23, .84)]
    ax = (0, 1, 0) if lying is None else lying
    m.lathe("Timber", at, prof, ax, 18)
    for h, r in ((.07, .262), (.22, .287), (.58, .290), (.75, .266)):
        m.lathe("Iron", np.asarray(at, float) + unit(np.asarray(ax, float)) * h, [(r, 0), (r, .05)], ax, 18, (False, False))


def barrels():
    m = Mesh("Barrels")
    barrel(m, (0, 0, 0))
    barrel(m, (.63, 0, .08))
    barrel(m, (.30, 0, .60))
    barrel(m, (.02, .84, .02))
    return [m]


def fruit_stand():
    m = Mesh("Fruit stand")
    rng = random.Random(4)
    w, colours = 2.3, ["GoodsRed", "GoodsAmber", "GoodsGreen", "GoodsCream", "GoodsRed", "GoodsGreen", "GoodsAmber", "GoodsRed"]
    for x in (-w / 2, w / 2):
        for z, h in ((-.42, 2.25), (.42, 2.0)):
            m.bar("TimberDark", V(x, 0, z), V(x, h, z), .06)
    for row in range(2):
        y, z = .62 + row * .30, .26 - row * .42
        tilt = turn("x", 18)
        m.box("Timber", (0, y, z), (w, .04, .44), tilt)
        m.box("Timber", (0, y - .04, z + .22), (w, .12, .03), tilt)
        for col in range(4):
            cx = -w / 2 + w * (col + .5) / 4
            if col:
                m.box("Timber", (cx - w / 8, y + .05, z), (.03, .10, .42), tilt)
            for a in range(5):
                for b in range(4):
                    p = V(cx + (a - 2) * .098 + rng.uniform(-.01, .01), 0, (b - 1.5) * .10)
                    q = tilt @ V(0, .06 + (.05 if a % 2 and b % 2 else 0), p[2]) + V(p[0], y, z)
                    m.ball(colours[row * 4 + col], q, (.10, .095, .10), 7, 5)
    n = 8
    for k in range(n):                      # striped canvas; the U direction carries the stripes
        a, b = -w / 2 - .15 + (w + .3) * k / n, -w / 2 - .15 + (w + .3) * (k + 1) / n
        uv = lambda u, v: (u, .26 + v * .2)
        m.face("Canvas", [V(a, 2.28, -.5), V(b, 2.28, -.5), V(b, 1.98, .72), V(a, 1.98, .72)], (0, 1, .2), [uv(k / n, 1), uv((k + 1) / n, 1), uv((k + 1) / n, .2), uv(k / n, .2)])
        m.face("Canvas", [V(a, 2.27, -.5), V(b, 2.27, -.5), V(b, 1.97, .72), V(a, 1.97, .72)], (0, -1, -.2), [uv(k / n, 1), uv((k + 1) / n, 1), uv((k + 1) / n, .2), uv(k / n, .2)])
        m.face("Canvas", [V(a, 1.98, .72), V(b, 1.98, .72), V(b, 1.80, .73), V((a + b) / 2, 1.75, .73), V(a, 1.80, .73)], (0, 0, 1), [uv(k / n, .2), uv((k + 1) / n, .2), uv((k + 1) / n, .04), uv((k + .5) / n, 0), uv(k / n, .04)])
    m.pipe("Iron", [V(0, 2.1, .1), V(0, 1.86, .1)], .008, 6)
    m.ball("LampWarm", (0, 1.82, .1), (.09, .12, .09), 10, 6)
    m.box("Timber", (0, .30, .1), (w * .9, .03, .5))
    for x in (-.8, -.25, .35, .85):
        m.box("Timber", (x, .42, .12), (.42, .20, .40))
    return [m]


def newsstand():
    m = Mesh("Newsstand")
    w, d = 2.4, 1.1
    m.box("Shopfront", (0, .5, 0), (w, 1.0, d), None, .02)
    m.box("Shopfront", (0, 1.65, -d / 2 + .04), (w, 1.3, .08))
    for s in (-1, 1):
        m.box("Shopfront", (s * (w / 2 - .04), 1.65, -.1), (.08, 1.3, d * .8))
    m.box("Shopfront", (0, 2.36, .12), (w + .4, .12, d + .6), None, .03)
    m.box("SignBoard", (0, 2.56, .40), (w * .9, .28, .07), None, .015)
    m.text("Gilt", Frame(V(0, 0, .436), V(-1, 0, 0), V(0, 0, 1)), "NEWS · CIGARS", 0, 2.56, .15, .015, fit=1.9)
    m.box("LampWarm", (0, 2.28, .25), (w * .7, .03, .06))
    rng = random.Random(2)
    colours = ["GoodsCream", "GoodsRed", "GoodsAmber", "GoodsGreen", "LinenWhite", "LinenBlue"]
    for row in range(3):
        for k in range(9):
            m.box(rng.choice(colours), (-1.0 + k * .25, 1.28 + row * .34, -d / 2 + .10), (.20, .28, .012), turn("x", -6))
    for k in range(6):
        x, h = -.95 + k * .38, rng.uniform(.05, .20)
        m.box("LinenWhite", (x, 1.0 + h / 2, .28), (.30, h, .38), turn("y", rng.uniform(-5, 5)))
        m.box("SignBoard", (x, 1.001 + h, .20), (.24, .004, .05))
    return [m]


def bench():
    m = Mesh("Bench")
    for x in (-.8, 0, .8):
        m.pipe("Iron", [V(x, 0, .24), V(x, .40, .22), V(x, .42, -.16), V(x, .90, -.30)], .022, 8)
        m.pipe("Iron", [V(x, .41, -.16), V(x, 0, -.26)], .022, 8)
    for k in range(4):
        m.box("Timber", (0, .445, .20 - k * .105), (1.9, .035, .085), None, .008)
    for k in range(3):
        m.box("Timber", (0, .60 + k * .13, -.205 - k * .037), (1.9, .09, .03), turn("x", -16), .008)
    return [m]


def cafe_table():
    m = Mesh("Cafe table")
    m.lathe("Iron", (0, 0, 0), [(.22, 0), (.20, .03), (.04, .07), (.03, .68), (.10, .71)], segments=12)
    m.lathe("LinenWhite", (0, .71, 0), [(.36, 0), (.37, .015), (.36, .03)], segments=22)
    m.lathe("BottleGreen", (.08, .74, .05), [(.04, 0), (.042, .18), (.015, .24), (.015, .31)], segments=10)
    for x, z in ((-.14, .02), (.05, -.16)):
        m.lathe("BottleClear", (x, .74, z), [(.025, 0), (.032, .08)], segments=10)
    for a in (40, 205):
        c = Mesh("chair")
        c.lathe("TimberDark", (0, .44, 0), [(.20, 0), (.21, .02), (.19, .035)], segments=16)
        for x, z in ((-.15, .13), (.15, .13), (-.14, -.14), (.14, -.14)):
            c.bar("TimberDark", V(x * 1.15, 0, z * 1.2), V(x, .44, z), .028)
        c.pipe("TimberDark", [V(-.17, .44, -.15), V(-.18, .80, -.22), V(-.10, .93, -.25), V(.10, .93, -.25), V(.18, .80, -.22), V(.17, .44, -.15)], .014, 7)
        c.pipe("TimberDark", [V(-.10, .46, -.17), V(-.07, .78, -.22), V(.07, .78, -.22), V(.10, .46, -.17)], .010, 6)
        b = turn("y", a)
        m.merge(c, b, b @ V(0, 0, -.62))
    return [m]


def barber_pole():
    m = Mesh("Barber pole")
    m.box("Chrome", (0, 2.2, .10), (.05, .05, .2))
    m.lathe("Chrome", (0, 2.10, .22), [(.05, -.20), (.09, -.12), (.10, 0)], segments=14)
    r, n = .075, 14
    for k in range(n):                      # helical stripes in three colours
        for i in range(12):
            a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
            y0, y1 = 2.10 + i * .06, 2.16 + i * .06
            colour = ("GoodsRed", "LinenWhite", "LinenBlue", "LinenWhite")[int((k / n * 4 + i / 3) % 4)]
            m.face(colour, [V(math.cos(a) * r, y0, .22 + math.sin(a) * r), V(math.cos(b) * r, y0, .22 + math.sin(b) * r), V(math.cos(b) * r, y1, .22 + math.sin(b) * r), V(math.cos(a) * r, y1, .22 + math.sin(a) * r)],
                   V(math.cos(a), 0, math.sin(a)))
    m.lathe("Chrome", (0, 2.82, .22), [(.10, 0), (.09, .10), (.05, .16)], segments=14)
    m.ball("LampWarm", (0, 3.06, .22), (.17, .17, .17), 12, 8)
    return [m]


def barricade():
    m = Mesh("Police barricade")
    m.box("LinenWhite", (0, .86, 0), (2.4, .20, .05), None, .008)
    m.text("SignBoard", Frame(V(0, 0, .025), V(-1, 0, 0), V(0, 0, 1)), "POLICE LINE", 0, .86, .11, .004)
    m.text("SignBoard", Frame(V(0, 0, -.025), V(1, 0, 0), V(0, 0, -1)), "POLICE LINE", 0, .86, .11, .004)
    for x in (-.95, .95):
        for s in (-1, 1):
            m.bar("Timber", V(x, 0, s * .34), V(x, .92, s * .03), .07, .04)
        m.box("Timber", (x, .28, 0), (.05, .06, .46))
    return [m]


def flower_cart():
    m = Mesh("Flower cart")
    rng = random.Random(9)
    m.box("TramRed", (0, .74, 0), (1.5, .26, .78), None, .015)
    for s in (-1, 1):
        m.lathe("TimberDark", (-.15, .42, s * .46), [(.42, -.025), (.44, 0), (.42, .025)], (0, 0, 1), 22, (False, False))
        m.lathe("TimberDark", (-.15, .42, s * .46), [(.38, .025), (.38, -.025)], (0, 0, 1), 22, (False, False))
        for k in range(6):
            a = math.pi * k / 6
            d = V(math.cos(a), math.sin(a), 0) * .40
            m.bar("TimberDark", V(-.15, .42, s * .46) - d, V(-.15, .42, s * .46) + d, .03)
        m.bar("Timber", V(.7, .74, s * .30), V(1.45, .86, s * .30), .045)
        m.bar("Timber", V(.62, 0, s * .30), V(.62, .64, s * .30), .05)
    for k in range(230):
        x, z = rng.uniform(-.66, .66), rng.uniform(-.32, .32)
        y = 1.02 + rng.uniform(0, .26) - abs(z) * .3
        m.ball(rng.choice(["GoodsRed", "LinenRed", "LinenWhite", "GoodsAmber", "GoodsCream"]), (x, y, z), (.07, .05, .07), 6, 4)
        if k % 2:
            m.bar("GoodsGreen", V(x * .85, .84, z * .85), V(x, y, z), .035, .012)
    return [m]


def tree(seed=1):
    """Bare winter street tree in an iron guard."""
    m = Mesh("Street tree")
    rng = random.Random(seed)

    def grow(p, d, r, length, depth):
        pts, rs = [p], [r]
        for i in range(4):
            d = unit(d + V(rng.uniform(-.2, .2), rng.uniform(.0, .16), rng.uniform(-.2, .2)))
            p = p + d * length / 4
            pts.append(p)
            rs.append(r * (1 - .13 * (i + 1)))
        m.pipe("TimberDark", pts, rs, 8 if depth > 2 else 5 if depth > 1 else 3)
        if depth == 0:
            return
        for k in range(3 if depth > 1 else 4):
            a = rng.uniform(0, 6.28)
            side = V(math.cos(a), rng.uniform(.25, .8), math.sin(a))
            at = pts[-1] if k == 0 else pts[rng.choice([2, 3, 4])]
            grow(at, unit(d * .8 + side * .8), rs[-1] * rng.uniform(.6, .85), length * rng.uniform(.58, .78), depth - 1)
    grow(V(0, 0, 0), V(.03, 1, 0), .13, 2.5, 4)
    for k in range(10):
        x, z = ring(.42, 10)[k]
        m.bar("Iron", V(x, 0, z), V(x * .9, 1.35, z * .9), .02)
    for y in (.15, .75, 1.3):
        m.lathe("Iron", (0, y, 0), [(.42 - .03 * y, 0), (.42 - .03 * y, .03)], segments=14, caps=(False, False))
    return [m]


def festoon():
    """Illuminated feast-day arch that spans the main street between two kerbs."""
    m = Mesh("Festoon arch")
    half, colours = 5.8, ["BulbRed", "LampWarm", "BulbGreen", "LampWarm"]
    for s in (-1, 1):
        m.box("Shopfront", (s * half, 2.3, 0), (.14, 4.6, .14), None, .02)
        m.box("Iron", (s * half, .12, 0), (.36, .24, .36), None, .03)
        m.ball("LampWarm", (s * half, 4.72, 0), (.16, .16, .16), 12, 8)
        for k in range(14):
            m.ball(colours[k % 4], (s * half, .7 + k * .28, .08), (.045, .055, .045), 7, 5)
    for lift, scale, n in ((0, 1, 46), (.55, .80, 38)):
        pts = [V(-half * scale + 2 * half * scale * i / n, 4.6 + lift + math.sin(math.pi * i / n) * 1.5 * scale, 0) for i in range(n + 1)]
        m.pipe("Iron", pts, .03, 6)
        for i, p in enumerate(pts):
            m.ball(colours[i % 4], p + V(0, -.02, .055), (.05, .06, .05), 7, 5)
            m.ball(colours[(i + 2) % 4], p + V(0, -.02, -.055), (.05, .06, .05), 7, 5)
    for k in range(9):                      # rosettes between the two arches
        u = -.64 + k * .16
        x = half * u
        y = 4.6 + math.cos(u * math.pi / 2) * 1.5 + .12
        c = V(x, y + .14, 0)
        for j in range(8):
            a = 2 * math.pi * j / 8
            m.ball(colours[k % 4], c + V(math.cos(a) * .17, math.sin(a) * .17, .03), (.05, .05, .05), 6, 4)
        m.ball("LampWarm", c + V(0, 0, .04), (.10, .10, .10), 8, 6)
    m.box("SignBoard", (0, 7.15, 0), (5.4, .62, .10), None, .02)
    f, b = Frame(V(0, 0, .05), V(-1, 0, 0), V(0, 0, 1)), Frame(V(0, 0, -.05), V(1, 0, 0), V(0, 0, -1))
    for fr in (f, b):
        m.text("BulbRed", fr, "MULBERRY STREET", 0, 7.15, .36, .04, fit=5.0)
    m.box("Iron", (0, 6.92, 0), (5.2, .05, .05))
    for x in (-2.4, -1.2, 0, 1.2, 2.4):
        m.bar("Iron", V(x, 6.1, 0), V(x, 7.4, 0), .03)
    return [m]


def manhole():
    m = Mesh("Manhole")
    m.lathe("Iron", (0, 0, 0), [(.42, 0), (.42, .012), (.37, .014), (.36, .010)], segments=24)
    for k in range(9):
        for j in range(9):
            x, z = (k - 4) * .075, (j - 4) * .075
            if x * x + z * z < .105:
                m.box("Iron", (x, .012, z), (.045, .010, .045))
    return [m]


# ------------------------------------------------------------------------------ elevated railway
def viaduct():
    """One riveted span of the El, running along x and centred on the origin."""
    m, far = Mesh("El viaduct_LOD0"), Mesh("El viaduct_LOD1")
    half = BAY / 2
    for s in (-1, 1):
        z = s * 3.35
        # Lattice column at the start of the bay. The next section supplies the far end.
        x = -half
        for dx in (-.19, .19):
            m.box("Iron", (x + dx, DECK / 2 - .2, z), (.05, DECK - .4, .34))
        for k in range(13):
            y = .5 + k * .36
            m.bar("Iron", V(x - .19, y, z + .17), V(x + .19, y + .36, z + .17), .045, .015)
            m.bar("Iron", V(x - .19, y + .36, z - .17), V(x + .19, y, z - .17), .045, .015)
        m.box("Iron", (x, .22, z), (.66, .44, .62), None, .05)
        for d in (-1, 1):                   # curved knee braces
            m.pipe("Iron", [V(x + d * .2, DECK - 1.9, z), V(x + d * .45, DECK - 1.15, z), V(x + d * 1.0, DECK - .65, z), V(x + d * 1.8, DECK - .42, z)], .06, 6)
        # Plate girder with stiffeners and rivets.
        m.box("Iron", (0, DECK - .02, z), (BAY, .86, .06))
        for y in (DECK - .44, DECK + .41):
            m.box("Iron", (0, y, z), (BAY, .05, .34))
        for k in range(14):
            m.box("Iron", (-half + BAY * (k + .5) / 14, DECK - .02, z), (.05, .80, .20))
        for k in range(44):
            for y in (DECK - .34, DECK + .31):
                m.box("Iron", (-half + BAY * (k + .5) / 44, y, z + s * .04), (.035, .035, .03))
        # Walkway railing.
        m.box("TimberDark", (0, DECK + .50, s * 3.95), (BAY, .05, .85))
        for k in range(9):
            m.bar("Iron", V(-half + BAY * k / 8.0001, DECK + .5, s * 4.35), V(-half + BAY * k / 8.0001, DECK + 1.5, s * 4.35), .04)
            m.bar("Iron", V(-half + BAY * k / 8.0001, DECK + .1, z), V(-half + BAY * k / 8.0001, DECK + .46, s * 4.3), .05)
        for y in (1.0, 1.5):
            m.bar("Iron", V(-half, DECK + y, s * 4.35), V(half, DECK + y, s * 4.35), .035)
        for dz in (-.72, .72):
            m.box("Chrome", (0, DECK + .66, s * 1.75 + dz), (BAY, .13, .07))
        m.box("Iron", (0, DECK + .72, s * 1.75 + s * 1.15), (BAY, .10, .09))
        far.box("Iron", (x, DECK / 2, z), (.42, DECK, .36))
        far.box("Iron", (0, DECK, z), (BAY, .86, .3))
        far.box("TimberDark", (0, DECK + .50, s * 3.95), (BAY, .05, .85))
        far.box("Iron", (0, DECK + 1.5, s * 4.35), (BAY, .05, .05))
        far.box("Chrome", (0, DECK + .66, s * 1.75), (BAY, .12, 1.5))
    m.box("Iron", (-half, DECK - .10, 0), (.30, .70, 6.7))
    far.box("Iron", (-half, DECK - .10, 0), (.30, .70, 6.7))
    for k in range(26):                     # open ties let light fall through to the street
        m.box("TimberDark", (-half + BAY * (k + .5) / 26, DECK + .52, 0), (.24, .15, 6.9))
    for k in range(13):
        far.box("TimberDark", (-half + BAY * (k + .5) / 13, DECK + .52, 0), (.48, .15, 6.9))
    for k in range(4):
        m.bar("Iron", V(-half + BAY * k / 4, DECK + .2, -3.3), V(-half + BAY * (k + 1) / 4, DECK + .2, 3.3), .08)
        m.bar("Iron", V(-half + BAY * k / 4, DECK + .2, 3.3), V(-half + BAY * (k + 1) / 4, DECK + .2, -3.3), .08)
    return [m, far]


def station():
    """Side platform with canopy and a covered stair to the sidewalk, on the +z edge of the viaduct."""
    m = Mesh("El station")
    y, z0, z1, half = DECK + 1.45, 3.35, 7.3, 13.0
    m.box("TimberDark", (0, y - .07, (z0 + z1) / 2), (half * 2, .14, z1 - z0))
    m.box("GoodsAmber", (0, y + .003, z0 + .14), (half * 2, .012, .14))
    for k in range(7):
        x = -half + 1 + k * (half * 2 - 2) / 6
        m.box("Iron", (x, (y - .1) / 2, z1 - .5), (.24, y - .1, .24))
        m.bar("Iron", V(x, y - .9, z1 - .5), V(x, y - .12, z0 + .4), .10)
        m.lathe("TrainGreen", (x, y, z1 - .55), [(.09, 0), (.06, .15), (.05, 2.6), (.10, 2.8)], segments=10)
        for d in (-1, 1):
            m.pipe("TrainGreen", [V(x, y + 2.0, z1 - .55), V(x + d * .25, y + 2.5, z1 - .55), V(x + d * .8, y + 2.82, z1 - .55)], .03, 6)
        m.bar("TrainGreen", V(x, y + 2.75, z1 - .4), V(x, y + 3.05, z0 + .2), .08)
        m.pipe("Iron", [V(x + 1.4, y + 2.9, z0 + 1.6), V(x + 1.4, y + 2.45, z0 + 1.6)], .012, 6)
        m.lathe("LampWarm", (x + 1.4, y + 2.30, z0 + 1.6), [(.05, 0), (.10, .07), (.04, .15)], segments=10)
        m.lathe("Iron", (x + 1.4, y + 2.43, z0 + 1.6), [(.20, 0), (.05, .08)], segments=12)
    m.face("Roofing", [V(-half, y + 2.82, z1 + .2), V(half, y + 2.82, z1 + .2), V(half, y + 3.12, z0 + .05), V(-half, y + 3.12, z0 + .05)], (0, 1, 0))
    m.face("TrainGreen", [V(-half, y + 2.79, z1 + .2), V(half, y + 2.79, z1 + .2), V(half, y + 3.09, z0 + .05), V(-half, y + 3.09, z0 + .05)], (0, -1, 0))
    for z, h in ((z1 + .2, 2.80), (z0 + .05, 3.10)):    # scalloped valance
        for k in range(70):
            a = -half + k * half / 35
            w = half / 35
            for o in (1, -1):
                m.face("TrainGreen", [V(a, y + h + .05, z), V(a + w, y + h + .05, z), V(a + w, y + h - .12, z), V(a + w / 2, y + h - .20, z), V(a, y + h - .12, z)], (0, 0, o))
    for k in range(29):
        m.bar("Iron", V(-half + k, y, z1), V(-half + k, y + 1.1, z1), .03)
    for h in (.55, 1.1):
        m.bar("Iron", V(-half, y + h, z1), V(half, y + h, z1), .04)
    f = Frame(V(0, 0, z0 + 2.9), V(1, 0, 0), V(0, 0, -1))
    m.fbox("SignBoard", f, 0, y + 2.1, 0, (3.2, .44, .06), .01)
    m.text("LinenWhite", f, "MULBERRY ST", 0, y + 2.1, .24, .008, .032, fit=2.9)
    n, run = 32, .22                        # stair runs down along the platform edge
    for k in range(n):
        h = y * (1 - (k + 1) / n)
        m.box("Iron", (half + .15 + k * run, h + .02, z1 - .65), (.25, .04, 1.2))
    for s in (z1 - 1.25, z1 - .05):
        m.bar("Iron", V(half, y - .1, s), V(half + n * run, .0, s), .05, .22)
        m.bar("Iron", V(half, y + .95, s), V(half + n * run, 1.0, s), .05)
        for k in range(0, n, 3):
            h = y * (1 - (k + 1) / n)
            m.bar("Iron", V(half + .15 + k * run, h, s), V(half + .15 + k * run, h + .97, s), .03)
    return [m]


def span_wire():
    """Streetcar catenary: two kerb poles and the contact wire for one half block along x."""
    m = Mesh("Trolley wire")
    for s in (-1, 1):
        m.lathe("Iron", (0, 0, s * 5.8), [(.13, 0), (.13, .3), (.08, .4), (.06, 6.2), (.09, 6.25), (.02, 6.4)], segments=10)
    m.pipe("Iron", [V(0, 6.0 - .35 * math.sin(math.pi * i / 10), -5.8 + 11.6 * i / 10) for i in range(11)], .012, 5)
    for z in (-1.6, 1.6):
        m.pipe("Iron", [V(-11 + 22 * i / 8, 5.62, z) for i in range(9)], .010, 5)
    return [m]


# ------------------------------------------------------------------------------ paving and water
def outline_pad(w, d, r, steps=6):
    pts = []
    for cx, cz, a0 in ((w / 2 - r, d / 2 - r, 0), (-w / 2 + r, d / 2 - r, 90), (-w / 2 + r, -d / 2 + r, 180), (w / 2 - r, -d / 2 + r, 270)):
        for i in range(steps + 1):
            a = math.radians(a0 + 90 * i / steps)
            pts.append((cx + math.cos(a) * r, cz + math.sin(a) * r))
    return pts


def pad():
    """Sidewalk slab for one block with rounded corners and a granite kerb."""
    m = Mesh("Sidewalk block")
    w, d = BLOCK
    outer, lip, inner = outline_pad(w, d, 2.2), outline_pad(w - .05, d - .05, 2.18), outline_pad(w - .36, d - .36, 2.0)
    n = len(outer)
    for i in range(n):
        j = (i + 1) % n
        out = V(outer[i][0] + outer[j][0], 0, outer[i][1] + outer[j][1])
        q = lambda ringed, y: [V(ringed[i][0], y, ringed[i][1]), V(ringed[j][0], y, ringed[j][1])]
        a, b, c, e = q(outer, -.10), q(outer, KERB - .03), q(lip, KERB), q(inner, KERB)
        m.face("Limestone", [a[0], a[1], b[1], b[0]], out)
        m.face("Limestone", [b[0], b[1], c[1], c[0]], out + V(0, 20, 0))
        m.face("Limestone", [c[0], c[1], e[1], e[0]], (0, 1, 0))
    m.face("Sidewalk", [V(x, KERB, z) for x, z in inner], (0, 1, 0))
    return [m]


def rails():
    """Streetcar track for one 44 m block: two pairs of grooved rail set flush in the stone."""
    m = Mesh("Street rails")
    for c in (-1.6, 1.6):
        for g in (-.72, .72):
            m.box("Chrome", (0, .004, c + g - .035), (44, .012, .05), None, 0, "-y")
            m.box("Rubber", (0, .001, c + g + .02), (44, .012, .05), None, 0, "-y")
    return [m]


def crossing():
    """Worn painted crossing. One quad per bar so it lies flat over the stones."""
    m = Mesh("Crosswalk")
    for k in range(11):
        z = -4.7 + k * .94
        m.box("RoadPaint", (0, .004, z), (2.4, .008, .48), None, 0, "-y")
    return [m]


def bridge():
    """Suspension bridge that closes the river view. Spans along x."""
    m = Mesh("Suspension bridge")
    tower, deck, span = 84.0, 34.0, 210.0
    for s in (-1, 1):
        x = s * span
        for z in (-9, 9):
            m.box("Limestone", (x, 8, z), (12, 22, 9), None, .6)
            m.box("Iron", (x, tower / 2 + 8, z), (5, tower, 3.4))
            m.ball("TailLamp", (x, tower + 10, z), (1.2, 1.6, 1.2), 8, 6)
        for y in (deck - 6, deck + 14, tower - 14, tower + 4):
            m.box("Iron", (x, y, 0), (4.4, 3.2, 18))
        for y in (deck + 16, deck + 30):
            for a in (-1, 1):
                m.bar("Iron", V(x, y, -8 * a), V(x, y + 14, 8 * a), 1.2)
    m.box("Iron", (0, deck, 0), (920, 3.4, 18))
    m.box("Roofing", (0, deck + 1.75, 0), (920, .2, 17))
    for z in (-9, 9):
        for k in range(64):                 # deck truss
            x = -460 + k * 920 / 64
            m.bar("Iron", V(x, deck + 1, z), V(x + 920 / 64, deck + 7, z) if k % 2 else V(x + 920 / 64, deck + 7, z), .5)
        m.box("Iron", (0, deck + 7, z), (920, .7, .7))

        def cable(x):
            if abs(x) <= span:
                return deck + 10 + (tower + 4 - deck - 10) * (x / span) ** 2
            return tower + 4 - (tower + 4 - deck - 4) * (abs(x) - span) / 250
        xs = [-460 + 920 * i / 92 for i in range(93)]
        m.pipe("Iron", [V(x, cable(x), z) for x in xs], .7, 6)
        for i, x in enumerate(xs):
            if cable(x) > deck + 9:
                m.bar("Iron", V(x, deck + 2, z), V(x, cable(x), z), .22)
            if i % 2:
                m.ball("LampWarm", (x, cable(x) + 1.0, z), (1.0, 1.0, 1.0), 6, 4)
            elif abs(x) < 450:
                m.ball("LampWarm", (x, deck + 9.5, z), (.8, .8, .8), 6, 4)
    return [m]


PROPS = {"Street lamp": lamp, "Traffic light": signal, "Hydrant": hydrant, "Mailbox": mailbox, "Ash can": trash, "Telephone pole": phone_pole, "Crates": crates,
         "Cover crates": cover_crate, "Barrels": barrels, "Fruit stand": fruit_stand, "Newsstand": newsstand, "Bench": bench, "Cafe table": cafe_table, "Barber pole": barber_pole,
         "Police barricade": barricade, "Flower cart": flower_cart, "Street tree": tree, "Festoon arch": festoon, "Manhole": manhole, "El viaduct": viaduct, "El station": station,
         "Trolley wire": span_wire, "Sidewalk block": pad, "Street rails": rails, "Crosswalk": crossing, "Suspension bridge": bridge}

# A contact sheet groups props so a whole family can be judged in one render.
SHEETS = {"small": ["Hydrant", "Mailbox", "Ash can", "Crates", "Cover crates", "Barrels", "Bench", "Cafe table", "Police barricade"],
          "tall": ["Street lamp", "Traffic light", "Telephone pole", "Street tree", "Newsstand", "Fruit stand", "Flower cart", "Barber pole"]}


if __name__ == "__main__":
    job, *rest = sys.argv[sys.argv.index("--") + 1:]
    if job == "review":
        clear()
        if rest[0] in SHEETS:
            gap = 1.9 if rest[0] == "small" else 2.9
            names = SHEETS[rest[0]]
            for i, n in enumerate(names):
                ob = PROPS[n]()[0].build()
                ob.location.x = -((len(names) - 1) / 2 - i) * gap
            review(rest[1], (0, 2.2 if rest[0] == "small" else 3.2, 17 if rest[0] == "small" else 25), (0, .6 if rest[0] == "small" else 3.2, 0), 36, (1800, 560 if rest[0] == "small" else 800), 64)
        else:
            lod = int(rest[2]) if len(rest) > 2 else 0
            parts = PROPS[rest[0]]()
            parts[min(lod, len(parts) - 1)].build()
            eye, at, lens = {"Festoon arch": ((4, 1.7, 13), (0, 3.6, 0), 32), "El viaduct": ((14, 1.7, 13), (0, 4, 0), 30), "El station": ((8, 12, -16), (2, 6, 4), 28),
                             "Suspension bridge": ((-330, 20, 420), (0, 45, 0), 32), "Sidewalk block": ((24, 5, 32), (14, 0, 20), 40)}.get(rest[0], ((3, 2, 5), (0, .8, 0), 45))
            review(rest[1], eye, at, lens, (1200, 760), 48)
    else:
        for name in rest or PROPS:
            clear()
            export(name, PROPS[name](), "Props")
