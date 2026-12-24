"""Hand-lettered shop signs, billboards and painted wall advertisements of Little Italy.

    blender -b --factory-startup --python Tools/Blender/signs.py

Bakes two atlases into Assets/_Project/Art/Surfaces:
    Signs_BC.png, Signs_E.png    sign boards. The second one holds the light of the gooseneck lamps above them
    WallAds_BC.png               advertisements painted on brick. Alpha shows where the paint has worn off
The building scripts import this file for the place of every sign in the atlas. Change a text here, bake again, and every
building that carries the sign shows it. New or resized signs move the others, so export the buildings again after that.
"""
import os
import sys
import bpy
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import surfaces
from surfaces import mix, noise, rgb, smooth

FONTS = "C:/Windows/Fonts/"
ROMAN, ITALIC, GOTHIC, BLOCK, BOOK, SCRIPT, HEAVY = (FONTS + f for f in (
    "georgiab.ttf", "georgiaz.ttf", "framd.ttf", "impact.ttf", "palab.ttf", "palabi.ttf", "Lato-Black.ttf"))
GOLD, CREAM, WHITE, RED, BLACK, NAVY, GREEN, WINE = 0xd9a84e, 0xe8d9b0, 0xe9e4d6, 0xa52a1e, 0x17140f, 0x1c2c47, 0x1f3f30, 0x54181c


class Sign:
    """One painted board. Sizes are metres. A line is (text, font, letter height, centre height above the middle, spacing)."""

    def __init__(self, width, height, lines, ground=BLACK, ink=GOLD, shade=0x3a2208, border="double", pixels=230, ornament=False):
        self.w, self.h, self.lines, self.ground, self.ink, self.shade = width, height, lines, ground, ink, shade
        self.border, self.pixels, self.ornament = border, pixels, ornament


def board(text, font=ROMAN, small="", width=7.0, height=.66, **look):
    """Fascia with one large line, and a small line under it when given."""
    if small:
        lines = [(text, font, height * .44, height * .11, 1.08), (small, GOTHIC, height * .15, -height * .29, 1.25)]
    else:
        lines = [(text, font, height * .52, 0, 1.08)]
    return Sign(width, height, lines, **look)


def stacked(word, width, height, letter, **look):
    """One letter under the other, for boards that stand out from the wall."""
    n = len(word)
    step = height * .84 / n
    return Sign(width, height, [(c, ROMAN, letter, (n / 2 - .5 - i) * step, 1) for i, c in enumerate(word)], **look)


CARVED = dict(font=BOOK, width=2.3, height=.36, ground=0x9a8d78, ink=0x3a3128, shade=0xc9bda6, border="none")
SIGNS = {
    # Baxter Street
    "Fusco Saloon": board("FUSCO  SALOON", ROMAN, "NEAR BEER    HOT LUNCH    ROOMS ABOVE", ground=WINE, shade=0x1b0506),
    "Baxter Laundry": board("BAXTER LAUNDRY", ITALIC, "WET WASH    SHIRTS & COLLARS    SAME DAY", ground=0xe2dcc8, ink=NAVY, shade=0x8fa3b8, border="single"),
    "Casa Pagano": board("CASA PAGANO", **CARVED),
    "Scala Printing": board("SCALA PRINTING", BLOCK, "JOB WORK    HANDBILLS    CARDS    LEDGERS", ground=0x20211f, ink=CREAM, shade=0x6d1c14, height=.8),
    "Longo Grocery": board("LONGO GROCERY", ITALIC, "OLIVE OIL    CHEESE    SALAMI    FRESH EGGS", ground=GREEN, shade=0x07160e),
    "Casa Amato": board("CASA AMATO", **CARVED),
    "Cuomo Pool Hall": board("CUOMO POOL HALL", BLOCK, "12 TABLES    CIGARS    SOFT DRINKS", ground=0x173b2c, ink=0xf0d58a, shade=0x06130d),
    "Baxter Boarding House": board("BAXTER BOARDING HOUSE", ROMAN, width=3.2, height=.42),
    "Goldberg Loans": board("GOLDBERG LOANS", ROMAN, "MONEY ON WATCHES    DIAMONDS    FURS", ground=NAVY, shade=0x060b14),
    "Sanna Coal Yard": board("SANNA COAL YARD", BLOCK, "ANTHRACITE    COKE    WOOD    ICE", width=6.6, height=.9, ground=0xd8cda8, ink=BLACK, shade=0x9c2a1c, border="single"),
    # Mott Street
    "Doyle Saloon": board("DOYLE SALOON", ROMAN, "OYSTERS    CHOPS    ROOMS ABOVE", ground=0x14301f, shade=0x04100a, ornament=True),
    "Duffy Undertakers": board("DUFFY UNDERTAKERS", BOOK, width=5.6, height=.5, ground=0x0e0e10, ink=0xcfc7b4, shade=0x000000, border="single"),
    "Casa Marini": board("CASA MARINI", **CARVED),
    "Rizzi Button Works": board("RIZZI BUTTON WORKS", GOTHIC, "PEARL    BONE    BRASS    CELLULOID", ground=0x2c2620, ink=WHITE, shade=0x0d0a08, height=.8, border="single"),
    "Mazza Drugs": board("MAZZA DRUGS", ROMAN, "PRESCRIPTIONS    SODA FOUNTAIN    PERFUMES", ground=0xe6dfca, ink=0x1d5a3c, shade=0xb7a77a),
    "Kowalski Shoe Repair": board("KOWALSKI SHOE REPAIR", GOTHIC, "SOLES & HEELS WHILE YOU WAIT", ground=0xb8862c, ink=0x201408, shade=0xe6c87a, border="single", height=.72),
    "Casa Palermo": board("CASA PALERMO", **{**CARVED, "ground": 0x6b4636, "ink": 0x26160f, "shade": 0x9a7462}),
    "Sons of Naples": board("SONS OF NAPLES", HEAVY, width=5.6, height=.7, ground=0x0b0c0f, ink=0xe6b95c, shade=0x4a1512, ornament=True),
    "Club card": Sign(1.05, 1.62, [("SONS OF", GOTHIC, .1, .60, 1.05), ("NAPLES", ROMAN, .17, .37, 1.02), ("DINE & DANCE", GOTHIC, .1, .02, 1.05), ("ORCHESTRA", GOTHIC, .1, -.18, 1.05), ("MEMBERS", ROMAN, .13, -.46, 1.02), ("ONLY", ROMAN, .13, -.64, 1.05)],
                      ground=0x101216, ink=0xe0b45c, shade=0x3a1210),
    "Villa Theatre": board("VILLA THEATRE", HEAVY, width=4.4, height=.56, ground=0x5a1216, ink=0xf3dca0, shade=0x1a0405),
    "Now playing": Sign(5.4, .74, [("TONIGHT  8.30", GOTHIC, .12, .23, 1.1), ("THE  MIDNIGHT  FERRY", BLOCK, .26, -.03, 1.1), ("ALL TALKING   ALL SINGING", GOTHIC, .085, -.25, 1.2)],
                        ground=0xefe6cd, ink=BLACK, shade=0xefe6cd, border="single"),
    "Now playing side": Sign(1.5, .74, [("THE", GOTHIC, .1, .24, 1.1), ("MIDNIGHT", BLOCK, .19, .05, 1.05), ("FERRY", BLOCK, .19, -.2, 1.05)],
                             ground=0xefe6cd, ink=BLACK, shade=0xefe6cd, border="single"),
    "Brennan Boarding House": board("BRENNAN BOARDING HOUSE", ROMAN, "ROOMS BY DAY OR WEEK    MEALS    GAS", ground=0x26364a, ink=CREAM, shade=0x080c12),
    # Hester and Broome Street
    "Gatti Garage": board("GATTI  GARAGE", BLOCK, "MOTOR CARS SOLD & REPAIRED    TIRES    OIL", width=5.4, height=.9, ground=0x8c1f17, ink=WHITE, shade=0x2a0705),
    "Hester Hat Shop": board("HESTER HAT SHOP", ITALIC, "LADIES & GENTLEMEN    CLEANED & BLOCKED", width=5.4, ground=0x3c2a3e, ink=0xeccf9a, shade=0x110a12),
    "Broome Dairy": board("BROOME DAIRY", ITALIC, "MILK    BUTTER    RICOTTA    EGGS", width=5.4, height=.72, ground=0xe9e6da, ink=0x1f4a7a, shade=0xa9bccd, border="single"),
    "Santoro Warehouse": board("SANTORO WAREHOUSE", BLOCK, "STORAGE    FORWARDING    BONDED", width=5.4, height=.8, ground=0x2b2d2a, ink=0xe2d3a4, shade=0x0a0b0a, border="single"),
    # Side streets, where nobody is named
    "Lunch Room": board("LUNCH ROOM", ROMAN, "COFFEE    PIES    BEEF STEW 15c", ground=0x7c2219, ink=CREAM, shade=0x1f0604),
    "Hand Laundry": board("HAND LAUNDRY", ROMAN, ground=0x9c2018, ink=WHITE, shade=0x2c0604, border="single"),
    "Dry Goods": board("DRY GOODS & NOTIONS", GOTHIC, ground=0x24374f, ink=CREAM, shade=0x090f18),
    "Fish Market": board("FISH MARKET", BLOCK, "OYSTERS    CLAMS    EELS", ground=0xdfe3dc, ink=0x1b4b63, shade=0xa8bcc0, border="single"),
    "Furniture": board("FURNITURE", ROMAN, "CASH OR CREDIT"),
    "Express and Moving": board("EXPRESS & MOVING", GOTHIC, "TRUNKS CALLED FOR", width=5.4, height=.8, ground=0x1f4030, ink=CREAM, shade=0x07130d),
    "Paper Box Factory": board("EMPIRE PAPER BOX", GOTHIC, ground=0x2c2620, ink=WHITE, shade=0x0d0a08, height=.8, border="single"),
    "Plumbing": board("PLUMBING & TIN WORK", GOTHIC, width=5.4, ground=0x34302a, ink=0xe6cf8e, shade=0x0e0c0a),
    "Caffe Vesuvio": board("CAFFE VESUVIO", ITALIC, ground=0x3f1a14, ink=0xf0cf8a, shade=0x120504),
    "To Let": Sign(1.7, .62, [("TO LET", BLOCK, .26, .1, 1.1), ("INQUIRE WITHIN", GOTHIC, .08, -.18, 1.15)], ground=WHITE, ink=BLACK, shade=WHITE, border="single"),
    # Projecting boards, read from both sides
    "Rooms": Sign(.8, 1.1, [("ROOMS", ROMAN, .15, .3, 1.02), ("BY DAY", GOTHIC, .1, .06, 1.1), ("OR WEEK", GOTHIC, .1, -.11, 1.1), ("75c", ROMAN, .15, -.34, 1)],
                  ground=NAVY, ink=CREAM, shade=0x060b14),
    "Drugs": stacked("DRUGS", .7, 1.6, .2, ground=0x1d5a3c, ink=CREAM, shade=0x06180f),
    "Billiards": stacked("BILLIARDS", .7, 2.5, .18, ground=0x173b2c, ink=0xf0d58a, shade=0x06130d),
    "Hats": stacked("HATS", .7, 1.4, .21, ground=0x3c2a3e, ink=0xeccf9a, shade=0x110a12),
    # Rooftop billboards
    "Board Soda": Sign(6.2, 3.0, [("DRINK", GOTHIC, .3, 1.02, 1.2), ("Rinaldi", SCRIPT, .82, .18, 1.0), ("CREAM SODA", BLOCK, .4, -.66, 1.1), ("5c  EVERYWHERE", GOTHIC, .17, -1.14, 1.2)],
                       ground=0x9c1f18, ink=CREAM, shade=0x3a0704, pixels=110),
    "Board Tires": Sign(6.2, 3.0, [("MARVEL", HEAVY, .74, .72, 1.05), ("TIRES", HEAVY, .74, -.24, 1.12), ("THEY HOLD THE ROAD", GOTHIC, .22, -1.06, 1.15)],
                        ground=0x20365a, ink=0xf2cf5a, shade=0x070d18, pixels=110),
    "Board Hats": Sign(5.2, 2.6, [("KINGSTON", ROMAN, .5, .62, 1.05), ("HATS", ROMAN, .72, -.24, 1.3), ("FOR THE MAN WHO MATTERS", GOTHIC, .16, -.92, 1.1)],
                       ground=0xe5d7ad, ink=0x2a1c12, shade=0xb48a4c, pixels=110),
}

ADS = {
    # Painted straight onto the brick of a side wall, decades ago in some cases.
    "Soda": Sign(5.2, 5.2, [("DRINK", GOTHIC, .5, 1.9, 1.2), ("Rinaldi's", SCRIPT, 1.05, .72, 1), ("CREAM SODA", BLOCK, .62, -.72, 1.05), ("5c", ROMAN, .8, -1.68, 1)],
                 ground=0x7d2a20, ink=0xd9cda8, shade=0x32100c),
    "Cigars": Sign(5.2, 4.6, [("SMOKE", GOTHIC, .42, 1.62, 1.25), ("HAVANA", ROMAN, .8, .68, 1.05), ("BOUQUET", ROMAN, .66, -.48, 1.05), ("THE 10c CIGAR", GOTHIC, .36, -1.55, 1.12)],
                   ground=0x2f4636, ink=0xe0cf96, shade=0x101a13),
    "Flour": Sign(5.2, 5.2, [("GOLD STAR", ROMAN, .7, 1.7, 1.05), ("FLOUR", BLOCK, 1.35, .22, 1.1), ("BETTER BREAD", GOTHIC, .42, -1.25, 1.1), ("IN EVERY HOME", GOTHIC, .3, -1.9, 1.15)],
                  ground=0x27394f, ink=0xd8cfb4, shade=0x0d141c),
    "Macaroni": Sign(5.2, 4.6, [("COLOMBO", ROMAN, .72, 1.4, 1.05), ("MACARONI", BLOCK, .95, .16, 1.05), ("THE FAMILY'S CHOICE", GOTHIC, .32, -1.05, 1.08), ("SINCE 1894", GOTHIC, .26, -1.65, 1.15)],
                     ground=0xbfa66a, ink=0x40201a, shade=0xd9c894),
    "Pills": Sign(5.2, 4.2, [("DR. BELLOWS", ROMAN, .55, 1.35, 1.05), ("LIVER PILLS", BLOCK, .85, .2, 1.08), ("PURELY VEGETABLE", GOTHIC, .3, -.85, 1.12), ("25c A BOX", GOTHIC, .36, -1.45, 1.1)],
                  ground=0xc9c0a6, ink=0x2c2a26, shade=0xe4dcc4),
    "Rooms": Sign(4.2, 3.4, [("FURNISHED", GOTHIC, .46, 1.02, 1.08), ("ROOMS", BLOCK, .95, 0, 1.15), ("STEAM HEAT", GOTHIC, .38, -1.05, 1.12)], ground=0x34332f, ink=0xd6cdb4, shade=0x12110f),
    "Coal": Sign(5.2, 3.6, [("COAL", BLOCK, 1.3, .7, 1.2), ("WOOD  COKE  ICE", GOTHIC, .44, -.62, 1.08), ("DELIVERED BY THE TON", GOTHIC, .27, -1.3, 1.08)], ground=0x26241f, ink=0xddd3b8, shade=0x7a261a),
    "Cooperage": Sign(5.2, 2.6, [("COOPERAGE", BLOCK, .82, .55, 1.08), ("CASKS & BARRELS", GOTHIC, .4, -.55, 1.1)], ground=0x3a2f24, ink=0xdccfae, shade=0x15100b),
    "Storage": Sign(5.2, 1.5, [("STORAGE", BLOCK, .9, 0, 1.25)], ground=0xb9ae92, ink=0x25241f, shade=0xd6ccb2),
}
ADS_PIXELS = 126
SIZE = {"Signs": (4096, 4096), "WallAds": (2048, 2048)}
_places = {}


def places(sheet="Signs"):
    """Position of every sign in its atlas as (left, bottom, width, height) in pixels, tallest first on simple shelves."""
    if sheet in _places:
        return _places[sheet]
    items, (full, high), gap = (SIGNS if sheet == "Signs" else ADS), SIZE[sheet], 6
    sizes = {k: (round(s.w * (s.pixels if sheet == "Signs" else ADS_PIXELS)), round(s.h * (s.pixels if sheet == "Signs" else ADS_PIXELS))) for k, s in items.items()}
    x = y = shelf = 0
    out = {}
    for k in sorted(sizes, key=lambda q: (-sizes[q][1], -sizes[q][0], q)):
        w, h = sizes[k]
        if x + w + gap > full:
            x, y, shelf = 0, y + shelf + gap, 0
        out[k] = (x + gap // 2, y + gap // 2, w, h)
        x, shelf = x + w + gap, max(shelf, h)
        if y + h + gap > high:
            raise ValueError(f"{sheet} is full at {k}")
    _places[sheet] = out
    return out


def uv(name, sheet="Signs"):
    """Texture rectangle of a sign: left, right, bottom, top."""
    x, y, w, h = places(sheet)[name]
    full, high = SIZE[sheet]
    return (x + .5) / full, (x + w - .5) / full, (y + .5) / high, (y + h - .5) / high


# ------------------------------------------------------------------------------ lettering
_glyphs = {}


def letters(words, font, spacing):
    """Triangles of a line of text in font units, and the height of its capitals."""
    key = (words, font, spacing)
    if key not in _glyphs:
        found = []
        for body in (words, "H"):
            cu = bpy.data.curves.new("line", "FONT")
            cu.body, cu.space_character, cu.resolution_u = body, spacing, 7
            cu.font = bpy.data.fonts.load(font, check_existing=True)
            ob = bpy.data.objects.new("line", cu)
            bpy.context.scene.collection.objects.link(ob)
            me = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
            me.calc_loop_triangles()
            found.append((np.array([v.co[:2] for v in me.vertices]), [tuple(t.vertices) for t in me.loop_triangles]))
            bpy.data.objects.remove(ob)
        cap = found[1][0][:, 1].max() - found[1][0][:, 1].min()
        _glyphs[key] = (*found[0], cap)
    return _glyphs[key]


def paint(canvas, points, faces):
    """Fill triangles given in pixels."""
    high, wide = canvas.shape
    for t in faces:
        a, b, c = points[t[0]], points[t[1]], points[t[2]]
        x0, x1 = max(int(min(a[0], b[0], c[0])), 0), min(int(max(a[0], b[0], c[0])) + 2, wide)
        y0, y1 = max(int(min(a[1], b[1], c[1])), 0), min(int(max(a[1], b[1], c[1])) + 2, high)
        area = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        if x1 <= x0 or y1 <= y0 or abs(area) < 1e-9:
            continue
        py, px = np.mgrid[y0:y1, x0:x1] + .5
        s = ((b[0] - a[0]) * (py - a[1]) - (b[1] - a[1]) * (px - a[0])) / area
        r = ((c[0] - b[0]) * (py - b[1]) - (c[1] - b[1]) * (px - b[0])) / area
        q = ((a[0] - c[0]) * (py - c[1]) - (a[1] - c[1]) * (px - c[0])) / area
        canvas[y0:y1, x0:x1] |= (s >= -1e-6) & (r >= -1e-6) & (q >= -1e-6)


def shifted(mask, right, down):
    """Mask moved by whole pixels. Row zero is the bottom."""
    out = np.zeros_like(mask)
    h, w = mask.shape
    out[max(-down, 0):h - max(down, 0), max(right, 0):w - max(-right, 0)] = mask[max(down, 0):h - max(-down, 0), max(-right, 0):w - max(right, 0)]
    return out


def grown(mask, pixels):
    out = mask.copy()
    for a in range(12):
        t = a * np.pi / 6
        out |= shifted(mask, int(round(np.cos(t) * pixels)), int(round(np.sin(t) * pixels)))
    return out


def render(sign, w, h, seed):
    """Colour of one sign and a mask of everything that is lettering or border."""
    fine = 2                                            # painted at twice the size, then averaged
    W, H = w * fine, h * fine
    k = W / sign.w
    ink, second = np.zeros((H, W), bool), np.zeros((H, W), bool)
    for text, font, size, centre, spacing in sign.lines:
        pts, faces, cap = letters(text, font, spacing)
        s = size / cap
        span = (pts[:, 0].max() - pts[:, 0].min()) * s
        narrow = min(1, sign.w * (.84 if sign.h < 1 else .80) / span)            # long names are painted narrower, as a sign painter would
        px = ((pts[:, 0] - (pts[:, 0].max() + pts[:, 0].min()) / 2) * s * narrow + sign.w / 2) * k
        py = (pts[:, 1] * s - size / 2 + centre + sign.h / 2) * k
        paint(ink if size > sign.h * .2 or len(sign.lines) > 3 else second, np.stack([px, py], 1), faces)
    y, x = np.mgrid[0:H, 0:W].astype(np.float32)
    side = np.minimum(np.minimum(x, W - 1 - x), np.minimum(y, H - 1 - y)) / k
    line = np.zeros((H, W), bool)
    unit = min(sign.w, sign.h)
    if sign.border != "none":
        line |= (side > unit * .05) & (side < unit * .05 + max(.010, unit * .018))
    if sign.border == "double":
        line |= (side > unit * .09) & (side < unit * .09 + max(.005, unit * .008))
    if sign.ornament:                                   # small diamonds at both ends of the name
        for cx in (sign.w * .05, sign.w * .95):
            line |= (np.abs(x / k - cx) / .07 + np.abs(y / k - sign.h / 2) / .15) < 1
    ground, letter, shade = rgb(sign.ground), rgb(sign.ink), rgb(sign.shade)
    grain = np.random.default_rng(seed).standard_normal((H, W)).astype(np.float32)
    color = np.broadcast_to(ground, (H, W, 3)) * (1 + grain * .02)[..., None] * (.92 + .12 * y / H)[..., None]
    drop = max(1, int(max(s[2] for s in sign.lines) * k * .055))
    thick = np.zeros((H, W), bool)
    for i in range(1, drop + 1):
        thick |= shifted(ink, i, i)
    color = np.where(thick[..., None], shade, color)
    if sign.border != "none":
        rim = grown(ink, max(1, drop // 4)) & ~ink
        color = np.where(rim[..., None], shade * .55 if sign.ink not in (BLACK, NAVY) else ground, color)
    leaf = letter * (.86 + .52 * np.abs(((y / H * 3.1) % 1) - .5))[..., None] if sign.ink == GOLD else np.broadcast_to(letter, (H, W, 3))
    color = np.where((ink | line | second)[..., None], leaf, color)
    average = lambda a: a.reshape(h, fine, w, fine, -1).mean((1, 3))
    return average(color.astype(np.float32)), average((ink | line | second | thick).astype(np.float32))[..., 0]


def square(n, seed, beta, low, high, w, h):
    """Cut a w by h piece from square periodic noise."""
    a = noise(n, seed, beta, low, high)
    return np.tile(a, (h // n + 1, w // n + 1))[:h, :w]


def bake_signs():
    full, high = SIZE["Signs"]
    color, glow = np.full((high, full, 3), .05, np.float32), np.zeros((high, full, 3), np.float32)
    for i, (name, sign) in enumerate(SIGNS.items()):
        x, y, w, h = places()[name]
        face, _ = render(sign, w, h, i)
        v, u = np.mgrid[0:h, 0:w].astype(np.float32)
        dirt = np.clip(.08 + .09 * square(512, 300 + i, 1.8, 2, 200, w, h) + .22 * smooth(.35, 0, v / h), 0, .5)
        scratch = smooth(2.1, 2.7, square(512, 400 + i, 1.0, 20, 240, w, h))
        face = mix(mix(face, rgb(0x3a3126), dirt), rgb(0x6d6250), scratch * .7)
        color[y:y + h, x:x + w] = face
        lamps = max(1, round(sign.w / 1.8))
        pool = sum(np.exp(-(((u / w - (k + .5) / lamps) * sign.w / .75) ** 2)) for k in range(lamps))
        glow[y:y + h, x:x + w] = face * rgb(0xffd9a0) * (np.clip(pool, 0, 1.2) * (.3 + .7 * v / h))[..., None]
    surfaces.write_png(os.path.join(surfaces.OUT, "Signs_BC.png"), color)
    surfaces.write_png(os.path.join(surfaces.OUT, "Signs_E.png"), glow)
    print("surface Signs", len(SIGNS), "used", max(y + h for x, y, w, h in places().values()))


def bake_ads():
    full, high = SIZE["WallAds"]
    out = np.zeros((high, full, 4), np.float32)
    out[..., :3] = rgb(0x6d5a48)
    for i, (name, sign) in enumerate(ADS.items()):
        x, y, w, h = places("WallAds")[name]
        color, drawn = render(sign, w, h, 50 + i)
        v, u = np.mgrid[0:h, 0:w].astype(np.float32) / ADS_PIXELS
        course = np.minimum(v % .075, .075 - v % .075)              # the joints of the brick stay visible under the paint
        large, small = square(512, 500 + i, 2.2, 1, 40, w, h), square(512, 520 + i, 1.1, 12, 250, w, h)
        color = mix(color, rgb(0x8a6a56), np.clip(.30 + large * .10, .1, .6))
        color = color * (.80 + .20 * smooth(.0, .012, course))[..., None] * (1 + small * .05)[..., None]
        edge = np.minimum(np.minimum(u, sign.w - u), np.minimum(v, sign.h - v))
        worn = .82 + large * .16 + small * .17 + drawn * .12 - .5 * smooth(.35, 0, edge) - .10 * smooth(.010, 0, course)
        out[y:y + h, x:x + w, :3] = color
        out[y:y + h, x:x + w, 3] = smooth(.35, .65, worn)
    surfaces.write_png(os.path.join(surfaces.OUT, "WallAds_BC.png"), out)
    print("surface WallAds", len(ADS))


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bake_signs()
    bake_ads()
