"""Small mesh library shared by every Rossi Dynasty Blender script.

Geometry is written in Unity space (x right, y up, z forward, metres) and converted when a mesh is created,
so numbers here match what you see in the Unity Inspector. UVs are in metres. Unity materials set
tiling = 1 / tile size, which keeps brick courses at true scale on every building.
"""
import math
import os
import random
import bpy
import numpy as np

ROOT = os.getcwd()
MODELS = os.path.join(ROOT, "Assets", "_Project", "Art", "Models")
FONT = "C:/Windows/Fonts/georgiab.ttf"


def V(x, y, z):
    return np.array([x, y, z], float)


def unit(v):
    return v / (np.linalg.norm(v) + 1e-12)


def turn(axis, degrees):
    """Rotation matrix about a Unity axis: 'x', 'y' or 'z'."""
    a = math.radians(degrees)
    c, s = math.cos(a), math.sin(a)
    return {"x": np.array([[1, 0, 0], [0, c, -s], [0, s, c]]),
            "y": np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]]),
            "z": np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])}[axis]


class Frame:
    """A wall-aligned coordinate system: u along the wall, v up, d out of the wall."""

    def __init__(self, origin, right, out):
        self.o, self.r, self.n, self.up = np.array(origin, float), np.array(right, float), np.array(out, float), V(0, 1, 0)

    def p(self, u, v, d=0.0):
        return self.o + self.r * u + self.up * v + self.n * d

    @property
    def basis(self):
        return np.stack([self.r, self.up, self.n], 1)


class Mesh:
    """Accumulates faces per material, then becomes one Blender object."""

    def __init__(self, name):
        self.name, self.verts, self.faces, self.uvs, self.mats, self.slots = name, [], [], [], [], {}

    def slot(self, material):
        return self.slots.setdefault(material, len(self.slots))

    def face(self, material, points, out=None, uv=None):
        """One polygon. 'out' fixes the winding. UVs default to a metric projection on the dominant axis."""
        pts = [np.asarray(p, float) for p in points]
        n = np.zeros(3)
        for i in range(len(pts)):                       # Newell's method also copes with concave outlines
            a, b = pts[i], pts[(i + 1) % len(pts)]
            n += np.cross(a, b)
        if out is not None and np.dot(n, out) > 0:      # mirrored on export, so inward here is outward in Unity
            pts = pts[::-1]
            uv = uv[::-1] if uv is not None else None
        if uv is None:
            k = int(np.argmax(np.abs(n)))
            uv = [(p[2], p[1]) if k == 0 else (p[0], p[2]) if k == 1 else (p[0], p[1]) for p in pts]
        base = len(self.verts)
        self.verts.extend(pts)
        self.faces.append(tuple(range(base, base + len(pts))))
        self.uvs.append(uv)
        self.mats.append(self.slot(material))

    def quad(self, material, center, right, up, out, uv=None):
        a = np.asarray(center, float) - (np.asarray(right) + np.asarray(up)) / 2
        self.face(material, [a, a + right, a + right + up, a + up], out, uv)

    def box(self, material, center, size, basis=None, bevel=0.0, skip=""):
        """Axis or basis aligned box. bevel chamfers the edges so they catch a highlight. skip drops faces, e.g. '-y'."""
        c, s = np.asarray(center, float), np.asarray(size, float)
        m = np.eye(3) if basis is None else basis
        h = s / 2
        b = min(bevel, h.min() * .49)
        for axis in range(3):
            i, j = (axis + 1) % 3, (axis + 2) % 3
            for sign in (-1, 1):
                if ("-" if sign < 0 else "+") + "xyz"[axis] in skip.split(","):
                    continue
                n = m[:, axis] * sign
                q = []
                for a, e in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                    local = np.zeros(3)
                    local[axis], local[i], local[j] = sign * h[axis], a * (h[i] - b), e * (h[j] - b)
                    q.append(c + m @ local)
                uv = None
                if basis is not None:
                    o = float(c.sum()) * .37
                    flat = [(a * h[i], e * h[j]) for a, e in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
                    swap = axis == 2 or axis == 0
                    uv = [((y, x) if axis == 0 else (x, y) if axis == 2 else (y, x)) for x, y in flat]
                    uv = [(x + o, y + o) for x, y in uv] if swap else [(x + o, y) for x, y in uv]
                self.face(material, q, n, uv)
        if b <= 0:
            return
        for axis in range(3):                           # twelve chamfered edges
            i, j = (axis + 1) % 3, (axis + 2) % 3
            for a in (-1, 1):
                for e in (-1, 1):
                    q = []
                    for t, (bi, bj) in ((-1, (0, b)), (1, (0, b)), (1, (b, 0)), (-1, (b, 0))):
                        local = np.zeros(3)
                        local[axis], local[i], local[j] = t * (h[axis] - b), a * (h[i] - bi), e * (h[j] - bj)
                        q.append(c + m @ local)
                    n = m[:, i] * a + m[:, j] * e
                    self.face(material, q, n)
        for sx in (-1, 1):
            for sy in (-1, 1):
                for sz in (-1, 1):
                    g = np.array([sx, sy, sz]) * h
                    tri = [c + m @ (g - np.array([sx, sy, sz]) * b * (1 - np.eye(3)[k])) for k in range(3)]
                    self.face(material, tri, m @ np.array([sx, sy, sz], float))

    def fbox(self, material, f, u, v, d, size, bevel=0.0, skip=""):
        """Box placed in a wall frame. size = (along wall, height, depth)."""
        b = f.basis
        if np.linalg.det(b) < 0:
            b = np.stack([-f.r, f.up, f.n], 1)
        axis_aligned = np.abs(np.abs(b).max(0) - 1).max() < 1e-6
        if axis_aligned and not skip:
            world = np.abs(b @ np.diag(size)).sum(1)
            self.box(material, f.p(u, v, d), world, None, bevel)
        else:
            self.box(material, f.p(u, v, d), size, b, bevel, skip)

    def bar(self, material, a, b, width, depth=None, bevel=0.0):
        """Rectangular beam between two points."""
        a, b = np.asarray(a, float), np.asarray(b, float)
        y = unit(b - a)
        ref = V(0, 0, 1) if abs(y[2]) < .9 else V(1, 0, 0)
        x = unit(np.cross(y, ref))
        self.box(material, (a + b) / 2, (width, np.linalg.norm(b - a), depth or width), np.stack([x, y, np.cross(x, y)], 1), bevel)

    def loft(self, material, rings, close=True, caps=(True, True), uvscale=1.0):
        """Smooth skin through rings of equal point count. Vertices are shared so normals stay smooth."""
        rings = [np.asarray(r, float) for r in rings]
        n = len(rings[0])
        base = len(self.verts)
        for r in rings:
            self.verts.extend(list(r))
        centre = sum(r.mean(0) for r in rings) / len(rings)
        along = np.cumsum([0] + [np.linalg.norm(rings[i + 1].mean(0) - rings[i].mean(0)) + 1e-4 for i in range(len(rings) - 1)])
        girth = np.cumsum([0] + [np.linalg.norm(rings[0][(i + 1) % n] - rings[0][i]) for i in range(n)])
        s = self.slot(material)
        # Decide the winding once, from the signed volume of the skin.
        vol = 0.0
        quads = []
        for i in range(len(rings) - 1):
            for j in range(n if close else n - 1):
                k = (j + 1) % n
                q = (i * n + j, i * n + k, (i + 1) * n + k, (i + 1) * n + j)
                quads.append((q, [(girth[j], along[i]), (girth[j + 1], along[i]), (girth[j + 1], along[i + 1]), (girth[j], along[i + 1])]))
                p = [self.verts[base + t] - rings[i].mean(0) for t in q]
                vol += np.dot(np.cross(p[1] - p[0], p[3] - p[0]), (p[0] + p[2]) / 2)
        for q, uv in quads:
            if vol > 0:
                q, uv = q[::-1], uv[::-1]
            self.faces.append(tuple(base + t for t in q))
            self.uvs.append([(a * uvscale, b * uvscale) for a, b in uv])
            self.mats.append(s)
        for flag, r, other in ((caps[0], rings[0], rings[min(1, len(rings) - 1)]), (caps[1], rings[-1], rings[-2])):
            if flag and close:
                self.face(material, list(r), r.mean(0) - other.mean(0) + 1e-9)

    def circle(self, center, radius, axis, segments=16, squash=1.0):
        axis = unit(np.asarray(axis, float))
        ref = V(0, 1, 0) if abs(axis[1]) < .9 else V(1, 0, 0)
        x = unit(np.cross(ref, axis))
        y = np.cross(axis, x)
        return [np.asarray(center, float) + (x * math.cos(t) + y * math.sin(t) * squash) * radius
                for t in (2 * math.pi * k / segments for k in range(segments))]

    def tube(self, material, a, b, r, r2=None, segments=12, caps=(True, True)):
        a, b = np.asarray(a, float), np.asarray(b, float)
        self.loft(material, [self.circle(a, r, b - a, segments), self.circle(b, r if r2 is None else r2, b - a, segments)], caps=caps)

    def lathe(self, material, base, profile, axis=(0, 1, 0), segments=16, caps=(True, True)):
        """Turned profile: list of (radius, distance along axis)."""
        base, axis = np.asarray(base, float), unit(np.asarray(axis, float))
        self.loft(material, [self.circle(base + axis * h, max(r, .0008), axis, segments) for r, h in profile], caps=caps)

    def pipe(self, material, points, radius, segments=8, flat=1.0):
        """Round bar that follows a polyline."""
        pts = [np.asarray(p, float) for p in points]
        rings = []
        x = None
        for i, p in enumerate(pts):
            t = unit(pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)])
            if x is None:
                ref = V(0, 1, 0) if abs(t[1]) < .9 else V(1, 0, 0)
                x = unit(np.cross(ref, t))
            x = unit(x - t * np.dot(x, t))
            y = np.cross(t, x)
            r = radius[i] if hasattr(radius, "__len__") else radius
            rings.append([p + (x * math.cos(a) + y * math.sin(a) * flat) * r for a in (2 * math.pi * k / segments for k in range(segments))])
        self.loft(material, rings)

    def ball(self, material, center, size, segments=14, rings=8):
        c, s = np.asarray(center, float), np.asarray(size, float) / 2
        out = []
        for i in range(rings + 1):
            a = math.pi * i / rings - math.pi / 2
            r = max(.004, math.cos(a))
            out.append([c + V(math.cos(t) * r * s[0], math.sin(a) * s[1], math.sin(t) * r * s[2])
                        for t in (2 * math.pi * k / segments for k in range(segments))])
        self.loft(material, out)

    def text(self, material, f, words, u, v, height, depth=.03, d=0.0, spacing=1.05, font=FONT, fit=None, vertical=False):
        """Raised lettering centred on a wall frame."""
        if vertical:
            for i, ch in enumerate(words):
                self.text(material, f, ch, u, v - i * height * 1.18, height, depth, d, 1, font)
            return
        flat = outline(words, font, spacing)
        pts, faces = flat
        if not faces:
            return
        w = pts[:, 0].max() - pts[:, 0].min()
        cap = capheight(font)
        k = height / cap
        if fit and w * k > fit:
            k = fit / w
        mid = (pts[:, 0].max() + pts[:, 0].min()) / 2
        edges = {}
        for tri in faces:
            q = [f.p(u + (pts[i, 0] - mid) * k, v + (pts[i, 1] - cap / 2) * k, d + depth) for i in tri]
            self.face(material, q, f.n)
            for e in range(3):
                edges[(tri[e], tri[(e + 1) % 3])] = tri[(e + 2) % 3]
        place = lambda i: f.p(u + (pts[i, 0] - mid) * k, v + (pts[i, 1] - cap / 2) * k, d)
        for (a, b), inner in edges.items():
            if (b, a) in edges:
                continue                                # shared by two triangles, so not on the outline
            pa, pb = place(a), place(b)
            t = unit(pb - pa)
            away = pa - place(inner)
            self.face(material, [pa, pb, pb + f.n * depth, pa + f.n * depth], away - t * np.dot(away, t))

    def merge(self, other, basis=None, offset=(0, 0, 0)):
        """Append another mesh with a rigid transform."""
        m = np.eye(3) if basis is None else basis
        o = np.asarray(offset, float)
        base = len(self.verts)
        self.verts.extend([m @ v + o for v in other.verts])
        names = {i: self.slot(k) for k, i in other.slots.items()}
        self.faces.extend([tuple(base + i for i in q) for q in other.faces])
        self.uvs.extend(other.uvs)
        self.mats.extend([names[i] for i in other.mats])

    def build(self, smooth=38):
        """Create the Blender object. Unity (x, y, z) is stored as Blender (-x, -z, y)."""
        me = bpy.data.meshes.new(self.name)
        v = np.array(self.verts)
        me.from_pydata(np.stack([-v[:, 0], -v[:, 2], v[:, 1]], 1).tolist(), [], self.faces)
        layer = me.uv_layers.new(name="UVMap")
        flat = np.array([c for q in self.uvs for c in q], np.float32).ravel()
        layer.data.foreach_set("uv", flat)
        for name in self.slots:
            mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
            me.materials.append(mat)
        me.polygons.foreach_set("material_index", np.array(self.mats, np.int32))
        me.shade_smooth()
        me.set_sharp_from_angle(angle=math.radians(smooth))
        me.update()
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


_text, _caps = {}, {}


def outline(words, font, spacing):
    """Triangulated glyph outlines in font units, cached."""
    key = (words, font, spacing)
    if key not in _text:
        cu = bpy.data.curves.new("glyph", "FONT")
        cu.body, cu.space_character, cu.resolution_u = words, spacing, 2
        cu.font = next((x for x in bpy.data.fonts if os.path.normcase(os.path.normpath(x.filepath)) == os.path.normcase(os.path.normpath(font))), None) or bpy.data.fonts.load(font)
        ob = bpy.data.objects.new("glyph", cu)
        bpy.context.scene.collection.objects.link(ob)
        dg = bpy.context.evaluated_depsgraph_get()
        me = ob.evaluated_get(dg).to_mesh()
        me.calc_loop_triangles()
        pts = np.array([v.co[:2] for v in me.vertices]) if me.vertices else np.zeros((0, 2))
        _text[key] = (pts, [tuple(t.vertices) for t in me.loop_triangles])
        bpy.data.objects.remove(ob)
    return _text[key]


def capheight(font):
    if font not in _caps:
        pts, _ = outline("H", font, 1)
        _caps[font] = pts[:, 1].max() - pts[:, 1].min()
    return _caps[font]


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _text.clear()


def export(name, meshes, folder=""):
    """Write meshes as children of one FBX. Names that end in _LOD0.._LOD2 become a Unity LODGroup."""
    path = os.path.join(MODELS, folder)
    os.makedirs(path, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for m in meshes:
        ob = m.build() if isinstance(m, Mesh) else m
        ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(path, name + ".fbx"), use_selection=True, object_types={"MESH", "EMPTY"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             mesh_smooth_type="OFF", use_mesh_modifiers=False, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
    tris = [sum(len(f) - 2 for f in m.faces) for m in meshes if isinstance(m, Mesh)]
    print("model", name, tris)


# ------------------------------------------------------------------------------ review renders
LOOK = {"Iron": (.02, .022, .025, .4, .5), "Windows": (.04, .05, .06, .1, 0), "Limestone": (.5, .45, .36, .8, 0), "Brick": (.36, .14, .09, .9, 0),
        "Trim": (.07, .11, .09, .5, 0), "Roofing": (.05, .045, .04, .9, 0), "Timber": (.3, .17, .09, .5, 0), "Gilt": (.9, .55, .15, .25, 1),
        "Canvas": (.55, .1, .07, .9, 0), "Glass": (.05, .07, .08, .05, 0), "Shopfront": (.03, .07, .05, .35, 0), "Chrome": (.7, .7, .72, .12, 1),
        "Lacquer": (.006, .007, .010, .12, 0), "Rubber": (.02, .02, .02, .7, 0), "Whitewall": (.75, .72, .65, .6, 0), "Plaster": (.6, .5, .38, .9, 0)}


def review(path, eye, target, lens=45, res=(1200, 800), samples=48, sun=(50, -35), strength=4.0, ground=True):
    """Quick Cycles render used to judge models before they go into Unity. Coordinates are in Unity space."""
    import mathutils
    sc = bpy.context.scene
    bpy.ops.preferences.addon_enable(module="cycles")
    p = bpy.context.preferences.addons["cycles"].preferences
    p.compute_device_type = "OPTIX"
    p.get_devices()
    for d in p.devices:
        d.use = d.type == "OPTIX"
    sc.render.engine, sc.cycles.device, sc.cycles.samples, sc.cycles.use_denoising = "CYCLES", "GPU", samples, True
    for m in bpy.data.materials:
        r, g, b, rough, metal = LOOK.get(m.name.split(".")[0], (.4, .4, .4, .6, 0))
        m.use_nodes = True
        n = m.node_tree.nodes.get("Principled BSDF")
        if not n:
            continue
        n.inputs["Base Color"].default_value = (r, g, b, 1)
        n.inputs["Roughness"].default_value, n.inputs["Metallic"].default_value = rough, metal
        if m.name.startswith(("Lamp", "Neon", "ShopGlow", "Headlamp")):
            n.inputs["Emission Color"].default_value = (1, .62, .28, 1)
            n.inputs["Emission Strength"].default_value = 4
    w = bpy.data.worlds.new("sky")
    sc.world = w
    w.use_nodes = True
    bg = w.node_tree.nodes.get("Background")
    bg.inputs[0].default_value, bg.inputs[1].default_value = (.42, .52, .68, 1), .9
    conv = lambda q: mathutils.Vector((-q[0], -q[2], q[1]))
    li = bpy.data.lights.new("sun", "SUN")
    li.energy, li.angle, li.color = strength, .02, (1, .86, .68)
    lo = bpy.data.objects.new("sun", li)
    lo.rotation_euler = (math.radians(90 - sun[0]), 0, math.radians(sun[1]))
    sc.collection.objects.link(lo)
    if ground:
        me = bpy.data.meshes.new("ground")
        me.from_pydata([(-90, -90, 0), (90, -90, 0), (90, 90, 0), (-90, 90, 0)], [], [(0, 1, 2, 3)])
        gm = bpy.data.materials.new("ground")
        gm.use_nodes = True
        gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.12, .115, .11, 1)
        gm.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = .35
        me.materials.append(gm)
        sc.collection.objects.link(bpy.data.objects.new("ground", me))
    cam = bpy.data.cameras.new("cam")
    cam.lens = lens
    co = bpy.data.objects.new("cam", cam)
    e, t = conv(eye), conv(target)
    co.location = e
    co.rotation_euler = (t - e).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(co)
    sc.camera = co
    sc.view_settings.view_transform = "AgX"
    sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = res[0], res[1], 100
    sc.render.image_settings.file_format = "JPEG"
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
