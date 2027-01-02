"""길목의 거점: 골짜기를 막고 선 관문과 강둑의 항구 (RQ-38, DC-46).

성(city.py)과 같은 단위와 부품을 쓴다. 관문은 앞(-y)과 뒤로 길이 지나가고, 항구는 앞이 물이다.
"""
import math

from castle import CANVAS, DARKWOOD, PLASTER, REDWOOD, STONE, TILE, WALL, scaled
from city import (CLOTH, MUD, ROUGHSTONE, STREET, THATCH, WHITEWALL, YARD, City, Style, boat, cottage, floor, gate, hall, pier, rampart, tower, tree)
from facility import cart, crates, flag

SHORE = 2.60                    # 항구의 가운데에서 강둑까지 (30m ÷ 11.55m)
DEEP = -.19                     # 항구의 마당에서 물까지의 높이


def pass_(seed, far, wall):
    """관문: 골짜기를 가로지르는 성벽이 양쪽 비탈을 타고 오른다."""
    m = City(seed, far)
    s = Style(wall, high=.92, thick=.52, batter=.08)
    m.next()
    floor(m, -1.35, -3.6, 1.35, 3.6, .9 if far else .45, lambda x, y: STREET, .03)
    m.next()
    gate(m, 0, 0, s, 0, 1.42, 2 if seed == 1 else 3, high=1.05)
    for side in (-1, 1):
        # 비탈을 타고 한 단씩 높아지는 성벽과 그 사이의 망루
        steps = ((1.30, 2.75, 0), (2.75, 3.95, .62), (3.95, 5.05, 1.45), (5.05, 5.95, 2.45))
        for x0, x1, z in steps:
            m.next()
            a, b = (side * x0, 0), (side * x1, 0)
            rampart(m, *((a, b) if side > 0 else (b, a)), s, z, foot=1.6 if z else .5)
        m.next()
        tower(m, side * 2.80, 0, 1.02, 1.62, s, 0, 0, 'hall')
        m.next()
        tower(m, side * 4.00, 0, .80, 1.15, s, .95, 0, 'beacon' if side > 0 else 'hall')
        m.next()
        tower(m, side * 6.00, 0, .74, 1.05, s, 2.45, 0, 'hall' if side > 0 else 'beacon')
        # 뒤쪽 마당의 군영
        for x, y, w in ((1.95, 1.15, .95), (1.95, 1.95, .95), (2.05, 2.75, .80)):
            m.next()
            cottage(m, (side * x, y, 0), w, .42, .26, .22, 0, PLASTER)
        if not far:
            flag(m, side * .98, -.95, 1.15, .30), flag(m, side * 1.55, -.62, .95, .24)
            crates(m, side * 1.45, 1.55, 5)
    if not far:
        cart(m, -.55, 2.35, 1.5)
        for x, y in ((-3.1, 2.1), (3.2, 1.6), (-3.3, -1.5), (3.4, -1.9), (-4.4, 1.5), (4.5, 1.3), (-2.9, -2.6), (2.8, -2.9)):
            m.next(), tree(m, x, y, .15 if abs(x) < 3.3 else .55, 1.25, 'pine')
    return m


def port(seed, far, wall, boats=True):
    """항구: 물 쪽이 열린 성채와 부두, 그 앞의 배. 전장에서는 부대의 배가 나루에 닿으므로 매인 배를 뺀다."""
    m = City(seed, far)
    south = wall == WHITEWALL
    s = Style(wall, high=.58, thick=.34, batter=.05, battlement='coping' if south else 'merlon')
    m.next()
    floor(m, -2.75, -2.45, 2.75, 2.45, .9 if far else .5, lambda x, y: STREET if abs(x) < .45 or y < -1.6 else YARD, .03)
    for a, b in (((2.85, -2.25), (2.85, 2.50)), ((2.85, 2.50), (-2.85, 2.50)), ((-2.85, 2.50), (-2.85, -2.25))):
        m.next()
        rampart(m, a, b, s)
    m.next()
    gate(m, 0, 2.52, s, math.pi, .74, 1)
    for x, y, top in ((-2.85, 2.50, 'hall'), (2.85, 2.50, 'hall'), (-2.85, -2.20, 'hall'), (2.85, -2.20, 'beacon')):
        m.next()
        tower(m, x, y, .82, 1.02, s, 0, 0, top)
    m.next()                                # 돌로 쌓은 물가
    m.box((0, -2.62, -.16), (6.1, .44, .44), STONE)
    for x, y0, y1, w in ((-1.75, -2.75, -4.35, .34), (.10, -2.75, -4.85, .40), (1.85, -2.75, -4.20, .34)):
        part = m.part()
        pier(part, x, y0, y1, w)
        m.tag = part.tag
        m.put(part, 0, (0, 0, -.02))
    m.next()
    hall(m, (-1.55, .95, 0), 1.30, .78, .42, .40, TILE, REDWOOD, 0, .24, .16, .034, None, .8)
    for x, y in ((1.55, 1.55), (1.55, .72), (1.55, -.10), (-1.70, -.35)):
        m.next()
        cottage(m, (x, y, 0), 1.25, .52, .32, .28, 0, WHITEWALL if south else DARKWOOD)
    # 싸움배 둘과 작은 배 셋
    for x, y, rz, k in () if not boats else ((-.82, -4.05, math.pi / 2, 2.7), (1.02, -4.25, -math.pi / 2, 2.5), (-2.75, -3.75, 1.45, 1.6), (2.75, -3.70, 1.72, 1.7), (3.9, -4.9, .25, 1.7)):
        part = m.part()
        boat(part, x, y, rz, k)
        m.tag = part.tag
        m.put(part, 0, (0, 0, DEEP))
    if not far:
        for x, y in ((-.95, -1.95), (.75, -2.00), (-2.20, -1.75), (2.15, -1.55), (.72, .35)):
            m.next(), crates(m, x, y, 6)
        cart(m, -.15, -1.10, 1.5), cart(m, .18, .95, 1.6)
        flag(m, -.55, -2.30, .95, .24), flag(m, .78, -2.30, .95, .24), flag(m, -2.35, 1.75, .9), flag(m, -.72, 1.55, .9)
        for x, y in ((-3.55, 1.2), (3.6, .8), (-3.5, 2.9), (3.5, 3.0)):
            m.next(), tree(m, x, y, 0, 1.15, 'willow' if south else 'round')
    return m


# 이름: (만드는 함수, 씨앗, 성벽의 재질). 1은 북쪽과 중원, 2는 서쪽 산과 남쪽 물가에 쓴다.
POSTS = {'pass_1': (pass_, 1, WALL), 'pass_2': (pass_, 2, ROUGHSTONE), 'port_1': (port, 3, WALL), 'port_2': (port, 4, WHITEWALL)}


def build(name, far=False):
    make, seed, wall = POSTS[name]
    return scaled(make(seed, far, wall))


def field(name):
    """전장에 서는 항구"""
    _, seed, wall = POSTS[name]
    return scaled(port(seed, False, wall, False))
