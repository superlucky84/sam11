"""성과 군영. 길이 단위를 SCALE배 해서 미터로 맞춘다."""
import math
import random

import numpy as np

from mesh import Model

WALL, TILE, RIDGE, REDWOOD, PLASTER, DARKWOOD, GOLDTILE, STONE, CANVAS = range(9)
SCALE = 3.5


def roof(m, c, w, d, h, tile, rz=0.0, lift=.18, ridge=.55, tube=.05, ns=10, nt=5):
    """처마 끝이 들린 기와지붕. w는 x, d는 y 길이이고 c는 처마 높이의 가운데다."""
    a, b = w / 2, d / 2
    top = min(max(a - b, 0) + b * ridge, a * .86)
    cr, sr = math.cos(rz), math.sin(rz)

    def at(p):
        return c[0] + p[0] * cr - p[1] * sr, c[1] + p[0] * sr + p[1] * cr, c[2] + p[2]

    def side(e0, e1, r0, r1, length, n):
        rows, uv = [], []
        for j in range(nt + 1):
            t, row = j / nt, []
            for i in range(n + 1):
                k = i / n
                q = abs(2 * k - 1)
                bow = (1 + .05 * q ** 4 * (1 - t)) * (1 - t)
                row.append(at(((e0[0] + (e1[0] - e0[0]) * k) * bow + (r0 + (r1 - r0) * k) * t,
                               (e0[1] + (e1[1] - e0[1]) * k) * bow,
                               h * (.34 * t + .66 * t * t) + lift * q ** 3.2 * (1 - t) ** 2.5)))
                uv.append((k * length, t * math.hypot(b, h)))
            rows.append(row)
        m.sheet(rows, tile, uv)

    side((-a, -b), (a, -b), -top, top, w, ns)
    side((a, b), (-a, b), top, -top, w, ns)
    side((a, -b), (a, b), top, top, d, max(4, ns // 2))
    side((-a, b), (-a, -b), -top, -top, d, max(4, ns // 2))
    m.add([at(p) for p in [(-a, -b, -.02), (a, -b, -.02), (a, b, -.02), (-a, b, -.02)]], [(0, 3, 2, 1)], DARKWOOD)
    for sx in (-1, 1):
        for sy in (-1, 1):
            pts = [at((sx * (a * (1 + .05 * (1 - t)) * (1 - t) + top * t), sy * b * (1 + .05 * (1 - t)) * (1 - t),
                       h * (.34 * t + .66 * t * t) + lift * (1 - t) ** 2.5 + tube * .5)) for t in np.linspace(0, 1, 6)]
            for p, q in zip(pts[:-1], pts[1:]):
                m.tube(p, q, tube, tube, RIDGE, 5, False)
    m.tube(at((-top, 0, h + tube)), at((top, 0, h + tube)), tube * 1.35, tube * 1.35, RIDGE, 6)
    for sx in (-1, 1):
        m.tube(at((sx * top, 0, h)), at((sx * (top + tube * 1.5), 0, h + tube * 5)), tube * 1.5, tube * .5, RIDGE, 5)


def hall(m, c, w, d, h, roof_h, tile=TILE, rz=0.0, over=.28, lift=.14, wall=PLASTER, tube=.035, columns=None):
    x, y, z = c
    cr, sr = math.cos(rz), math.sin(rz)
    m.box((x, y, z + h / 2), (w, d, h), wall, rz)
    m.box((x, y, z + h * .93), (w * 1.03, d * 1.04, h * .16), REDWOOD, rz)
    m.box((x, y, z + h * 1.02), (w * 1.12, d * 1.16, h * .08), DARKWOOD, rz)
    n = columns or max(3, int(w / .5) + 1)
    for sy in (-1, 1):
        for i in range(n):
            px, py = (-.5 + i / (n - 1)) * w * 1.01, sy * d * .515
            p = (x + px * cr - py * sr, y + px * sr + py * cr)
            m.tube((*p, z), (*p, z + h), .035, .035, REDWOOD, 5, False)
            if i < n - 1:
                px, py = (-.5 + (i + .5) / (n - 1)) * w, sy * d * .503
                m.box((x + px * cr - py * sr, y + px * sr + py * cr, z + h * .42), (w / (n - 1) * .62, .02, h * .62), DARKWOOD, rz)
    roof(m, (x, y, z + h * 1.04), w + over * 2, d + over * 2, roof_h, tile, rz, lift, tube=tube)


def parapet(m, x, y, w, d, h, rz=0.0):
    cr, sr = math.cos(rz), math.sin(rz)
    for ax, ay, length, along_y in ((0, -d / 2, w, 0), (0, d / 2, w, 0), (-w / 2, 0, d, 1), (w / 2, 0, d, 1)):
        px, py = ax, ay
        size = (.07, length, .09) if along_y else (length, .07, .09)
        m.box((x + px * cr - py * sr, y + px * sr + py * cr, h + .045), size, WALL, rz)
        n = max(2, int(length / .26))
        for i in range(n):
            t = (-.5 + (i + .5) / n) * length
            px, py = (ax, ay + t) if along_y else (ax + t, ay)
            m.box((x + px * cr - py * sr, y + px * sr + py * cr, h + .15), (.07, .15, .13) if along_y else (.15, .07, .13), WALL, rz)


def gate(m, x, y, rz=0.0, big=True):
    k = 1.0 if big else .74
    w, d, h = 2.7 * k, 1.5 * k, 1.75
    cr, sr = math.cos(rz), math.sin(rz)
    m.box((x, y, h / 2), (w, d, h), WALL, rz, .07)
    for s in (-1, 1):
        py = s * d * .49
        p = (x - py * sr, y + py * cr)
        m.box((*p, .46), (.80 * k, .1, .92), DARKWOOD, rz)
        m.tube((p[0] + .05 * sr, p[1] - .05 * cr, .92), (p[0] - .05 * sr, p[1] + .05 * cr, .92), .40 * k, .40 * k, DARKWOOD, 14)
    parapet(m, x, y, w * .95, d * .95, h, rz)
    hall(m, (x, y, h), w * .76, d * .64, .62 * k, .40 * k, rz=rz, over=.32 * k, lift=.2 * k, wall=REDWOOD, tube=.04)
    hall(m, (x, y, h + .88 * k), w * .58, d * .46, .44 * k, .56 * k, rz=rz, over=.33 * k, lift=.25 * k, wall=REDWOOD, tube=.045)


def house(seed):
    r = random.Random(seed)
    m = Model()
    hall(m, (0, 0, 0), r.uniform(.85, 1.2), r.uniform(.55, .7), .36, .30, lift=.05, over=.13, tube=.018, columns=3)
    if r.random() < .6:
        hall(m, (.5, -.52, 0), .45, .55, .30, .22, lift=.04, over=.1, tube=.015, columns=3)
    return m


def castle():
    random.seed(7)
    m, half, high, thick = Model(), 4.05, 1.35, .72
    for dx, dy, w, d in ((0, -half, 2 * half, thick), (0, half, 2 * half, thick), (-half, 0, thick, 2 * half), (half, 0, thick, 2 * half)):
        m.box((dx, dy, high / 2 - .2), (w, d, high + .4), WALL)
        for s in (-1, 1):       # 아래가 넓은 성벽
            if w > d:
                p = [(-w / 2, dy + s * (d / 2 + .16), -.4), (w / 2, dy + s * (d / 2 + .16), -.4), (w / 2, dy + s * d / 2, high), (-w / 2, dy + s * d / 2, high)]
                m.add(p, [(0, 1, 2, 3) if s < 0 else (3, 2, 1, 0)], WALL)
            else:
                p = [(dx + s * (w / 2 + .16), -d / 2, -.4), (dx + s * (w / 2 + .16), d / 2, -.4), (dx + s * w / 2, d / 2, high), (dx + s * w / 2, -d / 2, high)]
                m.add(p, [(0, 1, 2, 3) if s > 0 else (3, 2, 1, 0)], WALL)
        parapet(m, dx, dy, w, d, high)
        for u in (-.47, .47):    # 성벽에서 튀어나온 치
            px, py = (dx + u * half * 1.15, dy + math.copysign(thick * .5, dy)) if w > d else (dx + math.copysign(thick * .5, dx), dy + u * half * 1.15)
            m.box((px, py, high * .52 - .2), (.66, .66, high * 1.06 + .4), WALL, 0, .1)
            parapet(m, px, py, .58, .58, high * 1.06)
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * half, sy * half
            m.box((x, y, .75), (1.55, 1.55, 2.3), WALL, 0, .1)
            parapet(m, x, y, 1.38, 1.38, 1.9)
            hall(m, (x, y, 1.9), .92, .92, .5, .52, over=.28, lift=.2, wall=REDWOOD, tube=.035, columns=3)
    gate(m, 0, -half - .05)
    gate(m, 0, half, 0, False)
    gate(m, half, 0, math.pi / 2, False)
    gate(m, -half, 0, math.pi / 2, False)
    # 단 위의 전각
    py = 1.05
    m.box((0, py, .12), (4.0, 2.8, .5), STONE, 0, .03)
    m.box((0, py + .08, .45), (3.2, 2.1, .3), STONE, 0, .03)
    for i in range(5):
        m.box((0, py - 1.42 - .09 * i, .32 - .07 * i), (.95, .12, .1), STONE)
    hall(m, (0, py + .08, .6), 2.5, 1.35, .75, .42, GOLDTILE, over=.40, lift=.24, wall=REDWOOD, tube=.045)
    hall(m, (0, py + .08, 1.60), 1.8, .85, .48, .78, GOLDTILE, over=.40, lift=.30, wall=REDWOOD, tube=.05)
    homes = [house(i) for i in range(6)]
    for gx in (-3.05, -1.70, 1.70, 3.05):
        for gy in np.arange(-2.95, 3.2, .98):
            if abs(gx) < 2.6 and abs(gy - py) < 1.9 or abs(gx) > 3 and abs(gy) < .5:
                continue
            m.merge(random.choice(homes), random.uniform(.80, .95),
                    random.choice([0, 0, math.pi, math.pi / 2]) + random.uniform(-.05, .05),
                    (gx + random.uniform(-.06, .06), gy + random.uniform(-.06, .06), 0))
    return scaled(m)


def tent():
    m = Model()
    m.tube((0, 0, -.05), (0, 0, .42), .50, .47, CANVAS, 14, False)
    m.tube((0, 0, .40), (0, 0, .88), .56, .03, CANVAS, 14, False)
    m.tube((0, 0, .86), (0, 0, 1.0), .02, .012, DARKWOOD, 5)
    m.box((.475, 0, .18), (.05, .24, .36), DARKWOOD)
    return scaled(m)


def palisade():
    """나무 울타리 한 칸 (길이 4미터)"""
    m, r = Model(), random.Random(3)
    for i in range(11):
        y = (i / 10 - .5) * 4 / SCALE
        h = r.uniform(.44, .54)
        m.tube((0, y, -.1), (r.uniform(-.02, .02), y, h), .05, .045, DARKWOOD, 6, False)
        m.tube((0, y, h), (0, y, h + .1), .045, .004, DARKWOOD, 6, False)
    m.tube((-.05, -2 / SCALE, .28), (-.05, 2 / SCALE, .28), .025, .025, DARKWOOD, 5)
    return scaled(m)


def scaled(m):
    m.v = [(x * SCALE, y * SCALE, z * SCALE) for x, y, z in m.v]
    m.uv = [(u * SCALE, v * SCALE) for u, v in m.uv]
    return m
