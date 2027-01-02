"""공성 병기: 충차와 정란 (규칙서 RL-420, RL-421, DC-52). 단위는 미터, 앞은 +x, 땅이 z=0이다.

몸, 굴대(바퀴 한 쌍), 충차의 통나무를 따로 만들어 화면에서 굴리고 흔든다.
바퀴의 반지름과 자리, 마루의 높이는 SiegeEngine.cs의 값과 같다.
"""
import math

import numpy as np

from castle import DARKWOOD, RIDGE
from city import City, turned
from ship import PLANK, SHIELD
from works import pennant

HIDE = 27                        # 지붕과 앞가림에 씌운 생가죽
RAM_WHEEL, BELFRY_WHEEL = .62, .80       # 바퀴의 반지름
ROPE = 1.55                      # 통나무를 매단 밧줄의 길이
LOG = 1.35                       # 통나무의 높이
FLOOR = 8.9                      # 정란의 마루


def axle(radius, track):
    """굴대와 통판 바퀴 둘. 가운데가 원점이다."""
    m = City(2)
    m.tube((0, -track / 2 - .22, 0), (0, track / 2 + .22, 0), .10, .10, DARKWOOD, 6)
    for k in (-1, 1):
        y = k * track / 2
        m.next()
        rim = [(radius * math.cos(a), radius * math.sin(a)) for a in np.arange(18) * math.pi / 9]
        for side in (-.09, .09):
            m.add([(x, y + side, z) for x, z in rim], [tuple(range(18))[::1 if side < 0 else -1]], PLANK, rim)
        # 바퀴 판을 잡아 주는 띠와 쇠테
        for side in (-.11, .11):
            m.box((0, y + side, radius * .42), (radius * 1.5, .05, .14), DARKWOOD)
            m.box((0, y + side, -radius * .42), (radius * 1.5, .05, .14), DARKWOOD)
        m.tube((0, y - .15, 0), (0, y + .15, 0), .19, .19, RIDGE, 8)
        ring = [(radius * 1.03 * math.cos(a), radius * 1.03 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 19)]
        m.sheet([[(x, y + s, z) for x, z in ring] for s in (-.10, .10)], RIDGE)
    return m


def ram():
    m, half, long = City(4), .92, 3.1
    base = RAM_WHEEL + .18
    for k in (-1, 1):
        m.next()
        m.tube((-long, k * half, base), (long + .2, k * half, base), .17, .17, DARKWOOD, 6)
    for x in (-long + .1, -1.0, 1.0, long - .1):
        m.next()
        m.tube((x, -half, base), (x, half, base), .12, .12, DARKWOOD, 5, False)
        for k in (-1, 1):
            m.tube((x, k * half, base), (x, k * half * .98, 2.35), .12, .11, DARKWOOD, 5, False)
            m.tube((x, k * 1.50, 1.72), (x, 0, 3.52), .09, .09, DARKWOOD, 4, False)
    m.tube((-long - .25, 0, 3.50), (long + .45, 0, 3.50), .14, .14, DARKWOOD, 6)
    # 지붕: 널빤지 위에 생가죽을 겹쳐 씌운다.
    for k in (-1, 1):
        m.next()
        under = [[(x, k * (.02 + 1.62 * t), 3.56 - 1.95 * t) for t in (0, 1)] for x in (-long - .15, long + .35)]
        m.sheet(under, PLANK, [(p[1] * 1.3, p[0]) for row in under for p in row])
        rows, uv = [], []
        for x in np.linspace(-long - .22, long + .42, 11):
            row = []
            for t in np.linspace(0, 1, 7):
                sag = .05 * math.sin(x * 2.6 + t * 5) + .03 * math.sin(x * 5.1 - t * 9)
                end = (.10 * math.sin(x * 3.3) + .06 * math.sin(x * 7.7)) * (t > .99)
                row.append((x, k * (.02 + 1.74 * t), 3.68 - 2.06 * t + sag * (1 - t * .4) + end))
                uv.append((x, t * 2.6))
            rows.append(row)
        m.sheet(rows, HIDE, uv)
        for x in np.linspace(-long + .1, long, 5):
            m.tube((x, k * .05, 3.72), (x, k * 1.70, 1.73), .045, .045, DARKWOOD, 4, False)
        # 옆에 건 세력의 방패
        for x in np.linspace(-2.25, 2.25, 4):
            m.next()
            shape = [(-.44, -.42), (.44, -.42), (.44, .34), (.26, .52), (-.26, .52), (-.44, .34)]
            m.add([(x + p, k * (half + .20), 1.28 + q) for p, q in shape], [tuple(range(6))], SHIELD)
            m.box((x, k * (half + .24), 1.28), (.16, .08, .22), DARKWOOD)
    pennant(m, -long - .1, 0, 3.4, 2.3, .85)
    return m


def log():
    """밧줄에 매단 통나무. 매단 곳의 높이에 맞춰 화면에서 앞뒤로 흔든다."""
    m = City(6)
    around = np.linspace(0, 2 * math.pi, 13)
    m.sheet([[(x, r * math.cos(a), LOG + r * math.sin(a)) for a in around] for x, r in ((-3.0, .33), (3.55, .36))], PLANK,
            [(x, .12 + a * .29) for x in (-3.0, 3.55) for a in around])
    m.add([(-3.0, .33 * math.cos(a), LOG + .33 * math.sin(a)) for a in around[:-1]], [tuple(range(12))], PLANK)
    for x in (-2.2, -.6, 1.0, 2.6):
        m.tube((x - .09, 0, LOG), (x + .09, 0, LOG), .395, .395, RIDGE, 10, False)
    # 쇠를 씌운 머리
    m.next()
    m.tube((3.45, 0, LOG), (4.15, 0, LOG), .43, .38, RIDGE, 10)
    m.tube((4.15, 0, LOG), (4.70, 0, LOG), .38, .10, RIDGE, 10)
    for k in (-1, 1):
        m.tube((3.75, k * .34, LOG + .12), (4.05, k * .66, LOG + .34), .11, .03, RIDGE, 5)
    for x in (-1.9, 1.9):
        m.next()
        for k in (-1, 1):
            m.tube((x, k * .33, LOG + .05), (x, k * .06, LOG + ROPE + .55), .04, .04, DARKWOOD, 4, False)
    return m


def half(z):
    """그 높이에서 정란의 반 너비"""
    return 1.95 - .55 * z / FLOOR


def belfry():
    m = City(8)
    base = BELFRY_WHEEL + .15
    for k in (-1, 1):
        m.next()
        m.tube((-2.5, k * 1.75, base), (2.5, k * 1.75, base), .22, .22, DARKWOOD, 6)
        m.tube((k * 2.0, -2.0, base + .1), (k * 2.0, 2.0, base + .1), .20, .20, DARKWOOD, 6)
    m.box((0, 0, base + .28), (4.2, 3.9, .14), PLANK)
    for sx in (-1, 1):
        for sy in (-1, 1):
            m.next()
            m.tube((sx * half(0), sy * half(0), base), (sx * half(FLOOR), sy * half(FLOOR), FLOOR + 1.1), .20, .15, DARKWOOD, 6, False)
    stages = (base + .4, 3.4, 5.6, 7.6, FLOOR - .2)
    for rz in range(4):
        at = turned((0, 0, 0), rz * math.pi / 2)
        for lo, hi in zip(stages, stages[1:]):
            m.next()
            a, b = half(lo), half(hi)
            m.tube(at((a, -a, lo)), at((a, a, lo)), .11, .11, DARKWOOD, 4, False)
            m.tube(at((a + .04, -a, lo)), at((b + .04, b, hi)), .08, .08, PLANK, 4, False)
            m.tube(at((a + .04, a, lo)), at((b + .04, -b, hi)), .08, .08, PLANK, 4, False)
    # 앞은 생가죽을 늘어뜨려 화살을 막는다.
    m.next()
    rows, uv = [], []
    for z in np.linspace(2.3, FLOOR + .1, 9):
        b = half(z) + .18
        row = []
        for s in np.linspace(-1, 1, 7):
            hang = (.16 * math.sin(s * 7) + .1 * math.sin(s * 13)) * (z < 2.4)
            row.append((b + .10 + .05 * math.sin(s * 6 + z * 1.7), s * (b + .05), z + hang))
            uv.append((s * b, z))
        rows.append(row)
    m.sheet(rows, HIDE, uv)
    for z in (4.5, 6.8):
        b = half(z) + .24
        m.tube((b + .12, -b, z), (b + .12, b, z), .07, .07, DARKWOOD, 4, False)
    # 성벽과 키를 맞춘 마루. 지붕이 없어 위에 선 노병이 보인다.
    m.next()
    wide = 2.15
    m.box((0, 0, FLOOR), (wide * 2, wide * 2, .20), PLANK)
    for rz in range(4):
        at = turned((0, 0, 0), rz * math.pi / 2)
        for y in (-1.3, 1.3):
            m.tube(at((half(FLOOR - 1.1), y * .9, FLOOR - 1.1)), at((wide - .1, y, FLOOR - .05)), .08, .08, DARKWOOD, 4, False)
        m.next()
        high = .86 if rz else 1.02
        for side in (0, -.09):
            wall = [(wide + side, k * wide, FLOOR + .1 + h) for k, h in ((-1, 0), (1, 0), (1, high), (-1, high))]
            m.add([at(p) for p in wall], [(0, 1, 2, 3) if side == 0 else (3, 2, 1, 0)], PLANK, [(p[1], p[2]) for p in wall])
        m.tube(at((wide - .05, -wide, FLOOR + .1 + high)), at((wide - .05, wide, FLOOR + .1 + high)), .09, .09, DARKWOOD, 4, False)
        for y in (-1.38, 0, 1.38):
            m.next()
            shape = [(-.50, -.52), (.50, -.52), (.50, .40), (.30, .64), (-.30, .64), (-.50, .40)]
            m.add([at((wide + .05, y + p, FLOOR + .56 + q)) for p, q in shape], [tuple(range(6))], SHIELD)
            m.box(at((wide + .09, y, FLOOR + .56)), (.08, .20, .28), DARKWOOD, rz * math.pi / 2)
    for y in (-wide + .1, wide - .1):
        pennant(m, -wide + .1, y, FLOOR, 3.6, .95)
    # 뒤의 사다리
    m.next()
    for y in (-.38, .38):
        m.tube((-half(0) - .55, y, .35), (-wide + .05, y, FLOOR + .5), .07, .06, DARKWOOD, 4, False)
    for t in np.linspace(.04, .96, 17):
        x, z = -half(0) - .55 + (half(0) + .55 - wide + .05) * t, .35 + (FLOOR + .15) * t
        m.tube((x, -.4, z), (x, .4, z), .045, .045, PLANK, 4, False)
    return m


ENGINES = {'ram': ram, 'ram_log': log, 'ram_axle': lambda: axle(RAM_WHEEL, 2.35), 'belfry': belfry, 'belfry_axle': lambda: axle(BELFRY_WHEEL, 4.25)}
