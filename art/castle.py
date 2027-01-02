"""군영, 그리고 성과 함께 쓰는 재질 번호. 길이 단위를 SCALE배 해서 미터로 맞춘다."""
import random

from mesh import Model

WALL, TILE, RIDGE, REDWOOD, PLASTER, DARKWOOD, GOLDTILE, STONE, CANVAS = range(9)
SCALE = 3.5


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
