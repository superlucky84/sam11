"""나무, 풀, 바위, 깃발. 잎 조각에는 textures.py가 그린 잎 무늬를 입힌다.

잎과 풀은 뼈가 없으므로 둘째 뼈 자리에 조각마다 다른 색을 낼 난수를 적는다."""
import math

import bmesh
import bpy
import numpy as np
from mathutils import Vector, noise

from mesh import Model

BARK, LEAF = 0, 1
SIZE = 3.9


def leaves(m, c, r, count, size, rng, up):
    c, r = np.array(c), np.array(r)
    for _ in range(count):
        d = rng.normal(size=3)
        d /= np.linalg.norm(d)
        p = c + d * r * rng.uniform(.5, 1.0) ** .6
        n = d + rng.normal(size=3) * .55 + np.array([0, 0, up])
        n /= np.linalg.norm(n)
        u = np.cross(n, rng.normal(size=3))
        u /= np.linalg.norm(u)
        v, s = np.cross(n, u), size * rng.uniform(.6, 1.3)
        # 잎 뭉치 전체가 하나의 덩어리처럼 빛을 받게 바깥쪽을 향한 법선을 준다.
        soft = d * np.array([1, 1, 1.0]) + np.array([0, 0, .55])
        soft /= np.linalg.norm(soft)
        m.add([p - u * s - v * s * .5, p + u * s - v * s * .5, p + u * s * .7 + v * s * .6, p - u * s * .7 + v * s * .6],
              [(0, 1, 2, 3)], LEAF, [(0, 0), (1, 0), (1, 1), (0, 1)], normals=[soft] * 4,
              bone=(0, float(rng.random()), 0.0))


def grow(m):
    m.v = [(x * SIZE, y * SIZE, z * SIZE) for x, y, z in m.v]
    return m


def pine(seed, lod):
    rng, m = np.random.default_rng(seed), Model()
    h, bend = rng.uniform(1.25, 1.75), rng.uniform(-.16, .16, 2)

    def trunk(t): return Vector((bend[0] * math.sin(t * 3), bend[1] * math.sin(t * 2.3), h * t))
    pts = [trunk(t) for t in np.linspace(0, 1, (7, 5, 3)[lod])]
    k = len(pts) - 1
    for i in range(k):
        m.tube(pts[i] - (Vector((0, 0, .1)) if i == 0 else Vector()), pts[i + 1], .05 * (1 - .8 * i / k), .05 * (1 - .8 * (i + 1) / k), BARK, (7, 5, 3)[lod], False)
    for i in range(7):
        t, a = .42 + .58 * i / 6, i * 2.4 + rng.uniform(0, 1)
        reach = (1.15 - t) * .62 if i < 6 else 0
        p = trunk(t)
        q = p + Vector((reach * math.cos(a), reach * math.sin(a), .07))
        if lod < 2:
            m.tube(p, q, .018, .009, BARK, 4, False)
        r = .20 + .26 * (1.1 - t)
        leaves(m, q, (r, r, .085 + .03 * (1 - t)), (140, 46, 15)[lod], (.050, .086, .150)[lod], rng, .7)
    return grow(m)


def broad(seed, lod):
    rng, m = np.random.default_rng(seed + 50), Model()
    h = rng.uniform(.5, .75)
    m.tube((0, 0, -.1), (0, 0, h), .05, .032, BARK, (7, 5, 3)[lod], False)
    for i in range(7):
        a, reach = i * 1.05 + rng.uniform(0, .6), rng.uniform(.14, .32) if i else 0
        c = (reach * math.cos(a), reach * math.sin(a), h + rng.uniform(0, .42))
        if lod < 2:
            m.tube((0, 0, h * .7), c, .018, .009, BARK, 4, False)
        r = rng.uniform(.21, .32)
        leaves(m, c, (r, r, r * .8), (140, 46, 15)[lod], (.052, .090, .160)[lod], rng, .2)
    return grow(m)


def grass(seed, blades=8):
    rng, m = np.random.default_rng(seed + 90), Model()
    for _ in range(blades):
        a, (x, y) = rng.uniform(0, 2 * math.pi), rng.normal(size=2) * .16
        h, w = .42 * rng.uniform(.5, 1.2), .018
        b, dx, dy = rng.uniform(.1, .5) * h, math.cos(a), math.sin(a)
        ox, oy = -dy * w, dx * w
        m.add([(x - ox, y - oy, -.03), (x + ox, y + oy, -.03),
               (x + dx * b * .4 + ox * .7, y + dy * b * .4 + oy * .7, h * .6), (x + dx * b * .4 - ox * .7, y + dy * b * .4 - oy * .7, h * .6),
               (x + dx * b, y + dy * b, h)],
              [(0, 1, 2, 3), (3, 2, 4)], LEAF, [(0, 0), (0, 0), (.6, 0), (.6, 0), (1, 0)], normals=[(0, 0, 1)] * 5)
    return m


def rock(seed):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=.8)
    rng = np.random.default_rng(seed)
    offset, size = Vector(rng.uniform(0, 50, 3)), rng.uniform(.6, 1.3, 3)
    for v in bm.verts:
        v.co *= 1 + .45 * noise.noise(v.co * 1.5 + offset) + .15 * noise.noise(v.co * 4 + offset)
        v.co.x *= size[0]
        v.co.y *= size[1]
        v.co.z *= .7
    m = Model()
    m.add([tuple(v.co) for v in bm.verts], [tuple(v.index for v in f.verts) for f in bm.faces], 2, smooth=True)
    bm.free()
    return m


def banner():
    """깃대와 천. 천은 재질 1이고 uv로 글자와 펄럭임을 그린다."""
    m, h, w, d = Model(), 5.2, 1.15, 1.9
    m.tube((0, 0, -.2), (0, 0, h), .038, .026, 0, 7)
    m.tube((0, 0, h), (0, 0, h + .30), .06, .004, 2, 6)
    m.tube((0, 0, h - .12), (-w * 1.02, 0, h - .12), .018, .018, 0, 5)
    rows = [[(-.03 - w * i / 12, 0, h - .15 - d * j / 14) for i in range(13)] for j in range(15)]
    m.sheet(rows, 1, [(i / 12, 1 - j / 14) for j in range(15) for i in range(13)])
    return m
