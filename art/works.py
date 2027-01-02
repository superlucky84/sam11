"""전장에 짓는 방어 시설 (규칙서 RL-416~419, DC-51). 단위는 미터, 앞은 +x다.

화살탑은 땅 위(z=0)에, 쇠사슬은 물 높이(z=0)에 놓는다. 쇠사슬은 칸마다 선 말뚝과, 말뚝 사이를 잇는 통나무와 사슬로 나눈다(Barriers.cs).
"""
import math

import numpy as np

from castle import DARKWOOD, REDWOOD, RIDGE, TILE
from city import City, eaves, turned
from ship import PLANK, SHIELD

SPAN = 15.588457                 # 이웃한 두 칸의 거리. Field.cs의 HexWidth와 같다.
HOOK = 2.5                       # 말뚝에서 사슬이 걸리는 높이
FLOOR = 7.0                      # 화살탑의 마루


def leg(z):
    """그 높이에서 탑의 반 너비"""
    return 2.45 - .95 * z / FLOOR


def stakes(m, angles, r, high=2.1):
    """밖으로 기운 뾰족한 말뚝"""
    for a in angles:
        m.next()
        k, h = m.r.uniform(.94, 1.06), high * m.r.uniform(.88, 1.1)
        x, y = math.cos(a) * r * k, math.sin(a) * r * k
        top = (x * 1.09, y * 1.09, h)
        m.tube((x, y, -.5), top, .17, .15, DARKWOOD, 5, False)
        m.tube(top, (x * 1.115, y * 1.115, h + .42), .15, .01, PLANK, 5, False)


def pennant(m, x, y, z, high, size=1.0):
    """세력의 색을 칠한 세모 깃발"""
    m.next()
    m.tube((x, y, z), (x, y, z + high), .06, .04, DARKWOOD, 4, False)
    top, rows = z + high - .1, []
    for t in np.linspace(0, 1, 6):
        wave = .16 * math.sin(t * 5.0) * t * size
        half = .62 * size * (1 - t * .92)
        rows.append([(x - .05 - 2.1 * size * t, y + wave, top - .62 * size + half * s) for s in (-1, 0, 1)])
    m.sheet(rows, SHIELD)
    m.sheet([row[::-1] for row in rows], SHIELD)


def ladder(m, a, b):
    m.next()
    for y in (-.38, .38):
        m.tube((a[0], y, a[2]), (b[0], y, b[2]), .07, .06, DARKWOOD, 4, False)
    for t in np.linspace(.05, .95, 13):
        p = [a[i] + (b[i] - a[i]) * t for i in range(3)]
        m.tube((p[0], -.4, p[2]), (p[0], .4, p[2]), .045, .045, PLANK, 4, False)


def frame(m, top, braces):
    """다리 넷과 가로대, 엇갈린 버팀대"""
    for sx in (-1, 1):
        for sy in (-1, 1):
            m.next()
            a, b = leg(0), leg(top)
            m.tube((sx * a, sy * a, -.5), (sx * b, sy * b, top), .24, .19, DARKWOOD, 6, False)
    for z in braces:
        for rz in range(4):
            m.next()
            at = turned((0, 0, 0), rz * math.pi / 2)
            b, c, up = leg(z), leg(min(z + 2.3, top)), min(z + 2.3, top)
            m.tube(at((b, -b - .25, z)), at((b, b + .25, z)), .12, .12, DARKWOOD, 4, False)
            m.tube(at((b + .05, -b, z)), at((c + .05, c, up)), .09, .09, PLANK, 4, False)
            m.tube(at((b + .05, b, z)), at((c + .05, -c, up)), .09, .09, PLANK, 4, False)


def logs(m, x, y, rz, count=3, length=3.6):
    """쌓아 둔 통나무"""
    at, k = turned((x, y, 0), rz), 0
    for layer in range(count):
        for i in range(count - layer):
            m.next()
            z, side = .24 + layer * .40, (i - (count - layer - 1) / 2) * .48
            m.tube(at((-length / 2 + m.r.uniform(-.2, .2), side, z)), at((length / 2, side, z)), .23, .21, PLANK if k % 3 else DARKWOOD, 6)
            k += 1


def tower():
    m = City(3)
    frame(m, FLOOR + 2.9, (.5, 2.7))
    # 윗몸은 널빤지로 두르고 활 쏘는 틈을 낸다.
    for rz in range(4):
        at = turned((0, 0, 0), rz * math.pi / 2)
        for i, s in enumerate(np.linspace(-1, 1, 8)[:-1]):
            m.next()
            lo, hi = leg(4.7) + .16, leg(FLOOR) + .16
            a, b = s, s + 2 / 7 - .012
            quad = [(lo, a * lo, 4.55 + m.r.uniform(-.08, .05)), (lo, b * lo, 4.55), (hi, b * hi, FLOOR), (hi, a * hi, FLOOR)]
            m.add([at(p) for p in quad], [(0, 1, 2, 3)], PLANK, [(p[1], p[2]) for p in quad])
        for s in (-.55, 0, .55):
            m.box(at((leg(5.9) + .19, s * 1.9, 5.95)), (.06, .16, .75), RIDGE, rz * math.pi / 2)
        m.tube(at((leg(4.6) + .2, -leg(4.6) - .3, 4.6)), at((leg(4.6) + .2, leg(4.6) + .3, 4.6)), .13, .13, DARKWOOD, 4, False)
    # 마루는 몸보다 넓게 내밀고 까치발로 받친다.
    m.next()
    wide = 2.45
    m.box((0, 0, FLOOR + .1), (wide * 2, wide * 2, .24), PLANK)
    for rz in range(4):
        at = turned((0, 0, 0), rz * math.pi / 2)
        for y in (-1.5, 0, 1.5):
            m.tube(at((leg(FLOOR - 1) + .2, y * .85, FLOOR - 1.1)), at((wide - .1, y, FLOOR)), .09, .09, DARKWOOD, 4, False)
        # 난간과 방패
        m.next()
        m.box(at((wide - .06, 0, FLOOR + .72)), (.10, wide * 2, 1.05), PLANK, rz * math.pi / 2)
        m.tube(at((wide - .06, -wide, FLOOR + 1.28)), at((wide - .06, wide, FLOOR + 1.28)), .10, .10, DARKWOOD, 4, False)
        for y in (-1.55, 0, 1.55):
            m.next()
            shape = [(-.55, -.62), (.55, -.62), (.55, .42), (.32, .68), (-.32, .68), (-.55, .42)]
            m.add([at((wide + .05, y + p, FLOOR + .74 + q)) for p, q in shape], [tuple(range(6))], SHIELD)
            m.box(at((wide + .09, y, FLOOR + .74)), (.08, .22, .30), DARKWOOD, rz * math.pi / 2)
    m.next()
    eaves(m, (0, 0, FLOOR + 2.85), 6.1, 6.1, 1.9, TILE, 0, .55, .12, .8)
    m.tube((0, 0, FLOOR + 4.3), (0, 0, FLOOR + 5.2), .22, .10, REDWOOD, 6)
    pennant(m, 0, 0, FLOOR + 4.9, 3.0, 1.25)
    ladder(m, (-4.1, 0, 0), (-wide, 0, FLOOR + .1))
    gap = .42                       # 뒤쪽의 드나드는 틈
    stakes(m, np.linspace(-math.pi + gap, math.pi - gap, 40), 6.1)
    logs(m, -3.9, 3.0, .5, 2, 2.6)
    for x, y in ((3.6, -3.1), (3.9, -2.3), (3.2, -2.5)):
        m.next()
        m.tube((x, y, -.1), (x, y, .85), .36, .33, PLANK, 8)
    return m


def work():
    """짓고 있는 화살탑: 다리와 버팀대만 서 있고 재목이 쌓여 있다."""
    m = City(5)
    frame(m, 5.2, (.5, 2.7))
    m.next()
    for i, y in enumerate(np.linspace(-1.5, 1.5, 6)):
        if i != 3:
            m.box((m.r.uniform(-.15, .15), y, 5.05), (3.9, .5, .12), PLANK, m.r.uniform(-.03, .03))
    ladder(m, (-3.5, 0, 0), (-1.8, 0, 5.1))
    stakes(m, np.linspace(-1.5, .6, 14), 6.1)
    logs(m, 3.6, 3.4, 2.2, 4)
    logs(m, -3.8, -3.4, .9, 3, 3.0)
    for i in range(5):
        m.next()
        m.box((-3.6 + i * .08, 3.3, .1 + i * .13), (3.4, .55 + m.r.uniform(-.1, .1), .11), PLANK, -.5 + m.r.uniform(-.1, .1))
    return m


def pile():
    """물목의 칸마다 박은 말뚝. 세 개를 모아 밧줄로 묶는다."""
    m = City(11)
    for i in range(3):
        m.next()
        a = i * math.tau / 3 + .4
        x, y = math.cos(a), math.sin(a)
        m.tube((x * 1.15, y * 1.15, -.42), (x * .30, y * .30, 3.5 + i * .35), .36, .30, DARKWOOD, 7)
    for z in (2.15, 2.4, 2.65):
        r = .92 - .19 * z + .30
        ring = [(math.cos(a) * r, math.sin(a) * r, z) for a in np.linspace(0, math.tau, 9)]
        for a, b in zip(ring, ring[1:]):
            m.tube(a, b, .09, .09, RIDGE if z == 2.4 else PLANK, 4, False)
    pennant(m, 0, 0, 3.2, 3.0, .95)
    return m


def boom():
    """말뚝 사이의 물에 띄운 통나무와 뾰족한 나무들. 짓는 동안에도 배를 막는다."""
    m = City(13)
    for x0, x1, y in ((1.0, 5.6, .12), (5.3, 10.2, -.14), (9.9, 14.6, .10)):
        m.next()
        m.tube((x0, y, .02), (x1, y, .04), .40, .36, PLANK, 8)
        for x in np.arange(x0 + .6, x1 - .2, 1.15):
            m.next()
            k = m.r.uniform(-.12, .12)
            for s in (-1, 1):
                a, b = (x + k, y - s * .65, -.22), (x - k, y + s * 1.15, 1.32)
                m.tube(a, b, .11, .09, DARKWOOD, 4, False)
                m.tube(b, (b[0] - k * .2, b[1] + s * .24, b[2] + .22), .09, .01, RIDGE, 4, False)
    return m


def chain():
    """말뚝에서 말뚝으로 늘어뜨린 굵은 쇠사슬"""
    m = City(17)
    def spot(t):
        return np.array((SPAN * t, 0, HOOK - 1.55 * (1 - (2 * t - 1) ** 2)))
    points = [spot(t) for t in np.linspace(0, 1, 400)]
    far = np.concatenate([[0], np.cumsum([np.linalg.norm(b - a) for a, b in zip(points, points[1:])])])
    count = 17
    for i in range(count):
        m.next()
        s = far[-1] * (i + .5) / count
        t = np.interp(s, far, np.linspace(0, 1, 400))
        along = spot(min(1, t + .01)) - spot(max(0, t - .01))
        along /= np.linalg.norm(along)
        side = np.array((0, 1, 0))
        up = np.cross(along, side)
        wide = (side + up * .25 if i % 2 else up + side * .25)
        wide /= np.linalg.norm(wide)
        c, half, r = spot(t), .46, .27
        ring = [(half + r * math.cos(a), r * math.sin(a)) for a in np.linspace(-math.pi / 2, math.pi / 2, 4)]
        ring += [(-half - r * math.cos(a), r * math.sin(a)) for a in np.linspace(math.pi / 2, -math.pi / 2, 4)]
        ring = [c + along * p * .88 + wide * q * 1.25 for p, q in ring]
        for a, b in zip(ring, ring[1:] + ring[:1]):
            m.tube(a, b, .115, .115, RIDGE, 5, False)
    return m


WORKS = {'tower': tower, 'work': work, 'pile': pile, 'boom': boom, 'chain': chain}
