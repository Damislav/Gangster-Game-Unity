"""Reusable parts of a 1931 New York facade: walls, sash windows, cornices, fire escapes, shopfronts and roofs.

Every part takes a kit.Frame, so the same code dresses front, side and rear walls.
lod 0 is street level, lod 1 is the tactical camera and lod 2 is the territory map.
"""
import math
from kit import *

GROUND, STORY, DEPTH = 4.0, 3.4, 11.0
GOODS = ["GoodsRed", "GoodsGreen", "GoodsAmber", "GoodsCream"]


def pane_uv(rng, lit):
    """Pick an atlas cell. Cells 32-63 glow in the emissive texture."""
    r, c = divmod(rng.randrange(32, 64) if lit else rng.randrange(0, 32), 8)
    e = .004
    return c / 8 + e, (c + 1) / 8 - e, r / 8 + e, (r + 1) / 8 - e


def pane(m, f, u, v, w, h, d, rng, lit):
    """One window interior from the atlas."""
    u0, u1, v0, v1 = pane_uv(rng, lit)
    m.face("Windows", [f.p(u - w / 2, v - h / 2, d), f.p(u + w / 2, v - h / 2, d), f.p(u + w / 2, v + h / 2, d), f.p(u - w / 2, v + h / 2, d)],
           f.n, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)])


def wall(m, f, material, u0, u1, v0, v1, holes, reveal=.2):
    """A wall panel with rectangular openings (u, v, w, h) and masonry reveals."""
    us = sorted({u0, u1} | {h[0] - h[2] / 2 for h in holes} | {h[0] + h[2] / 2 for h in holes})
    vs = sorted({v0, v1} | {h[1] - h[3] / 2 for h in holes} | {h[1] + h[3] / 2 for h in holes})
    inside = lambda u, v: any(abs(u - h[0]) < h[2] / 2 and abs(v - h[1]) < h[3] / 2 for h in holes)
    for j in range(len(vs) - 1):
        start = None
        for i in range(len(us)):                        # merge neighbouring cells along the course
            solid = i < len(us) - 1 and not inside((us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2)
            if solid and start is None:
                start = us[i]
            if not solid and start is not None:
                m.face(material, [f.p(start, vs[j]), f.p(us[i], vs[j]), f.p(us[i], vs[j + 1]), f.p(start, vs[j + 1])], f.n)
                start = None
    if reveal:
        for u, v, w, h in holes:
            a, b, c, e = u - w / 2, u + w / 2, v - h / 2, v + h / 2
            for p, q, out in (((a, c), (a, e), f.r), ((b, c), (b, e), -f.r), ((a, c), (b, c), f.up), ((a, e), (b, e), -f.up)):
                m.face(material, [f.p(*p), f.p(*q), f.p(*q, -reveal), f.p(*p, -reveal)], out)


def sash(m, f, u, v, w, h, rng, lod, lit, trim="Trim"):
    """Double-hung sash set back in the opening."""
    pane(m, f, u, v, w, h, -.15, rng, lit)
    if lod > 1:
        return
    t = .06
    m.fbox(trim, f, u, v, -.11, (w, .05, .05))
    if lod:
        return
    for s in (-1, 1):
        m.fbox(trim, f, u + s * (w - t) / 2, v, -.11, (t, h, .08))
        m.fbox(trim, f, u, v + s * (h - t) / 2, -.11, (w, t, .08))
    m.fbox(trim, f, u, v + h / 4, -.125, (.03, h / 2, .03))


def lintel(m, f, u, v, w, h, style, lod):
    """Stone dressing around one window: flat, key, hood or arch."""
    if lod > 1:
        return
    top, bottom = v + h / 2, v - h / 2
    bev = 0 if lod else .018
    stone = "Limestone"
    m.fbox(stone, f, u, bottom - .06, .05, (w + .28, .12, .22), bev)
    if style == "flat":
        m.fbox(stone, f, u, top + .13, .015, (w + .34, .26, .11), bev)
    elif style == "key":
        m.fbox(stone, f, u, top + .12, .01, (w + .3, .24, .1), bev)
        m.fbox(stone, f, u, top + .15, .05, (.19, .36, .17), bev)
    elif style == "hood":
        m.fbox(stone, f, u, top + .12, .01, (w + .26, .24, .09), bev)
        m.fbox(stone, f, u, top + .29, .09, (w + .5, .11, .27), bev)
        if not lod:
            m.fbox(stone, f, u, top + .37, .06, (w + .36, .06, .19), bev)
            for s in (-1, 1):
                m.fbox(stone, f, u + s * (w / 2 + .1), top + .13, .07, (.12, .24, .18), bev)
    elif style == "arch":
        n, rise = 3 if lod else 9, .24
        r0 = (w * w / 4 + rise * rise) / (2 * rise)
        half, cy = math.asin(w / 2 / r0), top - r0
        pt = lambda a, r: (u - math.sin(a) * r, cy + math.cos(a) * r)
        for i in range(n):
            a, b = half - 2 * half * i / n, half - 2 * half * (i + 1) / n
            key = i == n // 2
            o, d = (.33, .075) if key else (.25, .045)
            q = [pt(a, r0), pt(b, r0), pt(b, r0 + o), pt(a, r0 + o)]
            m.face(stone, [f.p(*p, d) for p in q], f.n)
            m.face(stone, [f.p(*q[0], d), f.p(*q[1], d), f.p(*q[1], -.14), f.p(*q[0], -.14)], -f.up)
            m.face(stone, [f.p(*q[3], d), f.p(*q[2], d), f.p(*q[2], -.02), f.p(*q[3], -.02)], f.up)
            for e, s in ((0, -1), (1, 1)):
                if key or (i == 0 and e == 0) or (i == n - 1 and e == 1):
                    g, k = (q[0], q[3]) if e == 0 else (q[1], q[2])
                    m.face(stone, [f.p(*g, d), f.p(*k, d), f.p(*k, -.02), f.p(*g, -.02)], f.r * s)
            # Brick infill between the arch and the square head of the opening.
            m.face("Brick", [f.p(*q[0], -.012), f.p(*q[1], -.012), f.p(q[1][0], top + .001, -.012), f.p(q[0][0], top + .001, -.012)], f.n)


def cornice(m, f, u0, u1, y, lod, style):
    """Pressed-metal cornice with frieze panels, dentils and scrolled brackets."""
    w, c = u1 - u0, (u0 + u1) / 2
    bev = 0 if lod else .015
    if lod > 1:
        m.fbox("Cornice", f, c, y - .2, .25, (w, .9, .6))
        return
    m.fbox("Cornice", f, c, y - .62, .05, (w, .1, .18), bev)
    m.fbox("Cornice", f, c, y - .27, .02, (w, .62, .1))
    m.fbox("Cornice", f, c, y + .1, .22, (w + .04, .13, .5), bev)
    m.fbox("Cornice", f, c, y + .22, .30, (w + .10, .12, .66), bev)
    m.fbox("Cornice", f, c, y + .32, .35, (w + .16, .09, .78), bev)
    if lod:
        return
    n = max(2, round(w / (1.05 if style % 2 else .7)))
    for i in range(n + 1):
        u = u0 + .14 + (w - .28) * i / n
        m.fbox("Cornice", f, u, y - .12, .2, (.15, .32, .34), .02)
        m.fbox("Cornice", f, u, y - .37, .12, (.13, .24, .18), .02)
        if i < n:
            m.fbox("Cornice", f, u + (w - .28) / n / 2, y - .3, .08, ((w - .28) / n - .34, .3, .05), .015)
    k = int(w / .19)
    for i in range(k):
        m.fbox("Cornice", f, u0 + w * (i + .5) / k, y + .02, .12, (.09, .08, .14))


def fire_escape(m, f, u, width, floors, base, lod):
    """Iron balconies with diagonal stairs and a drop ladder."""
    if lod > 1:
        return
    d0, depth = .06, 1.05
    for k in range(floors):
        y = base + STORY * k + .42
        for d in (d0 + .02, d0 + depth):
            m.fbox("Iron", f, u, y, d, (width, .08, .045))
        n = int(width / (.16 if not lod else .55))
        for i in range(n + 1):                          # slatted floor lets the streetlight through
            m.fbox("Iron", f, u - width / 2 + width * i / n, y + .03, d0 + depth / 2, (.06 if not lod else .34, .02, depth))
        for rail in (.95, .5):
            m.fbox("Iron", f, u, y + rail, d0 + depth, (width, .035, .035))
            for s in (-1, 1):
                m.fbox("Iron", f, u + s * width / 2, y + rail, d0 + depth / 2, (.035, .035, depth))
        if not lod:
            n = int(width / .17)
            for i in range(n + 1):
                m.fbox("Iron", f, u - width / 2 + width * i / n, y + .48, d0 + depth, (.018, .94, .018))
            for s in (-1, 1):
                for i in range(1, 6):
                    m.fbox("Iron", f, u + s * width / 2, y + .48, d0 + depth * i / 6, (.018, .94, .018))
                m.bar("Iron", f.p(u + s * width * .42, y - .75, .02), f.p(u + s * width * .42, y, d0 + depth * .9), .05)
        if k < floors - 1:                              # stair to the next landing, alternating direction
            s = 1 if k % 2 else -1
            a, b = (u - s * width * .30, y + .03), (u + s * width * .24, y + STORY)
            for off in (.28, .78):
                m.bar("Iron", f.p(*a, d0 + off), f.p(*b, d0 + off), .035, .11)
                m.bar("Iron", f.p(a[0], a[1] + .85, d0 + off), f.p(b[0], b[1] + .85, d0 + off), .028)
            if not lod:
                for i in range(1, 12):
                    t = i / 12
                    m.fbox("Iron", f, a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, d0 + .53, (.21, .025, .5))
    if not lod:
        x, y = u + width * .36, base + .42
        for s in (-1, 1):
            m.fbox("Iron", f, x + s * .2, y - .55, d0 + depth + .05, (.035, 1.9, .03))
        for i in range(6):
            m.fbox("Iron", f, x, y - 1.35 + i * .3, d0 + depth + .05, (.4, .025, .025))


def water_tower(m, x, y, z, lod):
    """Cedar rooftop tank on a steel frame."""
    seg = 24 if not lod else 12
    legs = [(-.95, -.95), (-.95, .95), (.95, .95), (.95, -.95)]
    for lx, lz in legs:
        m.bar("Iron", V(x + lx, y, z + lz), V(x + lx * .85, y + 2.5, z + lz * .85), .13)
    if not lod:
        for i in range(4):
            (ax, az), (bx, bz) = legs[i], legs[(i + 1) % 4]
            m.bar("Iron", V(x + ax, y + .2, z + az), V(x + bx * .87, y + 2.3, z + bz * .87), .045)
            m.bar("Iron", V(x + bx, y + .2, z + bz), V(x + ax * .87, y + 2.3, z + az * .87), .045)
    m.box("Iron", (x, y + 2.52, z), (2.5, .12, 2.5))
    m.lathe("Timber", (x, y + 2.6, z), [(1.42, 0), (1.36, 2.6)], segments=seg)
    for h in (.2, .75, 1.35, 1.95, 2.45):
        m.lathe("Iron", (x, y + 2.6 + h, z), [(1.435 - h * .022, 0), (1.435 - h * .022, .05)], segments=seg)
    m.lathe("Roofing", (x, y + 5.18, z), [(1.55, 0), (1.56, .05), (.12, 1.0), (.05, 1.15)], segments=seg)
    if not lod:
        m.tube("Iron", (x + .3, y, z), (x + .3, y + 2.6, z), .07)


def rooftop(m, w, depth, y, lod, rng, style, tower=False):
    """Parapet, stair bulkhead, chimneys, skylight and roof clutter."""
    m.face("Roofing", [V(-w / 2, y, 0), V(w / 2, y, 0), V(w / 2, y, depth), V(-w / 2, y, depth)], V(0, 1, 0))
    t = .25
    for c, s in (((0, y + .4, t / 2), (w, .8, t)), ((0, y + .4, depth - t / 2), (w, .8, t)),
                 ((-w / 2 + t / 2, y + .4, depth / 2), (t, .8, depth)), ((w / 2 - t / 2, y + .4, depth / 2), (t, .8, depth))):
        m.box("Brick", c, s)
        m.box("Limestone", (c[0], y + .84, c[2]), (s[0] + .1, .09, s[2] + .1), None, 0 if lod else .02)
    side = 1 if style % 2 else -1
    bx, bz = side * (w * .24), depth * .66
    m.box("Brick", (bx, y + 1.25, bz), (2.1, 2.5, 2.8))
    m.box("Roofing", (bx, y + 2.55, bz), (2.35, .12, 3.05))
    if lod < 2:
        m.box("Shopfront", (bx, y + 1.02, bz - 1.42), (.9, 2.0, .06))
    for i in range(2):
        cx, cz = -side * (w / 2 - .5), depth * (.3 + .42 * i)
        m.box("Brick", (cx, y + 1.0, cz), (.62, 2.0, 1.05))
        m.box("Limestone", (cx, y + 2.02, cz), (.78, .12, 1.2), None, 0 if lod else .02)
        if not lod:
            for k in (-.28, .28):
                m.lathe("Terracotta", (cx, y + 2.06, cz + k), [(.13, 0), (.11, .42), (.14, .45), (.14, .5), (.08, .5)], segments=10)
    if lod > 1:
        return
    sx, sz = -side * w * .12, depth * .34
    m.box("Iron", (sx, y + .22, sz), (1.5, .44, 2.1))
    for s in (-1, 1):
        m.box("Skylight", (sx + s * .38, y + .58, sz), (.82, .04, 2.0), turn("z", -s * 24))
    if tower:
        water_tower(m, -side * w * .18, y, depth * .72, lod)
    if lod:
        return
    for _ in range(3):
        px, pz = rng.uniform(-w * .4, w * .4), rng.uniform(depth * .12, depth * .9)
        m.lathe("Iron", (px, y, pz), [(.09, 0), (.09, .7), (.2, .74), (.2, .8), (.05, .98)], segments=10)
    if not tower:                                       # Monday's washing
        a, b = V(-w * .36, y, depth * .5), V(w * .1 * side, y, depth * .9)
        for p in (a, b):
            m.tube("Timber", p, p + V(0, 2.0, 0), .045, segments=8)
        r = unit(b - a)
        for i in range(5):
            s = (i + .7) / 5.6
            p = a + (b - a) * s + V(0, 1.88 - .12 * math.sin(s * math.pi), 0)
            ww, hh = rng.uniform(.45, .8), rng.uniform(.6, 1.1)
            for out in (1, -1):
                n = np.cross(r, V(0, 1, 0)) * out
                m.quad(["LinenWhite", "LinenBlue", "LinenRed", "LinenWhite"][i % 4], p - V(0, hh / 2, 0) + n * .004, r * ww, V(0, hh, 0), n)
        m.bar("Iron", a + V(0, 1.92, 0), b + V(0, 1.92, 0), .012)


def awning(m, f, u, w, y, reach, way, lod):
    """Canvas awning with a scalloped valance. way picks one of four colourways in the canvas texture."""
    drop, v0, v1 = .78, way / 4 + .02, way / 4 + .23
    rep = max(1, round(w / 2.2))
    top0, top1 = f.p(u - w / 2, y, .16), f.p(u + w / 2, y, .16)
    lo0, lo1 = f.p(u - w / 2, y - drop, reach), f.p(u + w / 2, y - drop, reach)
    uv = [(0, v1), (rep, v1), (rep, v0), (0, v0)]
    n = unit(np.cross(f.r, lo0 - top0))
    n = n if n[1] > 0 else -n
    for s in (1, -1):
        m.face("Canvas", [p + n * (.006 * s) for p in (top0, top1, lo1, lo0)], n * s, uv)
    k = rep * 8 if not lod else rep * 2
    dn = V(0, -.2, 0)
    for i in range(k):                                  # scallops, one per stripe
        a, b = i / k, (i + 1) / k
        pa, pb = lo0 + (lo1 - lo0) * a, lo0 + (lo1 - lo0) * b
        if lod:
            pts, t = [pa, pb, pb + dn, pa + dn], [(a * rep, v1), (b * rep, v1), (b * rep, v0), (a * rep, v0)]
        else:
            pts = [pa, pb, pb + dn * .75, (pa + pb) / 2 + dn * 1.2, pa + dn * .75]
            t = [(a * rep, v1), (b * rep, v1), (b * rep, v0 + .03), ((a + b) / 2 * rep, v0), (a * rep, v0 + .03)]
        for s in (1, -1):
            m.face("Canvas", [p + f.n * (.004 * s) for p in pts], f.n * s, t)
    if not lod:
        for s in (-1, 1):
            uu = u + s * w / 2
            m.bar("Iron", f.p(uu, y - drop, .14), f.p(uu, y - drop, reach), .03)
            m.bar("Iron", f.p(uu, y, .16), f.p(uu, y - drop, reach), .03)


def gooseneck(m, f, u, y):
    """Enamelled sign lamp on a bent pipe."""
    m.pipe("Iron", [f.p(u, y, .1), f.p(u, y + .3, .22), f.p(u, y + .34, .5), f.p(u, y + .18, .72)], .018, 6)
    b = f.p(u, y + .16, .74)
    m.lathe("Shopfront", b, [(.05, .09), (.09, .06), (.2, -.05)], segments=12, caps=(True, False))
    m.ball("LampWarm", b + V(0, -.04, 0), (.12, .12, .12), 8, 5)


def shelves(m, f, u, w, d, rng, rows=4):
    """Goods behind the glass: jars, tins, cheeses and bread."""
    for r in range(rows):
        y = .55 + r * .58
        m.fbox("Timber", f, u, y, d, (w, .04, .34))
        x = u - w / 2 + .12
        while x < u + w / 2 - .12:
            k = rng.choice(GOODS + ["GoodsAmber", "Timber"])
            s, h = rng.uniform(.08, .2), rng.uniform(.14, .38)
            if rng.random() < .5:
                m.lathe(k, f.p(x, y + .02, d + .03), [(s * .48, 0), (s * .48, h * .75), (s * .22, h * .85), (s * .22, h)], segments=8)
            else:
                m.fbox(k, f, x, y + .02 + h / 2, d + .02, (s, h, .22))
            x += s + rng.uniform(.02, .09)


def blade_sign(m, f, u, y0, words, size=.44):
    """Two-sided vertical neon sign projecting over the pavement."""
    h = size * 1.4 * len(words) + .5
    y = y0 + h / 2
    m.fbox("SignBoard", f, u, y, .95, (.22, h, .95), .02)
    for s in (-1, 1):
        n = f.r * s
        g = Frame(f.p(u, 0, .95) + n * .112, np.cross(n, f.up), n)
        for i, ch in enumerate(words):
            m.text("NeonRed", g, ch, 0, y + h / 2 - .55 - i * size * 1.4, size)
        for e in (-1, 1):
            m.fbox("NeonAmber", g, 0, y + e * (h / 2 - .06), .015, (.82, .03, .03))
            m.fbox("NeonAmber", g, e * .41, y, .015, (.03, h - .12, .03))
    m.bar("Iron", f.p(u, y + h / 2 + .5, 0), f.p(u, y + h / 2, 1.2), .035)


def picture(m, f, u, v, w, h, d, name, sheet="Signs"):
    """A sign or a wall advertisement from its atlas, flat on a wall frame."""
    import signs
    u0, u1, v0, v1 = signs.uv(name, sheet)
    m.face(sheet, [f.p(u - w / 2, v - h / 2, d), f.p(u + w / 2, v - h / 2, d), f.p(u + w / 2, v + h / 2, d), f.p(u - w / 2, v + h / 2, d)],
           f.n, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)])


def storefront(m, f, u0, u1, lod, rng, name, way=0, has_awning=True, blade=None, door=None, sign=None):
    """Cast-iron ground floor: piers, bulkheads, plate glass, transoms, fascia and a lit shop behind.

    door places the entrance along the wall, otherwise it is drawn by chance. sign is a painted board from the sign atlas.
    """
    w, c = u1 - u0, (u0 + u1) / 2
    bev = 0 if lod else .02
    if lod > 1:
        m.fbox("Shopfront", f, c, 3.42, .1, (w, 1.16, .3))
        m.face("Windows", [f.p(u0, 0), f.p(u1, 0), f.p(u1, 3), f.p(u0, 3)], f.n, [(.004, .51), (.49, .51), (.49, .62), (.004, .62)])
        if has_awning:
            m.fbox("Canvas", f, c, 2.75, .7, (w * .9, .05, 1.2))
        if sign:
            picture(m, f, c, 3.42, w * .93, .66, .26, sign)
        return
    chance = u0 + w * rng.choice([.25, .5, .75])
    door = chance if door is None else door
    dw = 1.15
    m.fbox("Shopfront", f, c, 3.42, .06, (w, .84, .26), bev)
    m.fbox("Cornice", f, c, 3.9, .16, (w + .06, .2, .46), bev)
    m.fbox("Cornice", f, c, 2.95, .1, (w, .09, .34), bev)
    if name:
        m.text("Gilt", f, name, c, 3.42, .36, .025, .19, fit=w * .84)
    if sign:
        m.fbox("Shopfront", f, c, 3.42, .20, (w * .93 + .08, .74, .03), bev and .01)
        picture(m, f, c, 3.42, w * .93, .66, .218, sign)
    piers = sorted([u0 + .14, u1 - .14, door - dw / 2 - .1, door + dw / 2 + .1])
    for u in piers:
        m.fbox("Shopfront", f, u, 1.45, .06, (.22, 2.9, .28), bev)
        if not lod:
            m.fbox("Shopfront", f, u, .2, .09, (.3, .4, .36), .02)
            m.fbox("Shopfront", f, u, 2.72, .1, (.3, .22, .36), .02)
    for a, b in ((piers[0], piers[1]), (piers[2], piers[3])):
        a, b = a + .11, b - .11
        if b - a < .4:
            m.fbox("Shopfront", f, (a + b) / 2, 1.45, .02, (b - a, 2.9, .1))
            continue
        mid, ww = (a + b) / 2, b - a
        lights = max(2, round(ww / .8))
        m.fbox("Shopfront", f, mid, .28, .05, (ww, .56, .2), bev)
        m.fbox("Cornice", f, mid, .59, .08, (ww, .07, .26), bev)
        m.fbox("Shopfront", f, mid, 2.32, .02, (ww, .08, .1))
        m.quad("ShopGlass", f.p(mid, 1.77, 0), f.r * ww, V(0, 2.28, 0), f.n)
        for i in range(1, lights):
            m.fbox("Shopfront", f, a + ww * i / lights, 2.61, .02, (.04, .56, .06))
        if not lod:
            m.fbox("Cornice", f, mid, .28, .16, (ww * .82, .3, .03), .012)
            m.fbox("Timber", f, mid, .66, -.42, (ww, .05, .74))
            for i in range(int(ww / .15)):
                m.ball(rng.choice(GOODS), f.p(a + .1 + i * .15, .74, -.3 + rng.uniform(-.14, .14)), (.12, .11, .12), 7, 5)
    m.fbox("Shopfront", f, door, 1.05, -.72, (dw - .1, 2.1, .06), bev)
    m.fbox("ShopGlow", f, door, 1.45, -.68, (dw - .5, 1.1, .03))
    for s in (-1, 1):
        m.quad("Shopfront", f.p(door + s * dw / 2, 1.45, -.35), f.n * .75, V(0, 2.9, 0), -f.r * s)
    m.fbox("Limestone", f, door, .05, -.1, (dw + .2, .1, 1.0), bev)
    back = -2.4                                         # a real, shallow room gives the display parallax
    m.quad("ShopGlow", f.p(c, 1.5, back), f.r * w, V(0, 3, 0), f.n)
    m.quad("Timber", f.p(c, .02, back / 2), f.r * w, f.n * back, V(0, 1, 0))
    m.quad("Plaster", f.p(c, 2.95, back / 2), f.r * w, f.n * back, V(0, -1, 0))
    for s, u in ((-1, u1 - .02), (1, u0 + .02)):
        m.quad("ShopGlow", f.p(u, 1.5, back / 2), f.n * back, V(0, 3, 0), f.r * s)
    if not lod:
        for a, b in ((u0 + .3, door - dw / 2 - .1), (door + dw / 2 + .1, u1 - .3)):
            if b - a > .7:
                shelves(m, f, (a + b) / 2, b - a, back + .25, rng)
        m.ball("LampWarm", f.p(c, 2.5, -1.1), (.26, .22, .26), 10, 6)
        for u in (u0 + w * .22, u1 - w * .22):
            gooseneck(m, f, u, 3.72)
    if has_awning:
        awning(m, f, c, w * .94, 2.98, 1.65, way, lod)
    if blade and not lod:
        blade_sign(m, f, u1 - .55 if rng.random() < .5 else u0 + .55, 4.6, blade)
