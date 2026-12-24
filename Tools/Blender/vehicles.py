"""1931 rolling stock: sedans, taxi, police car, coupe, delivery truck, ambulance, streetcar, elevated train and a biplane.

    blender -b --factory-startup --python Tools/Blender/vehicles.py -- export [names...]
    blender -b --factory-startup --python Tools/Blender/vehicles.py -- review "Sedan" out.jpg

Cars face +z with the origin on the road between the axles. Wheels are separate objects named Wheel FL/FR/RL/RR
with their pivot at the hub, so the traffic system can spin and steer them.
The cars of the families live in family_cars.py: names that start with "Family" are passed on to it.
"""
import math
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *

HALF_TRACK, WHEEL_R = .74, .375
AXLE_F, AXLE_R = 1.58, -1.42


def ring(points, z):
    """Mirror a half outline (x >= 0, bottom to top) into a closed body section at depth z."""
    left = [(-x, y) for x, y in reversed(points)]
    return [V(x, y, z) for x, y in points + left]


def ease(stations, z):
    """Smooth interpolation through (z, value) pairs, used for the coachwork lines."""
    for (z0, a), (z1, b) in zip(stations, stations[1:]):
        if z0 <= z <= z1:
            t = (z - z0) / (z1 - z0 + 1e-9)
            t = t * t * (3 - 2 * t)
            return a + (b - a) * t
    return stations[0][1] if z < stations[0][0] else stations[-1][1]


def wheel(name, side):
    """Wire wheel with a whitewall tyre, hub cap and brake drum. Axle along x, outer face towards 'side'."""
    m = Mesh(name)
    r = WHEEL_R
    ax = (1, 0, 0)
    tyre = [(r - .105, -.072), (r - .05, -.088), (r - .012, -.07), (r, -.035), (r, .035), (r - .012, .07), (r - .05, .088), (r - .105, .072)]
    m.lathe("Rubber", (0, 0, 0), tyre, ax, 36, (False, False))
    for s in (-1, 1):
        m.lathe("Whitewall", (s * .0855, 0, 0), [(r - .098, 0), (r - .075, s * .006), (r - .048, s * .004)], ax, 36, (False, False))
    m.lathe("Chrome", (0, 0, 0), [(r - .1, -.07), (r - .13, -.06), (r - .14, 0), (r - .13, .06), (r - .1, .07)], ax, 36, (False, False))
    m.lathe("Iron", (-side * .04, 0, 0), [(.0, 0), (.15, 0), (.15, side * .05), (0, side * .05)], ax, 20)
    for i in range(24):                                 # crossed spokes
        a = 2 * math.pi * i / 24
        b = a + (.32 if i % 2 else -.32)
        m.bar("Chrome", V(side * (.07 if i % 4 < 2 else .015), math.sin(b) * .05, math.cos(b) * .05), V(0, math.sin(a) * (r - .135), math.cos(a) * (r - .135)), .0075)
    m.lathe("Chrome", (side * .02, 0, 0), [(.06, 0), (.072, side * .05), (.07, side * .075), (.045, side * .098), (.01, side * .105)], ax, 20)
    return m


def fender(m, paint, side, zc, front):
    """Clamshell mudguard: a crowned strip swept over the wheel and into the running board."""
    x0, x1 = side * .575, side * .925
    if front:
        path = [(-.86, .33), (-.70, .40), (-.52, .56), (-.34, .74), (-.12, .86), (.10, .885), (.30, .83), (.46, .70), (.55, .54), (.575, .42)]
    else:
        path = [(.80, .33), (.66, .40), (.50, .56), (.33, .735), (.12, .85), (-.10, .875), (-.31, .81), (-.47, .67), (-.565, .50), (-.60, .38)]
    rings = []
    for i, (dz, y) in enumerate(path):
        t = i / (len(path) - 1)
        crown = .055 * math.sin(math.pi * min(1, .15 + t * .9))
        lip = .045 + .05 * math.sin(math.pi * t)
        z = zc + dz
        outer = [(x0, 0), (x0 + (x1 - x0) * .25, crown * .8), (x0 + (x1 - x0) * .55, crown), (x0 + (x1 - x0) * .82, crown * .55),
                 (x1, -lip * .35), (x1 + side * .012, -lip)]
        inner = [(x1 - side * .012, -lip + .006), (x1 - side * .03, -lip * .35 - .02), (x0 + (x1 - x0) * .55, crown - .03), (x0, -.028)]
        rings.append([V(x, y + dy, z) for x, dy in outer + inner])
    m.loft(paint, rings)


def lamp(m, x, y, z, r=.135, material="Headlamp"):
    """Drum headlight with a bright lens."""
    m.lathe("Chrome", (x, y, z), [(.02, -.2), (r * .55, -.17), (r * .9, -.08), (r, 0), (r * 1.06, .02), (r * 1.04, .035), (r * .94, .035)], (0, 0, 1), 22, (True, False))
    m.lathe(material, (x, y, z), [(r * .94, .03), (r * .6, .05), (.01, .06)], (0, 0, 1), 22, (False, True))


def car(name, style="sedan", two_tone=None):
    """One separate-fender motor car. style: sedan, coupe, taxi, police, truck or ambulance."""
    m = Mesh("Body")
    paint, upper = "Lacquer", two_tone or "Lacquer"
    commercial = style in ("truck", "ambulance")
    tail = {"coupe": -1.72, "truck": -.05, "ambulance": -2.18}.get(style, -2.02)
    roof_z = {"coupe": (-.95, .42), "truck": (-.02, .62), "ambulance": (-2.12, .62)}.get(style, (-1.62, .52))
    cowl, nose = .92, 2.02

    # Lower coachwork from tail to radiator: half widths and shoulder heights.
    wide = [(tail, .50), (tail + .25, .655), (-.9, .735), (.2, .74), (cowl, .62), (1.5, .455), (nose, .375)]
    if commercial:
        wide = [(tail, .74), (.2, .74), (cowl, .62), (1.5, .455), (nose, .375)]
    belt = [(tail, .98), (-1.4, 1.085), (.2, 1.10), (cowl, 1.10), (1.5, 1.065), (nose, 1.045)]
    if style == "coupe":
        belt = [(tail, .74), (-1.45, .93), (-1.0, 1.05), (.2, 1.10), (cowl, 1.10), (1.5, 1.065), (nose, 1.045)]
    rings = []
    steps = 34
    for i in range(steps + 1):
        z = tail + (nose - tail) * i / steps
        w, h = ease(wide, z), ease(belt, z)
        hood = max(0, min(1, (z - cowl) / .12))
        flat = .52
        top_w = w * (1 - .10 * (1 - hood) - .22 * hood)
        dome = .05 + .045 * hood
        sec = [(w * .93, flat - .06), (w, flat + .04), (w * 1.0, flat + .25), (w * .995, h - .09), (w * .965, h - .03),
               (top_w * .80, h + dome * .55), (top_w * .45, h + dome * .9), (top_w * .02, h + dome)]
        rings.append(ring(sec, z))
    m.loft(paint, rings)
    for s in (-1, 1):                                   # waistline moulding and hood louvres
        pts = [V(s * (ease(wide, z) + .008), ease(belt, z) - .085, z) for z in (tail + .2 + (nose - .06 - tail - .2) * k / 18 for k in range(19))]
        m.pipe("Chrome" if not commercial else paint, pts, .011, 6)
        for k in range(13):
            z = 1.08 + k * .064
            m.box(paint, (s * (ease(wide, z) + .006), .80, z), (.022, .30, .030), turn("y", -s * 13), .008)
        m.bar("Iron", V(s * .47, .40, -2.1), V(s * .42, .40, 2.2), .07, .12)      # chassis rail
        m.box("Iron", (s * .80, .335, .02), (.30, .045, 1.62), None, .012)        # running board
        m.box("Rubber", (s * .80, .362, .02), (.26, .012, 1.56))
        m.box("Chrome", (s * .953, .345, .02), (.012, .03, 1.6))
        m.box(paint, (s * .66, .44, .05), (.02, .2, 1.7), turn("z", s * 14))
        fender(m, paint, s, AXLE_F, True)
        fender(m, paint, s, AXLE_R, False)
    m.pipe("Chrome", [V(0, ease(belt, z) + .098, z) for z in (cowl + .04, 1.3, 1.6, nose - .02)], .009, 6)

    # Greenhouse: windscreen rake, drop windows and a padded roof.
    zr, zf = roof_z
    base_y, head_y = 1.085, 1.70 if not commercial else 1.84
    wb = lambda z: ease(wide, z) * .965
    rear_round = style in ("sedan", "taxi", "police", "coupe")
    glass_top = head_y - .10
    for s in (-1, 1):
        posts = {"sedan": [(-1.55, -.98), (-.90, -.13), (-.05, .60)], "taxi": [(-1.55, -.98), (-.90, -.13), (-.05, .60)],
                 "police": [(-1.55, -.98), (-.90, -.13), (-.05, .60)], "coupe": [(-.42, .60)], "truck": [(.06, .60)], "ambulance": [(-.12, .60)]}[style]
        xb = lambda z: s * (min(wb(z), .715))
        xt = lambda z: s * (min(wb(z), .715) - .075)
        tail_z, rake_z = (zr if rear_round else zr - .02), zf + .28

        def side_p(z, y):
            t = (y - base_y) / (head_y - base_y)
            lean = -.17 * t if z >= rake_z - 1e-6 else 0    # front edge follows the windscreen
            return V(xb(z) + (xt(z) - xb(z)) * t, y, z + lean)
        edge = [tail_z] + [v for p in posts for v in p] + [zf + .30 - .02]
        for a, b in zip(edge[0::2], edge[1::2]):     # pillars and quarter panels
            k = max(1, int((b - a) / .12))
            for j in range(k):
                q0, q1 = a + (b - a) * j / k, a + (b - a) * (j + 1) / k
                m.face(upper, [side_p(q0, base_y - .03), side_p(q1, base_y - .03), side_p(q1, head_y), side_p(q0, head_y)], V(s, 0, 0))
        for a, b in posts:
            m.face("CarGlass", [side_p(a, base_y + .05) - V(s * .02, 0, 0), side_p(b, base_y + .05) - V(s * .02, 0, 0),
                                side_p(b, glass_top) - V(s * .02, 0, 0), side_p(a, glass_top) - V(s * .02, 0, 0)], V(s, 0, 0))
            for y0, y1 in ((base_y - .03, base_y + .05), (glass_top, head_y)):
                m.face(upper, [side_p(a, y0), side_p(b, y0), side_p(b, y1), side_p(a, y1)], V(s, 0, 0))
            loop = [side_p(a, base_y + .05), side_p(b, base_y + .05), side_p(b, glass_top), side_p(a, glass_top), side_p(a, base_y + .05)]
            m.pipe("Chrome", loop, .009, 5)
            if b - a > .4:
                m.box("Chrome", side_p(a + .10, base_y - .10) + V(s * .03, 0, 0), (.02, .02, .10))
            for z in (a - .035, b + .035):           # door shut lines
                if -1.1 < z < .66:
                    m.box("Iron", (s * (ease(wide, z) + .001), .78, z), (.006, .56, .008))
    # Windscreen, set upright in two lights.
    wx, zt, zb = .62, zf + .10, zf + .26
    n_out = V(0, .16, 1)
    m.face("CarGlass", [V(-wx, base_y + .06, zb), V(wx, base_y + .06, zb), V(wx - .05, glass_top, zt), V(-wx + .05, glass_top, zt)], n_out)
    frame = [V(-wx, base_y + .03, zb), V(wx, base_y + .03, zb), V(wx - .05, glass_top + .02, zt), V(-wx + .05, glass_top + .02, zt), V(-wx, base_y + .03, zb)]
    m.pipe("Chrome", frame, .016, 6)
    m.bar("Chrome", V(0, base_y + .04, zb), V(0, glass_top + .02, zt), .018)
    m.face(upper, [V(-.655, glass_top + .02, zt + .01), V(.655, glass_top + .02, zt + .01), V(.64, head_y + .01, zt + .02), V(-.64, head_y + .01, zt + .02)], n_out)
    for s in (-1, 1):
        m.bar(upper, V(s * .672, base_y - .03, zf + .275), V(s * .622, head_y, zf + .115), .05, .045)
    # Back panel with a small oval-cornered light.
    if rear_round:
        for i in range(10):
            a0, a1 = math.pi * i / 10, math.pi * (i + 1) / 10
            pt = lambda a, y, k: V(math.cos(a) * (min(wb(zr), .70) - .075 * (y - base_y) / (head_y - base_y)), y, zr - math.sin(a) * (.31 - .05 * k))
            m.face(upper, [pt(a0, base_y - .05, 0), pt(a1, base_y - .05, 0), pt(a1, head_y, 1), pt(a0, head_y, 1)], V(0, 0, -1))
        m.box("CarGlass", (0, 1.42, zr - .298), (.46, .2, .03), turn("x", 4), .03)
    # Roof: crowned skin with a drip rail and visor.
    rf = []
    z_end = zf + .165
    for i in range(19):
        t = i / 18
        z = (zr - (.29 if rear_round else .02)) + (z_end - zr + (.29 if rear_round else .02)) * t
        if rear_round:
            d = max(0, (zr - z) / .31)
            w = .665 * math.sqrt(max(.015, 1 - d * d))
        else:
            w = .69 if commercial else .665
        rise = .165 * max(.10, 1 - abs(2 * t - .96) ** 3.2)
        sec = [(w * .9, head_y - .02), (w * .985, head_y - .012), (w * .99, head_y + .012), (w * .955, head_y + .02 + rise * .30), (w * .86, head_y + .02 + rise * .60),
               (w * .66, head_y + .02 + rise * .85), (w * .36, head_y + .02 + rise * .97), (w * .02, head_y + .02 + rise)]
        rf.append(ring(sec, z))
    m.loft("Fabric" if style in ("sedan", "coupe", "police") else upper, rf)
    # Cabin: seats, wheel and dash are visible through the glass.
    m.box("Leather", (0, .86, -.02), (1.2, .2, .48), None, .05)
    m.box("Leather", (0, 1.13, -.30), (1.2, .5, .14), turn("x", -10), .05)
    if style in ("sedan", "taxi", "police"):
        m.box("Leather", (0, .86, -1.18), (1.2, .2, .48), None, .05)
        m.box("Leather", (0, 1.13, -1.46), (1.2, .5, .14), turn("x", -10), .05)
    hub = V(-.34, 1.17, .42)
    ring_pts = [hub + turn("x", 62) @ V(math.cos(a) * .19, 0, math.sin(a) * .19) for a in (2 * math.pi * k / 18 for k in range(19))]
    m.pipe("Rubber", ring_pts, .014, 6)
    m.bar("Iron", hub, V(-.34, .9, .72), .03)

    # Radiator shell, grille, headlamps, horns and bumpers.
    shell_half = [(.30, .50), (.335, .60), (.345, .84), (.33, 1.02), (.25, 1.12), (.12, 1.165), (.01, 1.18)]
    m.loft("Chrome", [ring(shell_half, nose - .06), ring(shell_half, nose + .05), ring([(x * .93, .5 + (y - .5) * .95 + .008) for x, y in shell_half], nose + .075)])
    for k in range(-9, 10):
        x = k * .031
        top = 1.115 - abs(k) ** 2.2 * .0012
        m.box("Chrome", (x, (.53 + top) / 2, nose + .082), (.010, top - .53, .022))
    m.box("Iron", (0, .80, nose + .078), (.58, .54, .008))
    m.lathe("Chrome", (0, 1.18, nose), [(.035, 0), (.04, .02), (.02, .05), (.012, .10)], segments=12)
    m.box("Chrome", (0, 1.305, nose - .02), (.010, .06, .13), None, .004)
    m.bar("Chrome", V(-.62, .86, nose - .06), V(.62, .86, nose - .06), .028)
    for s in (-1, 1):
        lamp(m, s * .50, .935, nose + .02)
        m.lathe("Chrome", (s * .70, .905, AXLE_F + .06), [(.02, -.1), (.04, -.05), (.045, 0)], (0, 0, 1), 12)
        m.lathe("Headlamp", (s * .70, .905, AXLE_F + .06), [(.042, 0), (.005, .015)], (0, 0, 1), 12)
        m.lathe("Chrome", (s * .29, .74, nose + .02), [(.018, 0), (.022, .12), (.06, .20), (.064, .205)], (0, 0, 1), 14, (True, False))
        tz = -2.03 if not commercial else -2.2
        m.lathe("Chrome", (s * .70, .72, tz), [(.02, .1), (.05, .05), (.055, 0)], (0, 0, 1), 14)
        m.lathe("TailLamp", (s * .70, .72, tz), [(.052, 0), (.03, -.015), (.004, -.02)], (0, 0, 1), 14)
        for z0, d in ((nose + .28, 1), (-2.30 if not commercial else -2.42, -1)):   # double-bar bumpers
            m.bar("Iron", V(s * .42, .42, z0 - d * .32), V(s * .42, .44, z0 - d * .02), .05, .03)
    for z0, d in ((nose + .28, 1), (-2.30 if not commercial else -2.42, -1)):
        for y in (.40, .49):
            m.pipe("Chrome", [V(x, y, z0 - d * (abs(x) / .86) ** 3 * .14) for x in (-.86, -.7, -.45, 0, .45, .7, .86)], .024, 8, .5)
        m.box("Plate", (0, .60 if d < 0 else .40, z0 + d * .035), (.34, .13, .012))
        m.text("Gilt", Frame(V(0, 0, z0 + d * .042), V(-d, 0, 0), V(0, 0, d)), {"police": "PD 119", "taxi": "O 44-18"}.get(style, "7N 8421"), 0, .60 if d < 0 else .40, .075, .004, fit=.28)
    m.tube("Iron", (.38, .30, -1.2), (.38, .30, -2.28), .028)

    if style in ("sedan", "taxi", "police", "coupe"):   # rear spare in a drum
        m.lathe("Rubber", (0, .86, tail - .07), [(.22, -.075), (.32, -.085), (.35, -.04), (.35, .04), (.32, .085)], (0, 0, 1), 30)
        m.lathe("Whitewall", (0, .86, tail - .156), [(.315, 0), (.24, -.006), (.22, 0)], (0, 0, 1), 30, (False, False))
        m.lathe(paint, (0, .86, tail - .15), [(.22, 0), (.17, -.03), (.02, -.045)], (0, 0, 1), 26)
        m.lathe("Chrome", (0, .86, tail - .19), [(.07, .01), (.06, -.012), (.01, -.02)], (0, 0, 1), 16)
    if style == "taxi":
        m.box("SignBoard", (0, 1.90, .22), (.52, .14, .12), None, .02)
        m.text("NeonAmber", Frame(V(0, 0, .282), V(-1, 0, 0), V(0, 0, 1)), "TAXI", 0, 1.90, .085, .006)
        for s in (-1, 1):                               # chequered band
            for k in range(26):
                z = -1.62 + k * .085
                for r in range(2):
                    if (k + r) % 2:
                        m.quad("Lacquer2", V(s * (ease(wide, z) + .010), .93 + r * .042, z), V(0, 0, .085), V(0, .042, 0), V(s, 0, 0))
    if style == "police":
        for s in (-1, 1):
            m.text("Gilt", Frame(V(s * .742, 0, -.5), V(0, 0, s), V(s, 0, 0)), "POLICE", 0, .76, .17, .006, fit=.95)
        m.lathe("Chrome", (0, 1.84, .20), [(.07, 0), (.075, .05)], segments=14)
        m.ball("LampPolice", (0, 1.93, .20), (.14, .15, .14), 12, 8)
    if style == "truck":
        bed0, bed1 = -2.42, -.12
        c, l = (bed0 + bed1) / 2, bed1 - bed0
        m.box("Timber", (0, .80, c), (1.78, .10, l), None, .015)
        for s in (-1, 1):
            for k in range(4):
                m.box("Timber", (s * .87, .98 + k * .19, c), (.035, .15, l - .04), None, .008)
            for k in range(5):
                m.box("Iron", (s * .895, 1.22, bed0 + .12 + k * (l - .24) / 4), (.03, .86, .07))
        for k in range(4):
            m.box("Timber", (0, .98 + k * .19, bed0 + .03), (1.72, .15, .035), None, .008)
            m.box("Timber", (0, .98 + k * .19, bed1 - .03), (1.72, .15, .035), None, .008)
        hoops = []
        for k in range(9):                              # canvas tilt over hoops
            z = bed0 + .04 + (l - .08) * k / 8
            sag = .02 * (k % 2)
            hoops.append(ring([(.86, 1.55), (.87, 1.95 - sag), (.80, 2.18 - sag), (.60, 2.30 - sag), (.3, 2.36 - sag), (.01, 2.38 - sag)], z))
        m.loft("Tarpaulin", hoops)
    if style == "ambulance":
        for s in (-1, 1):
            m.text("LinenRed", Frame(V(s * .662, 0, -1.2), V(0, 0, s), V(s, 0, 0)), "AMBULANCE", 0, 1.67, .13, .008, fit=1.3)
            f = Frame(V(s * .694, 0, -1.2), V(0, 0, s), V(s, 0, 0))
            for size in ((.10, .34, .012), (.34, .10, .012)):
                m.fbox("LinenRed", f, 0, 1.33, .003, size)
        m.box(upper, (0, 1.42, tail - .005), (1.30, .86, .04), None, .02)
        m.box("Iron", (0, 1.2, tail - .028), (.012, 1.1, .01))
        for s in (-1, 1):
            m.box("CarGlass", (s * .33, 1.50, tail - .03), (.4, .36, .02), None, .006)
        m.lathe("Chrome", (0, 1.98, .26), [(.06, 0), (.065, .05)], segments=14)
        m.ball("TailLamp", (0, 2.08, .26), (.13, .14, .13), 12, 8)
    parts = [m]
    for label, s, z in (("FL", -1, AXLE_F), ("FR", 1, AXLE_F), ("RL", -1, AXLE_R), ("RR", 1, AXLE_R)):
        w = wheel("Wheel " + label, s)
        w.pivot = V(s * HALF_TRACK, WHEEL_R, z)
        parts.append(w)
    return parts


def streetcar():
    """New York Railways trolley, double ended, with clerestory roof and trolley pole."""
    m = Mesh("Body")
    L, W = 11.6, 2.35
    m.box("TramRed", (0, 1.28, 0), (W, .88, L), None, .05)
    m.box("TramCream", (0, 1.80, 0), (W + .03, .16, L + .03), None, .03)
    m.box("Iron", (0, .72, 0), (W * .9, .26, L * .96))
    m.box("TramCream", (0, 2.86, 0), (W, .18, L), None, .03)
    m.box("Timber", (0, 1.0, 0), (W - .2, .06, L - .3))
    n = 9
    for s in (-1, 1):
        for k in range(n + 1):
            m.box("TramRed", (s * (W / 2 - .03), 2.32, -L / 2 + .25 + (L - .5) * k / n), (.07, .92, .12), None, .01)
        for k in range(n):
            z = -L / 2 + .25 + (L - .5) * (k + .5) / n
            m.quad("TramGlass", V(s * (W / 2 - .04), 2.32, z), V(0, 0, (L - .5) / n - .12), V(0, .9, 0), V(s, 0, 0))
            m.box("Timber", (s * .72, 1.34, z), (.7, .08, .42), None, .02)
            m.box("Timber", (s * .72, 1.62, z - .2), (.7, .5, .05), None, .015)
        m.text("Gilt", Frame(V(s * (W / 2 + .002), 0, 0), V(0, 0, s), V(s, 0, 0)), "THIRD AVENUE RAILWAY", 0, 1.34, .24, .01, fit=5.2)
        for e in (-1, 1):
            m.quad("TramGlass", V(s * .56, 2.32, e * (L / 2 - .02)), V(.86, 0, 0), V(0, .86, 0), V(0, 0, e))
            m.box("TramRed", (s * (W / 2 - .06), 2.32, e * (L / 2 - .05)), (.14, .92, .12), None, .02)
            m.lathe("Iron", (s * .62, .46, e * 3.2), [(.40, -.05), (.42, 0), (.38, .05)], (1, 0, 0), 24)
            m.lathe("Iron", (s * .62, .46, e * 2.0), [(.40, -.05), (.42, 0), (.38, .05)], (1, 0, 0), 24)
            m.box("Iron", (s * .78, .55, e * 2.6), (.1, .18, 2.2), None, .02)
    for e in (-1, 1):
        m.box("TramRed", (0, 2.32, e * (L / 2 - .05)), (.12, .92, .12), None, .02)
        lamp(m, 0, 1.42, e * (L / 2 + .04), .15) if e > 0 else m.ball("TailLamp", (0, 1.42, -L / 2 - .03), (.16, .16, .06), 12, 6)
        m.box("SignBoard", (0, 2.98, e * (L / 2 - .06)), (1.3, .26, .1), None, .02)
        m.text("LampWarm", Frame(V(0, 0, e * (L / 2)), V(-e, 0, 0), V(0, 0, e)), "BROADWAY", 0, 2.98, .15, .006, fit=1.1)
        m.box("Iron", (0, .5, e * (L / 2 - .1)), (1.9, .34, .06), turn("x", -e * 24))
    roof = [ring([(W / 2 + .04, 2.95), (W / 2, 3.04), (W / 2 - .4, 3.14), (.62, 3.18), (.60, 3.36), (.4, 3.42), (.01, 3.44)], z) for z in (-L / 2 - .1, -L / 2 + .5, 0, L / 2 - .5, L / 2 + .1)]
    m.loft("Roofing", roof)
    for k in range(6):
        m.ball("LampWarm", (0, 2.72, -4.4 + k * 1.76), (.2, .16, .2), 8, 5)
    m.lathe("Iron", (0, 3.42, -.6), [(.2, 0), (.16, .16), (.06, .24)], segments=14)
    m.bar("Iron", V(0, 3.6, -.6), V(0, 5.62, -4.6), .05)
    return [m]


def el_car(name, motor=False):
    """Manhattan Elevated gate car in weathered green."""
    m = Mesh("Body")
    L, W = 13.4, 2.6
    m.box("TrainGreen", (0, 1.5, 0), (W, .95, L - 1.6), None, .03)
    m.box("TrainGreen", (0, 3.05, 0), (W, .28, L - 1.6), None, .03)
    m.box("Iron", (0, .92, 0), (W * .86, .22, L))
    n = 12
    for s in (-1, 1):
        for k in range(n + 1):
            m.box("TrainGreen", (s * (W / 2 - .03), 2.44, -L / 2 + .84 + (L - 1.68) * k / n), (.07, .96, .16))
        for k in range(n):
            z = -L / 2 + .84 + (L - 1.68) * (k + .5) / n
            m.quad("TramGlass", V(s * (W / 2 - .05), 2.44, z), V(0, 0, (L - 1.68) / n - .16), V(0, .94, 0), V(s, 0, 0))
        m.text("Gilt", Frame(V(s * (W / 2 + .002), 0, 0), V(0, 0, s), V(s, 0, 0)), "INTERBOROUGH", 0, 3.05, .17, .008)
        for e in (-1, 1):
            m.quad("TramGlass", V(s * .72, 2.44, e * (L / 2 - .8)), V(.7, 0, 0), V(0, .9, 0), V(0, 0, e))
            m.box("TrainGreen", (s * (W / 2 - .08), 2.2, e * (L / 2 - .82)), (.16, 1.5, .08))
            m.bar("Iron", V(s * 1.2, 1.1, e * (L / 2 - .05)), V(s * 1.2, 3.1, e * (L / 2 - .05)), .05)
            for k in range(7):
                m.bar("Iron", V(s * 1.2, 1.1, e * (L / 2 - .05 - k * .11)), V(s * 1.2, 2.0, e * (L / 2 - .05 - k * .11)), .018)
            for z in (3.2, 4.8):
                m.lathe("Iron", (s * .72, .42, e * z), [(.38, -.05), (.42, 0), (.38, .05)], (1, 0, 0), 20)
    for e in (-1, 1):
        m.box("TrainGreen", (0, 2.2, e * (L / 2 - .82)), (.7, 2.2, .06))
    if motor:
        for s in (-1, 1):
            lamp(m, s * .8, 3.34, L / 2 - .5, .13)
    roof = [ring([(W / 2 + .06, 3.18), (W / 2, 3.28), (W / 2 - .5, 3.40), (.66, 3.44), (.64, 3.62), (.4, 3.7), (.01, 3.72)], z) for z in (-L / 2, -L / 2 + .7, 0, L / 2 - .7, L / 2)]
    m.loft("Roofing", roof)
    return [m]


def biplane():
    """Mail plane that crosses the evening sky."""
    m = Mesh("Body")
    fus = [(-3.4, .10, .14), (-2.4, .24, .32), (-.8, .42, .52), (.8, .50, .60), (1.9, .46, .50), (2.3, .30, .34)]
    m.loft("TrainGreen", [[V(math.cos(a) * w, math.sin(a) * h, z) for a in (2 * math.pi * k / 16 for k in range(16))] for z, w, h in fus])
    for y, z in ((-.42, .55), (1.05, .95)):
        m.box("GoodsAmber", (0, y, z), (9.6, .12, 1.4), None, .05)
    for s in (-1, 1):
        for x in (1.6, 3.8):
            for dz in (-.45, .45):
                m.bar("Iron", V(s * x, -.36, .55 + dz), V(s * x, 1.0, .95 + dz), .05)
        m.box("GoodsAmber", (s * .9, .12, -3.1), (1.6, .07, .8), None, .02)
        m.lathe("Rubber", (s * .9, -1.05, 1.1), [(.30, -.06), (.33, 0), (.30, .06)], (1, 0, 0), 16)
        m.bar("Iron", V(s * .3, -.4, 1.1), V(s * .9, -1.05, 1.1), .06)
        m.ball("TailLamp" if s < 0 else "LampPolice", (s * 4.8, 1.05, .95), (.12, .12, .12), 8, 5)
    m.box("GoodsAmber", (0, .65, -3.2), (.07, 1.1, .85), None, .02)
    p = Mesh("Propeller")
    p.box("Timber", (0, 0, 0), (.2, 2.4, .06), None, .02)
    p.pivot = V(0, 0, 2.38)
    return [m, p]


CARS = {"Sedan": ("sedan", None), "Coupe": ("coupe", None), "Taxi": ("taxi", None), "Police car": ("police", None),
        "Delivery truck": ("truck", None), "Ambulance": ("ambulance", None)}
RAIL = {"Streetcar": streetcar, "El motor car": lambda: el_car("El motor car", True), "El coach": lambda: el_car("El coach"), "Mail plane": biplane}


def make(name):
    return car(name, *CARS[name]) if name in CARS else RAIL[name]()


def place(parts):
    """Build objects and move each pivot into position without changing the mesh."""
    out = []
    for p in parts:
        ob = p.build()
        x, y, z = getattr(p, "pivot", (0, 0, 0))
        ob.location = (-x, -z, y)
        out.append(ob)
    return out


if __name__ == "__main__":
    job, *rest = sys.argv[sys.argv.index("--") + 1:]
    if rest and rest[0].startswith("Family"):           # hollow cars with doors, seats and loose parts
        import family_cars
        clear()
        family_cars.review_family(*rest) if job == "review" else family_cars.export_family(rest[0])
        for name in rest[1:] if job == "export" else ():
            clear()
            family_cars.export_family(name)
    elif job == "review":
        clear()
        place(make(rest[0]))
        big = rest[0] in RAIL
        back = rest[1].endswith("b.jpg")
        review(rest[1], (9, 4.5, 14) if big else (-3.7, 1.9, -5.2) if back else (3.9, 1.75, 5.4), (0, 1.8 if big else .85, 0), 34 if big else 42, (1200, 760), 64, (48, 215 if not back else 20), 4.5)
    else:
        for name in rest or list(CARS) + list(RAIL):
            clear()
            parts = make(name)
            place(parts)
            # The FBX keeps each wheel as a child object with its own pivot.
            export(name, list(bpy.context.scene.objects), "Vehicles")
