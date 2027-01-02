"""도시마다 다른 성 (DC-43). 길이 단위를 SCALE배 해서 미터로 맞춘다. 정문은 -y, 위는 +z다.

모델 하나는 성 안(가까이·멀리)과 성 밖으로 나뉜다. 면마다 뼈 자리에 덩어리 번호(tag)를 적는다.
셰이더는 번호로 집마다 색을 조금씩 바꾸고, 화면은 성 밖의 덩어리를 번호별로 땅에 맞추거나 뺀다.
  성 밖의 번호: 1~499 땅 위, 500~599 물가(물 위에만 둔다), 600~ 배(물 높이에 띄운다)
"""
import math
import random

import numpy as np

from castle import CANVAS, DARKWOOD, GOLDTILE, PLASTER, REDWOOD, RIDGE, STONE, TILE, WALL, scaled
from mesh import Model

(EARTHWALL, REDWALL, ROUGHSTONE, WHITEWALL, THATCH, MUD, STREET, WATER, LEAF, CROP, ROCK, REDTILE,
 YARD, PADDY, CLOTH, GRASS) = range(9, 25)
HALF = 4.7                      # 성벽 가운데까지. 전장에서 성의 발자국 일곱 칸에 들어간다.
DOCK, BOAT = 500, 600
OUTER = 10.4                     # 성 밖이 끝나는 곳


class City(Model):
    def __init__(self, seed=0, far=False):
        super().__init__()
        self.r, self.far, self.tag = random.Random(seed), far, 0

    def add(self, verts, faces, mat, uv=None, smooth=False, bone=0, normals=None):
        super().add(verts, faces, mat, uv, smooth, self.tag, normals)

    def next(self):
        self.tag += 1
        return self.tag

    def put(self, part, rz=0.0, at=(0, 0, 0), scale=1.0):
        """따로 만든 덩어리를 번호를 지켜서 놓는다."""
        self.merge(part, scale, rz, at)

    def part(self):
        """같은 난수와 번호를 이어 쓰는 빈 덩어리"""
        p = City(0, self.far)
        p.r, p.tag = self.r, self.tag
        return p


def turned(c, rz):
    cr, sr = math.cos(rz), math.sin(rz)
    return lambda p: (c[0] + p[0] * cr - p[1] * sr, c[1] + p[0] * sr + p[1] * cr, c[2] + p[2])


# ── 지붕과 집 ───────────────────────────────

def eaves(m, c, w, d, h, tile, rz=0.0, lift=.18, tube=.04, fine=1.0):
    """네 귀가 들린 큰 지붕. w는 x, d는 y 길이이고 c는 처마 높이의 가운데다."""
    a, b = w / 2, d / 2
    top = min(max(a - b, 0) + b * .55, a * .86)
    at = turned(c, rz)
    ns, nt = (2, 1) if m.far else (max(4, int(8 * fine)), max(2, int(4 * fine)))

    def height(t, q): return h * (.34 * t + .66 * t * t) + lift * q ** 3.2 * (1 - t) ** 2.5

    def side(e0, e1, r0, r1, length, n):
        rows, uv = [], []
        for j in range(nt + 1):
            t, row = j / nt, []
            for i in range(n + 1):
                k = i / n
                q = abs(2 * k - 1)
                bow = (1 + .05 * q ** 4 * (1 - t)) * (1 - t)
                row.append(at(((e0[0] + (e1[0] - e0[0]) * k) * bow + (r0 + (r1 - r0) * k) * t,
                               (e0[1] + (e1[1] - e0[1]) * k) * bow, height(t, q))))
                uv.append((k * length, t * math.hypot(b, h)))
            rows.append(row)
        m.sheet(rows, tile, uv)

    side((-a, -b), (a, -b), -top, top, w, ns)
    side((a, b), (-a, b), top, -top, w, ns)
    side((a, -b), (a, b), top, top, d, max(2, ns // 2))
    side((-a, b), (-a, -b), -top, -top, d, max(2, ns // 2))
    if m.far:
        return
    m.add([at(p) for p in [(-a, -b, -.02), (a, -b, -.02), (a, b, -.02), (-a, b, -.02)]], [(0, 3, 2, 1)], DARKWOOD)
    for sx in (-1, 1):
        for sy in (-1, 1):
            pts = [at((sx * (a * (1 + .05 * (1 - t)) * (1 - t) + top * t), sy * b * (1 + .05 * (1 - t)) * (1 - t), height(t, 1) + tube * .5))
                   for t in np.linspace(0, 1, nt + 1)]
            for p, q in zip(pts[:-1], pts[1:]):
                m.tube(p, q, tube, tube, RIDGE, 4, False)
    m.tube(at((-top, 0, h + tube)), at((top, 0, h + tube)), tube * 1.35, tube * 1.35, RIDGE, 5)
    for sx in (-1, 1):
        m.tube(at((sx * top, 0, h)), at((sx * (top + tube * 1.5), 0, h + tube * 5)), tube * 1.5, tube * .5, RIDGE, 4)


def gable(m, c, w, d, h, tile, rz=0.0, wall=PLASTER, over=.06, ridge=RIDGE):
    """용마루 하나에 두 면인 작은 집의 지붕. w와 d는 벽의 길이다."""
    a, b, at = w / 2 + over, d / 2 + over, turned(c, rz)
    nt = 1 if m.far else 2
    for s in (-1, 1):
        rows, uv = [], []
        for j in range(nt + 1):
            t = j / nt
            z = h * (.42 * t + .58 * t * t) if nt > 1 else h * t
            rows.append([at((s * a * (-1 if k else 1), s * b * (1 - t), z)) for k in (0, 1)])
            uv += [(0, t * b * 1.2), (2 * a, t * b * 1.2)]
        m.sheet(rows, tile, uv)
    k = b / (d / 2)
    for s in (-1, 1):       # 박공벽
        p = [at((s * w / 2, -s * d / 2, 0)), at((s * w / 2, s * d / 2, 0)), at((s * w / 2, 0, h * .96 / k ** .2))]
        m.add(p, [(0, 1, 2)], wall)
    if not m.far:
        m.box(at((0, 0, h + .008)), (2 * a, .05, .05), ridge, rz)


def cottage(m, c, w, d, h, rh, rz=0.0, wall=PLASTER, tile=TILE, ridge=RIDGE):
    """작은 집. 앞(-y)에 문과 창이 있다."""
    at = turned(c, rz)
    m.box(at((0, 0, h / 2)), (w, d, h), wall, rz)
    gable(m, at((0, 0, h)), w, d, rh, tile, rz, wall, ridge=ridge)
    if m.far:
        return
    y = -d / 2 - .006
    for x0, x1, z0, z1 in ((-.045, .045, 0, h * .78), (-w * .40, -w * .18, h * .30, h * .76), (w * .18, w * .40, h * .30, h * .76)):
        m.add([at(p) for p in ((x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1))], [(0, 1, 2, 3)], DARKWOOD)


def mudhouse(m, c, w, d, h, rz=0.0):
    """지붕이 평평한 흙집"""
    at = turned(c, rz)
    m.box(at((0, 0, h / 2)), (w, d, h), MUD, rz, .04)
    if m.far:
        return
    for x, y, a, b in ((0, -d / 2 + .02, w, .04), (0, d / 2 - .02, w, .04), (-w / 2 + .02, 0, .04, d), (w / 2 - .02, 0, .04, d)):
        m.box(at((x * .96, y * .96, h + .02)), (a * .96, b * .96 if b == d else b, .05), MUD, rz)
    y = -d / 2 - .004
    for x0, x1, z0, z1 in ((-.045, .045, 0, h * .72), (w * .22, w * .36, h * .45, h * .70)):
        m.add([at(p) for p in ((x0, y, z0), (x1, y, z0), (x1, y + .008, z1), (x0, y + .008, z1))], [(0, 1, 2, 3)], DARKWOOD)
    for k in (-.3, 0, .3):
        m.box(at((k * w, -d / 2 - .02, h * .88)), (.02, .07, .02), DARKWOOD, rz)


def stilt(m, c, w, d, rz=0.0, lift=.13, h=.17, rh=.26):
    """기둥 위에 지은 초가"""
    at = turned(c, rz)
    if not m.far:
        for x in (-.46, 0, .46):
            for y in (-.44, .44):
                m.tube(at((x * w, y * d, -.05)), at((x * w, y * d, lift)), .018, .016, DARKWOOD, 4, False)
        m.box(at((0, -d * .08, lift)), (w * 1.12, d * 1.3, .025), DARKWOOD, rz)
        m.box(at((0, -d * .78, lift * .45)), (.12, .15, .02), DARKWOOD, rz)
    cottage(m, at((0, 0, lift)), w, d, h, rh, rz, DARKWOOD if m.r.random() < .5 else MUD, THATCH, THATCH)


def hall(m, c, w, d, h, rh, tile=TILE, wall=REDWOOD, rz=0.0, over=.26, lift=.16, tube=.035, columns=None, fine=.75):
    """기둥과 창살이 있는 전각 한 층"""
    at = turned(c, rz)
    m.box(at((0, 0, h / 2)), (w, d, h), wall, rz)
    if not m.far:
        m.box(at((0, 0, h * .93)), (w * 1.03, d * 1.04, h * .16), REDWOOD, rz)
        m.box(at((0, 0, h * 1.02)), (w * 1.12, d * 1.16, h * .08), DARKWOOD, rz)
        n = columns or max(3, int(w / .42) + 1)
        for s in (-1, 1):
            for i in range(n):
                p = ((-.5 + i / (n - 1)) * w * 1.01, s * d * .515)
                m.tube(at((*p, 0)), at((*p, h)), .030, .030, REDWOOD, 4, False)
                if i < n - 1:
                    x, k = (-.5 + (i + .5) / (n - 1)) * w, w / (n - 1) * .31
                    y = s * (d * .5 + .008)
                    quad = [(x - s * -k, y, h * .12), (x + s * -k, y, h * .12), (x + s * -k, y, h * .78), (x - s * -k, y, h * .78)]
                    m.add([at(q) for q in quad], [(3, 2, 1, 0)], DARKWOOD)
    eaves(m, at((0, 0, h * 1.04)), w + over * 2, d + over * 2, rh, tile, rz, lift, tube, fine)


def pavilion(m, c, w, storeys, tile=TILE, wall=REDWOOD, rz=0.0, h=.40, shrink=.13, deep=1.0):
    """층마다 처마와 난간이 있는 높은 누각"""
    z = c[2]
    for i in range(storeys):
        k = 1 - shrink * i
        last = i == storeys - 1
        hall(m, (c[0], c[1], z), w * k, w * k * deep, h, (.42 if last else .20) * max(.7, w), tile, wall, rz, .24, .17, .03, 4, .6)
        z += h + .13 * max(.8, w)
        if not last and not m.far:
            m.box((c[0], c[1], z - .01), (w * k * 1.06, w * k * deep * 1.06, .05), DARKWOOD, rz)
    return z


# ── 나무와 땅 ───────────────────────────────

def blob(m, c, r, mat=LEAF, n=7, k=4, rough=.22):
    """울퉁불퉁한 덩어리"""
    if m.far:
        n, k = 5, 2
    base = []
    for j in range(k + 1):
        t = -1.35 + (2.92 * j / k)
        for i in range(n):
            a = (i + .5 * (j % 2)) * 2 * math.pi / n
            s = 1 + m.r.uniform(-rough, rough)
            base.append((c[0] + r[0] * s * math.cos(t) * math.cos(a), c[1] + r[1] * s * math.cos(t) * math.sin(a), c[2] + r[2] * s * math.sin(t)))
    m.add(base, [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(k) for i in range(n)], mat, smooth=mat == LEAF)


def tree(m, x, y, z=0.0, s=1.0, kind='round'):
    r = m.r
    s *= r.uniform(.8, 1.25)
    if kind == 'palm':
        lean = (r.uniform(-.08, .08), r.uniform(-.08, .08))
        top = (x + lean[0], y + lean[1], z + .52 * s)
        m.tube((x, y, z - .05), top, .022 * s, .014 * s, DARKWOOD, 4, False)
        turn, leaves = r.uniform(0, 6), 5 if m.far else 8
        for i in range(leaves):
            a = turn + i * 2 * math.pi / leaves
            d, e = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
            rows = []
            for t, wide in ((.02, .02), (.45, .055), (1, .008)):
                q = (top[0] + d[0] * .30 * s * t, top[1] + d[1] * .30 * s * t, top[2] + s * (.10 * t - .20 * t * t))
                rows.append([(q[0] - e[0] * wide * s, q[1] - e[1] * wide * s, q[2] - .01), (q[0] + e[0] * wide * s, q[1] + e[1] * wide * s, q[2])])
            m.sheet(rows, LEAF)
        return
    if not m.far:
        m.tube((x, y, z - .05), (x, y, z + .20 * s), .022 * s, .014 * s, DARKWOOD, 4, False)
    if kind == 'pine':
        for i in range(1 if m.far else 3):
            blob(m, (x + r.uniform(-.03, .03), y + r.uniform(-.03, .03), z + s * (.20 + .13 * i)), (s * (.17 - .04 * i), s * (.17 - .04 * i), s * .09), n=6, k=3)
    elif kind == 'willow':
        blob(m, (x, y, z + .27 * s), (.19 * s, .19 * s, .18 * s), n=8, k=4, rough=.32)
        if not m.far:
            blob(m, (x + .07 * s, y - .05 * s, z + .18 * s), (.14 * s, .14 * s, .15 * s), n=6, k=3, rough=.35)
    else:
        blob(m, (x, y, z + .27 * s), (.14 * s, .14 * s, .13 * s))
        if not m.far:
            blob(m, (x + r.uniform(-.08, .08) * s, y + r.uniform(-.08, .08) * s, z + .22 * s), (.11 * s, .11 * s, .10 * s), n=6, k=3)


def floor(m, x0, y0, x1, y1, step, kind, z=.045, height=None):
    """격자로 나눈 땅. kind(x, y)가 칸의 재질을 정하고 None이면 비운다. 잘게 나누어야 집 둘레의 그늘이 보인다."""
    if m.far:
        step *= 3
    nx, ny = max(1, round((x1 - x0) / step)), max(1, round((y1 - y0) / step))
    dx, dy = (x1 - x0) / nx, (y1 - y0) / ny
    cells = {}
    for j in range(ny):
        for i in range(nx):
            mat = kind(x0 + (i + .5) * dx, y0 + (j + .5) * dy)
            if mat is not None:
                cells.setdefault(mat, []).append((i, j))
    for mat, used in cells.items():
        index, verts, faces = {}, [], []
        for i, j in used:
            face = []
            for a, b in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)):
                if (a, b) not in index:
                    index[a, b] = len(verts)
                    p = (x0 + a * dx, y0 + b * dy)
                    verts.append((*p, z if height is None else height(*p)))
                face.append(index[a, b])
            faces.append(tuple(face))
        m.add(verts, faces, mat)


# ── 성벽, 망루, 성문 ─────────────────────────────

class Style:
    """양식이 정하는 재질과 치수"""
    def __init__(self, wall, tile=TILE, high=1.12, thick=.56, house='tile', battlement='merlon', hallwall=REDWOOD, trees='round', batter=.14):
        self.wall, self.tile, self.high, self.thick, self.house = wall, tile, high, thick, house
        self.battlement, self.hallwall, self.trees, self.batter = battlement, hallwall, trees, batter


def battlement(m, a, b, z, s, inward):
    """성벽 위 바깥쪽 가장자리. a에서 b로 갈 때 오른쪽이 바깥이다."""
    dx, dy = b[0] - a[0], b[1] - a[1]
    length = math.hypot(dx, dy)
    dx, dy, rz = dx / length, dy / length, math.atan2(dy, dx)
    nx, ny = dy, -dx
    def spot(t, out=0.0): return a[0] + dx * t + nx * out, a[1] + dy * t + ny * out
    if s.battlement == 'stakes' and not m.far:
        n = max(2, int(length / .105))
        for i in range(n):
            x, y = spot((i + .5) / n * length, -.05)
            h = .30 + m.r.uniform(-.03, .04)
            m.tube((x, y, z - .03), (x, y, z + h), .050, .042, DARKWOOD, 4, False)
            m.tube((x, y, z + h), (x, y, z + h + .07), .042, .004, DARKWOOD, 4, False)
        return
    x, y = spot(length / 2, -.04)
    m.box((x, y, z + .05), (length, .08, .10 if not m.far else .2), DARKWOOD if s.battlement == 'stakes' else s.wall, rz)
    if inward:
        x, y = spot(length / 2, -inward)
        m.box((x, y, z + .03), (length, .05, .06), s.wall, rz)
    if m.far:
        return
    n = max(2, round(length / .25))
    for i in range(n):
        x, y = spot((i + .5) / n * length, -.04)
        m.box((x, y, z + .155), (.145, .08, .11), s.wall, rz)
        if s.battlement == 'coping':
            m.box((x, y, z + .222), (.175, .12, .03), TILE, rz)


def rampart(m, a, b, s, z=0.0, high=None, thick=None, foot=.4):
    """a에서 b까지의 성벽. 오른쪽이 바깥이고 바깥쪽 아래가 넓다."""
    high, thick = high or s.high, thick or s.thick
    dx, dy = b[0] - a[0], b[1] - a[1]
    length = math.hypot(dx, dy)
    nx, ny = dy / length, -dx / length
    t = thick / 2
    n = 1 if m.far else max(1, round(length / 1.2))      # 잘게 나누어 그늘을 담는다.
    for i in range(n):
        p = [(a[0] + dx * k, a[1] + dy * k) for k in (i / n, (i + 1) / n)]
        v = [(q[0] + nx * o, q[1] + ny * o, h) for q in p for o, h in
             ((t + s.batter, z - foot), (t + s.batter * .5, z + high * .5), (t, z + high), (-t, z + high), (-t - s.batter * .4, z - foot))]
        m.add(v, [(0, 5, 6, 1), (1, 6, 7, 2), (3, 8, 9, 4)], s.wall)
        m.add(v, [(2, 7, 8, 3)], STREET if s.wall in (EARTHWALL, REDWALL) else STONE)
    m.add([(q[0] + nx * o, q[1] + ny * o, h) for q in (a, b) for o, h in ((t + s.batter, z - foot), (t, z + high), (-t, z + high), (-t - s.batter * .4, z - foot))],
          [(0, 1, 2, 3), (7, 6, 5, 4)], s.wall)
    battlement(m, (a[0] + nx * t, a[1] + ny * t), (b[0] + nx * t, b[1] + ny * t), z + high, s, thick - .03)


def crown(m, x, y, w, d, z, s, rz=0.0):
    """망루와 성문 위의 네 면 난간"""
    at = turned((x, y, 0), rz)
    p = [at(q)[:2] for q in ((-w / 2, -d / 2, 0), (w / 2, -d / 2, 0), (w / 2, d / 2, 0), (-w / 2, d / 2, 0))]
    for i in range(4):
        battlement(m, p[i], p[(i + 1) % 4], z, s, 0)


def tower(m, x, y, w, high, s, z=0.0, rz=0.0, top='hall'):
    """성벽보다 높은 망루"""
    m.box((x, y, z + high / 2 - .2), (w, w, high + .4), s.wall, rz, .09)
    k = w * .91
    crown(m, x, y, k, k, z + high, s, rz)
    if top == 'hall':
        hall(m, (x, y, z + high), k * .66, k * .66, .36, .36, s.tile, s.hallwall, rz, .20, .15, .028, 3, .6)
    elif top == 'beacon':        # 봉수대: 기둥 넷과 지붕 없는 마루, 불
        for sx in (-.36, .36):
            for sy in (-.36, .36):
                m.tube((x + sx * k, y + sy * k, z + high), (x + sx * k, y + sy * k, z + high + .62), .03, .026, DARKWOOD, 4, False)
        m.box((x, y, z + high + .42), (k * .95, k * .95, .05), DARKWOOD, rz)
        for sx, sy, a, b in ((0, -1, k, .03), (0, 1, k, .03), (-1, 0, .03, k), (1, 0, .03, k)):
            m.box((x + sx * k * .48, y + sy * k * .48, z + high + .60), (a, b, .03), DARKWOOD, rz)
        m.tube((x, y, z + high + .44), (x, y, z + high + .60), .10, .16, DARKWOOD, 6)
    elif top == 'thatch':
        for sx in (-.36, .36):
            for sy in (-.36, .36):
                m.tube((x + sx * k, y + sy * k, z + high), (x + sx * k, y + sy * k, z + high + .48), .03, .026, DARKWOOD, 4, False)
        m.box((x, y, z + high + .15), (k * .85, k * .85, .04), DARKWOOD, rz)
        eaves(m, (x, y, z + high + .46), k * 1.25, k * 1.25, .42, THATCH, rz, .02, .02, .5)


def gate(m, x, y, s, rz=0.0, k=1.0, storeys=2, z=0.0, roof='hall', high=None):
    """성문과 문루. 앞이 -y다."""
    w, d, h = 2.0 * k, 1.05 * k, (high or s.high) + .18
    at = turned((x, y, z), rz)
    m.box(at((0, 0, h / 2 - .2)), (w, d, h + .4), s.wall, rz, .05)
    for sy in (-1, 1):
        for gx in ((-.42, 0, .42) if k > 1.1 else (0,)):
            r, face = (.15 if k > 1.1 else .24) * k ** .5, sy * (d * .5 + .012)
            n = 4 if m.far else 10
            arch = [(gx - r, 0), (gx + r, 0)] + [(gx + r * math.cos(a), .42 + r * math.sin(a)) for a in np.linspace(0, math.pi, n)]
            p = [at((px, face * (1 - .045 * pz / h), pz)) for px, pz in arch]
            m.add(p, [tuple(range(len(p))) if sy < 0 else tuple(reversed(range(len(p))))], DARKWOOD)
    crown(m, x, y, w * .95, d * .95, z + h, s, rz)
    if roof == 'thatch':
        hall(m, at((0, 0, h)), w * .66, d * .55, .34, .46, THATCH, DARKWOOD, rz, .26, .03, .02, 4, .5)
        return
    top = h
    for i in range(storeys):
        f = 1 - .2 * i
        last = i == storeys - 1
        hall(m, at((0, 0, top)), w * .72 * f, d * .58 * f, (.44 - .08 * i) * k ** .5, (.46 if last else .26) * k ** .5, s.tile, s.hallwall, rz, .27 * k ** .5, .18, .035, None, .8)
        top += (.44 - .08 * i) * k ** .5 + .18


# ── 성 안 ─────────────────────────────────

def compound(m, w, d, house='tile'):
    """담을 두른 집 한 채. 가운데가 원점이고 대문이 -y에 있다."""
    p, r = m.part(), m.r
    p.tag = r.randrange(1, 400)
    wall = WHITEWALL if house == 'white' else PLASTER
    if house == 'mud':
        mudhouse(p, (0, d * .22, 0), w * r.uniform(.6, .8), d * .38, r.uniform(.21, .28))
        for s in (-1, 1):
            if r.random() < .75:
                mudhouse(p, (s * w * .30, -d * .18, 0), w * .30, d * r.uniform(.28, .36), r.uniform(.16, .22), math.pi / 2 if r.random() < .3 else 0)
    else:
        cottage(p, (0, d * .5 - .19, 0), w * r.uniform(.66, .84), .28, .20, .17, 0, wall)
        sides = [-1, 1] if r.random() < .55 else [r.choice((-1, 1))]
        for s in sides:
            p.tag = r.randrange(1, 400)
            cottage(p, (s * (w * .5 - .17), -d * .09, 0), d * r.uniform(.40, .52), .21, .17, .13, -s * math.pi / 2, wall)
    if not m.far:
        h = .13
        for x, y, a, b in ((-w * .31, -d / 2, w * .38, .03), (w * .31, -d / 2, w * .38, .03), (0, d / 2, w, .03), (-w / 2, 0, .03, d), (w / 2, 0, .03, d)):
            p.box((x, y, h / 2), (a, b, h), MUD if house == 'mud' else wall)
            if house != 'mud':
                p.box((x, y, h + .012), (a + .02, b + .035, .024), TILE)
        if house != 'mud':
            gable(p, (0, -d / 2, .19), .20, .05, .07, TILE, 0, wall, .04)
    if r.random() < (.2 if house == 'mud' else .62):
        tree(p, r.uniform(-.1, .1) * w, -d * r.uniform(.12, .30), 0, .8)
    return p


def market(m, w, d):
    """천막을 친 저잣거리"""
    p, r = m.part(), m.r
    n = max(2, int(w / .26))
    for row in (-1, 1):
        for i in range(n):
            p.tag = r.randrange(1, 400)
            x, y = (-.5 + (i + .5) / n) * w * .92, row * d * .23
            p.add([(x - .10, y - .10, .17), (x + .10, y - .10, .17), (x + .10, y + .10, .22), (x - .10, y + .10, .22)], [(0, 1, 2, 3)], CLOTH)
            if not m.far:
                p.box((x, y, .05), (.16, .12, .07), DARKWOOD)
                for sx in (-.09, .09):
                    p.tube((x + sx, y - .09, 0), (x + sx, y - .09, .18), .008, .008, DARKWOOD, 3, False)
    return p


def granary(m, w, d):
    """둥근 곳간"""
    p, r = m.part(), m.r
    for i in range(3):
        for j in range(2):
            p.tag = r.randrange(1, 400)
            x, y = (-.5 + (i + .5) / 3) * w * .9, (-.5 + (j + .5) / 2) * d * .9
            p.tube((x, y, 0), (x, y, .24), .125, .125, PLASTER, 5 if m.far else 9, False)
            p.tube((x, y, .23), (x, y, .42), .17, .012, THATCH, 5 if m.far else 9, False)
    return p


def garden(m, w, d):
    """못이 있는 뜰과 정자"""
    p, r = m.part(), m.r
    p.add([(w * .30 * math.cos(a) - .06, d * .26 * math.sin(a), .05) for a in np.linspace(0, 2 * math.pi, 12, endpoint=False)], [tuple(range(12))], WATER)
    hall(p, (w * .28, d * .22, 0), .26, .26, .20, .20, TILE, DARKWOOD, 0, .10, .07, .015, 3, .5)
    for _ in range(5):
        a = r.uniform(0, 6.28)
        tree(p, w * .42 * math.cos(a), d * .40 * math.sin(a), 0, .9, r.choice(('willow', 'round')))
    return p


def drill(m, w, d):
    """깃발과 병기가 있는 조련장"""
    p, r = m.part(), m.r
    for s in (-1, 1):
        for i in range(4):
            p.tag = r.randrange(1, 400)
            x, y = s * w * .44, (-.4 + .27 * i) * d
            p.tube((x, y, 0), (x, y, .42), .01, .008, DARKWOOD, 4, False)
            p.add([(x, y, .40), (x + .13, y + .02, .39), (x + .13, y + .02, .22), (x, y, .22)], [(0, 1, 2, 3)], CLOTH)
    hall(p, (0, d * .36, .05), w * .4, .2, .18, .16, TILE, REDWOOD, 0, .09, .05, .015, 3, .5)
    return p


def quarter(m, x0, y0, x1, y1, house, specials=(), tree_kind='round', lot=(.92, .80)):
    """길로 둘러싸인 구역을 집터로 나누어 채운다. 정문 쪽을 향한 줄과 등진 줄이 번갈아 선다."""
    w, d = x1 - x0, y1 - y0
    nx, ny = max(1, round(w / lot[0])), max(1, round(d / lot[1]))
    special = dict(specials)
    for j in range(ny):
        for i in range(nx):
            a, b = w / nx - .07, d / ny - (.05 if j % 2 else .11)
            c = (x0 + (i + .5) * w / nx, y0 + (j + .5) * d / ny, .05)
            if (i, j) in special:
                m.put(special[i, j](m, a, b), 0, c)
                continue
            m.put(compound(m, a, b, house), math.pi if j % 2 and ny > 1 and m.r.random() < .5 else 0, c)
            if m.r.random() < .25 and not m.far:
                m.next()
                tree(m, x0 + (i + 1) * w / nx, y0 + j * d / ny, .05, .7, tree_kind)


def court(m, x, y, w, d, tile, wall=REDWOOD, tiers=2, grand=1.0, storeys=2, side=True):
    """성 안의 관아나 궁. 담과 문, 단 위의 본전, 좌우 전각이 있다."""
    m.next()
    for sx, sy, a, b in ((-1, 0, .12, d), (1, 0, .12, d), (0, 1, w, .12)):      # 회랑
        px, py = x + sx * w / 2, y + sy * d / 2
        m.box((px, py, .17), (a, b, .30), wall)
        gable(m, (px, py, .32), max(a, b), .12, .13, tile, math.pi / 2 if b > a else 0, wall, .07)
    for s in (-1, 1):
        m.box((x + s * w * .32, y - d / 2, .17), (w * .36, .12, .30), wall)
        gable(m, (x + s * w * .32, y - d / 2, .32), w * .36, .12, .13, tile, 0, wall, .07)
    hall(m, (x, y - d / 2, .08), w * .24, .34, .36, .30, tile, wall, 0, .18, .12, .025, 4)
    for sx in (-1, 1):
        for sy in (-1, 1):
            hall(m, (x + sx * w / 2, y + sy * d / 2, .05), .34, .34, .40, .30, tile, wall, 0, .14, .12, .022, 3, .6)
    z, cy = .05, y + d * .10
    for i in range(tiers):
        k = 1 - .15 * i
        m.box((x, cy, z + .11), (w * .62 * k, d * .52 * k, .24), STONE, 0, .02)
        if not m.far:      # 단마다 난간과 계단
            for s in (-1, 1):
                m.box((x + s * w * .19 * k, cy - d * .26 * k + .02, z + .26), (w * .23 * k, .03, .07), STONE)
                m.box((x + s * (w * .31 * k - .02), cy, z + .26), (.03, d * .52 * k, .07), STONE)
            for n in range(5):
                m.box((x, cy - d * .26 * k - .05 * n, z + .19 - .045 * n), (w * .14, .055, .05), STONE)
        z += .22
    bw, bd = w * .42 * grand, d * .27 * grand
    hall(m, (x, cy, z), bw, bd, .50 * grand, (.30 if storeys > 1 else .55) * grand, tile, wall, 0, .30, .20, .04, None, 1)
    if storeys > 1:
        hall(m, (x, cy, z + .74 * grand), bw * .74, bd * .66, .32 * grand, .55 * grand, tile, wall, 0, .30, .24, .045, None, 1)
    if side:
        for s in (-1, 1):
            hall(m, (x + s * w * .385, y - d * .05, .05), d * .34, .36, .32, .28, tile, wall, math.pi / 2, .15, .10, .025, 4)
    hall(m, (x, y + d * .41, .05), w * .40, .30, .32, .30, tile, wall, 0, .15, .10, .025, 5)


def square_walls(m, s, half=HALF, main=1.0, minor=.72, towers='hall', ears=(-.5, .5), corner=1.05, gates=(0, 1, 2, 3), storeys=2, roof='hall'):
    """네모난 성벽, 네 귀의 망루, 네 성문"""
    c = [(-half, -half), (half, -half), (half, half), (-half, half)]
    for i in range(4):
        m.next()
        a, b = c[i], c[(i + 1) % 4]
        rampart(m, a, b, s)
        dx, dy = (b[0] - a[0]) / (2 * half), (b[1] - a[1]) / (2 * half)
        mid, rz = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2), i * math.pi / 2
        for u in ears:          # 밖으로 튀어나온 치
            x, y = mid[0] + dx * u * half + dy * s.thick * .42, mid[1] + dy * u * half - dx * s.thick * .42
            m.box((x, y, s.high * .5 - .17), (.56, .56, s.high * 1.03 + .4), s.wall, rz, .09)
            crown(m, x, y, .51, .51, s.high * 1.03, s, rz)
        if i in gates:
            gate(m, mid[0] + dy * .06, mid[1] - dx * .06, s, rz, main if i == 0 else minor, storeys if i == 0 else 1 if minor < .7 else storeys, 0, roof)
    for x, y in c:
        m.next()
        tower(m, x, y, corner, s.high * 1.32, s, top=towers)


def streets(main, cross, yard=None, canal=()):
    """성 안 바닥의 재질. main은 큰길의 반너비, cross는 동서로 난 길의 y 자리들이다."""
    inner = HALF - .42

    def kind(x, y):
        for c in canal:
            if abs(x - c) < .17:
                return WATER
        if abs(x) < main or any(abs(y - c) < .22 for c in cross) or max(abs(x), abs(y)) > inner - .12:
            return STREET
        if yard and yard[0] < x < yard[2] and yard[1] < y < yard[3]:
            return STONE
        return YARD
    return kind


def avenue_trees(m, x, y0, y1, kind, gap=.42, s=.8):
    for y in np.arange(y0, y1, gap):
        for sx in (-1, 1):
            m.next()
            tree(m, x * sx, float(y), .05, s, kind)


def plain(seed, far, landmark=None):
    """중원의 큰 성: 잿빛 벽돌 성벽, 바둑판 길, 빽빽한 기와집"""
    m, s = City(seed, far), Style(WALL)
    square_walls(m, s, main=1.0)
    cross = -.75 if seed % 2 else -.95
    floor(m, -HALF, -HALF, HALF, HALF, .2, streets(.24, (cross,), (-1.5, .1, 1.5, 3.1)))
    e, lo, hi = HALF - .60, .34, cross + .28
    court(m, 0, 1.62, 2.7, 2.7, TILE, tiers=2, grand=1)
    for sx in (-1, 1):
        x0, x1 = (lo, e) if sx > 0 else (-e, -lo)
        quarter(m, x0, -e, x1, cross - .28, s.house, [((1, 1), market)] if sx > 0 else [((2, 2), granary)])
        x0, x1 = (1.55, e) if sx > 0 else (-e, -1.55)
        if landmark == 'ye' and sx < 0:
            terraces(m, -2.95, .9)
            quarter(m, x0, hi, x1, hi + .8, s.house)
            continue
        quarter(m, x0, hi, x1, e, s.house, [((1, 2), garden)] if sx < 0 else [((1, 4), drill)])
    quarter(m, -1.5, 3.15, 1.5, e, s.house)
    avenue_trees(m, .36, -e, cross - .3, 'round', .55, .65)
    if landmark == 'xiapi':
        m.next()
        stupa(m, 2.9, 2.2)
    if landmark == 'chengdu':
        m.next()
        pavilion(m, (-2.75, -2.6, .05), 1.05, 4)
    return m


def terraces(m, x, y):
    """업의 세 누대. 높은 흙단 위의 누각을 구름다리로 잇는다."""
    for i, (dy, w, h) in enumerate(((-.05, 1.0, 1.35), (1.25, 1.25, 1.75), (2.6, 1.0, 1.35))):
        m.next()
        m.box((x, y + dy, h / 2), (w * 1.12, w, h), WALL, 0, .12)
        crown(m, x, y + dy, w * .98, w * .86, h, Style(WALL))
        pavilion(m, (x, y + dy, h), w * .62, 3 if i == 1 else 2, GOLDTILE if i == 1 else TILE)
        if i < 2:
            a, b = y + dy + w * .42, y + (1.25, 2.6)[i] - (1.25, 1.0)[i] * .42
            m.box((x, (a + b) / 2, 1.33), (.22, b - a + .1, .05), DARKWOOD)
            for s in (-1, 1):
                m.box((x + s * .10, (a + b) / 2, 1.42), (.02, b - a + .1, .02), REDWOOD)


def stupa(m, x, y):
    """하비의 부도. 네모난 누각 위에 둥근 쇠바퀴 아홉을 꽂았다."""
    m.box((x, y, .12), (1.6, 1.6, .24), STONE, 0, .03)
    z = pavilion(m, (x, y, .24), 1.0, 3, TILE)
    m.tube((x, y, z), (x, y, z + .95), .025, .012, GOLDTILE, 5, False)
    for i in range(9):
        r = .13 - .009 * i
        m.tube((x, y, z + .18 + i * .075), (x, y, z + .205 + i * .075), r, r, GOLDTILE, 6 if m.far else 10)


def capital(seed, far):
    """도읍: 성 안에 궁성이 또 있고 정문 앞에 쌍궐이 선다"""
    m, s = City(seed, far), Style(WALL, high=1.25)
    square_walls(m, s, main=1.25, minor=.85, ears=(-.55, .55), corner=1.15)
    kind = streets(.38, (-1.15,), (-2.05, -.35, 2.05, 3.85))
    floor(m, -HALF, -HALF, HALF, HALF, .2, kind)
    e = HALF - .62
    p = Style(REDWALL if seed % 2 else WALL, GOLDTILE, high=.52, thick=.26, battlement='coping', batter=.05)
    c = [(-2.1, -.35), (2.1, -.35), (2.1, 3.9), (-2.1, 3.9)]
    for i in range(4):
        m.next()
        rampart(m, c[i], c[(i + 1) % 4], p)
        hall(m, (*c[i], .52), .42, .42, .30, .30, GOLDTILE, REDWOOD, 0, .15, .13, .025, 3, .6)
    gate(m, 0, -.35, p, 0, .78, 1)
    court(m, 0, 1.55, 3.1, 2.9, GOLDTILE, tiers=3, grand=1.12)
    for sx in (-1, 1):
        m.next()
        hall(m, (sx * 1.15, 3.42, .05), .95, .38, .30, .28, GOLDTILE, REDWOOD, 0, .15, .10, .025, 4)
        m.next()            # 쌍궐
        x = sx * .98
        m.box((x, -1.55, .55), (.46, .40, 1.2), WALL, 0, .12)
        hall(m, (x, -1.55, 1.12), .46, .40, .26, .26, GOLDTILE, REDWOOD, 0, .15, .12, .022, 3, .6)
        x0, x1 = (.52, e) if sx > 0 else (-e, -.52)
        quarter(m, x0, -e, x1, -1.95, 'tile', [((2, 1), market)] if sx > 0 else [((1, 1), garden)])
        x0, x1 = (2.38, e) if sx > 0 else (-e, -2.38)
        quarter(m, x0, -.85, x1, e, 'tile', [((0, 3), granary)] if sx > 0 else [((1, 4), drill)])
    avenue_trees(m, .46, -e, -1.9, 'round', .36, .85)
    return m


def river(seed, far, landmark=None):
    """강남의 물가 성: 흰 벽, 물길과 무지개다리, 높은 누각"""
    m, s = City(seed, far), Style(WHITEWALL, high=.98, thick=.46, house='white', battlement='coping', trees='willow', batter=.08)
    square_walls(m, s, main=.95, minor=.70, corner=.98)
    canals, cross = (-2.45, 2.45), (-1.35, 2.6)
    floor(m, -HALF, -HALF, HALF, HALF, .1 if not far else .2, streets(.22, cross, (-1.35, -.4, 1.35, 2.2), canals))
    e = HALF - .56
    for c in canals:
        for sx in (-1, 1):      # 물길의 돌 기슭
            m.next()
            m.box((c + sx * .19, 0, .05), (.06, 2 * e + .3, .09), STONE)
        for end in (-1, 1):     # 수문
            m.next()
            y = end * HALF
            r, face = .22, y + end * (s.thick / 2 + s.batter + .02)
            arch = [(c - r, -.1), (c + r, -.1)] + [(c + r * math.cos(a), .30 + r * math.sin(a)) for a in np.linspace(0, math.pi, 8)]
            for f in (face, y - end * (s.thick / 2 + s.batter * .5 + .02)):
                p = [(px, f, pz) for px, pz in arch]
                m.add(p, [tuple(range(len(p))) if (f < y) else tuple(reversed(range(len(p))))], DARKWOOD)
            m.box((c, y, s.high + .05), (.9, .62, .12), WHITEWALL)
            hall(m, (c, y, s.high + .1), .62, .36, .28, .28, TILE, REDWOOD, 0, .16, .12, .025, 3, .6)
        for y in cross:
            m.next()
            bridge(m, (c, y, .04), .95, .34)
    court(m, 0, .92, 2.3, 2.4, TILE, WHITEWALL if seed % 2 else REDWOOD, tiers=1, grand=.95)
    for sx in (-1, 1):
        inner = sx * 1.28
        for y0, y1 in ((-e, -1.62), (-1.08, 2.33), (2.87, e)):
            a, b = sorted((sx * (1.42 if -1.1 < y0 < 0 else .30), sx * 2.20))
            quarter(m, a, y0, b, y1, 'white', lot=(.86, .74))
            a, b = sorted((sx * 2.72, sx * e))
            if not (sx > 0 and y0 < -2):
                quarter(m, a, y0, b, y1, 'white', [((0, 1), garden)] if sx < 0 and y0 > -2 and y0 < 0 else (), lot=(.86, .74))
    m.next()            # 물을 내려다보는 누각
    m.box((3.35, -2.85, .16), (1.5, 1.9, .30), STONE, 0, .03)
    pavilion(m, (3.35, -2.85, .30), 1.02, 4 + seed % 2, TILE, REDWOOD)
    for c in canals:
        for y in np.arange(-e + .3, e, .62):
            m.next()
            tree(m, c + m.r.choice((-.3, .3)), float(y), .05, .75, 'willow')
    if landmark == 'moling':
        m.next()
        pavilion(m, (-3.3, 3.4, .05), .95, 3)
    return m


def bridge(m, c, length, w, rz=0.0, rise=.16, mat=STONE):
    """무지개다리. x 쪽으로 건넌다."""
    at, n = turned(c, rz), 3 if m.far else 7
    line = [((-.5 + i / n) * length, rise * math.sin(math.pi * i / n)) for i in range(n + 1)]
    m.sheet([[at((x, -w / 2, z + .03)) for x, z in line], [at((x, w / 2, z + .03)) for x, z in line]], mat)
    for s in (-1, 1):
        y = s * w / 2
        for (x0, z0), (x1, z1) in zip(line[:-1], line[1:]):
            p = [at((x0, y, z0 - .05)), at((x1, y, z1 - .05)), at((x1, y, z1 + .11)), at((x0, y, z0 + .11))]
            m.add(p, [(0, 1, 2, 3) if s < 0 else (3, 2, 1, 0)], mat)
            q = [at((x0, y - s * .035, z0 - .05)), at((x1, y - s * .035, z1 - .05)), at((x1, y - s * .035, z1 + .11)), at((x0, y - s * .035, z0 + .11))]
            m.add(q, [(3, 2, 1, 0) if s < 0 else (0, 1, 2, 3)], mat)
            m.add([p[3], p[2], q[2], q[3]], [(0, 1, 2, 3) if s < 0 else (3, 2, 1, 0)], mat)


class Terrace:
    """산성의 한 층. 울퉁불퉁한 둥근 땅이다."""
    def __init__(self, r, c, z, seed, rough=.09):
        g = random.Random(seed)
        self.c, self.z, self.r = c, z, r
        self.waves = [(k, g.uniform(-rough, rough) / k ** .5, g.uniform(0, 6.28)) for k in (2, 3, 5)]

    def reach(self, a):
        return self.r * (1 + sum(h * math.cos(k * (a + math.pi / 2) + p) for k, h, p in self.waves) * min(1, abs(math.remainder(a + math.pi / 2, 2 * math.pi)) / .5))

    def at(self, a, k=1.0, more=0.0):
        r = self.reach(a) * k + more
        return self.c[0] + r * math.cos(a), self.c[1] + r * math.sin(a)

    def holds(self, x, y, more):
        dx, dy = x - self.c[0], y - self.c[1]
        return math.hypot(dx, dy) < self.reach(math.atan2(dy, dx)) + more


def mountain(seed, far, landmark=None):
    """산성: 바위산을 세 층으로 깎아 둘레마다 막돌 성벽을 둘렀다"""
    m, s = City(seed, far), Style(ROUGHSTONE, high=.62, thick=.34, batter=.05)
    levels = [Terrace(4.75, (0, 0), .60, seed * 7 + 1), Terrace(3.05, (0, .62), 1.55, seed * 7 + 2), Terrace(1.72, (.0, 1.05), 2.55, seed * 7 + 3, .05)]
    taken, n = [], 32 if far else 90
    for i, t in enumerate(levels):
        m.next()
        low = levels[i - 1].z if i else -.5
        rows = []
        for j in range(3 if far else 7):        # 벼랑
            f = j / (2 if far else 6)
            row = []
            for k in range(n):
                a = k * 2 * math.pi / n
                step = .10 * math.sin(f * 9 + 3 * math.sin(a * 4 + i)) + m.r.uniform(-.07, .07)
                out = .10 + (.20 + .42 * (i == 0)) * f ** 1.3 + (step if 0 < j else 0)
                row.append((*t.at(a, 1, out), t.z + (low - t.z - .05) * f + (m.r.uniform(-.05, .05) if 0 < f < 1 else 0)))
            rows.append(row + row[:1])
        pts = [p for row in rows for p in row]
        m.add(pts, [(j * (n + 1) + k, (j + 1) * (n + 1) + k, (j + 1) * (n + 1) + k + 1, j * (n + 1) + k + 1) for j in range(len(rows) - 1) for k in range(n)], ROCK)
        rings = 3 if far else 12
        pts = [(*(t.at(k * 2 * math.pi / n, 1, .10 - (t.r + .1) * j / rings) if j < rings else t.c), t.z) for j in range(rings + 1) for k in range(n)]
        m.add(pts, [(j * n + k, j * n + (k + 1) % n, (j + 1) * n + (k + 1) % n, (j + 1) * n + k) for j in range(rings) for k in range(n)], YARD if i < 2 else STONE)
        sides = (16, 12, 8)[i]
        ring = [t.at(-math.pi / 2 + (k + .5) * 2 * math.pi / sides, 1, -.12) for k in range(sides)]
        for k in range(sides - 1):
            rampart(m, ring[k], ring[k + 1], s, t.z, (.62, .52, .30)[i], (.34, .28, .18)[i], .12)
        for k in {0: (1, 4, 7, 10, 13), 1: (2, 5, 8), 2: ()}[i]:
            m.next()
            tower(m, *ring[k], .78, 1.05, s, t.z, math.atan2(ring[k][1] - t.c[1], ring[k][0] - t.c[0]) + math.pi / 2)
            taken.append((*ring[k], .7))
        y = t.c[1] - t.r * math.cos(math.pi / sides) + .12
        a, b = ring[-1], ring[0]
        g = (1.0, .74, .5)[i]
        for p, q in ((a, (-.8 * g, y)), ((.8 * g, y), b)):
            if abs(q[0] - p[0]) > .05:
                rampart(m, p, q, s, t.z, (.62, .52, .30)[i], (.34, .28, .18)[i], .12)
        if i < 2:
            gate(m, 0, y, s, 0, g, 2 - i, t.z, high=(.62, .52)[i])
    for z0, z1, y0, y1, w in ((-.02, .60, -6.15, -5.15, .62), (.60, 1.55, -3.95, -2.55, .50), (1.55, 2.55, -1.95, -.72, .42)):      # 돌계단
        m.next()
        steps = 3 if far else 9
        for k in range(steps):
            f = (k + .5) / steps
            z = z0 + (z1 - z0) * (k + 1) / steps
            m.box((0, y0 + (y1 - y0) * f, (z + z0 - .2) / 2), (w, (y1 - y0) / steps + .01, z - z0 + .2), STONE)
        for sx in (-1, 1):
            p = [(sx * w / 2, y0, z0 - .2), (sx * w / 2, y1, z0 - .2), (sx * w / 2, y1, z1 + .09), (sx * w / 2, y0, z0 + .09)]
            q = [(px + sx * .07, py, pz) for px, py, pz in p]
            m.add(p + q, [(0, 3, 2, 1), (4, 5, 6, 7), (3, 7, 6, 2), (0, 4, 7, 3)] if sx > 0 else [(0, 1, 2, 3), (4, 7, 6, 5), (3, 2, 6, 7), (0, 3, 7, 4)], ROUGHSTONE)
    for i, count in ((0, 46), (1, 26)):        # 층마다 집
        t, up = levels[i], levels[i + 1]
        for _ in range(count * 30):
            a, r = m.r.uniform(0, 6.283), t.r * math.sqrt(m.r.uniform(.1, 1))
            x, y = t.c[0] + r * math.cos(a), t.c[1] + r * math.sin(a)
            if not t.holds(x, y, -.62) or up.holds(x, y, .62) or abs(x) < .55 and y < up.c[1] or any(math.hypot(x - px, y - py) < pr for px, py, pr in taken):
                continue
            taken.append((x, y, .66))
            m.tag = m.r.randrange(1, 400)
            cottage(m, (x, y, t.z), m.r.uniform(.48, .68), .29, .21, .19, round((a + math.pi / 2) / (math.pi / 8)) * math.pi / 8, PLASTER)
            count -= 1
            if count == 0:
                break
        for _ in range(60):
            a = m.r.uniform(0, 6.283)
            x, y = t.at(a, 1, m.r.uniform(-1.2, -.35))
            if up.holds(x, y, .42) or abs(x) < .45 and y < 0 or any(math.hypot(x - px, y - py) < pr * .62 for px, py, pr in taken):
                continue
            taken.append((x, y, .35))
            tree(m, x, y, t.z, .95, 'pine')
    for _ in range(16 if not far else 6):       # 벼랑의 바위와 소나무
        a = m.r.uniform(0, 6.283)
        if abs(math.remainder(a + math.pi / 2, 2 * math.pi)) < .3:
            continue
        m.next()
        x, y = levels[0].at(a, 1, m.r.uniform(.45, .85))
        blob(m, (x, y, .0), (m.r.uniform(.2, .45), m.r.uniform(.2, .45), m.r.uniform(.25, .6)), ROCK, 7, 4, .25)
        x, y = levels[0].at(a + .15, 1, .55)
        tree(m, x, y, .15, 1.1, 'pine')
    x, y = levels[2].c
    hall(m, (x, y + .25, 2.55), 1.55, .80, .46, .30, TILE, REDWOOD, 0, .28, .20, .04, None, 1)
    hall(m, (x, y + .25, 3.22), 1.10, .52, .32, .50, TILE, REDWOOD, 0, .28, .22, .04, None, 1)
    for sx in (-1, 1):
        hall(m, (x + sx * .98, y - .30, 2.55), .55, .32, .30, .26, TILE, REDWOOD, math.pi / 2, .13, .10, .022, 3, .6)
    return m


def frontier(seed, far, landmark=None):
    """변경의 흙성: 두꺼운 흙벽, 봉수대, 마구간과 흙집"""
    m, s = City(seed, far), Style(EARTHWALL, high=1.22, thick=.78, house='mud', battlement='merlon', batter=.20)
    square_walls(m, s, main=1.0, minor=.8, towers='beacon', gates=(0, 2), corner=1.2, ears=(-.52, .52), storeys=1)
    cross = -.55
    floor(m, -HALF, -HALF, HALF, HALF, .2, streets(.28, (cross,), None))
    e = HALF - .78
    court(m, 0, 1.75, 2.5, 2.3, TILE, tiers=1, grand=1)
    for sx in (-1, 1):
        x0, x1 = (.36, e) if sx > 0 else (-e, -.36)
        quarter(m, x0, -e, x1, cross - .30, 'mud', [((2, 1), corral)] if sx > 0 else [((0, 2), granary)], lot=(.95, .86))
        x0, x1 = (1.52, e) if sx > 0 else (-e, -1.52)
        stables = [((1, j), stable) for j in range(4)] if sx > 0 else [((0, 2), corral), ((1, 3), stable)]
        quarter(m, x0, cross + .30, x1, e, 'mud', stables, lot=(1.1, .95))
    quarter(m, -1.4, 3.1, 1.4, e, 'mud')
    return m


def stable(m, w, d):
    """한쪽이 트인 마구간"""
    p = m.part()
    p.tag = m.r.randrange(1, 400)
    for y in (-.22, .22):
        if not m.far:
            for i in range(5):
                x = (-.45 + .225 * i) * w
                p.tube((x, y * d - .10, 0), (x, y * d - .10, .17), .014, .014, DARKWOOD, 4, False)
        p.box((0, y * d + .11, .10), (w * .92, .03, .2), DARKWOOD)
        gable(p, (0, y * d, .18), w * .92, .22, .12, THATCH, 0, DARKWOOD, .05, THATCH)
    return p


def corral(m, w, d):
    """울타리를 두른 말 우리와 건초"""
    p = m.part()
    fence(p, [(-w * .46, -d * .46), (w * .46, -d * .46), (w * .46, d * .46), (-w * .46, d * .46)], 0)
    for _ in range(2):
        x, y = m.r.uniform(-.3, .3) * w, m.r.uniform(-.3, .3) * d
        p.tube((x, y, 0), (x, y, .17), .10, .02, THATCH, 7, False)
    return p


def fence(m, pts, z=0.0, closed=True):
    for a, b in zip(pts, pts[1:] + pts[:1] if closed else pts[1:]):
        length, rz = math.dist(a, b), math.atan2(b[1] - a[1], b[0] - a[0])
        for h in (.07, .13):
            m.box(((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, z + h), (length, .014, .016), DARKWOOD, rz)
        if m.far:
            continue
        n = max(1, int(length / .22))
        for i in range(n):
            k = i / n
            x, y = a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k
            m.tube((x, y, z - .03), (x, y, z + .17), .012, .010, DARKWOOD, 4, False)


def south(seed, far, landmark=None):
    """남방의 성: 붉은 흙벽과 통나무 울타리, 기둥 위의 초가, 야자나무"""
    m, s = City(seed, far), Style(REDWALL, REDTILE, high=.86, thick=.50, house='stilt', battlement='stakes', trees='palm', batter=.14)
    square_walls(m, s, main=.95, minor=.66, towers='thatch', gates=(0, 2), corner=1.0, ears=(), roof='thatch')
    floor(m, -HALF, -HALF, HALF, HALF, .2, lambda x, y: STREET if abs(x + .18 * math.sin(y * 1.6)) < .28 or abs(y + .55 + .15 * math.sin(x * 1.3)) < .22 else YARD if math.sin(x * 2.1 + seed) * math.sin(y * 1.7) < .25 else GRASS)
    court(m, 0, 1.75, 2.4, 2.2, REDTILE, tiers=1, grand=.95)
    e, taken = HALF - .72, []
    for _ in range(4000):
        x, y = m.r.uniform(-e, e), m.r.uniform(-e, e)
        if abs(x) < 1.55 and .25 < y < 3.3 or abs(x) < .62 or abs(y + .55) < .52 or any(abs(x - a) < .74 and abs(y - b) < .62 for a, b in taken):
            continue
        taken.append((x, y))
        m.tag = m.r.randrange(1, 400)
        stilt(m, (x, y, .05), m.r.uniform(.44, .60), m.r.uniform(.30, .36), m.r.choice((0, 0, math.pi / 2, math.pi)) + m.r.uniform(-.12, .12))
        if len(taken) > 64:
            break
    for _ in range(70):
        x, y = m.r.uniform(-e, e), m.r.uniform(-e, e)
        if abs(x) < 1.5 and .3 < y < 3.2 or abs(x) < .4 or any(abs(x - a) < .36 and abs(y - b) < .32 for a, b in taken):
            continue
        m.next()
        tree(m, x, y, .05, m.r.uniform(.9, 1.3), m.r.choice(('palm', 'palm', 'round')))
    return m


# ── 성 밖 ─────────────────────────────────

def ribbon(m, pts, w, mat, z=.055):
    """땅 위에 깔린 길이나 물길. 한 조각이 한 덩어리다."""
    for a, b in zip(pts[:-1], pts[1:]):
        length = math.dist(a, b)
        nx, ny = -(b[1] - a[1]) / length, (b[0] - a[0]) / length
        for i in range(max(1, round(length / .55))):
            n = max(1, round(length / .55))
            p = [(a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k) for k in (i / n, (i + 1) / n)]
            m.next()
            m.sheet([[(q[0] + nx * w * o, q[1] + ny * w * o, z) for o in (.5, 0, -.5)] for q in p], mat)


def field(m, x, y, w, d, rz, mat):
    """밭 한 뙈기. 두둑이 둘레를 두른다."""
    m.next()
    at = turned((x, y, 0), rz)
    nx, ny, along = max(1, round(w / .4)), max(1, round(d / .4)), m.r.random() < .5        # 이랑은 가로나 세로로 낸다.
    m.sheet([[at(((-.5 + i / nx) * w, (-.5 + j / ny) * d, .05)) for i in range(nx + 1)] for j in range(ny + 1)], mat,
            [(i / nx * w, j / ny * d) if along else (j / ny * d, i / nx * w) for j in range(ny + 1) for i in range(nx + 1)])
    for px, py, a, b in ((0, -d / 2 - .03, w + .1, .05), (0, d / 2 + .03, w + .1, .05), (-w / 2 - .03, 0, .05, d), (w / 2 + .03, 0, .05, d)):
        m.box(at((px, py, .04)), (a, b, .07), GRASS, rz)


def farmland(m, mats, blocked, inner, share=.8, size=(.86, .62)):
    """성 둘레의 밭. 네 면의 띠를 성에서부터 줄지어 나누고, 가장자리로 갈수록 성기게 둔다."""
    r = m.r
    for side in range(4):
        turn = turned((0, 0, 0), side * math.pi / 2)
        y = -inner - .05
        while y > -OUTER:
            d = size[1] * r.uniform(.8, 1.35)
            x, end = -OUTER, inner if side % 2 else OUTER       # 모퉁이는 남쪽과 북쪽 띠가 채운다.
            x = -end + r.uniform(0, .25)
            while x < end - .3:
                w = min(size[0] * r.uniform(.75, 1.6), end - x)
                cx, cy, _ = turn((x + w / 2, y - d / 2, 0))
                hw, hd = (d / 2, w / 2) if side % 2 else (w / 2, d / 2)
                away = math.hypot(cx, cy)
                if away < OUTER * r.uniform(.86, 1.04) and not blocked(cx, cy, hw, hd):
                    if r.random() < share:
                        field(m, cx, cy, hw * 2 - .11, hd * 2 - .11, r.uniform(-.015, .015), r.choice(mats))
                    elif r.random() < .6:
                        m.next()
                        for _ in range(r.randint(1, 4)):
                            tree(m, cx + r.uniform(-.8, .8) * hw, cy + r.uniform(-.8, .8) * hd, 0, 1.0, m.kind)
                x += w
            y -= d


def hamlet(m, x, y, count, house):
    """성 밖 마을"""
    r, spots = m.r, []
    m.next()
    for _ in range(60):
        px, py = x + r.gauss(0, .45), y + r.gauss(0, .40)
        if any(abs(px - a) < .66 and abs(py - b) < .48 for a, b in spots):
            continue
        spots.append((px, py))
        rz = r.choice((0, 0, math.pi / 2)) + r.uniform(-.15, .15)
        if house == 'mud':
            mudhouse(m, (px, py, 0), r.uniform(.4, .55), .32, .22, rz)
        elif house == 'stilt':
            stilt(m, (px, py, 0), r.uniform(.42, .56), .32, rz)
        else:
            thatched = r.random() < .5
            cottage(m, (px, py, 0), r.uniform(.44, .6), .28, .19, .18, rz, WHITEWALL if house == 'white' else PLASTER, THATCH if thatched else TILE, THATCH if thatched else RIDGE)
        if len(spots) >= count:
            break
    for _ in range(count // 2 + 1):
        tree(m, x + r.gauss(0, .6), y + r.gauss(0, .55), 0, 1.1, m.kind)


def yurt(m, x, y, s=1.0):
    m.next()
    m.tube((x, y, -.03), (x, y, .17 * s), .22 * s, .225 * s, CANVAS, 10, False)
    m.tube((x, y, .17 * s), (x, y, .30 * s), .24 * s, .05 * s, CANVAS, 10)
    m.add([(x - .05 * s, y - .226 * s, 0), (x + .05 * s, y - .226 * s, 0), (x + .05 * s, y - .226 * s, .14 * s), (x - .05 * s, y - .226 * s, .14 * s)], [(0, 1, 2, 3)], DARKWOOD)


def boat(m, x, y, rz, s=1.0, sail=True):
    """물 높이가 z=0이다."""
    m.next()
    at = turned((x, y, 0), rz)
    side = [(-.42, .05, .12), (-.30, .10, .07), (0, .115, .05), (.28, .09, .07), (.44, .015, .14)]
    for k in (-1, 1):
        top = [at((px * s, k * py * s, pz * s)) for px, py, pz in side]
        low = [at((px * .8 * s, k * py * .45 * s, -.05 * s)) for px, py, pz in side]
        m.sheet([low, top] if k < 0 else [top, low], DARKWOOD)
    deck = [at((px * s, k * py * .95 * s, .035 * s)) for k in (-1, 1) for px, py, pz in (side if k < 0 else side[::-1])]
    m.add(deck, [tuple(range(len(deck)))], MUD)
    m.box(at((-.16 * s, 0, .10 * s)), (.20 * s, .13 * s, .09 * s), THATCH, rz)
    if sail:
        m.tube(at((.08 * s, 0, 0)), at((.08 * s, 0, .62 * s)), .010 * s, .007 * s, DARKWOOD, 4, False)
        rows = [[at(((.09 + .05 * math.sin(math.pi * t)) * s, (k * .17) * s, (.16 + .42 * t) * s)) for k in (-1, 0, 1)] for t in np.linspace(0, 1, 4)]
        m.sheet(rows, CANVAS)


def pier(m, x, y0, y1, w=.24):
    """말뚝 위의 나루. y0에서 물 쪽 y1로 뻗는다."""
    m.next()
    m.box((x, (y0 + y1) / 2, .02), (w, abs(y1 - y0), .035), DARKWOOD)
    n = max(2, int(abs(y1 - y0) / .3))
    for i in range(n + 1):
        for s in (-1, 1):
            y = y0 + (y1 - y0) * i / n
            m.tube((x + s * w * .46, y, -.6), (x + s * w * .46, y, .09), .018, .016, DARKWOOD, 4, False)


def outskirts(style, seed):
    """성 밖. 전국 지도에서만 보인다. delta는 물가의 성인데 곁에 강이 없을 때 쓴다."""
    m = City(seed + 100)
    r = m.r
    m.kind = {'river': 'willow', 'delta': 'willow', 'mountain': 'pine', 'south': 'palm'}.get(style, 'round')
    gates = {'mountain': (0,), 'frontier': (0, 2), 'south': (0, 2)}.get(style, (0, 1, 2, 3))
    moat = style in ('plain', 'capital')
    inner = HALF + {'plain': 1.75, 'capital': 1.85, 'mountain': 1.5, 'frontier': 1.5, 'south': 1.3, 'river': 1.0, 'delta': 1.0}[style]
    if moat:
        a, b = HALF + .78, HALF + 1.38
        for i in range(4):
            part = City(seed + i)
            part.tag = m.tag
            for k in range(12):
                x0, x1 = -b + 2 * b * k / 12, -b + 2 * b * (k + 1) / 12
                part.next()
                part.sheet([[(x0, -b, .05), (x1, -b, .05)], [(max(-a, x0) if k == 0 else x0, -a, .05), (min(a, x1) if k == 11 else x1, -a, .05)]], WATER)
                for y, e0, e1 in ((-b, x0, x1), (-a, max(x0, -a), min(x1, a))):
                    part.box(((e0 + e1) / 2, y, .04), (e1 - e0, .07, .11), STONE)
            part.next()
            bridge(part, (0, -(a + b) / 2, .03), .95, .62 if i == 0 else .46, math.pi / 2, .10)
            m.tag = part.tag
            m.put(part, i * math.pi / 2)
    water_front, bends = style == 'river', {}
    for g in gates:         # 성문에서 벌판으로 나가는 길
        if water_front and g == 0:
            continue
        a, bend = g * math.pi / 2, r.uniform(-.6, .6)
        bends[g] = bend
        line = [(0, -HALF - .5), (0, -inner), (bend * .35, -inner - 1.2), (bend, -OUTER - .3)]
        ribbon(m, [turned((0, 0, 0), a)((x, y, 0))[:2] for x, y in line], .44, STREET)

    def blocked(x, y, w, d):
        if max(abs(x) - w, abs(y) - d) < inner:
            return True
        if water_front and y - d < -HALF - .3:
            return True
        for g in gates:     # 길을 비운다.
            px, py, _ = turned((0, 0, 0), -g * math.pi / 2)((x, y, 0))
            pw, pd = (d, w) if g % 2 else (w, d)
            if py < 0 and abs(px - bends.get(g, 0) * min(1, max(0, -py - inner) / 2.5)) < pw + .36 + .25 * min(1, pd):
                return True
        return False

    spots = []

    def place(count, near, far, room, make, front=False):
        for _ in range(count * 40):
            a, d = r.uniform(0, 6.283), r.uniform(near, far)
            x, y = d * math.cos(a), d * math.sin(a)
            if blocked(x, y, room * .6, room * .6) or any(math.hypot(x - px, y - py) < room + pr for px, py, pr in spots):
                continue
            spots.append((x, y, room))
            make(x, y)
            count -= 1
            if count == 0:
                return

    clear = blocked

    def busy(x, y, w, d): return clear(x, y, w, d) or any(abs(x - px) < w + pr and abs(y - py) < d + pr for px, py, pr in spots)

    if style in ('plain', 'capital'):
        place(6, 7.2, 8.9, .85, lambda x, y: hamlet(m, x, y, 6, 'tile'))
        farmland(m, (CROP,), busy, inner, .94)
    elif style in ('river', 'delta'):
        place(5, 6.6, 8.6, .8, lambda x, y: hamlet(m, x, y, 6, 'white'))
        farmland(m, (PADDY, PADDY, CROP), busy, inner, .92)
        if not water_front:
            return m
        for x in np.arange(-5.2, 5.2, .52):         # 강가의 돌 축대
            m.next()
            m.box((x, -5.80, .0), (.53, .42, .12), STONE)
        m.tag = DOCK
        for x in (-4.2, -2.9, -1.5, .1, 1.6, 3.1, 4.4):
            pier(m, x + r.uniform(-.2, .2), -5.95, -5.95 - r.uniform(.75, 1.3))
        for x in (-3.5, .9, 3.8):
            m.next()
            m.box((x, -6.25, .03), (.95, .5, .04), DARKWOOD)
            cottage(m, (x, -6.22, .05), .7, .3, .2, .16, 0, DARKWOOD, TILE)
            for sx in (-.42, 0, .42):
                for sy in (-6.03, -6.47):
                    m.tube((x + sx, sy, -.6), (x + sx, sy, .03), .02, .02, DARKWOOD, 4, False)
        m.tag = BOAT
        for _ in range(13):
            boat(m, r.uniform(-5.2, 5.2), r.uniform(-8.3, -6.9), r.choice((0, math.pi)) + r.uniform(-.5, .5), r.uniform(.8, 1.35), r.random() < .65)
    elif style == 'mountain':
        place(3, 6.9, 8.6, .8, lambda x, y: hamlet(m, x, y, 5, 'tile'))
        place(9, 6.4, 9.2, .5, lambda x, y: (m.next(), blob(m, (x, y, .0), (r.uniform(.3, .6), r.uniform(.3, .6), r.uniform(.3, .8)), ROCK, 8, 4, .25)))
        place(26, 6.3, 9.4, .35, lambda x, y: (m.next(), [tree(m, x + r.gauss(0, .25), y + r.gauss(0, .25), 0, 1.3, 'pine') for _ in range(4)]))
        farmland(m, (CROP,), busy, inner, .30, (.85, .6))
    elif style == 'frontier':
        m.next()                # 성문을 감싼 옹성
        s = Style(EARTHWALL, high=.95, thick=.5, batter=.14)
        c = [(-1.25, -HALF - .3), (-1.25, -HALF - 1.45), (1.25, -HALF - 1.45), (1.25, -HALF - .3)]
        for a, b in zip(c[:-1], c[1:]):
            rampart(m, a, b, s)
        gate(m, 0, -HALF - 1.45, s, 0, .7, 0)
        for cx, cy in ((-7.4, -3.2), (7.3, 2.6), (-6.9, 5.4)):
            def camp(x, y):
                for _ in range(6):
                    yurt(m, x + r.uniform(-.8, .8), y + r.uniform(-.75, .75), r.uniform(.85, 1.15))
            spots.append((cx, cy, 1.1))
            camp(cx, cy)
        for cx, cy, w, d in ((7.3, -3.9, 1.5, 1.1), (-7.5, .8, 1.2, 1.3), (4.2, 7.4, 1.5, 1.0)):
            m.next()
            fence(m, [(cx - w / 2, cy - d / 2), (cx + w / 2, cy - d / 2), (cx + w / 2, cy + d / 2), (cx - w / 2, cy + d / 2)])
            m.put(stable(m, .9, .7), 0, (cx, cy + d * .2, 0))
            spots.append((cx, cy, .9))
        for cx, cy in ((-3.4, -8.3), (8.6, 6.2)):
            m.next()
            tower(m, cx, cy, .9, 1.5, s, top='beacon')
            spots.append((cx, cy, .7))
        place(3, 6.9, 8.8, .8, lambda x, y: hamlet(m, x, y, 5, 'mud'))
        farmland(m, (CROP,), busy, inner, .16)
    elif style == 'south':
        for g in (0, 2):
            x, y, _ = turned((0, 0, 0), g * math.pi / 2)((1.0, -HALF - 1.0, 0))
            m.next()
            tower(m, x, y, .5, .55, Style(DARKWOOD, battlement='none'), top='thatch')
        place(5, 6.6, 8.7, .85, lambda x, y: hamlet(m, x, y, 5, 'stilt'))
        place(16, 6.3, 9.3, .4, lambda x, y: (m.next(), [tree(m, x + r.gauss(0, .3), y + r.gauss(0, .3), 0, 1.35, 'palm') for _ in range(4)]))
        farmland(m, (PADDY, PADDY, PADDY, CROP), busy, inner, .88)
    return m


# ── 모델 목록 ────────────────────────────────
# 이름은 양식_번호이거나 양식_도시다: (만드는 함수, 씨앗, 그 도시만의 건물). world-196.json의 castle이 이 이름을 쓴다.
CITIES = {
    'capital_1': (capital, 1, None), 'capital_2': (capital, 2, None), 'capital_3': (capital, 3, None),
    'plain_1': (plain, 1, None), 'plain_2': (plain, 2, None),
    'plain_ye': (plain, 3, 'ye'), 'plain_xiapi': (plain, 4, 'xiapi'), 'plain_chengdu': (plain, 5, 'chengdu'),
    'river_1': (river, 1, None), 'river_2': (river, 2, None), 'river_moling': (river, 3, 'moling'),
    'mountain_1': (mountain, 1, None), 'mountain_2': (mountain, 2, None),
    'frontier_1': (frontier, 1, None), 'frontier_2': (frontier, 2, None),
    'south_1': (south, 1, None), 'south_2': (south, 2, None),
}


def build(name, far=False):
    make, seed, landmark = CITIES[name]
    return scaled(make(seed, far) if landmark is None else make(seed, far, landmark))


STYLES = ('plain', 'capital', 'river', 'mountain', 'frontier', 'south', 'delta')


def build_out(style):
    return scaled(outskirts(style, 1 + STYLES.index(style)))
