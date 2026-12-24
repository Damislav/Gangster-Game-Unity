"""
Draws "Rossi Deco", the display typeface of the game, and writes it as a TrueType font. No packages are needed.

    python Tools/Fonts/rossi_deco.py

The letters are geometric poster capitals of about 1930: round O and C with a heavy left and a fine right side, high waists on
B, E, F, H and R, a low bar on A. The lower case holds small capitals. All figures share one width, so a clock never shifts.
Units: 1000 to the em, capitals are 700 high. Every shape is built by one of the small functions below, so a letter is easy to change.
"""
import math, os, struct, time

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "Assets", "_Project", "Resources", "Fonts", "RossiDeco.ttf")
CAP = 700
OVER = 9                # round letters reach a little over the line, or they look too small
FIGURE = 590            # width of every figure


# ---------------------------------------------------------------- shapes
# A contour is a list of (x, y, on). Filled shapes run clockwise, holes run the other way.
def area(c):
    return sum(c[i][0] * c[(i + 1) % len(c)][1] - c[(i + 1) % len(c)][0] * c[i][1] for i in range(len(c))) / 2


def solid(c):
    return c if area(c) < 0 else c[::-1]


def hole(c):
    return solid(c)[::-1]


def poly(*p):
    return solid([(x, y, True) for x, y in p])


def box(x0, y0, x1, y1):
    return poly((x0, y0), (x0, y1), (x1, y1), (x1, y0))


def arc(cx, cy, rx, ry, a0, a1):
    """Points of an elliptic arc in degrees, as quadratic curves. Both ends are on the curve."""
    n = max(1, math.ceil(abs(a1 - a0) / 30))
    out, step = [], math.radians((a1 - a0) / n)
    k = 1 / math.cos(step / 2)
    for i in range(n + 1):
        a = math.radians(a0) + i * step
        out.append((cx + rx * math.cos(a), cy + ry * math.sin(a), True))
        if i < n:
            out.append((cx + rx * k * math.cos(a + step / 2), cy + ry * k * math.sin(a + step / 2), False))
    return out


def ellipse(cx, cy, rx, ry):
    return solid(arc(cx, cy, rx, ry, 0, 360)[:-1])


def brush(path, width, n=64):
    """A stroke along path(s) with width(s), s from 0 to 1. For letters like S whose weight changes all the way."""
    left, right = [], []
    for i in range(n + 1):
        s = i / n
        (x, y), (x0, y0), (x1, y1) = path(s), path(max(0, s - 1e-3)), path(min(1, s + 1e-3))
        d = math.hypot(x1 - x0, y1 - y0) or 1
        nx, ny, w = -(y1 - y0) / d, (x1 - x0) / d, width(s) / 2
        left.append((x + nx * w, y + ny * w, True))
        right.append((x - nx * w, y - ny * w, True))
    return solid(left + right[::-1])


def chain(*parts):
    """Join (function, length) pieces to one path."""
    total = sum(l for _, l in parts)

    def at(s):
        t = s * total
        for f, l in parts:
            if t <= l or f is parts[-1][0]:
                return f(min(1, t / l))
            t -= l
    return at


def round_way(cx, cy, rx, ry, a0, a1):
    return (lambda s: (cx + rx * math.cos(math.radians(a0 + (a1 - a0) * s)), cy + ry * math.sin(math.radians(a0 + (a1 - a0) * s))),
            abs(math.radians(a1 - a0)) * (rx + ry) / 2)


def line_way(x0, y0, x1, y1):
    return lambda s: (x0 + (x1 - x0) * s, y0 + (y1 - y0) * s), math.hypot(x1 - x0, y1 - y0)


def bump(s, middle, reach):
    return max(0, math.cos(max(-1, min(1, (s - middle) / reach)) * math.pi / 2)) ** 1.3


# ---------------------------------------------------------------- letters
class Pen:
    """One size of capitals. Heights and widths scale, the strokes keep their weight, so small capitals sit well beside big ones."""

    def __init__(self, high, wide, thick, thin, bar):
        self.H, self.k, self.T, self.t, self.b = high, wide, thick, thin, bar
        self.waist = high * .60        # lower edge of the middle bar in E, F, H and B

    def x(self, v):
        return v * self.k

    # The heart of the design: a round letter with a heavy left and a fine right side.
    def moon(self, w, cut=None):
        H, T, t = self.H, self.T, self.t
        rx, ry, cy = w / 2, H / 2 + OVER, H / 2
        irx, iry, icx = (w - T - t) / 2, ry - self.b * 1.06, (T + w - t) / 2
        if cut is None:
            return [ellipse(rx, cy, rx, ry), hole(ellipse(icx, cy, irx, iry))]
        a = math.degrees(math.acos((cut - rx) / rx))
        i = math.degrees(math.acos(max(-1, min(1, (cut - icx) / irx))))
        return [solid(arc(rx, cy, rx, ry, a, 360 - a) + arc(icx, cy, irx, iry, 360 - i, i))]

    def bowl(self, x0, xr, y0, y1, side, flat):
        """A half round from a stem: straight for a while, then a half circle."""
        ry = (y1 - y0) / 2
        rx = min(xr - x0 - flat, ry * 1.06)
        xc, cy, b = xr - rx, (y0 + y1) / 2, self.b
        outer = [(x0, y0, True), (x0, y1, True)] + arc(xc, cy, rx, ry, 90, -90)
        inner = [(x0 + 4, y0 + b, True), (x0 + 4, y1 - b, True)] + arc(xc, cy, rx - side, ry - b, 90, -90)
        return [solid(outer), hole(inner)]

    def A(s):
        H, w = s.H, s.x(660)
        T, t, p = s.T * 1.13, s.t * 1.1, w * .49
        y = H * .17
        return w, [poly((0, 0), (t, 0), (p + t * .55, H), (p - t * .45, H)), poly((w - T, 0), (w, 0), (p + T * .52, H), (p - t * .45, H)),
                   box(w * .5 * y / H + t * .6, y, w - T * .9 - (w - T - p) * .1, y + s.b)]

    def B(s):
        w, y = s.x(500), s.waist
        return w, [box(0, 0, s.T, s.H)] + s.bowl(s.T - 6, w * .92, y, s.H, s.t * 1.12, s.x(70)) + s.bowl(s.T - 6, w, 0, y + s.b, s.t * 1.12, s.x(70))

    def C(s):
        w = s.H + OVER * 2 if s.k >= 1 else s.x(718)
        return w * .885, s.moon(w, w * .885)

    def D(s):
        w = s.x(640)
        return w, [box(0, 0, s.T, s.H)] + s.bowl(s.T - 6, w, 0, s.H, s.t * 1.12, s.x(90))

    def E(s):
        w, H, b, y = s.x(430), s.H, s.b, s.waist
        return w, [box(0, 0, s.T, H), box(s.T - 6, H - b, w, H), box(s.T - 6, y, w * .84, y + b), box(s.T - 6, 0, w, b)]

    def F(s):
        w, H, b, y = s.x(415), s.H, s.b, s.waist
        return w, [box(0, 0, s.T, H), box(s.T - 6, H - b, w, H), box(s.T - 6, y, w * .84, y + b)]

    def G(s):
        w = s.H + OVER * 2 if s.k >= 1 else s.x(718)
        cut, y = w * .9, s.H * .43
        bar = [box(w * .52, y, cut, y + s.b), box(cut - s.t * 1.1, s.H * .16, cut, y + s.b)]
        return cut, s.moon(w, w * .885) + bar

    def Hh(s):
        w = s.x(610)
        return w, [box(0, 0, s.T, s.H), box(w - s.t * 1.12, 0, w, s.H), box(s.T - 6, s.waist, w - s.t, s.waist + s.b)]

    def I(s):
        return s.T, [box(0, 0, s.T, s.H)]

    def J(s):
        w, H, T, t = s.x(370), s.H, s.T, s.t * 1.1
        ry, y = s.x(205) + OVER, s.H * .27
        cy = ry - OVER
        r = arc(w / 2, cy, w / 2, ry, 0, -180)
        i = arc((t + w - T) / 2, cy, (w - T - t) / 2, ry - s.b, -180, 0)
        return w, [solid([(w, H, True)] + r + [(0, y, True), (t, y, True)] + i + [(w - T, H, True)])]

    def K(s):
        w, H, T, t = s.x(590), s.H, s.T, s.t * 1.15
        y = H * .40
        return w, [box(0, 0, T, H), poly((T - 6, y), (T - 6, y + t * 1.3), (w - t * 1.35 - 14, H), (w - 14, H)),
                   poly((T + s.x(74), y + s.x(92)), (T + s.x(74) + T * .92, y + s.x(170)), (w, 0), (w - T * 1.18, 0))]

    def L(s):
        w = s.x(415)
        return w, [box(0, 0, s.T, s.H), box(s.T - 6, 0, w, s.b)]

    def M(s):
        w, H, T, t = s.x(800), s.H, s.T, s.t * 1.12
        v, y = w * .485, H * .13
        return w, [box(0, 0, t, H), box(w - T, 0, w, H), poly((0, H), (T * 1.02, H), (v + T * .34, y), (v - T * .34, y)),
                   poly((w - T, H), (w - T + 8, H - t * 1.6), (v + T * .34, y), (v - T * .1, y))]

    def N(s):
        w, H, T, t = s.x(640), s.H, s.T, s.t * 1.12
        return w, [box(0, 0, t, H), box(w - t, 0, w, H), poly((0, H), (T * 1.12, H), (w, 0), (w - T * 1.12, 0))]

    def O(s):
        w = s.H + OVER * 2 if s.k >= 1 else s.x(718)
        return w, s.moon(w)

    def P(s):
        w = s.x(500)
        return w, [box(0, 0, s.T, s.H)] + s.bowl(s.T - 6, w, s.H * .38, s.H, s.t * 1.12, s.x(70))

    def Q(s):
        w, shape = s.O()
        T, H = s.T, s.H
        return w, shape + [poly((w * .52, H * .27), (w * .52 + T * .95, H * .27), (w * 1.0, -H * .07), (w * 1.0 - T * 1.15, -H * .07))]

    def R(s):
        w, y = s.x(550), s.H * .42
        return w, [box(0, 0, s.T, s.H)] + s.bowl(s.T - 6, w * .92, y, s.H, s.t * 1.12, s.x(70)) + [
            poly((w * .40, y + s.b * .8), (w * .40 + s.T * 1.06, y + s.b * .8), (w, 0), (w - s.T * 1.2, 0))]

    def S(s):
        w, H, b, T = s.x(480), s.H, s.b * 1.05, s.T
        y, top, low = H * .545, H + OVER - b / 2, b / 2 - OVER
        up, down = w * .43, w * .5 - b * .42
        c = w * .5
        way = chain(round_way(c + s.x(6), (top + y) / 2, up - b * .3, (top - y) / 2, 28, 270), round_way(c + s.x(2), (y + low) / 2, down, (y - low) / 2, 90, -154))
        return w, [brush(way, lambda u: b + (T * 1.02 - b) * bump(u, .49, .34), 90)]

    def Tt(s):
        w = s.x(540)
        return w, [box(0, s.H - s.b, w, s.H), box((w - s.T) / 2, 0, (w + s.T) / 2, s.H - 4)]

    def U(s):
        w, H, T, t = s.x(600), s.H, s.T, s.t * 1.12
        ry = w * .5
        cy = ry - OVER
        return w, [solid([(w, H, True)] + arc(w / 2, cy, w / 2, ry, 0, -180) + [(0, H, True), (T, H, True)] +
                         arc((T + w - t) / 2, cy, (w - T - t) / 2, ry - s.b, -180, 0) + [(w - t, H, True)])]

    def V(s):
        H, w, T, t = s.H, s.x(640), s.T * 1.13, s.t * 1.1
        p = w * .51
        return w, [poly((0, H), (T, H), (p + t * .45, 0), (p - T * .5, 0)), poly((w - t, H), (w, H), (p + t * .45, 0), (p - t * .55, 0))]

    def W(s):
        H, w, T, t = s.H, s.x(940), s.T * 1.1, s.t * 1.1
        a, m, c = w * .285, w * .5, w * .75
        return w, [poly((0, H), (T, H), (a + t * .5, 0), (a - T * .5, 0)), poly((m - t * .6, H), (m + t * .4, H), (a + t * .5, 0), (a - t * .5, 0)),
                   poly((m - T * .55, H), (m + T * .45, H), (c + t * .5, 0), (c - T * .5, 0)), poly((w - t, H), (w, H), (c + t * .5, 0), (c - t * .5, 0))]

    def X(s):
        H, w, T, t = s.H, s.x(610), s.T * 1.2, s.t * 1.25
        return w, [poly((8, H), (8 + T, H), (w, 0), (w - T, 0)), poly((0, 0), (t, 0), (w - 12, H), (w - 12 - t, H))]

    def Y(s):
        H, w, T, t = s.H, s.x(600), s.T * 1.13, s.t * 1.15
        c, y = w * .5, H * .43
        return w, [box(c - s.T / 2, 0, c + s.T / 2, y), poly((0, H), (T, H), (c + s.T * .5, y - 2), (c + s.T * .1, y - 30), (c - s.T / 2, y - 2)),
                   poly((w - t, H), (w, H), (c + s.T / 2, y - 2), (c + s.T * .1, y - 6))]

    def Z(s):
        H, w, T = s.H, s.x(540), s.T * 1.15
        return w, [box(6, H - s.b, w - 4, H), box(0, 0, w, s.b), poly((w - 4 - T, H - 4), (w - 4, H - 4), (T, 4), (0, 4))]


NAMES = dict(H="Hh", T="Tt")
SIDES = {       # room left and right of a letter: stems need the most, round and slanted sides less
    'A': (10, 8), 'B': (72, 40), 'C': (38, 30), 'D': (72, 38), 'E': (72, 34), 'F': (72, 22), 'G': (38, 58), 'H': (72, 66), 'I': (72, 72), 'J': (24, 70),
    'K': (72, 8), 'L': (72, 18), 'M': (66, 72), 'N': (66, 66), 'O': (38, 38), 'P': (72, 26), 'Q': (38, 34), 'R': (72, 10), 'S': (42, 40), 'T': (18, 18),
    'U': (68, 62), 'V': (8, 8), 'W': (8, 8), 'X': (12, 10), 'Y': (6, 6), 'Z': (30, 30)}

BIG = Pen(CAP, 1, 150, 50, 54)
SMALL = Pen(545, .81, 126, 48, 50)


# ---------------------------------------------------------------- figures
def figures():
    H, T, t, b, w = CAP, 142, 54, 56, 480
    out, c, r = {}, w / 2, H / 2 + OVER

    def ring(cx, cy, rx, ry, left, right, flat=b):
        return [ellipse(cx, cy, rx, ry), hole(ellipse(cx + (left - right) / 2, cy, rx - (left + right) / 2, ry - flat))]

    out['0'] = ring(c, H / 2, c, r, T, t)
    out['1'] = [box(c - T / 2 + 20, 0, c + T / 2 + 20, H), poly((c - T / 2 + 24, H), (c - T / 2 + 24, H - 92), (c - 175, H - 168), (c - 175, H - 104))]
    top = 205
    way = chain(round_way(c - 6, H + OVER - b / 2 - top + b / 2, top - 14, top - b / 2, 168, -30), line_way(c - 6 + (top - 14) * math.cos(math.radians(-30)), H + OVER - top - (top - b / 2) * .5, 62, b * .6))
    out['2'] = [brush(way, lambda s: b + (T - b) * bump(s, .52, .42), 90), box(4, 0, w - 6, b)]
    y = H * .53
    up, low = (H + OVER - b / 2 - y) / 2, (y + OVER - b / 2) / 2
    three = chain(round_way(c - 22, y + up, 168, up, 152, -90), round_way(c - 22, y - low, 200, low, 90, -154))
    out['3'] = [brush(chain(round_way(c - 22, y + up, 166, up, 152, -90)), lambda s: b + (T * .92 - b) * bump(s, .62, .4), 60),
                brush(chain(round_way(c - 22, y - low, 196, low, 90, -154)), lambda s: b + (T - b) * bump(s, .40, .42), 60)]
    out['4'] = [box(w - T - 62, 0, w - 62, H), box(0, 168, w, 168 + b), poly((0, 168), (0, 168 + b), (w - T - 62, H), (w - T * .5 - 62, H), (w - T - 58, H - 86), (76, 168))]
    ry = 226
    out['5'] = [box(70, H - b, w - 34, H), box(70, H * .5 - 20, 70 + t * 1.12, H - 4),
                brush(chain(round_way(c - 24, ry - OVER, 226 - T / 2 + 32, ry - b / 2, 132, -152)), lambda s: b + (T - b) * bump(s, .5, .46), 80)]
    ry = 222
    six = ring(c, ry - OVER, c, ry, T, t)
    lift = chain(round_way(250, ry - OVER, 250 - T / 2, H - ry + OVER * 2 - b / 2, 180, 68))
    out['6'] = six + [brush(lift, lambda s: T + (b - T) * min(1, s * 1.15) ** .8, 60)]
    nine = [[(w - x, H - y, on) for x, y, on in q] for q in out['6']]
    out['9'] = nine
    out['7'] = [box(6, H - b, w - 4, H), poly((w - 4 - T * 1.08, H - 4), (w - 4, H - 4), (190, 0), (190 - T * 1.05, 0))]
    out['8'] = ring(c, H - 172 + OVER, 186, 172, T * .9, t) + ring(c, 210 - OVER, c, 210, T, t)
    return {k: (w, v) for k, v in out.items()}


# ---------------------------------------------------------------- signs
def signs():
    H, T, t, b = CAP, 122, 52, 56
    dot = 62

    def round_dot(x, y, r=dot):
        return ellipse(x, y, r, r)

    def comma(x, y):
        return [round_dot(x, y), poly((x + dot - 2, y - 6), (x + 4, y - 20), (x - 40, y - 150), (x - 4, y - 150))]

    out = {}
    out['.'] = (dot * 2, [round_dot(dot, dot - 6)], 40, 40)
    out[','] = (dot * 2, comma(dot, dot - 6), 40, 40)
    out[':'] = (dot * 2, [round_dot(dot, dot + 40), round_dot(dot, 430)], 48, 48)
    out[';'] = (dot * 2, comma(dot, dot + 10) + [round_dot(dot, 430)], 48, 48)
    out['!'] = (T, [poly((0, H), (T, H), (T * .66, 190), (T * .34, 190)), round_dot(T / 2, dot - 6)], 60, 60)
    w = 420
    hook = chain(round_way(w / 2, H + OVER - 200, 178, 200 - b / 2, 165, -62), line_way(w / 2 + 178 * math.cos(math.radians(-62)), H + OVER - 200 - (200 - b / 2) * math.sin(math.radians(62)), w / 2 - 8, 190))
    out['?'] = (w, [brush(hook, lambda s: b + (T * .95 - b) * bump(s, .5, .4), 70), round_dot(w / 2 - 8, dot - 6)], 34, 30)
    quote = lambda x: poly((x, H), (x + 74, H), (x + 54, H - 220), (x + 20, H - 220))
    out["'"] = (74, [quote(0)], 40, 40)
    out['"'] = (200, [quote(0), quote(126)], 40, 40)
    tail = lambda x: [round_dot(x, H - dot, 54), poly((x + 53, H - dot - 4), (x + 2, H - dot - 16), (x - 32, H - 210), (x, H - 210))]
    turn = lambda q, x, y: [[(2 * x - px, 2 * y - py, on) for px, py, on in c] for c in q]
    out['\u2019'] = (108, tail(54), 34, 34)
    out['\u2018'] = (108, turn(tail(54), 54, H - 105), 34, 34)
    out['\u201d'] = (248, tail(54) + tail(194), 34, 34)
    out['\u201c'] = (248, turn(tail(54), 54, H - 105) + turn(tail(194), 194, H - 105), 34, 34)
    out['-'] = (230, [box(0, 262, 230, 262 + b + 6)], 44, 44)
    out['\u2013'] = (420, [box(0, 262, 420, 262 + b)], 44, 44)
    out['\u2014'] = (760, [box(0, 262, 760, 262 + b)], 44, 44)
    out['_'] = (500, [box(0, -120, 500, -120 + b)], 0, 0)
    out['('] = (190, [solid(arc(330, 290, 330, 500, 122, 238) + arc(420, 290, 350, 520, 236, 124))], 50, 24)
    out[')'] = (190, [[(190 - x, y, on) for x, y, on in c][::-1] for c in out['('][1]], 24, 50)
    out['['] = (190, [box(0, -110, t * 1.2, 760), box(0, 760 - b, 190, 760), box(0, -110, 190, -110 + b)], 60, 24)
    out[']'] = (190, [box(190 - t * 1.2, -110, 190, 760), box(0, 760 - b, 190, 760), box(0, -110, 190, -110 + b)], 24, 60)
    out['/'] = (400, [poly((0, -60), (t * 1.25, -60), (400, 760), (400 - t * 1.25, 760))], 14, 14)
    out['+'] = (430, [box(0, 296, 430, 296 + b), box(215 - b / 2, 110, 215 + b / 2, 540)], 50, 50)
    out['='] = (430, [box(0, 220, 430, 220 + b), box(0, 380, 430, 380 + b)], 50, 50)
    out['<'] = (400, [poly((0, 300), (0, 352), (400, 560), (400, 494), (78, 326), (400, 158), (400, 92))], 50, 50)
    out['>'] = (400, [poly((400, 300), (400, 352), (0, 560), (0, 494), (322, 326), (0, 158), (0, 92))], 50, 50)
    out['*'] = (330, [poly(*[(165 + math.cos(math.radians(90 + 36 * i)) * (165 if i % 2 == 0 else 66), 540 + math.sin(math.radians(90 + 36 * i)) * (165 if i % 2 == 0 else 66)) for i in range(10)])], 40, 40)
    out['\u2022'] = (150, [round_dot(75, 330, 75)], 60, 60)
    out['\u00b7'] = (110, [round_dot(55, 320, 55)], 60, 60)
    out['\u00b0'] = (230, [ellipse(115, 585, 115, 115), hole(ellipse(115, 585, 66, 66))], 30, 30)
    out['\u00d7'] = (360, [poly((0, 160), (44, 116), (360, 432), (316, 476)), poly((0, 432), (44, 476), (360, 160), (316, 116))], 50, 50)
    out['#'] = (560, [poly((90, 0), (148, 0), (258, 700), (200, 700)), poly((320, 0), (378, 0), (488, 700), (430, 700)), box(0, 210, 510, 210 + b), box(46, 440, 556, 440 + b)], 40, 40)
    ring = lambda x, y: [ellipse(x, y, 140, 160), hole(ellipse(x + 10, y, 82, 116))]
    out['%'] = (700, ring(140, 540) + ring(560, 160) + [poly((120, 0), (176, 0), (580, 700), (524, 700))], 40, 40)
    # The dollar: the S of the figures with a line above and below it.
    w, s = Pen(CAP, 1, 140, 54, 58).S()
    out['$'] = (w, s + [box(w / 2 - 26, 640, w / 2 + 26, 790), box(w / 2 - 26, -90, w / 2 + 26, 60)], 55, 55)
    w, c = Pen(CAP, .72, 112, 54, 56).C()
    out['\u00a2'] = (w, c + [box(w / 2, 640, w / 2 + 50, 780), box(w / 2, -80, w / 2 + 50, 60)], 60, 60)
    # Ampersand: a small ring on a large open one, with a straight heavy leg.
    amp = [ellipse(258, 536, 158, 172), hole(ellipse(268, 536, 96, 116))]
    amp += [ellipse(232, 210, 232, 219), hole(ellipse(246, 212, 134, 158))]
    amp += [poly((118, 470), (118 + T * 1.15, 470), (650, 0), (650 - T * 1.25, 0)), poly((560, 330), (620, 330), (470, 62), (392, 30), (392, 74))]
    out['&'] = (650, amp, 40, 14)
    return out


ACCENTS = {'\u00c0': ('A', -1), '\u00c8': ('E', -1), '\u00c9': ('E', 1), '\u00cc': ('I', -1), '\u00d2': ('O', -1), '\u00d9': ('U', -1),
           '\u00e0': ('a', -1), '\u00e8': ('e', -1), '\u00e9': ('e', 1), '\u00ec': ('i', -1), '\u00f2': ('o', -1), '\u00f9': ('u', -1)}


def alphabet():
    """Every character: (advance, contours)."""
    glyphs = {' ': (250, []), '\u00a0': (250, [])}

    def put(ch, width, contours, left, right):
        glyphs[ch] = (round(width + left + right), [[(x + left, y, on) for x, y, on in c] for c in contours])

    for pen, lower, tight in ((BIG, False, 1), (SMALL, True, .86)):
        for ch, (left, right) in SIDES.items():
            w, contours = getattr(pen, NAMES.get(ch, ch))()
            put(ch.lower() if lower else ch, w, contours, left * tight + 7, right * tight + 7)
    for ch, (w, contours) in figures().items():
        put(ch, w, contours, (FIGURE - w) / 2, (FIGURE - w) / 2)
    for ch, (w, contours, left, right) in signs().items():
        put(ch, w, contours, left, right)
    for ch, (base, way) in ACCENTS.items():
        adv, contours = glyphs[base]
        top, m = (CAP if base.isupper() else SMALL.H) + 40, adv / 2
        glyphs[ch] = (adv, contours + [poly((m - 30 * way - 30, top), (m - 30 * way + 24, top), (m + 60 * way + 40, top + 130), (m + 60 * way - 40, top + 130))])
    return glyphs


# ---------------------------------------------------------------- kerning
def flat(contour):
    """A contour as straight pieces, for measuring."""
    out, n = [], len(contour)
    for i in range(n):
        x, y, on = contour[i]
        if on:
            out.append((x, y))
            continue
        ax, ay, _ = contour[i - 1]
        bx, by, _ = contour[(i + 1) % n]
        out += [((1 - s) ** 2 * ax + 2 * s * (1 - s) * x + s * s * bx, (1 - s) ** 2 * ay + 2 * s * (1 - s) * y + s * s * by) for s in (.25, .5, .75)]
    return out


def profile(adv, contours, levels):
    """Free room beside the letter at each height."""
    left, right = [None] * len(levels), [None] * len(levels)
    for c in contours:
        p = flat(c)
        for i in range(len(p)):
            (x0, y0), (x1, y1) = p[i], p[(i + 1) % len(p)]
            for k, y in enumerate(levels):
                if min(y0, y1) <= y <= max(y0, y1) and y0 != y1:
                    x = x0 + (x1 - x0) * (y - y0) / (y1 - y0)
                    left[k] = x if left[k] is None else min(left[k], x)
                    right[k] = adv - x if right[k] is None else min(right[k], adv - x)
    return left, right


def kerning(glyphs):
    """Even out the white between letters. A pair moves together until its white is close to that of two stems."""
    levels = [15 + 30 * i for i in range(23)]
    letters = [c for c in glyphs if c.isalpha()] + list(".,'\u2019-")
    sides = {c: profile(*glyphs[c], levels) for c in letters}
    deep, near = 150, 72
    pairs = {}

    def white(a, b, top):
        room, least = [], 1e9
        for k, y in enumerate(levels):
            if y > top:
                break
            r, l = sides[a][1][k], sides[b][0][k]
            if r is not None and l is not None:
                least = min(least, r + l)
            room.append(min(deep, r if r is not None else deep) + min(deep, l if l is not None else deep))
        return sum(room) / len(room), least

    for a in letters:
        for b in letters:
            if a.islower() and b.isupper():
                continue
            top = CAP if a.isupper() or b.isupper() else SMALL.H
            if a.isupper() and b.islower():
                top = SMALL.H
            mean, least = white(a, b, top)
            want = 160 if top == CAP else 146
            move = -(mean - want) * .62
            if move > 0:
                move = 0
            move = max(move, -(least - near) if least < 1e9 else -120, -118)
            if a in ".,'\u2019-" and b in ".,'\u2019-":
                continue
            if move <= -14:
                pairs[a, b] = round(move)
    return pairs


# ---------------------------------------------------------------- font file
def tables(glyphs, pairs):
    order = ['\0'] + sorted(glyphs)
    glyphs = dict(glyphs)
    glyphs['\0'] = (500, [box(60, 0, 440, 700), hole(box(110, 50, 390, 650))])
    index = {c: i for i, c in enumerate(order)}
    glyf, loca, hmtx, most, shapes, bounds = b'', [0], b'', 0, 0, []
    for ch in order:
        adv, contours = glyphs[ch]
        contours = [[(round(x), round(y), on) for x, y, on in c] for c in contours]
        points = [p for c in contours for p in c]
        lsb = min((p[0] for p in points), default=0)
        hmtx += struct.pack('>Hh', adv, lsb)
        if points:
            xs, ys = [p[0] for p in points], [p[1] for p in points]
            bounds.append((min(xs), min(ys), max(xs), max(ys), adv))
            data = struct.pack('>hhhhh', len(contours), min(xs), min(ys), max(xs), max(ys))
            end = -1
            for c in contours:
                end += len(c)
                data += struct.pack('>H', end)
            data += struct.pack('>H', 0)
            flags, dx, dy, px, py = b'', b'', b'', 0, 0
            for i, (x, y, on) in enumerate(points):
                # Bit 6 of the first flag tells the rasterizer that shapes overlap.
                flags += bytes([(1 if on else 0) | (64 if i == 0 else 0)])
                dx += struct.pack('>h', x - px)
                dy += struct.pack('>h', y - py)
                px, py = x, y
            data += flags + dx + dy
            data += b'\0' * (-len(data) % 4)
            glyf += data
            most, shapes = max(most, len(points)), max(shapes, len(contours))
        loca.append(len(glyf))
    x0, y0, x1, y1 = min(b[0] for b in bounds), min(b[1] for b in bounds), max(b[2] for b in bounds), max(b[3] for b in bounds)
    widest = max(b[4] for b in bounds)
    ascent, descent, stamp = 800, -190, 2082844800 + 1767225600      # a fixed date keeps the file identical from run to run
    out = {}
    out['head'] = struct.pack('>IIIIHHQQhhhhHHhhh', 0x10000, 0x10000, 0, 0x5F0F3CF5, 0x000B, 1000, stamp, stamp, x0, y0, x1, y1, 0, 8, 2, 1, 0)
    out['hhea'] = struct.pack('>IhhhHhhhhhhhhhhhH', 0x10000, ascent, descent, 0, widest, min(b[0] for b in bounds), min(b[4] - b[2] for b in bounds), x1, 1, 0, 0, 0, 0, 0, 0, 0, len(order))
    out['maxp'] = struct.pack('>IHHHHHHHHHHHHHH', 0x10000, len(order), most, shapes, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0)
    out['OS/2'] = struct.pack('>HhHHHhhhhhhhhhhh', 4, 600, 500, 5, 0, 600, 600, 0, 75, 600, 600, 0, 350, 50, 300, 0) + bytes([2, 0, 5, 3, 6, 0, 0, 2, 0, 3]) + \
        struct.pack('>IIII4sHHHhhhHHII', 1, 0, 0, 0, b'ROSI', 0x40, 0x20, max(map(ord, order)), ascent, descent, 0, 900, 220, 1, 0) + struct.pack('>hhHHH', SMALL.H, CAP, 0, 32, 2)
    out['hmtx'], out['glyf'], out['loca'] = hmtx, glyf, b''.join(struct.pack('>I', o) for o in loca)
    out['cmap'] = character_map(index)
    out['name'] = names()
    out['post'] = struct.pack('>IIhhIIIII', 0x30000, 0, -100, 50, 0, 0, 0, 0, 0)
    out['GPOS'] = positions(pairs, index)
    out['kern'] = old_kerning(pairs, index)
    return out


def character_map(index):
    codes = sorted((ord(c), i) for c, i in index.items() if c != '\0')
    runs = []
    for code, glyph in codes:
        if runs and runs[-1][1] + 1 == code and runs[-1][2] + code - runs[-1][0] == glyph:
            runs[-1][1] = code
        else:
            runs.append([code, code, glyph])
    runs.append([0xFFFF, 0xFFFF, 0])
    n = len(runs)
    p = 2 ** int(math.log2(n))
    body = struct.pack('>HHHH', n * 2, p * 2, int(math.log2(p)), (n - p) * 2)
    body += b''.join(struct.pack('>H', r[1]) for r in runs) + struct.pack('>H', 0) + b''.join(struct.pack('>H', r[0]) for r in runs)
    body += b''.join(struct.pack('>H', (r[2] - r[0]) % 65536 if r[0] != 0xFFFF else 1) for r in runs) + struct.pack('>H', 0) * n
    sub = struct.pack('>HHH', 4, len(body) + 6, 0) + body
    return struct.pack('>HHHHIHHI', 0, 2, 0, 3, 20, 3, 1, 20) + sub


def names():
    words = {0: "Drawn for the game Rossi Dynasty", 1: "Rossi Deco", 2: "Regular", 3: "Rossi Deco 1.0", 4: "Rossi Deco", 5: "Version 1.000", 6: "RossiDeco-Regular"}
    head, text = b'', b''
    for key, value in words.items():
        raw = value.encode('utf-16-be')
        head += struct.pack('>HHHHHH', 3, 1, 0x409, key, len(raw), len(text))
        text += raw
    return struct.pack('>HHH', 0, len(words), 6 + len(head)) + head + text


def positions(pairs, index):
    """GPOS table with one kerning lookup."""
    first = {}
    for (a, b), move in pairs.items():
        first.setdefault(index[a], []).append((index[b], move))
    ids = sorted(first)
    sets, offsets, at = b'', [], 10 + 2 * len(ids)
    for g in ids:
        offsets.append(at + len(sets))
        rows = sorted(first[g])
        sets += struct.pack('>H', len(rows)) + b''.join(struct.pack('>Hh', b, m) for b, m in rows)
    cover = struct.pack('>HH', 1, len(ids)) + b''.join(struct.pack('>H', g) for g in ids)
    pair = struct.pack('>HHHHH', 1, at + len(sets), 4, 0, len(ids)) + b''.join(struct.pack('>H', o) for o in offsets) + sets + cover
    lookup = struct.pack('>HH', 1, 4) + struct.pack('>HHHH', 2, 0, 1, 8) + pair
    feature = struct.pack('>H4sH', 1, b'kern', 8) + struct.pack('>HHH', 0, 1, 0)
    lang = struct.pack('>HHHH', 0, 0xFFFF, 1, 0)
    script = struct.pack('>HH', 4, 0) + lang
    scripts = struct.pack('>H4sH4sH', 2, b'DFLT', 14, b'latn', 14) + script
    return struct.pack('>IHHH', 0x10000, 10, 10 + len(scripts), 10 + len(scripts) + len(feature)) + scripts + feature + lookup


def old_kerning(pairs, index):
    """The older kern table, for text engines that do not read GPOS."""
    rows = sorted((index[a], index[b], m) for (a, b), m in pairs.items())
    n = len(rows)
    p = 2 ** int(math.log2(n))
    data = struct.pack('>HHHH', n, p * 6, int(math.log2(p)), (n - p) * 6) + b''.join(struct.pack('>HHh', *r) for r in rows)
    return struct.pack('>HH', 0, 1) + struct.pack('>HHH', 0, len(data) + 6, 1) + data


def checksum(data):
    data += b'\0' * (-len(data) % 4)
    return sum(struct.unpack('>%dI' % (len(data) // 4), data)) & 0xFFFFFFFF


def write(path, parts):
    tags = sorted(parts)
    n = len(tags)
    p = 2 ** int(math.log2(n))
    head, body, at = struct.pack('>IHHHH', 0x10000, n, p * 16, int(math.log2(p)), (n - p) * 16), b'', 12 + 16 * n
    for tag in tags:
        data = parts[tag]
        head += struct.pack('>4sIII', tag.encode(), checksum(data), at + len(body), len(data))
        body += data + b'\0' * (-len(data) % 4)
    raw = bytearray(head + body)
    spot = 12 + 16 * tags.index('head') + 8
    spot = struct.unpack('>I', raw[spot:spot + 4])[0] + 8
    raw[spot:spot + 4] = struct.pack('>I', (0xB1B0AFBA - checksum(bytes(raw))) & 0xFFFFFFFF)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, 'wb') as f:
        f.write(raw)


if __name__ == "__main__":
    letters = alphabet()
    kerns = kerning(letters)
    write(os.path.normpath(OUT), tables(letters, kerns))
    print(len(letters), "characters,", len(kerns), "kerning pairs,", os.path.getsize(OUT), "bytes")
