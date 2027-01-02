"""성 밖의 땅에 짓는 시설 (RQ-36, DC-44). 육각 땅 하나가 시설 하나다. 앞은 -y, 뾰족한 쪽이 ±y다.

성(city.py)과 같은 단위와 부품을 쓴다. 전국 지도에서는 성과 똑같이 3.3배로 커진다.
"""
import math

import numpy as np

from castle import DARKWOOD, PLASTER, REDWOOD, RIDGE, STONE, TILE, WALL, scaled
from city import (CLOTH, CROP, GRASS, LEAF, MUD, PADDY, ROCK, STREET, THATCH, WATER, YARD, City, Style, blob, boat, cottage, fence, field, gable, hall, pavilion,
                  pier, stable, tower, tree, turned)
from castle import CANVAS

REACH = 2.08                    # 땅의 가운데에서 꼭짓점까지 (24m ÷ 11.55m)
ROOM = REACH * .866             # 가운데에서 변까지


def pad(m, mat, size=.90, z=.05):
    """땅을 고른 마당. 땅의 높낮이를 따라가게 잘게 나눈다."""
    m.next()
    corner = [(size * REACH * math.sin(i * math.pi / 3), size * REACH * math.cos(i * math.pi / 3)) for i in range(6)]
    n = 7
    for a, b in zip(corner, corner[1:] + corner[:1]):
        rows = []
        for j in range(n + 1):
            k = j / n
            p, q = (a[0] * k, a[1] * k), (b[0] * k, b[1] * k)
            rows.append([(p[0] + (q[0] - p[0]) * i / n, p[1] + (q[1] - p[1]) * i / n, z) for i in range(n + 1)])
        m.sheet(rows, mat)


def half(y):
    """그 높이에서 땅의 반 너비"""
    return min(ROOM, (REACH - abs(y)) * 1.732)


def crates(m, x, y, n=4):
    for _ in range(n):
        s = m.r.uniform(.06, .10)
        m.box((x + m.r.uniform(-.16, .16), y + m.r.uniform(-.12, .12), .05 + s / 2), (s * 1.2, s, s), m.r.choice((DARKWOOD, MUD, THATCH)), m.r.uniform(0, 3))


def flag(m, x, y, h=.75, w=.20):
    m.next()
    m.tube((x, y, 0), (x, y, h), .012, .008, DARKWOOD, 4, False)
    m.add([(x, y, h - .02), (x + w, y + .03, h - .04), (x + w * .92, y + .03, h - .30), (x, y, h - .28)], [(0, 1, 2, 3)], CLOTH)


def stall(m, x, y, rz=0.0):
    m.next()
    at = turned((x, y, 0), rz)
    m.add([at(p) for p in ((-.15, -.13, .22), (.15, -.13, .22), (.15, .13, .30), (-.15, .13, .30))], [(0, 1, 2, 3)], CLOTH)
    m.box(at((0, 0, .11)), (.24, .15, .09), DARKWOOD, rz)
    for px in (-.13, .13):
        for py, h in ((-.11, .22), (.11, .29)):
            m.tube(at((px, py, 0)), at((px, py, h)), .010, .010, DARKWOOD, 3, False)


def cart(m, x, y, rz):
    m.next()
    at = turned((x, y, 0), rz)
    m.box(at((0, 0, .13)), (.26, .14, .05), DARKWOOD, rz)
    m.box(at((-.02, 0, .19)), (.18, .11, .07), THATCH, rz)
    for s in (-1, 1):
        m.tube(at((0, s * .08, .08)), at((0, s * .10, .08)), .08, .08, DARKWOOD, 8)
        m.tube(at((.12, s * .05, .13)), at((.34, s * .04, .06)), .008, .008, DARKWOOD, 3, False)


def horse(m, x, y, rz):
    m.next()
    at, coat = turned((x, y, 0), rz), m.r.choice((MUD, DARKWOOD, DARKWOOD, PLASTER))
    m.tube(at((-.10, 0, .17)), at((.09, 0, .18)), .045, .048, coat, 6)
    m.tube(at((.08, 0, .19)), at((.16, 0, .29)), .035, .022, coat, 5)
    m.tube(at((.15, 0, .30)), at((.22, 0, .26)), .024, .014, coat, 5)
    m.tube(at((-.10, 0, .19)), at((-.16, 0, .09)), .016, .006, DARKWOOD, 4, False)
    for px in (-.085, .075):
        for py in (-.025, .025):
            m.tube(at((px, py, .15)), at((px, py, 0)), .015, .010, coat, 4, False)


def silo(m, x, y, r, h):
    """둥근 곳간"""
    m.next()
    m.tube((x, y, 0), (x, y, .06), r * 1.12, r * 1.12, STONE, 14)
    m.tube((x, y, .06), (x, y, h), r, r * 1.04, PLASTER, 14, False)
    for z in (.45, .80):
        m.tube((x, y, h * z), (x, y, h * z + .025), r * 1.045, r * 1.045, DARKWOOD, 14, False)
    m.tube((x, y, h - .02), (x, y, h + r * .85), r * 1.34, r * .10, THATCH, 14)
    m.tube((x, y, h + r * .82), (x, y, h + r * 1.05), r * .11, .01, DARKWOOD, 6)
    m.box((x, y - r - .005, h * .42), (r * .5, .03, h * .46), DARKWOOD)


# ── 시설 ─────────────────────────────────

def market(seed):
    """저자: 가운데의 시루(市樓)와 천막 줄, 둘레의 가게"""
    m = City(seed)
    pad(m, STREET)
    m.next()
    m.box((0, .15, .08), (.95, .95, .12), STONE, taper=.06)
    pavilion(m, (0, .15, .14), .68, 2, TILE, REDWOOD, h=.38)
    for s in (-1, 1):
        for i in range(3):
            stall(m, s * (.62 + .0 * i), -.38 - .36 * i, 0)
            stall(m, s * (1.02), -.50 - .36 * i, 0) if i < 2 else None
        stall(m, s * 1.02, .18), stall(m, s * 1.02, .58)
        m.next()
        for y in (-.42, .22, .84):          # 거리를 보는 가게
            if abs(y) < 1.0:
                cottage(m, (s * 1.52, y, 0), .54, .30, .24, .17, -s * math.pi / 2)
    m.next()
    for x in (-.62, 0, .62):
        cottage(m, (x, 1.22 if x else 1.42, 0), .54, .32, .26, .19)
    m.next()                                # 패루
    for x in (-.30, .30):
        m.tube((x, -1.62, 0), (x, -1.62, .50), .030, .026, REDWOOD, 6)
    m.box((0, -1.62, .46), (.74, .05, .07), REDWOOD)
    gable(m, (0, -1.62, .50), .72, .10, .10, TILE)
    crates(m, .42, -1.30, 6), crates(m, -.45, .86, 6), crates(m, .48, .92, 5)
    cart(m, -.30, -1.15, 1.2), cart(m, .15, -.62, 1.7)
    for x, y in ((-.52, -1.45), (.52, -1.45)):
        flag(m, x, y)
    for x, y in ((-1.3, 1.02), (1.3, 1.02), (-1.25, -.98), (1.25, -.98)):
        m.next(), tree(m, x, y, 0, 1.0)
    return m


def farm(seed, wet=False):
    """밭. 강가에서는 물길을 낸 논이다."""
    m = City(seed)
    m.kind = 'willow' if wet else 'round'
    r, rows = m.r, (-1.42, -.86, -.30, .26, .82, 1.36)
    for j, y in enumerate(rows):
        w = half(abs(y) + .24) - .06
        x, home = -w, j in (3, 4)
        while x < w - .2:
            d = min(r.uniform(.66, 1.15), w - x)
            if w - x - d < .34:
                d = w - x
            if home and -.62 < x + d / 2 < .58:         # 농가의 자리
                x += d
                continue
            field(m, x + d / 2, y, d - .11, .43, 0, r.choice((PADDY, PADDY, CROP)) if wet else CROP)
            x += d
    m.next()
    m.sheet([[(px, py, .052) for px in (-.55, -.18, .18, .52)] for py in (-.02, .34, .70, 1.06)][::-1], YARD)
    m.next()
    cottage(m, (-.16, .76, 0), .58, .32, .23, .21, 0, PLASTER, THATCH, THATCH)
    cottage(m, (.34, .52, 0), .36, .24, .19, .16, math.pi / 2, MUD, THATCH, THATCH)
    for x, y, s in ((-.46, .34, 1.0), (-.30, .16, .8)):
        m.next()
        m.tube((x, y, 0), (x, y, .20 * s), .13 * s, .11 * s, THATCH, 9, False)
        m.tube((x, y, .20 * s), (x, y, .34 * s), .14 * s, .015, THATCH, 9, False)
    cart(m, .12, .20, .4)
    if wet:                                 # 물길과 수차
        m.next()
        m.sheet([[(-.02 + k * .05 + .03 * math.sin(y * 3), y, .06) for k in (1, -1)] for y in np.linspace(-.05, -1.66, 12)], WATER)
        m.next()
        at = (.14, -.62, .17)
        for i in range(10):
            a = i * math.pi / 5
            p = (at[0], at[1] + .17 * math.cos(a), at[2] + .17 * math.sin(a))
            m.tube(at, p, .008, .008, DARKWOOD, 3, False)
            m.box(p, (.11, .05, .012), DARKWOOD)
    for x, y in ((-1.62, .52), (1.66, -.55), (-.72, 1.02), (.78, .98), (1.0, 1.42)):
        m.next(), tree(m, x, y, 0, 1.15, m.kind)
    return m


def granary(seed):
    """곡창: 둥근 곳간 여섯과 셈을 보는 집"""
    m = City(seed)
    pad(m, YARD)
    for i, (x, y) in enumerate(((-1.02, .42), (0, .58), (1.02, .42), (-.62, 1.22), (.62, 1.22), (-1.06, -.52), (1.06, -.52))):
        silo(m, x, y, .36 if i < 3 else .31, .62 if i < 3 else .52)
    m.next()
    hall(m, (0, -.62, 0), .82, .40, .28, .26, TILE, REDWOOD, 0, .14, .09, .022, 4, .6)
    cart(m, -.50, -1.10, .3), cart(m, .52, -1.02, 2.6), cart(m, .1, -1.42, 1.5)
    crates(m, -.40, -.05, 6), crates(m, .44, -.02, 6), crates(m, .78, -1.04, 5)
    m.next()
    fence(m, [(-1.50, -.96), (-1.60, .78), (-.72, 1.62), (.72, 1.62), (1.60, .78), (1.50, -.96)], closed=False)
    for x, y in ((-1.45, -1.02), (1.45, -1.02)):
        m.next(), tree(m, x, y, 0, 1.0)
    flag(m, -.28, -1.62), flag(m, .28, -1.62)
    return m


def dock(seed):
    """나루의 창고. 물가의 부두는 pier_ 모델이 따로 있다."""
    m = City(seed)
    pad(m, STREET)
    for x, y, rz in ((-.78, .52, 0), (.78, .52, 0), (0, 1.22, 0)):
        m.next()
        m.box((x, y, .05), (1.16, .62, .08), STONE)
        cottage(m, (x, y, .08), 1.04, .50, .32, .28, rz, DARKWOOD)
    m.next()
    hall(m, (-.92, -.52, 0), .62, .40, .27, .24, TILE, REDWOOD, 0, .12, .08, .02, 3, .6)
    m.next()                                # 짐을 드는 지브
    m.tube((.90, -.72, 0), (.90, -.72, .74), .036, .028, DARKWOOD, 6)
    m.tube((1.20, -.50, .30), (.46, -1.05, .96), .022, .016, DARKWOOD, 5)
    m.tube((.48, -1.03, .94), (.48, -1.03, .34), .006, .006, DARKWOOD, 3, False)
    m.box((.48, -1.03, .28), (.20, .16, .14), THATCH)
    for x, y in ((-.1, .15), (.3, -.1), (1.28, .0), (-.2, -.75), (.2, -1.35), (-.35, -1.25)):
        m.next(), crates(m, x, y, 6)
    cart(m, .12, -.48, 1.3), cart(m, -.45, .05, .2)
    for x, y in ((-1.48, -.1), (1.45, -.82), (-1.1, 1.18)):
        m.next(), tree(m, x, y, 0, 1.1, 'willow')
    flag(m, -.42, -1.55)
    return m


def quay(seed):
    """물가의 부두와 배. 앞(-y)이 물이고 z=0이 물 높이다."""
    m = City(seed)
    m.next()
    m.box((0, .10, .05), (2.5, .46, .30), STONE)
    for x, far in ((-.85, -1.25), (.05, -1.65), (.92, -1.15)):
        part = City(seed)
        part.tag = m.tag
        pier(part, x, .0, far, .26)
        m.tag = part.tag
        m.put(part, 0, (0, 0, .14))
    crates(m, .60, .15, 5), crates(m, -.45, .12, 5)
    for x, y, rz, s in ((-.42, -.95, math.pi / 2, 1.25), (.50, -1.10, math.pi / 2, 1.35), (1.45, -1.55, .3, 1.3), (-1.40, -1.75, 2.8, 1.2)):
        boat(m, x, y, rz, s)
    return m


def barracks(seed):
    """병영: 나무 울타리 안의 군막과 조련장"""
    m = City(seed)
    pad(m, YARD)
    c = [(REACH * .84 * math.sin(i * math.pi / 3), REACH * .84 * math.cos(i * math.pi / 3)) for i in range(6)]
    for i, (a, b) in enumerate(zip(c, c[1:] + c[:1])):
        m.next()
        length = math.dist(a, b)
        n = int(length / .085)
        for k in range(n):
            t = k / n
            x, y = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t
            if i == 2 and t > .80 or i == 3 and t < .20:         # 앞 꼭짓점의 문
                continue
            m.tube((x, y, -.06), (x, y, .30 + m.r.uniform(-.02, .03)), .030, .026, DARKWOOD, 5, False)
            m.tube((x, y, .29), (x, y, .36), .027, .002, DARKWOOD, 5, False)
    s = Style(DARKWOOD, battlement='none')
    for x in (-.52, .52):
        m.next()
        tower(m, x, -1.30, .34, .62, s, top='thatch')
    m.next()
    for x, y in ((-.92, .18), (-.92, .66), (.92, .18), (.92, .66)):
        cottage(m, (x, y, 0), .78, .30, .22, .18, 0, PLASTER)
    m.next()
    m.box((0, 1.02, .05), (1.05, .62, .08), STONE)
    hall(m, (0, 1.02, .08), .82, .42, .32, .32, TILE, REDWOOD, 0, .16, .11, .024, 4, .6)
    for x, y in ((-.28, -.62), (.0, -.62), (.28, -.62), (-.28, -.30), (.0, -.30), (.28, -.30)):   # 허수아비 과녁
        m.next()
        m.tube((x, y, 0), (x, y, .24), .012, .012, DARKWOOD, 4, False)
        m.tube((x, y, .10), (x, y, .24), .036, .030, THATCH, 6)
        m.tube((x - .07, y, .19), (x + .07, y, .19), .010, .010, DARKWOOD, 4)
    for s_ in (-1, 1):                      # 창 꽂이
        m.next()
        x = s_ * .72
        m.box((x, -.44, .12), (.03, .52, .025), DARKWOOD)
        for i in range(7):
            m.tube((x - .03, -.66 + .073 * i, 0), (x + .05, -.66 + .073 * i, .36), .007, .004, DARKWOOD, 3, False)
    for x, y in ((-.52, .98), (.52, .98), (-1.25, -.35), (1.25, -.35)):
        flag(m, x, y, .9, .24)
    return m


def smithy(seed):
    """대장간: 지붕만 있는 작업장과 벽돌 가마, 숯과 창 묶음"""
    m = City(seed)
    pad(m, YARD)
    for x in (-.84, .84):
        m.next()
        for px in (-.48, 0, .48):
            for py in (-.26, .26):
                m.tube((x + px, .22 + py, 0), (x + px, .22 + py, .34), .028, .026, DARKWOOD, 5, False)
        m.box((x, .48, .16), (1.02, .05, .32), PLASTER)
        gable(m, (x, .22, .34), 1.04, .58, .26, TILE, 0, DARKWOOD, .08)
        for px in (-.28, .24):              # 모루와 화덕
            m.box((x + px, .18, .08), (.18, .14, .14), STONE, taper=.2)
        m.tube((x - .02, .30, 0), (x - .02, .30, .22), .11, .08, WALL, 7)
    for x, y, r_ in ((-.44, 1.10, .30), (.46, 1.10, .30)):     # 가마와 굴뚝
        m.next()
        m.tube((x, y, 0), (x, y, .36), r_, r_ * .78, WALL, 11, False)
        m.ball((x, y, .34), (r_ * .80, r_ * .80, .17), WALL, 11, 4, 0, 1)
        m.tube((x, y + .05, .42), (x, y + .05, .92), .095, .075, WALL, 7, False)
        m.box((x, y - r_ + .02, .11), (.15, .06, .18), DARKWOOD)
    m.next()
    cottage(m, (-.95, -.72, 0), .66, .34, .24, .19)
    for x, y, s in ((.66, -.62, 1.0), (.98, -.50, .8), (.88, -.86, .7)):     # 숯 더미
        m.next(), blob(m, (x, y, .02), (.20 * s, .18 * s, .17 * s), RIDGE, 7, 3, .2)
    for x in (-.22, .04, .30):              # 창 묶음
        m.next()
        for i in range(6):
            a = i * math.pi / 3
            m.tube((x + .07 * math.cos(a), -1.02 + .07 * math.sin(a), 0), (x - .01 * math.cos(a), -1.02 - .01 * math.sin(a), .44), .008, .004, DARKWOOD, 3, False)
    cart(m, .04, -.42, .2), crates(m, -.32, -.52, 5), crates(m, 1.34, .28, 4)
    m.next()
    for i in range(3):                      # 통나무
        for j in range(3 - i):
            m.tube((.30 + .0 * i, -1.46 + .11 * j + .055 * i, .05 + .09 * i), (.86, -1.46 + .11 * j + .055 * i, .05 + .09 * i), .05, .05, DARKWOOD, 6)
    flag(m, -.30, -1.55)
    m.next(), tree(m, -1.45, .95, 0, 1.0), m.next(), tree(m, 1.42, 1.0, 0, 1.0)
    return m


def wheel(m, x, y, r_=.11):
    """병기의 바퀴. 축은 y쪽이다."""
    m.tube((x, y - .025, r_), (x, y + .025, r_), r_, r_, DARKWOOD, 10)


def workshop(seed):
    """병기창: 지붕만 있는 긴 작업장, 짜 맞추는 정란, 다 만든 충차와 통나무"""
    m = City(seed)
    pad(m, YARD)
    m.next()                                # 작업장
    for x in np.linspace(-1.28, .28, 4):
        for y in (.52, 1.18):
            m.tube((x, y, 0), (x, y, .46), .034, .030, DARKWOOD, 5, False)
        m.box((x, .85, .46), (.05, .74, .05), DARKWOOD)
    m.box((-.50, 1.20, .20), (1.66, .04, .40), PLASTER)
    gable(m, (-.50, .85, .48), 1.78, .92, .30, TILE, 0, DARKWOOD, .10)
    for x in (-1.0, -.46, .08):             # 작업대와 깎는 나무
        m.next()
        for px in (-.14, .14):
            m.box((x + px, .78, .07), (.04, .20, .14), MUD)
        m.tube((x - .22, .78, .17), (x + .22, .78, .17), .036, .036, MUD, 6)
    m.next()                                # 짜 맞추는 정란: 위로 갈수록 좁은 틀과 반쯤 댄 널
    cx, cy = .98, .62
    for sx in (-1, 1):
        for sy in (-1, 1):
            m.tube((cx + .27 * sx, cy + .27 * sy, .12), (cx + .17 * sx, cy + .17 * sy, 1.34), .026, .022, DARKWOOD, 5, False)
            wheel(m, cx + .27 * sx, cy + .32 * sy)
    for z, s in ((.18, .27), (.56, .24), (.92, .21), (1.30, .18)):
        for sx in (-1, 1):
            m.tube((cx + s * sx, cy - s, z), (cx + s * sx, cy + s, z), .018, .018, DARKWOOD, 4, False)
            m.tube((cx - s, cy + s * sx, z), (cx + s, cy + s * sx, z), .018, .018, DARKWOOD, 4, False)
    m.box((cx, cy, 1.31), (.44, .44, .025), MUD)
    m.box((cx, cy, .57), (.46, .46, .02), MUD)
    m.box((cx, cy - .255, .37), (.48, .02, .34), MUD)      # 앞은 아래만 널을 댔다
    m.tube((cx - .24, cy - .27, .18), (cx + .24, cy - .24, .92), .013, .013, DARKWOOD, 4, False)
    m.next()                                # 기대어 둔 사다리
    for s in (-.07, .07):
        m.tube((cx - .78, cy + s, 0), (cx - .24, cy + s, 1.10), .013, .012, MUD, 4, False)
    for t in np.linspace(.1, .9, 8):
        m.tube((cx - .78 + .54 * t, cy - .07, 1.10 * t), (cx - .78 + .54 * t, cy + .07, 1.10 * t), .009, .009, MUD, 3, False)
    m.next()                                # 다 만든 충차: 가죽 지붕 아래에 매단 통나무
    x, y = -.62, -.62
    for sx in (-.30, .30):
        for sy in (-.20, .20):
            wheel(m, x + sx, y + sy)
            m.tube((x + sx, y + sy * .9, .12), (x + sx, y + sy * .55, .50), .022, .020, DARKWOOD, 5, False)
    m.box((x, y, .13), (.80, .36, .04), DARKWOOD)
    gable(m, (x, y, .46), .92, .52, .22, THATCH, 0, DARKWOOD, .05)
    m.tube((x - .52, y, .28), (x + .66, y, .28), .050, .056, DARKWOOD, 8)
    m.tube((x + .62, y, .28), (x + .80, y, .28), .066, .030, STONE, 8)
    for bx, by, n in ((.42, -.62, 4), (.40, -1.20, 3)):       # 쌓아 둔 통나무
        m.next()
        for i in range(n):
            for j in range(n - i):
                b = by + .115 * j + .057 * i
                m.tube((bx, b, .055 + .095 * i), (bx + .86, b, .055 + .095 * i), .054, .054, DARKWOOD if (i + j) % 3 else MUD, 7)
    cart(m, -.20, -1.25, .15), crates(m, -1.30, -1.20, 5), crates(m, .52, 1.30, 4)
    flag(m, -1.30, -.30)
    m.next(), tree(m, -1.48, 1.30, 0, .95), m.next(), tree(m, 1.45, -.10, 0, .9)
    return m


def mine(seed):
    """광산: 바위 언덕에 뚫은 갱과 쇳돌 더미"""
    m = City(seed)
    r = m.r
    pad(m, YARD)
    m.next()
    for x, y, a, h in ((-.55, 1.05, .78, .85), (.45, 1.15, .85, 1.05), (1.20, .72, .55, .60), (-1.22, .62, .52, .55), (0, .78, .62, .62)):
        blob(m, (x, y, -.05), (a, a * .62, h), ROCK, 11, 5, .16)
    for x, y in ((-.52, .34), (.50, .36)):       # 갱의 문
        m.next()
        m.box((x, y + .12, .19), (.34, .30, .36), RIDGE)
        for s in (-1, 1):
            m.tube((x + s * .19, y - .05, 0), (x + s * .17, y - .05, .40), .034, .032, DARKWOOD, 5)
        m.box((x, y - .05, .41), (.50, .08, .07), DARKWOOD)
    for x, y, s in ((-1.10, -.25, 1.0), (-.86, -.52, .8), (1.18, -.18, 1.0), (.92, -.44, .7)):
        m.next(), blob(m, (x, y, .0), (.26 * s, .22 * s, .19 * s), ROCK, 9, 3, .3)
    m.next()                                # 쇠를 녹이는 가마
    m.tube((-.05, -.72, 0), (-.05, -.72, .62), .28, .15, WALL, 11, False)
    m.tube((-.05, -.72, .60), (-.05, -.72, .66), .18, .18, STONE, 11)
    m.box((-.05, -.98, .09), (.16, .08, .15), DARKWOOD)
    m.next()
    cottage(m, (.95, -.86, 0), .60, .32, .22, .18, 0, MUD, THATCH, THATCH)
    cottage(m, (-.95, -.98, 0), .52, .30, .21, .17, 0, MUD, THATCH, THATCH)
    cart(m, -.46, -.12, 1.5), cart(m, .42, -.10, 1.7), cart(m, .28, -1.25, .3)
    crates(m, -.50, -1.32, 5)
    for _ in range(5):
        x = r.uniform(-1.3, 1.3)
        m.next(), tree(m, x, 1.25 - abs(x) * .30, .35, 1.1, 'pine')
    return m


def horses(seed):
    """마구간: 긴 마구간 둘과 말을 놓아기르는 우리"""
    m = City(seed)
    pad(m, GRASS, .88)
    m.put(stable(m, 1.9, 1.15), 0, (0, .84, 0), 1.0)
    m.next()
    fence(m, [(-1.50, -.78), (-.42, -1.46), (.42, -1.46), (1.50, -.78), (1.50, .18), (-1.50, .18)])
    fence(m, [(0, .18), (0, -1.46)], closed=False)
    for x, y in ((-1.1, -.3), (-.7, -.75), (-.35, -.2), (-.3, -1.1), (.45, -.35), (.9, -.7), (1.2, -.1), (.3, -1.0), (.75, .0)):
        horse(m, x, y, m.r.uniform(0, 6.28))
    for x, y, s in ((-1.36, .44, 1.0), (1.36, .44, 1.0), (1.10, .40, .7)):
        m.next()
        m.tube((x, y, 0), (x, y, .18 * s), .16 * s, .15 * s, THATCH, 9, False)
        m.tube((x, y, .18 * s), (x, y, .36 * s), .165 * s, .02, THATCH, 9, False)
    m.next()
    m.box((-1.05, -.52, .05), (.46, .15, .08), DARKWOOD), m.box((.62, -.62, .05), (.15, .46, .08), DARKWOOD)      # 여물통
    cart(m, -.95, .46, .1)
    for x, y in ((-1.50, .82), (1.50, .82), (0, 1.66)):
        m.next(), tree(m, x, y, 0, 1.1)
    return m


def station(seed):
    """역참: 길손이 묵는 객사와 갈아탈 말, 소식을 알리는 망루와 말뚝 울타리"""
    m = City(seed)
    pad(m, YARD)
    m.next()                                # 문에서 마당을 지나는 길
    m.sheet([[(x, y, .058) for x in (-.24, 0, .24)] for y in np.linspace(-1.70, .36, 8)], STREET)
    m.next()
    m.box((0, .92, .06), (1.72, .84, .10), STONE)
    pavilion(m, (0, .92, .11), .74, 2, TILE, REDWOOD, h=.34, deep=.72)
    for s in (-1, 1):                       # 객사의 두 날개
        m.next()
        cottage(m, (s * .74, .92, .11), .66, .44, .27, .22)
        cottage(m, (s * 1.34, .18, 0), .92, .36, .25, .20, -s * math.pi / 2)
    m.next()                                # 말을 매는 헛간
    for i in range(5):
        m.tube((-1.28 + .22 * i, -.84, 0), (-1.28 + .22 * i, -.84, .22), .018, .016, DARKWOOD, 4, False)
    m.box((-.84, -.50, .12), (.98, .03, .24), DARKWOOD)
    gable(m, (-.84, -.67, .23), .98, .34, .15, THATCH, 0, DARKWOOD, .06, THATCH)
    for x, y, rz in ((-1.14, -.72, 1.5), (-.80, -.74, 1.7), (-.50, -.70, 1.4), (-.44, -1.10, .3), (.02, -.56, 1.5)):
        horse(m, x, y, rz)
    tower(m, 1.06, -.66, .32, .78, Style(DARKWOOD, battlement='none'), top='thatch')
    flag(m, 1.06, -.66, 1.72, .30)
    cart(m, .40, -.26, 1.9), cart(m, .56, -1.14, .4)
    crates(m, .62, .22, 6), crates(m, -.64, .26, 5), crates(m, .30, -1.30, 4)
    m.next()                                # 우물
    m.tube((-.42, -.08, 0), (-.42, -.08, .13), .11, .11, STONE, 8)
    for x in (-.52, -.32):
        m.tube((x, -.08, 0), (x, -.08, .32), .012, .012, DARKWOOD, 4, False)
    gable(m, (-.42, -.08, .30), .24, .18, .08, THATCH, 0, DARKWOOD, .03, THATCH)
    m.next()                                # 길가의 문
    for x in (-.32, .32):
        m.tube((x, -1.62, 0), (x, -1.62, .46), .030, .026, REDWOOD, 6)
    m.box((0, -1.62, .43), (.80, .05, .06), REDWOOD)
    gable(m, (0, -1.62, .46), .78, .12, .10, TILE)
    fence(m, [(-.36, -1.62), (-1.50, -.96), (-1.62, .72)], closed=False), fence(m, [(.36, -1.62), (1.50, -.96), (1.62, .72)], closed=False)
    for x, y in ((-1.30, 1.06), (1.30, 1.06), (-.06, 1.62)):
        m.next(), tree(m, x, y, 0, 1.15)
    return m


def great_market(seed):
    """큰 시장: 세 층 시루를 두 층 상점이 둘러싸고, 천막이 줄지어 선다"""
    m = City(seed)
    pad(m, STREET, .95)
    m.next()
    m.box((0, .22, .09), (1.16, 1.16, .16), STONE, taper=.06)
    m.box((0, -.46, .05), (.44, .26, .08), STONE)
    pavilion(m, (0, .22, .17), .86, 3, TILE, REDWOOD, h=.42)
    for s in (-1, 1):
        for y in (-.48, .22, .92):          # 거리를 보는 두 층 상점
            m.next()
            hall(m, (s * 1.50, y, 0), .58, .36, .27, .14, TILE, REDWOOD, -s * math.pi / 2, .10, .06, .020, 3, .5)
            hall(m, (s * 1.50, y, .34), .50, .30, .22, .20, TILE, PLASTER, -s * math.pi / 2, .11, .08, .020, 3, .5)
        for i in range(4):                  # 두 줄의 천막
            stall(m, s * .44, -.66 - .27 * i)
            stall(m, s * .84, -.60 - .27 * i) if i < 3 else None
        stall(m, s * 1.00, .02), stall(m, s * 1.00, .44), stall(m, s * 1.00, .84)
        m.next()
        cottage(m, (s * .78, 1.36, 0), .62, .36, .30, .22)
        flag(m, s * .68, -.22, 1.05, .26), flag(m, s * .68, .86, 1.05, .26), flag(m, s * .52, -1.58, .85, .24)
    m.next()
    hall(m, (0, 1.58, 0), .62, .34, .30, .26, TILE, REDWOOD, 0, .11, .08, .020, 3, .5)
    m.next()                                # 세 칸 패루
    for x, h in ((-.50, .46), (-.20, .62), (.20, .62), (.50, .46)):
        m.tube((x, -1.70, 0), (x, -1.70, h), .030, .026, REDWOOD, 6)
    m.box((0, -1.70, .57), (.50, .06, .08), REDWOOD), gable(m, (0, -1.70, .62), .50, .14, .13, TILE)
    for s in (-1, 1):
        m.box((s * .36, -1.70, .42), (.34, .05, .06), REDWOOD), gable(m, (s * .37, -1.70, .46), .30, .12, .10, TILE)
    crates(m, .30, 1.10, 7), crates(m, -.34, 1.12, 7), crates(m, 1.14, -.92, 6), crates(m, -1.14, -.94, 6)
    cart(m, .05, -.82, 1.6), cart(m, -.08, -1.26, 1.4), cart(m, -.62, .98, .3), cart(m, .66, .44, 1.8)
    for x, y in ((-1.16, 1.28), (1.16, 1.28)):
        m.next(), tree(m, x, y, 0, 1.0)
    return m


def great_farm(seed, wet=False):
    """큰 농장: 빈틈없는 밭 가운데에 안채와 곳간, 높은 물레방아나 타작마당"""
    m = City(seed)
    m.kind = 'willow' if wet else 'round'
    r = m.r
    for y in (-1.50, -1.02, -.54, -.06, .42, .90, 1.38):
        w = half(abs(y) + .22) - .02
        x = -w
        while x < w - .2:
            d = min(r.uniform(.56, .86), w - x)
            if w - x - d < .30:
                d = w - x
            inside = abs(x + d / 2) < .80 and -.20 < y < 1.0
            if not inside:
                field(m, x + d / 2, y, d - .08, .40, 0, r.choice((PADDY, PADDY, CROP)) if wet else CROP)
            x += d
    m.next()
    m.sheet([[(px, py, .056) for px in np.linspace(-.74, .74, 6)] for py in np.linspace(-.24, 1.10, 6)], YARD)
    m.next()                                # 안채와 두 행랑
    m.box((0, .82, .05), (.84, .48, .08), STONE)
    hall(m, (0, .82, .08), .70, .36, .32, .30, TILE, PLASTER, 0, .13, .09, .022, 4, .6)
    cottage(m, (-.58, .52, 0), .52, .28, .24, .20, math.pi / 2, PLASTER, THATCH, THATCH)
    silo(m, .46, .34, .21, .48), silo(m, .62, .84, .19, .44)
    for x, y, s in ((-.20, .30, 1.1), (.02, .38, .9), (-.34, .04, .8)):
        m.next()
        m.tube((x, y, 0), (x, y, .20 * s), .13 * s, .11 * s, THATCH, 9, False)
        m.tube((x, y, .20 * s), (x, y, .36 * s), .14 * s, .015, THATCH, 9, False)
    cart(m, .12, .04, .4), cart(m, .50, -.06, 2.7)
    m.next()
    fence(m, [(-.78, -.24), (-.78, 1.10), (.78, 1.10), (.78, -.24)], closed=False)
    if wet:                                 # 물길과 큰 물레방아
        m.next()
        m.sheet([[(-.02 + k * .07 + .04 * math.sin(y * 3), y, .062) for k in (1, -1)] for y in np.linspace(-.26, -1.70, 12)], WATER)
        m.next()
        at = (.22, -.66, .30)
        for i in range(14):
            a = i * math.pi / 7
            p = (at[0], at[1] + .30 * math.cos(a), at[2] + .30 * math.sin(a))
            m.tube(at, p, .010, .010, DARKWOOD, 3, False)
            m.box(p, (.15, .06, .014), DARKWOOD)
        cottage(m, (.52, -.66, 0), .40, .34, .26, .22, 0, MUD, THATCH, THATCH)
    else:                                   # 타작마당
        m.next()
        m.tube((0, -.62, .03), (0, -.62, .075), .30, .30, YARD, 18)
        for i in range(7):
            a = i * .9
            m.tube((.20 * math.cos(a), -.62 + .20 * math.sin(a), .07), (.20 * math.cos(a), -.62 + .20 * math.sin(a), .16), .055, .012, THATCH, 6, False)
    flag(m, -.66, -.22, .85, .22)
    for x, y in ((-1.68, .26), (1.68, -.28), (-.96, 1.18), (.98, 1.16), (-.94, -1.20), (.98, -1.22)):
        m.next(), tree(m, x, y, 0, 1.15, m.kind)
    return m


def work(seed):
    """짓는 중인 터: 뼈대와 비계, 목재와 천막"""
    m = City(seed)
    pad(m, YARD)
    m.next()
    m.box((0, .25, .06), (1.75, 1.05, .10), STONE)
    for x in np.linspace(-.76, .76, 5):
        for y in (-.16, .25, .66):
            m.tube((x, y, .10), (x, y, .62 if y == .25 else .50), .030, .026, DARKWOOD, 5)
    for y, z in ((-.16, .50), (.66, .50), (.25, .74)):
        m.tube((-.86, y, z), (.86, y, z), .026, .026, DARKWOOD, 5)
    for x in np.linspace(-.76, .76, 5):
        for y in (-.16, .66):
            m.tube((x, y, .50), (x, .25, .74), .018, .018, DARKWOOD, 4, False)
    m.next()                                # 비계
    for x in (-.95, -.32, .32, .95):
        m.tube((x, -.42, 0), (x, -.42, .78), .014, .012, MUD, 4, False)
        m.tube((x, -.42, .40), (x, -.16, .40), .010, .010, MUD, 4, False)
    for z in (.20, .40, .62):
        m.tube((-1.0, -.42, z), (1.0, -.42, z), .010, .010, MUD, 4, False)
    m.box((0, -.34, .41), (1.95, .16, .02), MUD)
    for x, y, rz in ((-.95, -.88, .2), (.55, -1.10, -.3), (1.22, -.30, 1.3)):
        m.next()
        at = turned((x, y, 0), rz)
        for i in range(3):
            for j in range(4 - i):
                m.tube(at((-.34, -.15 + .10 * j + .05 * i, .05 + .085 * i)), at((.34, -.15 + .10 * j + .05 * i, .05 + .085 * i)), .046, .046, DARKWOOD if (i + j) % 3 else MUD, 6)
    for x, y in ((-1.18, .90), (1.20, .86)):                # 일꾼의 천막
        m.next()
        m.add([(x - .26, y - .20, 0), (x + .26, y - .20, 0), (x + .26, y, .32), (x - .26, y, .32), (x + .26, y + .20, 0), (x - .26, y + .20, 0)], [(0, 1, 2, 3), (3, 2, 4, 5)], CANVAS)
    cart(m, -.10, -.95, 1.2), crates(m, -.30, -1.40, 6), crates(m, .15, 1.20, 6)
    m.next(), blob(m, (.05, -1.42, 0), (.20, .17, .11), ROCK, 8, 3, .3)
    flag(m, -.60, -1.25)
    return m


SITES = {
    'market': lambda: market(1), 'farm': lambda: farm(2), 'paddy': lambda: farm(3, True), 'granary': lambda: granary(4), 'dock': lambda: dock(5), 'quay': lambda: quay(6),
    'barracks': lambda: barracks(7), 'smithy': lambda: smithy(8), 'workshop': lambda: workshop(16), 'mine': lambda: mine(9), 'stable': lambda: horses(10), 'work': lambda: work(11),
    'station': lambda: station(12), 'great_market': lambda: great_market(13), 'great_farm': lambda: great_farm(14), 'great_paddy': lambda: great_farm(15, True),
}


def build(name):
    return scaled(SITES[name]())
