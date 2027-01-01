"""병사와 기병. 쉬는 자세로 빚고 뼈 번호를 적어 둔다. 동작은 Unity의 SoldierMotion이 만든다."""
import math

import numpy as np

from mesh import Clay, Model

ARMOR, CLOTH, SKIN, LEATHER, WOOD, STEEL, PLUME, HORSE, MANE, TRIM = range(10)

(PELVIS, CHEST, HEAD, R_ARM, R_FORE, L_ARM, L_FORE, R_THIGH, R_SHIN, L_THIGH, L_SHIN, WEAPON, OFFHAND,
 H_BODY, H_NECK, H_HEAD, FR_UP, FR_LOW, FL_UP, FL_LOW, HR_UP, HR_MID, HR_LOW, HL_UP, HL_MID, HL_LOW, TAIL) = range(27)

# 뼈마다 쉬는 자세의 시작과 끝. s는 왼쪽이 +1, 오른쪽이 -1이다.
def arm(s): return (0, .185 * s, 1.40), (-.02, .26 * s, 1.13), (.17, .24 * s, .97)
def leg(s): return (0, .09 * s, .93), (.03, .105 * s, .50), (0, .115 * s, .08)


SADDLE = 1.33          # 말 등의 높이
FRONT = ((.52, .15, 1.02), (.55, .15, .56), (.53, .15, .06))
HIND = ((-.60, .15, 1.08), (-.52, .15, .74), (-.74, .15, .47), (-.66, .15, .06))

RIG = {
    'pelvis': (0, 0, .95), 'chest': (0, 0, 1.12), 'head': (.01, 0, 1.50),
    'arm': arm(1), 'leg': leg(1), 'front': FRONT, 'hind': HIND, 'saddle': (-.05, 0, SADDLE),
    'neck': (.56, 0, 1.28), 'horseHead': (.98, 0, 1.82), 'tail': (-.86, 0, 1.28),
}


def nearest(bones, blend=.07):
    """가까운 뼈 둘을 거리에 따라 섞는다."""
    def pick(p):
        p = np.array(p)
        found = []
        for index, a, b in bones:
            a, b = np.array(a), np.array(b)
            t = np.clip((p - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1)
            found.append((float(np.linalg.norm(p - a - t * (b - a))), index))
        found.sort()
        (d0, i0), (d1, i1) = found[:2]
        return i0, i1, max(0.0, .5 - (d1 - d0) / (2 * blend))
    return pick


def body_bones():
    out = [(PELVIS, (0, 0, .86), (0, 0, 1.08)), (CHEST, (0, 0, 1.14), (0, 0, 1.42)), (HEAD, (.01, 0, 1.52), (.01, 0, 1.75))]
    for s, up, low in ((-1, R_ARM, R_FORE), (1, L_ARM, L_FORE)):
        a, b, c = arm(s)
        out += [(up, a, b), (low, b, c)]
    for s, up, low in ((-1, R_THIGH, R_SHIN), (1, L_THIGH, L_SHIN)):
        a, b, c = leg(s)
        out += [(up, a, b), (low, b, c)]
    return out


def shell(m, z0, z1, r0, r1, mat, n, rows=3, a0=0.0, a1=2 * math.pi, wide=1.22, x=0.0, bone=0):
    """몸통을 두르는 껍데기. 무늬 좌표는 미터 단위다."""
    grid, uv = [], []
    for j in range(rows + 1):
        t = j / rows
        r, z = r0 + (r1 - r0) * t, z0 + (z1 - z0) * t
        grid.append([(x + r * math.cos(a), wide * r * math.sin(a), z) for a in np.linspace(a0, a1, n + 1)])
        uv += [((a1 - a0) * i / n * .2, z) for i in range(n + 1)]
    m.sheet(grid, mat, uv, bone)


def person(lod, riding=False):
    """lod 0은 가까이, 2는 멀리서 쓴다."""
    m = Model()
    n = (16, 10, 6)[lod]
    clay = Clay((-.35, -.50, -.05), (.45, .50, 1.60), (.022, .03, .04)[lod])
    clay.capsule((0, 0, .94), (0, 0, 1.12), .125, .12, .04, 1.2)
    clay.capsule((0, 0, 1.12), (0, 0, 1.36), .125, .135, .04, 1.3)
    for s in (-1, 1):
        a, b, c = arm(s)
        clay.capsule(a, b, .062, .050, .03)
        clay.capsule(b, c, .052, .036, .025)
        a, b, c = leg(s)
        clay.capsule(a, b, .088, .062, .03)
        clay.capsule(b, c, .060, .040, .025)
    clay.into(m, CLOTH, (620, 230, 72)[lod], nearest(body_bones()))

    for s, fore, shin in ((-1, R_FORE, R_SHIN), (1, L_FORE, L_SHIN)):
        hand, ankle = arm(s)[2], leg(s)[2]
        if lod < 2:
            m.ball((hand[0] + .03, hand[1], hand[2] - .02), (.05, .035, .045), SKIN, 8 - 2 * lod, 5 - 2 * lod, bone=fore)
            wrist, elbow = np.array(hand), np.array(arm(s)[1])
            m.tube(elbow * .55 + wrist * .45, wrist, .049, .042, LEATHER, 8 - 2 * lod, False, bone=fore)
        m.ball((ankle[0] + .05, ankle[1], .045), (.125, .05, .06), LEATHER, 8 - 2 * lod, 4 - lod, bone=shin)
        if lod < 2:
            m.tube((ankle[0], ankle[1], .07), (leg(s)[1][0], leg(s)[1][1], .36), .052, .068, LEATHER, 8 - 2 * lod, False, bone=shin)

    # 허벅지를 덮는 옷자락은 골반과 다리를 반씩 따라간다.
    def skirt(p):
        side = L_THIGH if p[1] > 0 else R_THIGH
        return PELVIS, side, min(.75, max(0.0, (.98 - p[2]) * 1.9)) * min(1.0, abs(p[1]) * 9)

    if riding:
        for s, thigh in ((-1, R_THIGH), (1, L_THIGH)):
            a, b, _ = leg(s)
            m.tube((a[0], a[1], a[2] - .02), (b[0], b[1], b[2] + .08), .115, .10, ARMOR, n // 2 + 2, False, bone=thigh)
    else:
        shell(m, .50, .98, .245, .150, CLOTH, n, 3 - lod, bone=skirt)
        for a in (0, math.pi / 2, math.pi, -math.pi / 2):
            shell(m, .62, 1.00, .245, .165, ARMOR, max(2, n // 4), 2 if lod == 0 else 1, a - .62, a + .62, bone=skirt)

    shell(m, 1.00, 1.38, .158, .165, ARMOR, n, 3 - lod, bone=CHEST)
    shell(m, 1.38, 1.46, .165, .075, ARMOR, n, 1, bone=CHEST)
    m.tube((0, 0, .965), (0, 0, 1.035), .172, .172, LEATHER, n, False, bone=PELVIS)
    for s, up in ((-1, R_ARM), (1, L_ARM)):
        a, b, _ = arm(s)
        mid = tuple(np.array(a) * .45 + np.array(b) * .55)
        m.tube((a[0], a[1], a[2] + .055), mid, .072, .088, ARMOR, max(5, n // 2), False, bone=up)

    if lod < 2:
        m.tube((0, 0, 1.42), (.01, 0, 1.53), .05, .048, SKIN, 8, False, bone=HEAD)
    m.ball((.025, 0, 1.595), (.082, .070, .102), SKIN, (12, 8, 6)[lod], (8, 5, 3)[lod], bone=HEAD)
    # 투구와 목 가리개
    m.ball((.008, 0, 1.625), (.108, .098, .125), ARMOR, n, (6, 4, 2)[lod], .0, 1, bone=HEAD)
    m.tube((.008, 0, 1.612), (.008, 0, 1.64), .114, .110, LEATHER, n, False, bone=HEAD)
    shell(m, 1.47, 1.63, .140, .108, ARMOR, max(4, n // 2 + 2), 2 if lod == 0 else 1, math.pi * .36, math.pi * 1.64, .95, .005, HEAD)
    m.tube((.008, 0, 1.74), (.008, 0, 1.81), .016, .008, STEEL, 5, False, bone=HEAD)
    if lod < 2:
        m.ball((.066, 0, 1.525), (.040, .042, .055), MANE, 7 - lod, 4 - lod, bone=HEAD)     # 수염
    m.ball((-.020, 0, 1.82), (.030, .018, .060), PLUME, (8, 6, 4)[lod], (5, 3, 2)[lod], bone=HEAD)
    return m


def blade_shaft(m, back, front, lod):
    m.tube((-back, 0, 0), (front, 0, 0), .016, .014, WOOD, (7, 5, 3)[lod], False, bone=WEAPON)


def spear(m, lod, back=.95, front=1.45):
    blade_shaft(m, back, front, lod)
    sides = (6, 4, 3)[lod]
    m.tube((front, 0, 0), (front + .05, 0, 0), .022, .034, STEEL, sides, False, bone=WEAPON)
    m.tube((front + .05, 0, 0), (front + .27, 0, 0), .034, .002, STEEL, sides, False, bone=WEAPON)
    m.ball((front - .03, 0, -.045), (.028, .020, .065), PLUME, (8, 5, 4)[lod], (4, 3, 2)[lod], bone=WEAPON)


def halberd(m, lod):
    spear(m, lod, .85, 1.25)
    # 옆으로 뻗은 날
    for pts in ([(1.20, 0), (1.27, 0), (1.30, .12), (1.20, .30), (1.215, .12)], [(1.02, 0), (1.08, 0), (1.07, .10), (1.00, .11)]):
        t = .007
        p = [(x, t, -z) for x, z in pts] + [(x, -t, -z) for x, z in pts]
        k = len(pts)
        m.add(p, [tuple(range(k)), tuple(range(2 * k - 1, k - 1, -1))] + [(i, k + i, k + (i + 1) % k, (i + 1) % k) for i in range(k)],
              STEEL, bone=WEAPON)


def crossbow(m, lod):
    m.box((.10, 0, 0), (.62, .035, .05), WOOD, bone=WEAPON)
    span = np.linspace(-1, 1, (9, 7, 5)[lod])
    pts = [(.36 - .13 * t * t, .36 * t, .015) for t in span]
    for a, b in zip(pts[:-1], pts[1:]):
        m.tube(a, b, .014, .014, WOOD, 4, False, bone=WEAPON)
    if lod < 2:
        for end in (pts[0], pts[-1]):
            m.tube(end, (.06, 0, .03), .003, .003, LEATHER, 3, False, bone=WEAPON)
        m.tube((.05, 0, .034), (.42, 0, .034), .006, .006, WOOD, 4, bone=WEAPON)
    m.tube((-.09, -.16, 1.02), (-.15, -.10, 1.45), .05, .055, LEATHER, (8, 6, 4)[lod], bone=CHEST)   # 화살통


def sword_and_shield(m, lod):
    m.tube((-.09, 0, 0), (.06, 0, 0), .014, .014, LEATHER, 5, False, bone=WEAPON)
    m.box((.07, 0, 0), (.02, .035, .09), STEEL, bone=WEAPON)
    m.add([(.08, .004, -.022), (.70, .003, -.016), (.80, 0, .012), (.08, .004, .018),
           (.08, -.004, -.022), (.70, -.003, -.016), (.80, 0, .012), (.08, -.004, .018)],
          [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (2, 6, 7, 3), (1, 5, 6, 2)], STEEL, bone=WEAPON)
    n = (8, 6, 4)[lod]
    for mat, off, size in ((TRIM, 0, 1.0), (LEATHER, -.012, .98)):
        rows = [[(.07 * (1 - (2 * i / n - 1) ** 2) + off, (i / n - .5) * .52 * size * (1 - .10 * abs(2 * j / n - 1) ** 3), (j / n - .5) * .92 * size)
                 for i in range(n + 1)] for j in range(n + 1)]
        m.sheet(rows if mat == TRIM else [r[::-1] for r in rows], mat, bone=OFFHAND)
    m.ball((.075, 0, 0), (.03, .06, .06), STEEL, 8 - 2 * lod, 4, bone=OFFHAND)


def horse(lod):
    m = Model()
    clay = Clay((-1.15, -.42, -.05), (1.55, .42, 2.15), (.032, .045, .06)[lod])
    clay.capsule((-.44, 0, 1.13), (.38, 0, 1.13), .265, .25, .12, .92)
    clay.ellipsoid((-.58, 0, 1.18), (.32, .25, .29), .12)
    clay.ellipsoid((.48, 0, 1.13), (.25, .21, .30), .12)
    clay.capsule((.54, 0, 1.26), (.96, 0, 1.78), .185, .100, .12, .70)
    clay.capsule((.95, 0, 1.82), (1.14, 0, 1.72), .098, .082, .07, .82)
    clay.capsule((1.14, 0, 1.72), (1.34, 0, 1.50), .076, .050, .05, .85)
    bones = [(H_BODY, (-.7, 0, 1.15), (.5, 0, 1.15)), (H_NECK, (.62, 0, 1.38), (.92, 0, 1.74)), (H_HEAD, (1.02, 0, 1.80), (1.34, 0, 1.50))]
    for s, up, low in ((-1, FR_UP, FR_LOW), (1, FL_UP, FL_LOW)):
        a, b, c = [(p[0], p[1] * s, p[2]) for p in FRONT]
        clay.capsule(a, b, .115, .056, .06)
        clay.capsule(b, (c[0], c[1], .16), .050, .034, .03)
        clay.capsule((c[0], c[1], .16), (c[0] + .05, c[1], .04), .036, .052, .03)
        bones += [(up, (a[0], a[1], a[2] - .14), b), (low, b, c)]
    for s, up, mid, low in ((-1, HR_UP, HR_MID, HR_LOW), (1, HL_UP, HL_MID, HL_LOW)):
        a, b, c, d = [(p[0], p[1] * s, p[2]) for p in HIND]
        clay.capsule(a, b, .175, .100, .07, .8)
        clay.capsule(b, c, .084, .050, .04)
        clay.capsule(c, (d[0], d[1], .16), .046, .036, .03)
        clay.capsule((d[0], d[1], .16), (d[0] + .05, d[1], .04), .038, .054, .03)
        bones += [(up, (a[0], a[1], a[2] - .10), b), (mid, b, c), (low, c, d)]
    clay.into(m, HORSE, (1300, 460, 130)[lod], nearest(bones, .12))

    for s in (-1, 1):
        if lod < 2:
            m.tube((.93, s * .055, 1.88), (.92, s * .07, 2.02), .028, .004, HORSE, 5, False, bone=H_HEAD)
            m.tube((1.22, s * .062, 1.60), (.40, s * .13, 1.44), .008, .008, LEATHER, 3, False, bone=H_NECK)
    hair = Clay((-1.50, -.16, .35), (1.15, .16, 2.10), (.04, .055, .07)[lod])
    hair.capsule((.55, 0, 1.50), (.80, 0, 1.80), .045, .050, .05, .5)
    hair.capsule((.80, 0, 1.80), (.97, 0, 1.94), .050, .030, .05, .5)
    hair.into(m, MANE, (110, 50, 16)[lod], H_NECK)
    tail = Clay((-1.50, -.16, .35), (-.70, .16, 1.50), (.04, .05, .06)[lod])
    tail.capsule((-.84, 0, 1.32), (-1.04, 0, 1.28), .045, .065, .05)
    tail.capsule((-1.04, 0, 1.28), (-1.20, 0, 1.00), .068, .072, .05)
    tail.capsule((-1.20, 0, 1.00), (-1.26, 0, .62), .068, .018, .05)
    tail.into(m, MANE, (130, 60, 18)[lod], TAIL)

    def wrap(x0, x1, r, reach, mat, n):
        rows, uv = [], []
        for x in np.linspace(x0, x1, 4 - lod):
            rows.append([(x, r * .96 * math.cos(t), 1.13 + r * 1.03 * math.sin(t)) for t in np.linspace(math.pi / 2 - reach, math.pi / 2 + reach, n + 1)])
            uv += [(x, r * (2 * reach * i / n)) for i in range(n + 1)]
        m.sheet(rows, mat, uv, H_BODY)
    wrap(-.42, .28, .296, 1.65, CLOTH, (14, 9, 5)[lod])
    wrap(-.24, .14, .318, .85, LEATHER, (10, 6, 4)[lod])
    wrap(.30, .66, .300, 2.2, ARMOR, (16, 10, 6)[lod])
    return m


def cavalry(lod):
    m = horse(lod)
    rider = person(lod, True)
    m.merge(rider)          # 기수는 선 자세로 두고, 안장에 앉히는 일은 동작이 맡는다.
    spear(m, lod, 1.0, 1.9)
    return m


def soldier(kind, lod):
    if kind == 'cavalry':
        return cavalry(lod)
    m = person(lod)
    {'spear': spear, 'halberd': halberd, 'bow': crossbow, 'sword': sword_and_shield}[kind](m, lod)
    return m
