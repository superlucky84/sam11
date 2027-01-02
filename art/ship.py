"""부대가 타는 싸움배 (규칙서 RL-411, DC-50). 단위는 미터, 앞은 +x, 물 높이가 z=0이다.

갑판은 병사 네 줄이 서는 너비다(Troops.cs). 뱃전에 방패를 두르고 양옆으로 노를 낸다. 돛은 병사를 가리지 않게 고물에 둔다.
"""
import math

import numpy as np

from castle import CANVAS, DARKWOOD
from city import THATCH, City, turned

PLANK, SHIELD = 25, 26          # 배의 널빤지, 세력의 색을 칠한 방패
DECK = 1.0                      # 물에서 갑판까지. Troops.cs의 값과 같다.

# 이물에서 고물까지: 자리, 반 너비, 뱃전의 높이
SIDE = ((-7.5, 1.10, 2.05), (-6.5, 1.62, 1.72), (-5.0, 1.92, 1.50), (-2.5, 2.04, 1.42), (0, 2.08, 1.40), (2.5, 2.02, 1.44), (4.6, 1.78, 1.58), (6.2, 1.18, 1.95), (7.7, .22, 2.75))


def build(far=False):
    m = City(7, far)
    side = SIDE[::2] if far else SIDE
    m.next()
    for k in (-1, 1):
        rows = [[(x * (.90 if x > 0 else .95), k * b * .80, -.28) for x, b, z in side],
                [(x * .97, k * b * .93, .18) for x, b, z in side],
                [(x, k * b, z) for x, b, z in side]]
        uv = [[(x, 0) for x, b, z in side], [(x, .95) for x, b, z in side], [(x, .95 + z - .18) for x, b, z in side]]
        n = len(side)
        points, marks = [p for row in rows for p in row], [q for row in uv for q in row]
        faces = [(j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i) for j in range(2) for i in range(n - 1)]
        m.add(points, [f if k < 0 else f[::-1] for f in faces], PLANK, marks, True)
    # 고물은 널빤지로 막는다.
    x, b, z = side[0]
    m.add([(x * .95, -b * .80, -.28), (x * .97, -b * .93, .18), (x, -b, z), (x, b, z), (x * .97, b * .93, .18), (x * .95, b * .80, -.28)],
          [(0, 1, 2, 3, 4, 5)], PLANK, [(-b * .80, 0), (-b * .93, .95), (-b, z), (b, z), (b * .93, .95), (b * .80, 0)])
    m.next()
    inner = [(x, b * .97) for x, b, z in side if x < 7]
    deck = [(x, -b, DECK) for x, b in inner] + [(x, b, DECK) for x, b in inner[::-1]]
    m.add(deck, [tuple(range(len(deck)))], PLANK, [(p[0], p[1]) for p in deck])

    def along(x):
        """그 자리의 반 너비와 뱃전의 높이"""
        return np.interp(x, [s[0] for s in SIDE], [s[1] for s in SIDE]), np.interp(x, [s[0] for s in SIDE], [s[2] for s in SIDE])

    # 뱃전의 굵은 테와 방패
    for k in (-1, 1):
        for (x0, b0, z0), (x1, b1, z1) in zip(side, side[1:]):
            m.tube((x0, k * b0, z0), (x1, k * b1, z1), .075, .075, DARKWOOD, 4 if far else 5, False)
        xs = np.linspace(-4.9, 4.2, 4 if far else 9)
        for i, x in enumerate(xs):
            m.next()
            b, z = along(x)
            b1, _ = along(x + .2)
            turn = math.atan2(k * (b1 - b), .2)
            wide, high = (2.2 if far else .84), .92
            at = turned((x, k * (b + .07), z + .02), turn)
            lo, hi = -.34, high - .34
            if far:
                m.box(at((0, 0, (lo + hi) / 2)), (wide, .07, high), SHIELD, turn)
                continue
            # 위가 조금 둥근 긴 방패
            shape = [(-wide / 2, lo), (wide / 2, lo), (wide / 2, hi - .16), (wide * .28, hi), (-wide * .28, hi), (-wide / 2, hi - .16)]
            for y in (-.035, .035):
                m.add([at((px, y, pz)) for px, pz in shape], [tuple(range(6)) if y < 0 else tuple(range(5, -1, -1))], SHIELD)
            m.box(at((0, k * .05, .14)), (.16, .06, .20), DARKWOOD, turn)
        # 노. 물속으로 비스듬히 들어간다.
        for x in np.linspace(-4.4, 3.8, 5 if far else 8):
            m.next()
            b, _ = along(x)
            a, e = (x + .25, k * (b - .1), .92), (x - .70, k * (b + 1.85), -.10)
            m.tube(a, e, .045, .04, DARKWOOD, 4, False)
            if not far:
                m.box((e[0] - .05, e[1] + k * .12, e[2] - .03), (.16, .62, .05), PLANK, -k * .45)
    # 고물의 키잡이 자리와 지붕
    m.next()
    m.box((-6.55, 0, 1.35), (1.5, 2.5, .7), PLANK)
    for x in (-7.1, -6.0):
        for y in (-1.0, 1.0):
            m.tube((x, y, 1.7), (x, y, 2.95), .05, .05, DARKWOOD, 4, False)
    m.next()
    roof = [[(x, y, 3.0 + .42 * math.cos(y * 1.1)) for x in (-7.35, -5.75)] for y in np.linspace(-1.28, 1.28, 3 if far else 6)]
    m.sheet(roof, THATCH, [(x, y) for row in roof for x, y, z in row])
    if not far:
        m.tube((-7.3, .35, 1.9), (-8.9, .55, -.5), .06, .05, DARKWOOD, 5, False)
        m.box((-8.75, .53, -.25), (.5, .06, .8), PLANK, .1)
    # 돛대와 대나무 살을 댄 돛. 조금 비스듬히 달아 바람을 받는다.
    m.next()
    m.tube((-5.55, 0, .9), (-5.55, 0, 8.3), .11, .06, DARKWOOD, 5 if far else 7, False)
    at, n = turned((-5.38, 0, 0), .22), 3 if far else 6
    rows = []
    for t in np.linspace(0, 1, n + 1):
        half = 1.95 - .55 * t * t
        rows.append([at((.42 * math.sin(math.pi * (s + 1) / 2), s * half, 3.55 + 4.3 * t)) for s in np.linspace(-1, 1, 3 if far else 7)])
    m.next()
    m.sheet(rows, CANVAS)
    if not far:
        for row in rows:
            for a, b in zip(row, row[1:]):
                m.tube(a, b, .032, .032, DARKWOOD, 3, False)
    return m
