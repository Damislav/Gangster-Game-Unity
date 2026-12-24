"""Bakes the tileable PBR surfaces used by the Rossi Dynasty building kit.

Run from the project root (no third-party downloads, numpy ships with Blender):
    blender -b --factory-startup --python Tools/Blender/surfaces.py

Each surface writes three textures to Assets/_Project/Art/Surfaces:
    <Name>_BC.png  sRGB base colour
    <Name>_N.png   tangent-space normal (OpenGL, +Y up, what Unity expects)
    <Name>_M.png   HDRP mask map: R metallic, G ambient occlusion, B unused, A smoothness
All height fields are in metres, so the normals are physically proportioned.
"""
import os
import struct
import sys
import zlib
import numpy as np

OUT = os.path.join(os.getcwd(), "Assets", "_Project", "Art", "Surfaces")


# --------------------------------------------------------------------------- helpers
def write_png(path, array):
    """Save an (h, w, 3|4) float array in 0..1. Row zero is the bottom of the image."""
    data = (np.clip(array[::-1], 0, 1) * 255 + .5).astype(np.uint8)
    h, w, c = data.shape
    raw = np.empty((h, w * c + 1), np.uint8)
    raw[:, 0] = 0
    raw[:, 1:] = data.reshape(h, w * c)

    def chunk(tag, body):
        return struct.pack(">I", len(body)) + tag + body + struct.pack(">I", zlib.crc32(tag + body))
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6 if c == 4 else 2, 0, 0, 0)))
        f.write(chunk(b"IDAT", zlib.compress(raw.tobytes(), 4)))
        f.write(chunk(b"IEND", b""))


def noise(n, seed, beta=2.0, low=1, high=None):
    """Periodic fractal noise, zero mean and unit deviation. low/high bound the cycles per tile."""
    rng = np.random.default_rng(seed)
    f = np.fft.rfft2(rng.standard_normal((n, n)).astype(np.float32))
    fy = np.fft.fftfreq(n)[:, None] * n
    fx = np.fft.rfftfreq(n)[None, :] * n
    r = np.sqrt(fx * fx + fy * fy)
    amp = np.where(r >= low, np.maximum(r, 1) ** (-beta / 2), 0)
    if high:
        amp = amp * np.exp(-(r / high) ** 2)
    out = np.fft.irfft2(f * amp, s=(n, n)).astype(np.float32)
    out -= out.mean()
    return out / (out.std() + 1e-9)


def blur(a, pixels):
    """Periodic Gaussian blur through the frequency domain."""
    n = a.shape[0]
    fy = np.fft.fftfreq(n)[:, None]
    fx = np.fft.rfftfreq(n)[None, :]
    return np.fft.irfft2(np.fft.rfft2(a) * np.exp(-2 * (np.pi * pixels) ** 2 * (fx * fx + fy * fy)), s=a.shape).astype(np.float32)


def smooth(edge0, edge1, x):
    t = np.clip((x - edge0) / (edge1 - edge0), 0, 1)
    return t * t * (3 - 2 * t)


def rgb(value):
    return np.array([(value >> 16 & 255), (value >> 8 & 255), value & 255], np.float32) / 255


def mix(a, b, t):
    return a + (b - a) * t[..., None]


def save(name, color, height, size, smoothness, ao=None, metal=0.0, flatten=None):
    """Derives normal and occlusion from a height field measured in metres."""
    n = height.shape[0]
    px = size / n
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / (2 * px)
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) / (2 * px)
    if flatten is not None:
        dx, dy = dx * (1 - flatten), dy * (1 - flatten)
    inv = 1 / np.sqrt(dx * dx + dy * dy + 1)
    normal = np.stack([-dx * inv * .5 + .5, -dy * inv * .5 + .5, inv * .5 + .5], -1)
    if ao is None:
        spread = .012 / px
        ao = np.clip(1 + (height - blur(height, spread)) * 85, .25, 1)
    mask = np.stack([np.broadcast_to(np.float32(metal), height.shape), ao, np.ones_like(height), np.clip(smoothness, 0, 1)], -1)
    write_png(os.path.join(OUT, name + "_BC.png"), color)
    write_png(os.path.join(OUT, name + "_N.png"), normal)
    write_png(os.path.join(OUT, name + "_M.png"), mask)
    print("surface", name, n)


def grid(n, size):
    c = (np.arange(n, dtype=np.float32) + .5) / n * size
    return np.meshgrid(c, c)


def courses(n, size, cols, rows, joint, seed, jitter=.0, bond=.5, wobble=0.0):
    """Masonry layout: distance to the nearest joint and a random value per unit."""
    x, y = grid(n, size)
    if wobble:
        x = x + noise(n, seed + 91, 2, 2, 60) * wobble
        y = y + noise(n, seed + 92, 2, 2, 60) * wobble
    ch, cw = size / rows, size / cols
    row = np.floor(y / ch).astype(int) % rows
    shift = (row % 2) * bond
    rng = np.random.default_rng(seed)
    if jitter:
        shift = shift + rng.uniform(-jitter, jitter, rows)[row]
    u = (x / cw + shift) % cols
    col = np.floor(u).astype(int) % cols
    fu, fv = (u % 1) * cw, (y % ch)
    half = joint / 2
    edge_x = np.minimum(fu, cw - fu) - half
    edge_y = np.minimum(fv, ch - fv) - half
    ident = row * cols + col
    return edge_x, edge_y, ident, fu / cw, fv / ch, rng


# -------------------------------------------------------------------------- surfaces
def brick():
    """Common-bond New York tenement brick with lime mortar, soot and a little spalling. 2.4 m tile."""
    n, size = 2048, 2.4
    ex, ey, ident, u, v, rng = courses(n, size, 10, 32, .011, 7, jitter=.03, wobble=.0009)
    units = 320
    tone = rng.normal(0, 1, units).astype(np.float32)[ident]
    proud = rng.normal(0, 1, units).astype(np.float32)[ident]
    burnt = (rng.random(units) < .10)[ident]
    pale = (rng.random(units) < .07)[ident]
    edge = np.minimum(ex, ey) + noise(n, 3, 1.4, 20, 300) * .0011
    body = smooth(0, .0045, edge)
    grain = noise(n, 4, 1.2, 40)
    large = noise(n, 5, 2.4, 1, 14)
    pits = smooth(1.5, 2.4, noise(n, 6, 1.0, 60, 420))
    height = body * (.0075 + proud * .0009) + grain * .00033 * body - pits * .0017 * body + (1 - body) * grain * .0005
    base = mix(rgb(0x8a4a38), rgb(0xa65f46), np.clip(.5 + tone * .28, 0, 1))
    base = mix(base, rgb(0x4c2f2a), burnt * .75)
    base = mix(base, rgb(0xb98664), pale * .6)
    base = base * (1 + grain * .055 + tone * .035)[..., None]
    mortar = rgb(0x8d8071) * (1 + grain * .08)[..., None]
    color = mix(mortar, base, body)
    soot = np.clip(.16 + large * .11, 0, .42)
    color = mix(color, rgb(0x2a2422), soot)
    save("Brick", color, height, size, .17 + body * .07 + grain * .02)


def limestone():
    """Dressed stone for cornices, lintels and civic facades. 2.4 m tile, jointed ashlar."""
    n, size = 1024, 2.4
    ex, ey, ident, u, v, rng = courses(n, size, 2, 4, .006, 17, wobble=.0006)
    edge = np.minimum(ex, ey)
    body = smooth(0, .005, edge)
    grain, large = noise(n, 18, 1.1, 30), noise(n, 19, 2.4, 1, 18)
    streak = noise(n, 20, 2.2, 1, 40)
    tone = rng.normal(0, 1, 8).astype(np.float32)[ident]
    height = body * .004 + grain * .00025 + large * .0002
    color = mix(rgb(0x9c907c), rgb(0xb9ab92), np.clip(.5 + large * .2 + tone * .12, 0, 1)) * (1 + grain * .035)[..., None]
    color = mix(color, rgb(0x3b352e), np.clip(.12 + streak * .1, 0, .4))
    color = mix(color * .55, color, body)
    save("Limestone", color, height, size, .27 + grain * .02)


def cobbles():
    """Granite setts after rain. Standing water collects in the low ground. 12 m tile."""
    n, size = 4096, 12.0
    cols, rows = 50, 92
    ex, ey, ident, u, v, rng = courses(n, size, cols, rows, .012, 23, jitter=.22, wobble=.0042)
    units = cols * rows
    tone = rng.normal(0, 1, units).astype(np.float32)[ident]
    rise = rng.normal(0, 1, units).astype(np.float32)[ident]
    lean = rng.normal(0, 1, units).astype(np.float32)[ident]
    edge = np.minimum(ex, ey) + noise(n, 24, 1.5, 60, 900) * .0017
    dome = smooth(-.002, .030, edge)
    grain = noise(n, 25, 1.15, 120)
    ground = noise(n, 26, 3.2, 1, 9)
    height = dome * .013 + rise * .0016 * dome + (u - .5) * lean * .003 * dome + grain * .00035 * dome + ground * .0042
    # Water finds its own level: anything beneath the surface becomes a flat mirror.
    level = .0065
    water = smooth(-.0016, .0016, level - height) * smooth(.35, 1.05, -ground + noise(n, 27, 2.2, 3, 60) * .22)
    stone = mix(rgb(0x3a3836), rgb(0x5f5a54), np.clip(.5 + tone * .25, 0, 1)) * (1 + grain * .07)[..., None]
    color = mix(rgb(0x1d1a17), stone, dome)
    damp = np.clip(.62 + noise(n, 28, 2.4, 1, 30) * .17, .25, 1)
    color = color * (1 - .33 * damp)[..., None]
    color = mix(color, rgb(0x121211), water * .72)
    smoothness = .40 + damp * .33 * (.55 + .45 * dome) + grain * .015
    smoothness = smoothness + (.965 - smoothness) * water
    save("Cobbles", color, height, size, smoothness, flatten=water * .985)


def sidewalk():
    """Bluestone flags, damp at the joints. 6 m tile."""
    n, size = 2048, 6.0
    ex, ey, ident, u, v, rng = courses(n, size, 4, 5, .011, 33, bond=.5, wobble=.002)
    edge = np.minimum(ex, ey) + noise(n, 34, 1.4, 50, 500) * .0012
    body = smooth(0, .008, edge)
    grain, large = noise(n, 35, 1.2, 80), noise(n, 36, 2.6, 1, 16)
    tone = rng.normal(0, 1, 20).astype(np.float32)[ident]
    crack = smooth(.05, .0, np.abs(noise(n, 37, 2.4, 2, 70))) * smooth(.8, 1.5, noise(n, 38, 2.5, 1, 7))
    height = body * (.006 + tone * .0010) + grain * .0003 - crack * .003
    color = mix(rgb(0x6f6b64), rgb(0x8b857a), np.clip(.5 + tone * .22 + large * .12, 0, 1)) * (1 + grain * .05)[..., None]
    color = mix(color * .42, color, np.clip(body - crack * .6, 0, 1))
    damp = smooth(-.1, 1.2, noise(n, 39, 2.6, 1, 20))
    color = color * (1 - damp * .40)[..., None]
    gum = smooth(2.5, 2.9, noise(n, 40, 1.0, 20, 120))
    color = mix(color, rgb(0x2b2927), gum * .55)
    save("Sidewalk", color, height, size, .28 + damp * .52 + grain * .015, flatten=smooth(.75, 1, damp) * .7)


def roofing():
    """Tar and gravel roofing with seams, patches and a few ponding stains. 8 m tile."""
    n, size = 2048, 8.0
    x, y = grid(n, size)
    grain, large = noise(n, 43, .9, 120), noise(n, 44, 2.5, 1, 14)
    seam = np.abs(((x + noise(n, 45, 2, 1, 14) * .012) % 1.0) - .5)
    lap = smooth(.02, .0, seam)
    patch = smooth(1.15, 1.22, noise(n, 46, 3.0, 2, 8))
    height = grain * .0007 + lap * .004 + patch * .003
    color = mix(rgb(0x2d2a28), rgb(0x4d4741), np.clip(.45 + large * .2 + grain * .09, 0, 1))
    color = mix(color, rgb(0x1a1918), np.clip(lap * .8 + patch * .6, 0, 1))
    pond = smooth(.9, 1.5, large)
    color = color * (1 - pond * .35)[..., None]
    save("Roofing", color, height, size, .2 + pond * .55 + lap * .15, flatten=pond * .6)


def timber():
    """Planed boards for floors, crates and counters. Neutral enough to be stained by the material colour. 2 m tile."""
    n, size = 1024, 2.0
    x, y = grid(n, size)
    boards = 14
    w = size / boards
    ident = np.floor(x / w).astype(int) % boards
    rng = np.random.default_rng(50)
    tone = rng.normal(0, 1, boards).astype(np.float32)[ident]
    offset = rng.integers(0, n, boards)[ident]
    fibre = noise(n, 51, 1.6, 1)
    # Stretch the noise along the board to form continuous grain.
    rows = (np.arange(n)[:, None] // 10 + offset) % n
    grain = blur(fibre[rows, np.arange(n)[None, :]], 1.2)
    ring = np.sin((x * 120 + grain * 2.2 + noise(n, 52, 3, 1, 6) * 5))
    edge = np.minimum(x % w, w - x % w)
    body = smooth(.0, .004, edge)
    height = body * .003 + grain * .00025 + ring * .00008
    color = mix(rgb(0x8c6a4c), rgb(0xb38f69), np.clip(.5 + grain * .16 + ring * .12 + tone * .16, 0, 1))
    color = mix(color * .3, color, body)
    save("Timber", color, height, size, .38 + ring * .03 + tone * .02)


def plaster():
    """Painted walls for interiors, also used for render and enamel panels. 3 m tile."""
    n, size = 1024, 3.0
    grain, large = noise(n, 60, 1.2, 30), noise(n, 61, 2.6, 1, 14)
    height = grain * .0003 + large * .0006
    color = np.ones((n, n, 3), np.float32) * .78 * (1 + large * .035 + grain * .02)[..., None]
    stain = smooth(1.2, 2.4, noise(n, 62, 2.6, 1, 12))
    color = mix(color, rgb(0x6e5c45), stain * .35)
    save("Plaster", color, height, size, .3 + grain * .02)


def paint():
    """Lacquer and iron. A faint orange peel keeps highlights alive under moving lamps. 1 m tile."""
    n, size = 512, 1.0
    grain, large = noise(n, 70, 1.4, 12, 140), noise(n, 71, 2.6, 1, 12)
    scuff = smooth(1.7, 2.6, noise(n, 72, 1.6, 8, 200))
    color = np.ones((n, n, 3), np.float32) * .86 * (1 - scuff * .18 + large * .025)[..., None]
    save("Paint", color, grain * .00003 + scuff * .0001, size, .80 - scuff * .32 + large * .03)


def wool():
    """Herringbone cloth for awnings, seats and bedding. 0.25 m tile."""
    n, size = 512, .25
    x, y = grid(n, size)
    k = 64
    zig = np.abs(((x * k / size / 8) % 2) - 1) * 8
    weave = np.sin((y * k / size + zig) * 2 * np.pi * .5)
    fuzz = noise(n, 80, .8, 30)
    color = np.ones((n, n, 3), np.float32) * (.72 + weave * .05 + fuzz * .04)[..., None]
    save("Wool", color, weave * .00012 + fuzz * .00005, size, .12 + fuzz * .02)


def windows():
    """Eight by four atlas of sash-window interiors: blinds, lace, lamps and dark rooms.

    Cells 0-15 (lower half) are unlit, 16-31 (upper half) glow. The emissive texture only lights the upper half.
    """
    n, cols, rows = 2048, 8, 8
    cell = n // cols
    color = np.zeros((n, n, 3), np.float32)
    glow = np.zeros((n, n, 3), np.float32)
    rng = np.random.default_rng(101)
    v, u = np.mgrid[0:cell, 0:cell].astype(np.float32) / cell
    for k in range(cols * rows):
        lit = k >= 32
        warm = [rgb(0xffb765), rgb(0xffc987), rgb(0xf7a24d), rgb(0xffd9a3)][rng.integers(4)]
        # A lamp somewhere in the room with a wall gradient behind it.
        lx, ly = rng.uniform(.2, .8), rng.uniform(.35, .7)
        pool = np.exp(-((u - lx) ** 2 * 5 + (v - ly) ** 2 * 4))
        room = (.22 + .95 * pool) * rng.uniform(.55, 1.0)
        # Furniture and figures read as silhouettes against the far wall.
        for _ in range(rng.integers(1, 4)):
            cx, w, h = rng.uniform(0, 1), rng.uniform(.07, .2), rng.uniform(.12, .4)
            room = room * (1 - .7 * ((np.abs(u - cx) < w) & (v < h)))
        if rng.random() < .28:
            cx = rng.uniform(.25, .75)
            body = (((u - cx) / .13) ** 2 + ((v - .22) / .30) ** 2 < 1) | (((u - cx) / .055) ** 2 + ((v - .58) / .075) ** 2 < 1)
            room = room * (1 - .8 * body)
        cloth = np.zeros_like(u)
        kind = rng.integers(5)
        fold = .5 + .5 * np.sin(u * rng.uniform(60, 100) + np.sin(v * 5) * .6)
        if kind == 0:                                   # side drapes
            cloth = ((np.abs(u - .5) > .5 - .22 - .05 * v)).astype(np.float32) * (.6 + .4 * fold)
        elif kind == 1:                                 # roller blind, part way down
            cloth = (v > rng.uniform(.35, .75)).astype(np.float32) * .95
        elif kind == 2:                                 # lace across the lower sash
            cloth = (v < .52) * (.45 + .25 * fold)
        elif kind == 3:                                 # full curtains
            cloth = .75 + .25 * fold
        tint = [rgb(0xd9c7a2), rgb(0xa5533d), rgb(0xe8dcc2), rgb(0x5d7a62)][rng.integers(4)]
        body = mix(np.broadcast_to(rgb(0x1a1d20), (cell, cell, 3)), np.broadcast_to(tint * .5, (cell, cell, 3)), cloth)
        light = (room * (1 - cloth * .55))[..., None] * warm * (1 - cloth[..., None] * (1 - tint) * .7)
        r, c = divmod(k, cols)
        area = np.s_[r * cell:(r + 1) * cell, c * cell:(c + 1) * cell]
        color[area] = body * (.55 if not lit else .8)
        if lit:
            glow[area] = light
    write_png(os.path.join(OUT, "Windows_BC.png"), color)
    write_png(os.path.join(OUT, "Windows_E.png"), glow)
    print("surface Windows", n)


def skyline():
    """Distant office facade, 8 x 12 bays with a third of the offices lit. 24 x 36 m tile."""
    n = 1024
    v, u = np.mgrid[0:n, 0:n].astype(np.float32) / n
    bx, by = 12, 16
    cu, cv = (u * bx) % 1, (v * by) % 1
    ident = (np.floor(v * by).astype(int) * bx + np.floor(u * bx).astype(int))
    rng = np.random.default_rng(110)
    pane = smooth(.24, .28, cu) * smooth(.76, .72, cu) * smooth(.2, .23, cv) * smooth(.82, .79, cv)
    lit = (rng.random(bx * by) < .34).astype(np.float32)[ident] * rng.uniform(.4, 1, bx * by).astype(np.float32)[ident]
    warm = np.where((rng.random(bx * by) < .75)[ident][..., None], rgb(0xffbd74), rgb(0xffe2b5))
    large, grain = noise(n, 111, 2.4, 1, 20), noise(n, 112, 1.2, 30)
    wall = mix(rgb(0x8d8069), rgb(0xa8987d), np.clip(.5 + large * .2, 0, 1)) * (1 + grain * .05)[..., None]
    wall = wall * (.82 + .18 * smooth(.1, .2, np.abs(cu - .5) * 2 - .55))[..., None]
    color = mix(wall, rgb(0x1b2125), pane)
    height = (1 - pane) * .18
    mask_smooth = .25 + pane * .6
    save("Skyline", color, height * .12, 24.0, mask_smooth, ao=np.ones((n, n), np.float32))
    write_png(os.path.join(OUT, "Skyline_E.png"), pane[..., None] * lit[..., None] * warm)


def stripes():
    """Canvas awnings: eight stripes, the pale ones weathered. Column atlas of four colourways."""
    n = 1024
    v, u = np.mgrid[0:n, 0:n].astype(np.float32) / n
    ways = [rgb(0x8e2a22), rgb(0x2d5142), rgb(0x24304a), rgb(0x7a4a22)]
    large, grain = noise(n, 120, 2.4, 2, 40), noise(n, 121, .8, 60)
    way = np.clip((v * 4).astype(int), 0, 3)
    dark = np.stack(ways)[way]
    band = ((u * 8) % 1 < .5)[..., None]
    color = np.where(band, dark, rgb(0xd8c8a4)) * (1 + grain * .03 - np.clip(large, 0, 2) * .09)[..., None]
    write_png(os.path.join(OUT, "Canvas_BC.png"), color)
    print("surface Canvas", n)


def blood():
    """Four decals with alpha: a spreading pool, a drip pool and two directional splatters."""
    n = 1024
    half = n // 2
    out = np.zeros((n, n, 4), np.float32)
    nrm = np.zeros((n, n), np.float32)
    v, u = np.mgrid[0:half, 0:half].astype(np.float32) / half - .5
    rng = np.random.default_rng(130)
    for k in range(4):
        field = np.full((half, half), -1., np.float32)
        wob = noise(half, 131 + k, 2.6, 2, 24)
        if k < 2:
            r = np.sqrt((u * (1 + .12 * k)) ** 2 + v ** 2)
            field = np.maximum(field, .30 + wob * .035 - r)
            for _ in range(16 + 14 * k):
                a, d, s = rng.uniform(0, 6.28), rng.uniform(.28, .44), rng.uniform(.004, .022)
                field = np.maximum(field, s - np.sqrt((u - np.cos(a) * d) ** 2 + (v - np.sin(a) * d) ** 2))
        else:
            for _ in range(150):
                t = rng.beta(1.3, 2.2)
                cx, cy = -.4 + t * .82, rng.normal(0, .03 + .16 * t)
                s, stretch = rng.uniform(.003, .03) * (1.15 - t), rng.uniform(1.5, 5)
                ang = np.arctan2(cy, cx + .55)
                du, dv = u - cx, v - cy
                along, across = du * np.cos(ang) + dv * np.sin(ang), -du * np.sin(ang) + dv * np.cos(ang)
                field = np.maximum(field, s - np.sqrt((along / stretch) ** 2 + across ** 2))
            field += wob * .0012
        alpha = smooth(-.0015, .0035, field)
        depth = smooth(0, .05, field)
        tone = mix(np.broadcast_to(rgb(0x8e100c), (half, half, 3)), np.broadcast_to(rgb(0x640806), (half, half, 3)), depth)
        r, c = divmod(k, 2)
        area = np.s_[r * half:(r + 1) * half, c * half:(c + 1) * half]
        out[area] = np.concatenate([tone, alpha[..., None]], -1)
    write_png(os.path.join(OUT, "Blood_BC.png"), out)
    print("surface Blood", n)


def gravel():
    """Pale pebbles rolled into tar. Neutral grey, so one texture gives sand, red and green roofs through the material tint. 6 m tile."""
    n, size = 1024, 6.0
    grain, large = noise(n, 150, .7, 90), noise(n, 151, 2.5, 1, 12)
    x, y = grid(n, size)
    lap = smooth(.03, .0, np.abs((y + noise(n, 152, 2, 1, 14) * .02) % 1.5 - .75))
    patch = smooth(1.25, 1.32, noise(n, 153, 3.0, 2, 9))
    color = mix(rgb(0x8d877c), rgb(0xc3bcae), np.clip(.5 + large * .16 + grain * .15, 0, 1))
    color = mix(color, rgb(0x3a3733), np.clip(lap * .55 + patch * .8, 0, 1))
    pond = smooth(.9, 1.7, large)
    color = color * (1 - pond * .3)[..., None]
    save("Gravel", color, grain * .0012 + lap * .004, size, .16 + pond * .4 + patch * .12)


def corrugated():
    """Galvanised sheet with rust along the laps. Waves run up the sheet. 2.4 m tile."""
    n, size = 1024, 2.4
    x, y = grid(n, size)
    wave = np.sin(x / size * 32 * 2 * np.pi)
    large, streak = noise(n, 160, 2.4, 1, 14), blur(noise(n, 161, 1.5, 4, 80), 1)
    lap = smooth(.05, .0, np.abs(y % 1.2 - .02))
    rust = np.clip(smooth(.3, 1.6, large + streak * .5) + lap * .5, 0, 1)
    color = mix(rgb(0x9aa0a0), rgb(0x767c7d), np.clip(.5 + streak * .2, 0, 1))
    color = mix(color, rgb(0x7d4529), rust * .85) * (.86 + .14 * wave)[..., None]
    save("Corrugated", color, wave * .009 + lap * .003, size, .5 - rust * .32, ao=.85 + .15 * wave)


def slate():
    """Roof slates in staggered courses. 2 m tile."""
    n, size = 1024, 2.0
    ex, ey, ident, u, v, rng = courses(n, size, 8, 10, .004, 170, jitter=.05, wobble=.001)
    tone = rng.normal(0, 1, 80).astype(np.float32)[ident]
    body = smooth(0, .004, np.minimum(ex, ey))
    grain = noise(n, 171, 1.2, 40)
    color = mix(rgb(0x70747b), rgb(0x9b9ea3), np.clip(.5 + tone * .25, 0, 1)) * (1 + grain * .05)[..., None]
    color = mix(color * .3, color, body)
    save("Slate", color, body * (.012 - v * .010) + grain * .0004, size, .34 + tone * .04)


def panes():
    """Four by four atlas of steel factory windows, each about 2.4 m square. The upper half is lit from inside."""
    n, cells = 2048, 4
    cell = n // cells
    color, glow = np.zeros((n, n, 3), np.float32), np.zeros((n, n, 3), np.float32)
    mask = np.zeros((n, n, 4), np.float32)
    rng = np.random.default_rng(180)
    v, u = np.mgrid[0:cell, 0:cell].astype(np.float32) / cell
    for k in range(cells * cells):
        lit, cols, rows = k >= 8, 5, 6
        ident = np.floor(v * rows).astype(int) * cols + np.floor(u * cols).astype(int)
        fu, fv = (u * cols) % 1, (v * rows) % 1
        bar = np.maximum(smooth(.06, .045, np.minimum(fu, 1 - fu)), smooth(.06, .045, np.minimum(fv, 1 - fv)))
        frame = smooth(.022, .018, np.minimum(np.minimum(u, 1 - u), np.minimum(v, 1 - v)))
        steel = np.maximum(bar, frame)
        dirt = rng.uniform(0, 1, cols * rows).astype(np.float32)[ident]
        painted = (rng.random(cols * rows) < .10)[ident]            # panes that were replaced by tin or painted over
        sky = mix(np.broadcast_to(rgb(0x1c2529), u.shape + (3,)), np.broadcast_to(rgb(0x55646a), u.shape + (3,)), np.clip(dirt * .55 + v * .25, 0, 1))
        glass = np.where(painted[..., None], rgb(0x6d6a5c) * .8, sky)
        r, c = divmod(k, cells)
        area = np.s_[r * cell:(r + 1) * cell, c * cell:(c + 1) * cell]
        color[area] = mix(glass, rgb(0x23302b), steel)
        mask[area] = np.stack([np.zeros_like(u), np.ones_like(u), np.ones_like(u), np.where(painted, .3, .86 - dirt * .25) * (1 - steel) + .45 * steel], -1)
        if not lit:
            continue
        light = np.full_like(u, .16)
        for lx in rng.uniform(.1, .9, 3):                           # hanging workshop lamps
            light += .8 * np.exp(-((u - lx) ** 2 * 26 + (v - .74) ** 2 * 18))
        for _ in range(3):                                          # machines and benches
            cx, w, h = rng.uniform(0, 1), rng.uniform(.06, .2), rng.uniform(.15, .42)
            light = light * (1 - .6 * ((np.abs(u - cx) < w) & (v < h)))
        glow[area] = (light * (1 - steel) * np.where(painted, .08, 1 - dirt * .45))[..., None] * rgb(0xffcf8c)
    write_png(os.path.join(OUT, "Panes_BC.png"), color)
    write_png(os.path.join(OUT, "Panes_E.png"), glow)
    write_png(os.path.join(OUT, "Panes_M.png"), mask)
    print("surface Panes", n)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for bake in (brick, limestone, cobbles, sidewalk, roofing, timber, plaster, paint, wool, windows, skyline, stripes, blood, gravel, corrugated, slate, panes):
        if not wanted or bake.__name__ in wanted:
            bake()
