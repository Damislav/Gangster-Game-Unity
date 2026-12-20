"""Little Italy building kit: tenements, corner houses, the eight enterable properties and the skyline.

    blender -b --factory-startup --python Tools/Blender/buildings.py -- lots|fronts|towers [names...]
    blender -b --factory-startup --python Tools/Blender/buildings.py -- review "Tenement A" out.jpg [lod]

Add an exclamation mark to a property name to review its interior, for example "Speakeasy!".
Facades sit on z = 0 and face -z. Buildings extend to z = depth.
"""
import os
import random
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from facades import *
from interiors import furnish

LOTS = {
    "Tenement A": dict(width=7, floors=5, seed=11, style="hood", shop="SALUMERIA", way=0, tower=True),
    "Tenement B": dict(width=7, floors=4, seed=12, style="arch", shop="BARBER", way=1, blade="BAR", has_awning=False),
    "Tenement C": dict(width=7, floors=5, seed=13, style="flat", shop="PANETTERIA", way=2),
    "Tenement D": dict(width=7, floors=4, seed=14, style="key", shop="TAILOR", way=3, tower=True),
    "Tenement E": dict(width=7, floors=6, seed=15, style="arch", shop="CIGARS", way=0, blade="HOTEL", has_awning=False),
    "Corner A": dict(width=7, floors=5, seed=21, style="hood", shop="PHARMACY", way=1, corner=True, escape=False, tower=True),
    "Corner B": dict(width=7, floors=4, seed=22, style="arch", shop="CAFFE", way=0, corner=True),
    "Corner C": dict(width=7, floors=6, seed=23, style="key", shop="BANCA STABILE", way=3, corner=True, escape=False, has_awning=False, blade="BANK"),
    "Infill A": dict(width=5.7, floors=3, seed=31, style="flat", shop="LAUNDRY", way=2, cols=3),
    "Infill B": dict(width=5.7, floors=4, seed=32, style="hood", shop="MACELLERIA", way=0, cols=3),
    # Independent shops that can be extorted, robbed or burnt. Each has its own sign, so the street names the target.
    "Shop Tailor": dict(width=7, floors=5, seed=51, style="key", shop="SARTORIA CONTI", way=3, tower=True),
    "Shop Barber": dict(width=7, floors=4, seed=52, style="arch", shop="BARBIERE", way=1, blade="BARBER", has_awning=False),
    "Shop Bakery": dict(width=7, floors=4, seed=53, style="hood", shop="PANETTERIA GALLO", way=2),
    "Shop Cigars": dict(width=7, floors=5, seed=54, style="flat", shop="HAVANA CIGARS", way=0, blade="CIGARS", has_awning=False),
    "Shop Butcher": dict(width=5.7, floors=3, seed=55, style="flat", shop="MACELLERIA", way=0, cols=3),
    "Shop Pharmacy": dict(width=5.7, floors=4, seed=56, style="key", shop="FARMACIA", way=1, cols=3),
    "Shop Hardware": dict(width=5.7, floors=3, seed=57, style="hood", shop="FERRAMENTA", way=3, cols=3),
    "Shop Cafe": dict(width=5.7, floors=4, seed=58, style="arch", shop="CAFFE NAPOLI", way=2, cols=3),
}

PROPERTIES = {
    # name: kind, sign, floors, style, seed, awning way or None, blade sign, water tower
    "Rossi House": ("Compound", "ROSSI & SONS", 3, "hood", 41, None, None, False),
    "Distillery": ("Distillery", "VITALE COOPERAGE", 2, "arch", 42, None, None, True),
    "Grocery": ("Grocery", "SALUMERIA ROSSI", 4, "hood", 43, 0, None, True),
    "Speakeasy": ("Speakeasy", "THE VELVET ROOM", 3, "key", 44, None, "CLUB", False),
    "Trattoria": ("Restaurant", "TRATTORIA ROMA", 4, "arch", 45, 1, None, False),
    "Freight depot": ("Warehouse", "HUDSON FREIGHT CO.", 1, "flat", 46, None, None, True),
    "Precinct": ("Precinct", "19TH PRECINCT", 2, "key", 47, None, None, False),
    "St. Agnes": ("Hospital", "ST. AGNES HOSPITAL", 4, "hood", 48, None, None, False),
}


def walls(width, depth):
    """Front, side and rear frames of a rectangular building."""
    return (Frame(V(0, 0, 0), V(1, 0, 0), V(0, 0, -1)), Frame(V(0, 0, depth), V(-1, 0, 0), V(0, 0, 1)),
            Frame(V(-width / 2, 0, depth / 2), V(0, 0, -1), V(-1, 0, 0)), Frame(V(width / 2, 0, depth / 2), V(0, 0, 1), V(1, 0, 0)))


def tenement(name, width, floors, seed, lod, style="flat", cols=None, corner=False, shop=None, way=0,
             escape=True, tower=False, blade=None, has_awning=True, depth=DEPTH):
    """A complete walk-up with shop. Corner houses dress all three street walls."""
    rng = random.Random(seed)
    m = Mesh(f"{name}_LOD{lod}")
    front, back, left, right = walls(width, depth)
    height = GROUND + floors * STORY
    cols = cols or max(3, round(width / 1.85))
    share = rng.uniform(.3, .5)                         # how many rooms have a lamp on
    for f, span, n, dressed in ((front, width, cols, True), (left, depth, 5 if corner else 2, corner),
                                (right, depth, 5 if corner else 2, corner), (back, width, cols, False)):
        holes = []
        for k in range(floors):
            for i in range(n):
                u = -span / 2 + span * (i + .5) / n if dressed or f is back else (-span * .18, span * .22)[i % 2]
                holes.append((u, GROUND + STORY * k + 1.75, 1.02, 1.95))
        base = GROUND if f is front else 0
        wall(m, f, "Brick", -span / 2, span / 2, base, height, holes if lod < 2 else [], .2)
        level = lod if dressed else max(lod, 1)
        for h in holes:
            if lod > 1:
                pane(m, f, *h, .03, rng, rng.random() < share)
            else:
                sash(m, f, *h, rng, level, rng.random() < share)
                lintel(m, f, *h, style if dressed else "flat", level)
        if not dressed:
            continue
        cornice(m, f, -span / 2, span / 2, height + .5, lod, seed)
        if lod > 1:
            continue
        for k in (0, floors - 1):
            m.fbox("Limestone", f, 0, GROUND + STORY * k + .18, .03, (span, .2, .14), 0 if lod else .02)
        if style in ("key", "arch"):                    # stone quoins
            for s in (-1, 1):
                for q in range(int((height - GROUND) / .62)):
                    m.fbox("Limestone", f, s * (span / 2 - (.2 if q % 2 else .15)), GROUND + .5 + q * .62, .015, (.4 if q % 2 else .3, .3, .06))
    storefront(m, front, -width / 2, width / 2, lod, rng, shop, way, has_awning, blade)
    if corner and lod < 2:
        bev = 0 if lod else .02
        for f in (left, right):
            for i in range(3):
                u = -3.6 + i * 3.6
                m.fbox("Shopfront", f, u, 1.7, .03, (2.1, 2.3, .12), bev)
                pane(m, f, u, 1.75, 1.8, 1.95, .1, rng, True)
            m.fbox("Limestone", f, 0, .25, .04, (depth, .5, .1), bev)
            m.fbox("Cornice", f, 0, 3.9, .1, (depth, .14, .28), bev)
    if escape and floors > 1:
        fire_escape(m, front, 0 if cols % 2 else width / cols / 2, min(width * .62, 3.9), floors, GROUND, lod)
    rooftop(m, width, depth, height, lod, rng, seed, tower)
    return m


def lower(name, spec, width=15.0):
    """Open-topped ground floor with a furnished interior."""
    kind, sign, floors, style, seed, way, blade, tower = spec
    rng = random.Random(seed)
    m = Mesh("Lower")
    f, back, left, right = walls(width, DEPTH)
    civic = kind in ("Precinct", "Hospital")
    shell = "Limestone" if civic else "Brick"
    inner = {"Compound": "WallGreen", "Speakeasy": "WallWine", "Restaurant": "WallCream", "Grocery": "WallCream",
             "Hospital": "WallMint", "Precinct": "WallMint"}.get(kind, "Brick")
    D = DEPTH
    m.box("Tile" if kind in ("Hospital", "Grocery", "Precinct", "Restaurant") else "Timber", (0, .067, D / 2), (width, .134, D))
    for s in (-1, 1):
        m.quad(shell, V(s * width / 2, 2, D / 2), V(0, 0, D), V(0, 4, 0), V(s, 0, 0))
        m.quad(inner, V(s * (width / 2 - .25), 2.07, D / 2), V(0, 0, D), V(0, 3.87, 0), V(-s, 0, 0))
        m.quad("Limestone", V(s * (width / 2 - .125), 4, D / 2), V(.25, 0, 0), V(0, 0, D), V(0, 1, 0))
        m.box("TimberDark", (s * (width / 2 - .27), .65, D / 2), (.04, 1.05, D - .5))
    m.quad(shell, V(0, 2, D), V(width, 0, 0), V(0, 4, 0), V(0, 0, 1))
    m.quad(inner, V(0, 2.07, D - .25), V(width, 0, 0), V(0, 3.87, 0), V(0, 0, -1))
    m.quad("Limestone", V(0, 4, D - .125), V(width, 0, 0), V(0, 0, .25), V(0, 1, 0))
    m.box("TimberDark", (0, .65, D - .27), (width - .5, 1.05, .04))
    front = "Limestone" if civic else "Shopfront"
    m.fbox(front, f, 0, 3.42, .06, (width, .86, .3), .025)
    m.fbox("Cornice", f, 0, 3.92, .18, (width + .1, .14, .52), .02)
    m.fbox("Cornice", f, 0, 2.95, .1, (width, .1, .36), .02)
    m.text("NeonRed" if kind == "Speakeasy" else "Gilt", f, sign, 0, 3.42, .42, .03, .21, fit=width * .78)
    piers = [-7.35, -4.35, -1.15, 1.15, 4.35, 7.35]
    for u in piers:
        m.fbox(front, f, u, 1.45, .07, (.3, 2.9, .34), .025)
        m.fbox(front, f, u, .24, .12, (.42, .48, .46), .03)
        m.fbox(front, f, u, 2.72, .13, (.42, .26, .46), .03)
    for a, b in zip(piers, piers[1:]):
        a, b = a + .15, b - .15
        mid, w = (a + b) / 2, b - a
        if abs(mid) < .1:
            for s in (-1, 1):                           # double doors, one leaf ajar
                bs = turn("y", (62 if s > 0 else 8) * -s)
                hinge = f.p(s * w / 2, 0, -.3)
                c = hinge + bs @ V(-s * w / 4, 1.12, 0)
                m.box("TimberDark", c, (w / 2 - .02, 2.24, .06), bs, .015)
                m.box("ShopGlass", c + V(0, .35, 0), (w / 2 - .34, 1.2, .075), bs)
                m.ball("Brass", hinge + bs @ V(-s * (w / 2 - .12), 1.05, -.07), (.07, .07, .07), 8, 5)
            m.fbox("Shopfront", f, 0, 2.6, -.2, (w, .6, .06))
            m.fbox("Limestone", f, 0, .05, .35, (w + .5, .1, .9), .03)
            continue
        m.fbox(front, f, mid, .3, .04, (w, .6, .22), .02)
        m.fbox("Cornice", f, mid, .3, .16, (w * .84, .34, .04), .015)
        m.fbox("Cornice", f, mid, .64, .09, (w, .08, .3), .02)
        m.fbox("Shopfront", f, mid, 2.3, .02, (w, .08, .1))
        m.quad("ShopGlass", f.p(mid, 1.78, .02), f.r * w, V(0, 2.2, 0), f.n)
        for i in range(1, 4):
            m.fbox("Shopfront", f, a + w * i / 4, 2.6, .02, (.04, .58, .06))
        if kind in ("Distillery", "Warehouse"):         # barred windows keep the trade discreet
            for i in range(9):
                m.fbox("Iron", f, a + w * (i + .5) / 9, 1.5, .1, (.03, 1.6, .03))
    if kind == "Grocery":                               # produce stalls on the pavement
        tilt = turn("x", -18)
        for s in (-1, 1):
            for i in range(4):
                x = s * (2.0 + i * 1.32)
                m.box("Timber", V(x, .72, -.62), (1.2, .12, .9), tilt)
                m.box("TimberDark", V(x, .34, -.62), (1.1, .60, .7))
                for gx in range(12):                    # fruit the size of fruit, about nine centimetres
                    for gz in range(9):
                        p = V(x, .80, -.62) + tilt @ V(-.5 + gx * .091, rng.uniform(0, .035), -.37 + gz * .092)
                        m.ball(GOODS[i], p, (.092, .088, .092), 6, 4)
    if way is not None:
        for s in (-1, 1):
            awning(m, f, s * 4.25, 6.0, 2.98, 1.75, way, 0)
        awning(m, f, 0, 2.3, 2.98, 1.75, way, 0)
    elif kind == "Speakeasy":                           # marquee with running bulbs
        m.fbox("SignBoard", f, 0, 2.98, 1.0, (4.4, .3, 1.9), .03)
        for i in range(20):
            m.ball("LampWarm", f.p(-2.1 + i * .221, 2.98, 1.97), (.06, .06, .06), 7, 4)
        for s in (-1, 1):
            for i in range(8):
                m.ball("LampWarm", f.p(s * 2.22, 2.98, .2 + i * .24), (.06, .06, .06), 7, 4)
    elif kind in ("Compound", "Hospital", "Precinct"):  # stone porch with lanterns
        for s in (-1, 1):
            m.lathe("Limestone", f.p(s * 1.45, 0, .55), [(.24, 0), (.24, .22), (.17, .3), (.155, 2.55), (.22, 2.68), (.24, 2.85)], segments=18)
            m.lathe("Iron", f.p(s * 1.45, 2.3, .85), [(.02, .42), (.11, .34), (.13, 0), (.03, -.07)], segments=8)
            m.ball("LampPolice" if kind == "Precinct" else "LampWarm", f.p(s * 1.45, 2.44, .85), (.2, .28, .2), 10, 6)
        m.fbox("Limestone", f, 0, 2.97, .5, (3.5, .24, 1.1), .03)
    if kind != "Speakeasy":
        for u in (-5.8, -2.8, 2.8, 5.8):
            gooseneck(m, f, u, 3.74)
    furnish(m, kind, rng)
    return m


def upper(name, spec, width=15.0):
    """Upper floors as a separate object, hidden when the player inspects the interior."""
    kind, sign, floors, style, seed, way, blade, tower = spec
    rng = random.Random(seed + 500)
    m = Mesh("Upper")
    height = GROUND + STORY * floors
    front, back, left, right = walls(width, DEPTH)
    shell = "Limestone" if kind in ("Precinct", "Hospital") else "Brick"
    for f, span, n in ((front, width, 8), (back, width, 6), (left, DEPTH, 4), (right, DEPTH, 4)):
        level = 1 if f is back else 0
        holes = [(-span / 2 + span * (i + .5) / n, GROUND + STORY * k + 1.75, 1.05, 1.98) for k in range(floors) for i in range(n)]
        wall(m, f, shell, -span / 2, span / 2, GROUND, height, holes, .2)
        for h in holes:
            sash(m, f, *h, rng, level, rng.random() < .5)
            lintel(m, f, *h, style if f is front else "flat", level)
        if f is back:
            continue
        for k in (0, floors - 1):
            m.fbox("Limestone", f, 0, GROUND + STORY * k + .18, .03, (span, .2, .14), .02)
        for s in (-1, 1):
            for q in range(int((height - GROUND) / .62)):
                m.fbox("Limestone", f, s * (span / 2 - (.22 if q % 2 else .16)), GROUND + .5 + q * .62, .015, (.44 if q % 2 else .32, .3, .07), .012)
        cornice(m, f, -span / 2, span / 2, height + .5, 0, seed)
    m.quad("Plaster", V(0, 4.0, DEPTH / 2), V(width, 0, 0), V(0, 0, DEPTH), V(0, -1, 0))
    if kind in ("Compound", "Grocery", "Restaurant", "Speakeasy"):
        for s in (-1, 1):
            fire_escape(m, front, s * 3.75, 3.6, floors, GROUND, 0)
    rooftop(m, width, DEPTH, height, 0, rng, seed, tower)
    if blade:
        blade_sign(m, front, 6.8, 4.7, blade, .55)
    if kind == "Hospital":
        for size in ((.3, 1.1, .1), (1.1, .3, .1)):
            m.fbox("NeonRed", front, 0, height - 1.6, .32, size, .02)
    return m


def tower(name, plan, spire=0.0):
    """Stepped Art Deco tower from (width, depth, top height) tiers."""
    m = Mesh(name)
    y0 = 0
    for w, d, y1 in plan:
        for f, span in ((Frame(V(0, 0, -d / 2), V(1, 0, 0), V(0, 0, -1)), w), (Frame(V(0, 0, d / 2), V(1, 0, 0), V(0, 0, 1)), w),
                        (Frame(V(-w / 2, 0, 0), V(0, 0, 1), V(-1, 0, 0)), d), (Frame(V(w / 2, 0, 0), V(0, 0, 1), V(1, 0, 0)), d)):
            k = round(span / 2) / 12
            m.face("Skyline", [f.p(-span / 2, y0), f.p(span / 2, y0), f.p(span / 2, y1), f.p(-span / 2, y1)], f.n,
                   [(0, y0 / 48), (k, y0 / 48), (k, y1 / 48), (0, y1 / 48)])
            n = max(3, round(span / 4))
            for j in range(n + 1):                      # piers run unbroken to each setback
                m.fbox("Limestone", f, -span / 2 + span * j / n, (y0 + y1) / 2 + .6, .12, (.7, y1 - y0 + 1.2, .5))
            m.fbox("Limestone", f, 0, y1 + .3, .05, (span, 1.4, .5))
        m.face("Roofing", [V(-w / 2, y1, -d / 2), V(w / 2, y1, -d / 2), V(w / 2, y1, d / 2), V(-w / 2, y1, d / 2)], V(0, 1, 0))
        y0 = y1
    if spire:
        w = plan[-1][0]
        m.lathe("Limestone", (0, y0, 0), [(w * .36, 0), (w * .33, spire * .22), (w * .24, spire * .26), (w * .2, spire * .45),
                                          (w * .1, spire * .5), (w * .05, spire * .55), (.5, spire * .6), (.15, spire)], segments=12)
        m.lathe("LampWarm", (0, y0 + spire * .235, 0), [(w * .31, 0), (w * .27, spire * .02)], segments=12)
    return m


TOWERS = {
    "Tower Empire": dict(plan=[(58, 46, 26), (46, 38, 78), (38, 32, 235), (30, 26, 262), (22, 20, 282)], spire=66),
    "Tower Deco": dict(plan=[(34, 30, 30), (28, 24, 88), (21, 18, 128), (14, 12, 146)], spire=30),
    "Tower Office": dict(plan=[(32, 28, 62), (25, 21, 84)]),
    "Tower Slab": dict(plan=[(40, 22, 48), (32, 18, 66), (20, 14, 78)]),
    "Tower Campanile": dict(plan=[(22, 22, 96), (17, 17, 112)], spire=38),
}


if __name__ == "__main__":
    job, *rest = sys.argv[sys.argv.index("--") + 1:]
    clear()
    if job == "review":
        what, out = rest[0], rest[1]
        if what in LOTS:
            tenement(what, lod=int(rest[2]) if len(rest) > 2 else 0, **LOTS[what]).build()
            review(out, (-9, 5, -17), (0, 8.5, 2), 30)
        elif what.endswith("!"):
            lower(what[:-1], PROPERTIES[what[:-1]]).build()
            review(out, (6, 13, -11), (0, .5, 4.5), 34)
        else:
            lower(what, PROPERTIES[what]).build()
            upper(what, PROPERTIES[what]).build()
            review(out, (-13, 6, -20), (0, 7.5, 2), 30)
    else:
        catalog = {"lots": LOTS, "fronts": PROPERTIES, "towers": TOWERS}[job]
        for name in rest or catalog:
            clear()
            if job == "lots":
                export(name, [tenement(name, lod=l, **catalog[name]) for l in range(3)], "Buildings")
            elif job == "fronts":
                export(name, [lower(name, catalog[name]), upper(name, catalog[name])], "Properties")
            else:
                export(name, [tower(name, **catalog[name])], "Skyline")
