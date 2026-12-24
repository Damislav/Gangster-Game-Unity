"""
Draws the materials and ornaments of the interface: walnut, oxblood leather, paper, brass frames, the family medallion, a paper clip.

    python Tools/Fonts/ornaments.py [name ...]

Every picture is an SVG drawing below. The browser that is already on the computer (Edge or Chrome) turns it into a PNG for UI/Textures.
Frames are drawn with 3 pixels to one interface unit, so they stay sharp at 4K. Nothing is downloaded.
"""
import math, os, subprocess, sys, tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "_Project"))
OUT = os.path.join(ASSETS, "UI", "Textures")
FONT = "file:///" + os.path.join(ASSETS, "Resources", "Fonts", "RossiDeco.ttf").replace("\\", "/").replace(" ", "%20")
BROWSERS = [r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", r"C:\Program Files\Google\Chrome\Application\chrome.exe"]

BRASS = """<linearGradient id="brass" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#f6dfa4"/><stop offset=".38" stop-color="#cda557"/><stop offset=".62" stop-color="#a47a34"/><stop offset="1" stop-color="#dcb668"/></linearGradient>
<linearGradient id="dull" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#e6c481"/><stop offset=".5" stop-color="#a67c38"/><stop offset="1" stop-color="#d2aa5c"/></linearGradient>"""


def noise(name, freq, octaves, seed, matrix, w, h, extra=""):
    return f"""<filter id="{name}" x="0" y="0" width="100%" height="100%" color-interpolation-filters="sRGB"><feTurbulence type="fractalNoise" baseFrequency="{freq}" numOctaves="{octaves}" seed="{seed}" stitchTiles="stitch" result="n"/>
<feColorMatrix in="n" type="matrix" values="{matrix}"/>{extra}</filter>"""


def fill(name, w, h, opacity=1):
    return f'<rect width="{w}" height="{h}" filter="url(#{name})" opacity="{opacity}"/>'


def walnut():
    w, h = 1024, 512
    # Long low waves are the grain, short ones the pores.
    a = noise("grain", ".0019 .035", 4, 7, ".34 0 0 0 .02  .20 0 0 0 .008  .135 0 0 0 .003  0 0 0 0 1", w, h)
    b = noise("pores", ".006 .55", 2, 3, "0 0 0 0 .05  0 0 0 0 .02  0 0 0 0 .01  2.6 0 0 0 -1.22", w, h)
    return w, h, a + b, fill("grain", w, h) + fill("pores", w, h, .75)


def leather():
    w = h = 512
    f = f"""<filter id="hide" x="0" y="0" width="100%" height="100%" color-interpolation-filters="sRGB"><feTurbulence type="turbulence" baseFrequency=".078" numOctaves="3" seed="11" stitchTiles="stitch"/>
<feColorMatrix type="matrix" values="0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 1.4 0 0 0 0"/><feDiffuseLighting surfaceScale="1.3" lighting-color="#6b2420" diffuseConstant=".9"><feDistantLight azimuth="235" elevation="58"/></feDiffuseLighting></filter>"""
    return w, h, f, fill("hide", w, h)


def paper(tone, seed):
    def draw():
        w = h = 1024
        r, g, b = tone
        clouds = noise("clouds", ".0039", 4, seed, f".16 0 0 0 {r - .08}  .17 0 0 0 {g - .085}  .20 0 0 0 {b - .10}  0 0 0 0 1", w, h)
        grain = noise("grain", ".43", 2, seed + 1, "0 0 0 0 .32  0 0 0 0 .22  0 0 0 0 .1  .55 0 0 0 -.235", w, h)
        fibre = noise("fibre", ".012 .19", 2, seed + 2, "0 0 0 0 .38  0 0 0 0 .27  0 0 0 0 .13  1.5 0 0 0 -.86", w, h)
        return w, h, clouds + grain + fibre, fill("clouds", w, h) + fill("grain", w, h, .7) + fill("fibre", w, h, .13)
    return draw


def corner():
    """The upper left corner of the brass frame, in interface units."""
    rays = "".join(f'<path d="M2.4 2.4L{2.4 + 13 * math.cos(math.radians(a)):.2f} {2.4 + 13 * math.sin(math.radians(a)):.2f}" stroke-width=".7"/>' for a in range(0, 91, 15))
    return f'<g fill="none" stroke="url(#dull)">{rays}<path d="M2.4 18.5H8V14H14V8H18.5V2.4" stroke-width="1.15"/></g>'


def frame():
    s, u = 288, 3
    size = s / u
    four = "".join(f'<g transform="translate({x} {y}) scale({a} {b})">{corner()}</g>' for x, y, a, b in ((0, 0, 1, 1), (size, 0, -1, 1), (0, size, 1, -1), (size, size, -1, -1)))
    body = f"""<g transform="scale({u})"><rect x=".5" y=".5" width="{size - 1}" height="{size - 1}" fill="none" stroke="#120a06" stroke-width="1"/>
<rect x="1.9" y="1.9" width="{size - 3.8}" height="{size - 3.8}" fill="none" stroke="url(#dull)" stroke-width="1.8"/>
<path d="M18.5 5.6H{size - 18.5}M18.5 {size - 5.6}H{size - 18.5}M5.6 18.5V{size - 18.5}M{size - 5.6} 18.5V{size - 18.5}" stroke="#b58b45" stroke-width=".7" fill="none"/>{four}</g>"""
    return s, s, BRASS, body


def chart():
    """Heavier frame for the street plan: a solid brass moulding with stepped corners, open in the middle."""
    s, u = 288, 3
    size = s / u
    m = 9
    ring = f"M0 0H{size}V{size}H0ZM{m} {m + 6}V{size - m - 6}H{m + 3}V{size - m - 3}H{m + 6}V{size - m}H{size - m - 6}V{size - m - 3}H{size - m - 3}V{size - m - 6}H{size - m}V{m + 6}H{size - m - 3}V{m + 3}H{size - m - 6}V{m}H{m + 6}V{m + 3}H{m + 3}V{m + 6}Z"
    lines = f'<rect x="1.2" y="1.2" width="{size - 2.4}" height="{size - 2.4}" fill="none" stroke="#fbe9ba" stroke-width=".7" opacity=".8"/><rect x="5" y="5" width="{size - 10}" height="{size - 10}" fill="none" stroke="#5a3d16" stroke-width=".8"/><rect x=".4" y=".4" width="{size - .8}" height="{size - .8}" fill="none" stroke="#1a0f07" stroke-width=".8"/>'
    screws = "".join(f'<circle cx="{x}" cy="{y}" r="1.7" fill="#e9cd8b" stroke="#4d3412" stroke-width=".5"/><path d="M{x - 1.1} {y - 1.1}L{x + 1.1} {y + 1.1}" stroke="#4d3412" stroke-width=".6"/>' for x in (7.4, size - 7.4) for y in (7.4, size - 7.4))
    return s, s, BRASS, f'<g transform="scale({u})"><path d="{ring}" fill="url(#dull)" fill-rule="evenodd" stroke="#2a1a08" stroke-width=".7"/>{lines}{screws}</g>'


def crest():
    """The family medallion that hangs over the top strip, with stepped wings."""
    w, h = 1200, 344
    cx, cy, r = 600, 168, 152
    rays = "".join(f'<path d="M{cx} {cy}L{cx + (r - 26) * math.cos(math.radians(a - 2.6)):.1f} {cy + (r - 26) * math.sin(math.radians(a - 2.6)):.1f}L{cx + (r - 26) * math.cos(math.radians(a + 2.6)):.1f} {cy + (r - 26) * math.sin(math.radians(a + 2.6)):.1f}Z"/>' for a in range(0, 360, 12))
    beads = "".join(f'<circle cx="{cx + (r - 13) * math.cos(math.radians(a)):.1f}" cy="{cy + (r - 13) * math.sin(math.radians(a)):.1f}" r="3.6"/>' for a in range(0, 360, 9))
    wing = ""
    for i, (y, length) in enumerate(((62, 400), (88, 330), (114, 262), (140, 200))):
        wing += f'<path d="M{cx + 120} {y}h{length - 26}l26 9l-26 9H{cx + 120}Z" fill="url(#brass)" stroke="#2c1b08" stroke-width="2.5"/>'
    body = f"""<g>{wing}</g><g transform="translate({2 * cx} 0) scale(-1 1)">{wing}</g>
<circle cx="{cx}" cy="{cy + 5}" r="{r + 5}" fill="#0c0603" opacity=".55"/>
<circle cx="{cx}" cy="{cy}" r="{r}" fill="url(#brass)" stroke="#1d1006" stroke-width="4"/><g fill="#5c3f17">{beads}</g>
<circle cx="{cx}" cy="{cy}" r="{r - 25}" fill="#4a1512" stroke="#2a1206" stroke-width="5"/><g fill="#7c2a22">{rays}</g>
<circle cx="{cx}" cy="{cy}" r="{r - 31}" fill="none" stroke="#d9b369" stroke-width="3"/>
<text x="{cx}" y="{cy + 62}" font-family="Rossi" font-size="178" text-anchor="middle" fill="#2a0f0a" transform="translate(4 5)">R</text>
<text x="{cx}" y="{cy + 62}" font-family="Rossi" font-size="178" text-anchor="middle" fill="url(#brass)">R</text>"""
    return w, h, BRASS + f'<style>@font-face{{font-family:Rossi;src:url("{FONT}")}}</style>', body


def rule():
    """A printed divider for paper: two lines that step up to a lozenge in the middle."""
    w, h = 900, 36
    m, y = w / 2, h / 2
    half = f'<path d="M0 {y - 4}H{m - 48}" stroke-width="5"/><path d="M0 {y + 6}H{m - 48}" stroke-width="2.4"/>'
    return w, h, "", f'<g stroke="#fff" fill="none">{half}<g transform="translate({w} 0) scale(-1 1)">{half}</g><path d="M{m - 40} {y}L{m - 28} {y - 9}L{m - 16} {y}L{m - 28} {y + 9}ZM{m + 40} {y}L{m + 28} {y - 9}L{m + 16} {y}L{m + 28} {y + 9}Z" stroke-width="2.4"/><path d="M{m} {y - 14}L{m + 14} {y}L{m} {y + 14}L{m - 14} {y}Z" fill="#fff"/></g>'


def clip():
    w, h = 84, 204
    wire = "M24 60V152A19 19 0 0 0 62 152V38A26 26 0 0 0 10 38V160"
    return w, h, "", f'<g fill="none" stroke-linecap="round" transform="translate(6 4)"><path d="{wire}" stroke="#000" stroke-opacity=".32" stroke-width="8" transform="translate(4 5)"/><path d="{wire}" stroke="#6d6a66" stroke-width="8"/><path d="{wire}" stroke="#d9d6cf" stroke-width="3.4" transform="translate(-1.2 -1)"/></g>'


def torn():
    """A piece torn out of a newspaper. The edge is rough, the middle can be stretched."""
    w, h = 384, 384
    r = [0]

    def rough():
        r[0] = (r[0] * 1103515245 + 12345) % 2 ** 31
        return r[0] / 2 ** 31 * 7
    points = [(6 + i * 12, 5 + rough()) for i in range(31)] + [(w - 5 - rough(), 6 + i * 12) for i in range(31)] + [(w - 6 - i * 12, h - 5 - rough()) for i in range(31)] + [(5 + rough(), h - 6 - i * 12) for i in range(31)]
    line = "M" + "L".join(f"{x:.1f} {y:.1f}" for x, y in points) + "Z"
    return w, h, "", f'<path d="{line}" fill="#d9d2be" stroke="#f4efe0" stroke-width="4"/><path d="{line}" fill="#d9d2be"/>'


def stamp():
    """Rubber stamp frame with worn edges, white so that the ink colour comes from the style."""
    w, h = 384, 144
    worn = noise("worn", ".09", 3, 5, "0 0 0 0 1 0 0 0 0 1 0 0 0 0 1 -9 0 0 0 5.4", w, h, '<feComposite in2="SourceGraphic" operator="in"/>')
    return w, h, worn, f'<g filter="url(#worn)"><rect x="8" y="8" width="{w - 16}" height="{h - 16}" rx="10" fill="none" stroke="#fff" stroke-width="9"/><rect x="22" y="22" width="{w - 44}" height="{h - 44}" rx="4" fill="none" stroke="#fff" stroke-width="3"/></g>'


PICTURES = {
    "walnut": walnut, "leather": leather, "card": paper((.925, .875, .765), 21), "ledger": paper((.865, .885, .775), 41), "manila": paper((.835, .725, .53), 61),
    "frame": frame, "chart": chart, "crest": crest, "rule": rule, "clip": clip, "torn": torn, "stamp": stamp,
}


def shoot(name):
    w, h, defs, body = PICTURES[name]()
    browser = next(b for b in BROWSERS if os.path.exists(b))
    with tempfile.TemporaryDirectory() as folder:
        page = os.path.join(folder, "page.html")
        with open(page, "w", encoding="utf-8") as f:
            f.write(f'<!doctype html><style>html,body{{margin:0;background:transparent;overflow:hidden}}svg{{display:block}}</style><svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}"><defs>{defs}</defs>{body}</svg>')
        subprocess.run([browser, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--allow-file-access-from-files", "--force-device-scale-factor=1", "--default-background-color=00000000",
                        "--user-data-dir=" + os.path.join(folder, "profile"), "--virtual-time-budget=1500", f"--window-size={max(w, 520)},{h}", "--screenshot=" + os.path.join(folder, "shot.png"), "file:///" + page.replace("\\", "/")],
                       check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        crop(os.path.join(folder, "shot.png"), os.path.join(OUT, name + ".png"), w, h)
    print(name, w, "x", h, os.path.getsize(os.path.join(OUT, name + ".png")), "bytes")


def crop(source, target, w, h):
    """Cut the picture out of the browser window, which cannot be narrower than about 500 pixels."""
    import struct, zlib
    raw = open(source, "rb").read()
    at, data = 8, b""
    while at < len(raw):
        size, kind = struct.unpack(">I4s", raw[at:at + 8])
        part = raw[at + 8:at + 8 + size]
        if kind == b"IHDR":
            width, height, depth, colour = struct.unpack(">IIBB", part[:10])
        elif kind == b"IDAT":
            data += part
        at += 12 + size
    assert depth == 8 and colour in (2, 6), (depth, colour)
    n = 4 if colour == 6 else 3
    data, stride, last, rows = zlib.decompress(data), width * n, bytearray(width * n), []
    for y in range(h):
        kind, line = data[y * (stride + 1)], bytearray(data[y * (stride + 1) + 1:(y + 1) * (stride + 1)])
        for x in range(stride):
            a, b, c = line[x - n] if x >= n else 0, last[x], last[x - n] if x >= n else 0
            if kind == 1: line[x] = line[x] + a & 255
            elif kind == 2: line[x] = line[x] + b & 255
            elif kind == 3: line[x] = line[x] + (a + b) // 2 & 255
            elif kind == 4:
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                line[x] = line[x] + (a if pa <= pb and pa <= pc else b if pb <= pc else c) & 255
        rows.append(b"\0" + bytes(line[:w * n]))
        last = line

    def chunk(kind, body):
        return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body))
    with open(target, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, colour, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(b"".join(rows), 9)) + chunk(b"IEND", b""))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for picture in sys.argv[1:] or PICTURES:
        shoot(picture)
