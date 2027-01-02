"""초상화가 아직 없는 장수를 대신할 그림자. 우리 초상화 두 장의 윤곽만 떠서 먹으로 칠한다."""
import os

import bpy
import numpy as np

from textures import noise


def blur(a, r):
    """가로세로로 세 번 고르게 번지게 한다."""
    k = np.ones(2 * r + 1) / (2 * r + 1)
    for _ in range(3):
        for axis in (0, 1):
            pad = [(r, r) if i == axis else (0, 0) for i in range(2)]
            a = np.apply_along_axis(lambda v: np.convolve(v, k, 'valid'), axis, np.pad(a, pad, 'edge'))
    return a


def outline(pixels):
    """종이와 이어진 밝은 곳을 바깥으로 보고, 나머지를 사람으로 본다."""
    paper = np.median(pixels[-40:, :40].reshape(-1, 3), axis=0)
    empty = np.abs(pixels - paper).max(axis=2) < .13
    h, w = empty.shape
    outside = np.zeros_like(empty)
    outside[-1, :] = outside[:, 0] = outside[:, -1] = True
    outside &= empty
    while True:
        grown = outside.copy()
        for axis, step in ((0, 1), (0, -1), (1, 1), (1, -1)):
            grown |= np.roll(outside, step, axis)
        grown &= empty
        grown[0, :] &= outside[0, :] | grown[1, :]
        if (grown == outside).all():
            break
        outside = grown
    figure = blur((~outside).astype(float), 3) > .5
    y, x = np.mgrid[0:h, 0:w]
    return figure & ~((x > w * .86) & (y < h * .14))


def build(portraits, name, source, face):
    """face는 얼굴을 덮어 지울 타원이다 (가운데 가로, 가운데 세로, 반폭, 반높이. 왼쪽 아래가 0)."""
    image = bpy.data.images.load(os.path.join(portraits, source + '.jpg'))
    w, h = image.size
    pixels = np.empty(w * h * 4, np.float32)
    image.pixels.foreach_get(pixels)
    pixels = pixels.reshape(h, w, 4)[:, :, :3]
    figure = outline(pixels).astype(float)
    y, x = np.mgrid[0:h, 0:w] / h
    cloud, grain = noise(h, 1.9, 5), noise(h, .9, 9)
    edge = blur(figure, 1)
    light = pixels.mean(axis=2)
    # 갑옷과 옷의 선만 희미하게 남기고 얼굴은 먹으로 덮는다.
    lines = np.clip((blur(light, 5) - light) * 2.2, -.35, .5)
    hidden = blur((((x - face[0]) / face[2]) ** 2 + ((y - face[1]) / face[3]) ** 2 < 1).astype(float), 5)
    ink = edge * np.clip(.66 + .14 * cloud + lines * (1 - hidden), .30, .97)
    ink *= np.clip((y - .06 - .07 * cloud) / .10, 0, 1)
    paper = np.array([.97, .945, .89]) * (1 - .03 * grain[..., None]) * (1 - .10 * ((x - .5) ** 2 + (y - .5) ** 2)[..., None])
    rgb = paper * (1 - ink[..., None]) + np.array([.15, .17, .20]) * ink[..., None]
    out = bpy.data.images.new(name, w, h)
    out.pixels.foreach_set(np.dstack([rgb, np.ones((h, w))]).astype(np.float32).ravel())
    out.filepath_raw, out.file_format = os.path.join(portraits, name + '.jpg'), 'JPEG'
    out.save(quality=92)
