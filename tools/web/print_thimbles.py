"""Cut the title-page thimbles and thread in Blender 5.2.

blender -b --factory-startup --python-exit-code 1 -P tools/web/print_thimbles.py -- /tmp/pair.png
ffmpeg -i /tmp/pair.png -vf scale=480:220:flags=lanczos -c:v libwebp -quality 87 -compression_level 6 tools/web/menu/thimbles.webp

The profile lists radius, height and ink index. A second pass stamps the
collar after the rings are closed. Both objects share the same punch.
"""

import random
import sys
from math import cos, pi, sin, tau
from pathlib import Path

import bpy as b
from mathutils import Vector

destination = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
b.ops.wm.read_factory_settings(use_empty=True)
scene = b.context.scene
scene.render.engine = "CYCLES"
scene.cycles.samples = 8
scene.cycles.max_bounces = 5
scene.cycles.use_denoising = True
scene.render.resolution_percentage = 100
scene.render.resolution_x = 1024
scene.render.resolution_y = 470
scene.render.film_transparent = True
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.render.filepath = str(destination)
scene.view_settings.view_transform = "AgX"
scene.view_settings.look = "AgX - Medium High Contrast"


def spawn(n, asset):
    ob = b.data.objects.new(n, asset)
    scene.collection.objects.link(ob)
    return ob


def print_alloy(n):
    mat = b.data.materials.new(n)
    if mat.node_tree is None:
        mat.use_nodes = True
    m = mat.node_tree
    ns = m.nodes
    L = m.links

    def wire(v, sock):
        if isinstance(v, (tuple, int, float)):
            sock.default_value = v
        else:
            L.new(v, sock)

    def scalar(op, a, v):
        nd = ns.new("ShaderNodeMath")
        nd.operation = op
        wire(a, nd.inputs[0])
        wire(v, nd.inputs[1])
        return nd.outputs[0]

    def dotted(x, v):
        f = ns.new("ShaderNodeVectorMath")
        f.operation = "DOT_PRODUCT"
        wire(x, f.inputs[0])
        wire(v, f.inputs[1])
        return f.outputs["Value"]

    def dust(scale):
        t = ns.new("ShaderNodeTexNoise")
        t.inputs["Scale"].default_value = scale
        t.inputs["Detail"].default_value = 3
        return scalar("SUBTRACT", t.outputs["Fac"], 0.5)

    geom = ns.new("ShaderNodeNewGeometry")
    normal = geom.outputs["Normal"]
    diffuse = dotted(normal, (0.54, -0.62, 0.47))
    spec = dotted(normal, (0.65, -0.71, 0.21))
    sheen = scalar("MULTIPLY", scalar("POWER", scalar("MAXIMUM", spec, 0), 8), 0.74)
    lit = scalar("ADD", diffuse, sheen)
    lit = scalar("ADD", lit, scalar("MULTIPLY", dust(10), 0.70))
    lit = scalar("ADD", lit, scalar("MULTIPLY", dust(155), 0.88))
    # screen direction is straight across the press; the shade goes on in one pass
    line = dotted(geom.outputs["Position"], (122, -34, 274))
    hatch = scalar("SINE", scalar("ADD", line, scalar("MULTIPLY", dust(6), 8)), 0)
    lit = scalar("ADD", lit, scalar("MULTIPLY", hatch, 0.16))
    fac = scalar("ADD", scalar("MULTIPLY", lit, 0.55), 0.22 if n != "Burnished edge" else 0.31)
    fres = ns.new("ShaderNodeLayerWeight")
    fres.inputs[0].default_value = 0.5
    fac = scalar("SUBTRACT", fac, scalar("MULTIPLY", scalar("POWER", fres.outputs["Facing"], 5), 0.44))
    r = ns.new("ShaderNodeValToRGB")
    ramp = r.color_ramp
    ramp.interpolation = "EASE"
    e = ramp.elements
    e.remove(e[1])
    palette = [
        (0.0, (0.035, 0.014, 0.008)),
        (0.23, (0.125, 0.050, 0.021)),
        (0.29, (0.27, 0.086, 0.030)),
        (0.46, (0.34, 0.139, 0.048)),
        (0.50, (0.56, 0.29, 0.109)),
        (0.77, (0.80, 0.43, 0.15)),
        (0.85, (1.33, 0.87, 0.41)),
        (0.98, (2.5, 1.78, 0.96)),
    ]
    if n == "The reverse":
        palette = [
            (0.0, (0.022, 0.009, 0.004)),
            (0.62, (0.059, 0.024, 0.009)),
            (0.99, (0.208, 0.117, 0.056)),
        ]
    if n == "Bitumen in the stamp":
        palette = [(0, (0.014, 0.007, 0.004)), (1, (0.144, 0.045, 0.018))]
    if n == "Ash-coloured flax":
        palette = [(0, (0.064, 0.047, 0.033)), (0.5, (0.19, 0.135, 0.09)), (1, (0.76, 0.55, 0.30))]
    if n == "Graphite in twist":
        palette = [(0, (0.022, 0.011, 0.004)), (1, (0.115, 0.065, 0.035))]
    e[0].color = palette[0][1] + (1,)
    for k, c in palette[1:]:
        e.new(k).color = c + (1,)
    L.new(fac, r.inputs[0])
    out = ns.new("ShaderNodeEmission")
    L.new(r.outputs[0], out.inputs[0])
    L.new(out.outputs[0], ns.get("Material Output").inputs[0])
    return mat


body = print_alloy("Hammered ochre")
rim = print_alloy("Burnished edge")
incision = print_alloy("Bitumen in the stamp")
inside = print_alloy("The reverse")
line = print_alloy("Ash-coloured flax")
cord = print_alloy("Graphite in twist")


def build(n, loc, scale, axis=None, pattern=0):
    ob = spawn(n, None)
    ob.location = loc
    ob.scale = (scale,) * 3
    if axis:
        ob.rotation_euler = Vector(axis).to_track_quat("Z", "Y").to_euler()
    levels = [
        (0.64, 0.002, 0),
        (0.682, 0.009, 1),
        (0.706, 0.027, 1),
        (0.711, 0.049, 1),
        (0.703, 0.069, 1),
        (0.687, 0.077, 0),
        (0.678, 0.085, 2),
        (0.674, 0.098, 1),
        (0.685, 0.107, 1),
        (0.679, 0.124, 1),
        (0.659, 0.132, 2),
        (0.657, 0.15, 0),
        (0.656, 0.184, 0),
        (0.653, 0.197, 2),
        (0.66, 0.212, 1),
        (0.656, 0.235, 1),
        (0.642, 0.241, 2),
        (0.64, 0.256, 0),
        (0.624, 0.43, 0),
        (0.629, 0.442, 2),
        (0.64, 0.452, 1),
        (0.635, 0.48, 1),
        (0.613, 0.492, 2),
    ]
    for k in range(121):
        f = k / 120
        levels.append((0.613 - 0.098 * f - 0.032 * f * f, 0.496 + f * 0.895, 0))
    for k in range(1, 26):
        a = pi / 2 * k / 25
        levels.append((0.483 * cos(a), 1.391 + 0.169 * sin(a), 0))
    levels += [(0.0001, 1.469, 3)]
    for k in range(1, 19):
        a = pi / 2 * k / 18
        levels.append((0.408 * sin(a), 1.347 + 0.122 * cos(a), 3))
    levels += [
        (0.488, 0.88, 3),
        (0.552, 0.44, 3),
        (0.579, 0.20, 3),
        (0.573, 0.184, 1),
        (0.587, 0.166, 2),
        (0.59, 0.112, 2),
        (0.578, 0.085, 1),
        (0.581, 0.033, 1),
        (0.598, 0.012, 1),
        (0.64, 0.002, 1),
    ]
    segments = 320
    verts = []
    faces = []
    indices = []
    for j, (radius, z, mat) in enumerate(levels):
        for k in range(segments):
            a = k * tau / segments
            r = radius
            zz = z
            idx = mat
            if 0.496 <= z < 1.391:
                v = (z - 0.496) / 0.128 - 0.52
                row = round(v)
                u = k / segments * 20 - 0.5 * (row % 2)
                d = ((u - round(u)) * 2.42) ** 2 + ((v - row) * 2.23) ** 2
                bowl = max(0, 1 - d)
                r -= 0.035 * bowl**1.5
                r += 0.0035 * max(0, 1 - abs(d - 1) * 3)
            if z > 1.391 and mat == 0:
                x, y = r * cos(a) / 0.11, r * sin(a) / 0.11
                s = max(0, 1 - 6.8 * ((x - round(x)) ** 2 + (y - round(y)) ** 2))
                zz -= s * s * 0.016
            r *= 1 + 0.0015 * sin(3 * a + z * 6.1) + 0.0009 * cos(9 * a + z * 1.4)
            verts.append((r * cos(a), r * sin(a), zz))
            if j > 0:
                i = (j - 1) * segments + k
                k1 = (j - 1) * segments + (k + 1) % segments
                faces.append((i, k1, k1 + segments, i + segments))
                indices.append(idx)
    mesh = b.data.meshes.new(n + " metal")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    form = spawn(n + " press", mesh)
    form.parent = ob
    for m in [body, rim, incision, inside]:
        mesh.materials.append(m)
    for face, mat in zip(mesh.polygons, indices):
        face.material_index = mat
        face.use_smooth = True
    # Stamped swift and grain, adapted to the curved collar.
    vs = []
    fs = []
    shapes = [
        [
            (-0.46, 0.01),
            (-0.175, 0.029),
            (0.11, -0.005),
            (0.39, 0.062),
            (0.285, -0.002),
            (0.424, -0.044),
            (0.13, -0.025),
            (-0.115, 0.009),
            (-0.32, -0.05),
            (-0.257, -0.005),
        ],
        [(-0.18, -0.052), (0.045, -0.03), (0.135, -0.041), (-0.11, -0.057)],
        [(-0.29, 0.044), (-0.28, 0.064), (-0.08, 0.052), (-0.095, 0.028)],
    ]
    for j in range(12):
        for shape in shapes:
            start = len(vs)
            for u, v in shape:
                a = (j + u + 0.08) * tau / 12
                z = 0.342 + v
                r = 0.638 - v * 0.105
                vs.append((r * cos(a), r * sin(a), z))
            fs.append(tuple(range(start, len(vs))))
    mesh = b.data.meshes.new(n + " swift")
    mesh.from_pydata(vs, [], fs)
    mesh.update()
    form = spawn(n + " inscription", mesh)
    form.parent = ob
    mesh.materials.append(incision)
    for j in range(3):
        curve(
            n + " buried thread",
            [
                (0.569 * cos(k * tau / 96), 0.569 * sin(k * tau / 96), 0.095 + j * 0.032)
                for k in range(97)
            ],
            0.018,
            [cord, line, cord][j],
            ob,
        )
    return ob


def curve(n, points, size, mat, parent=None):
    c = b.data.curves.new(n, "CURVE")
    c.dimensions = "3D"
    c.resolution_u = 3
    c.bevel_resolution = 2
    c.bevel_depth = size
    spl = c.splines.new("POLY")
    spl.points.add(len(points) - 1)
    for v, p in zip(spl.points, points):
        v.co = tuple(p) + (1,)
    ob = spawn(n, c)
    ob.parent = parent
    c.materials.append(mat)
    return ob


cam = spawn("View", b.data.cameras.new("Plate"))
scene.camera = cam
cam.data.type = "ORTHO"
cam.data.ortho_scale = 5.8
cam.location = (0, -9.5, 4.7)
cam.rotation_euler = (Vector((0, 0, 0.74)) - cam.location).to_track_quat("-Z", "Y").to_euler()
build("Noor I", (-0.77, 0.28, 0), 1.09)
axis = Vector((0.82, 0.59, -0.161)).normalized()
build("Noor II", (0.208, -0.59, 0.633), 0.878, axis, 1)
b.context.view_layer.update()


def ease(points):
    v = list(map(Vector, points))
    out = []
    for i in range(len(v) - 1):
        a, b, c, d = v[max(0, i - 1)], v[i], v[i + 1], v[min(i + 2, len(v) - 1)]
        for j in range(56):
            t = j / 56
            out.append(
                0.5
                * (
                    2 * b
                    + (c - a) * t
                    + (2 * a - 5 * b + 4 * c - d) * t * t
                    + (-a + 3 * b - 3 * c + d) * t * t * t
                )
            )
    out.append(v[-1])
    return out


def yarn(points):
    v = ease(points)
    for side, col in enumerate([line, cord, line]):
        out = []
        d = 0
        for i, p in enumerate(v):
            if i > 0:
                d += (p - v[i - 1]).length
            t = (v[min(i + 1, len(v) - 1)] - v[max(0, i - 1)]).normalized()
            u = t.cross(Vector((0, 0, 1))).normalized()
            w = u.cross(t)
            r = tau * (side / 3 + d / 0.119)
            out.append(p + 0.009 * (u * cos(r) + w * sin(r)))
        curve("Binding", out, 0.0125, col)


yarn(
    [
        (-1.34, -0.15, 0.04),
        (-1.42, -0.27, 0.031),
        (-1.72, -0.44, 0.023),
        (-1.97, -0.42, 0.022),
        (-2.03, -0.29, 0.02),
        (-1.85, -0.21, 0.023),
        (-1.54, -0.40, 0.074),
        (-1.1, -0.86, 0.032),
        (-0.63, -1.02, 0.029),
        (-0.126, -0.91, 0.11),
        (0.397, -0.721, 0.302),
    ]
)
yarn(
    [
        (-1.495, 0.35, 0.043),
        (-1.62, 0.56, 0.028),
        (-1.93, 0.63, 0.026),
        (-2.22, 0.56, 0.026),
        (-2.61, 0.67, 0.026),
    ]
)
yarn(
    [
        (1.23, 0.16, 0.06),
        (1.42, -0.49, 0.029),
        (1.97, -0.71, 0.024),
        (2.14, -0.44, 0.025),
        (1.93, -0.41, 0.021),
        (1.83, -0.69, 0.066),
        (2.14, -0.89, 0.03),
        (2.71, -0.68, 0.027),
    ]
)
# Grain at the two contact points. Small irregular cuts in the plate.
random.seed(724)
vs = []
fs = []
for x, y, A, B in [(-0.78, 0.27, 1.25, 0.73), (0.56, -0.34, 1.04, 0.56)]:
    for i in range(24):
        v = 2 * ((i + 0.5) / 24) - 1
        w = (1 - v * v) ** 0.5 * A * random.uniform(0.72, 1.07)
        dx = x + random.uniform(-0.14, 0.1)
        dy = y + v * B
        sz = 0.04 * (1 - 0.4 * abs(v))
        k = len(vs)
        vs.extend(
            [
                (dx - w, dy - 0.032, 0.006),
                (dx - 0.27 * w, dy + sz, 0.006),
                (dx + w, dy + 0.032, 0.006),
                (dx + 0.27 * w, dy - sz, 0.006),
            ]
        )
        fs.append(tuple(range(k, k + 4)))
mesh = b.data.meshes.new("Ground marks")
mesh.from_pydata(vs, [], fs)
mesh.update()
form = spawn("Ground strokes", mesh)
mesh.materials.append(incision)
b.ops.render.render(write_still=True)
