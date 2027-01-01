"""땅과 잎에 쓰는 무늬. 모두 수식으로 그리며 이어 붙여도 경계가 보이지 않는다."""
import math
import os

import bpy
import numpy as np


def noise(size, slope, seed, low=1):
    """주파수마다 세기를 정해 만든 무늬. slope가 클수록 덩어리가 크다. 값은 0~1에 고르게 퍼진다."""
    rng = np.random.default_rng(seed)
    f = np.hypot(*np.meshgrid(np.fft.fftfreq(size) * size, np.fft.fftfreq(size) * size))
    power = np.where(f < low, 0, 1 / np.maximum(f, 1) ** slope)
    n = np.fft.ifft2(power * np.exp(2j * math.pi * rng.random((size, size)))).real
    rank = np.empty(size * size)
    rank[np.argsort(n.ravel())] = np.linspace(0, 1, size * size)
    return rank.reshape(size, size)


def save(path, rgba):
    h, w, _ = rgba.shape
    image = bpy.data.images.new('t', w, h, alpha=True)
    image.alpha_mode = 'CHANNEL_PACKED'
    image.colorspace_settings.name = 'Non-Color'
    image.pixels.foreach_set(np.clip(rgba, 0, 1).astype(np.float32).ravel())
    image.filepath_raw, image.file_format = path, 'PNG'
    image.save()


def leaves(size, count, length, width, seed, needles):
    """알파에 잎 모양을, 빨강에 잎마다 다른 밝기를 그린다."""
    rng = np.random.default_rng(seed)
    y, x = np.mgrid[0:size, 0:size] / size - .5
    tone, alpha = np.full((size, size), .5), np.zeros((size, size))
    for i in range(count):
        a = rng.uniform(0, 2 * math.pi)
        r = rng.uniform(0, .30) if needles else .33 * math.sqrt(rng.random())
        t = rng.uniform(0, 2 * math.pi)
        cx, cy = r * math.cos(t), r * math.sin(t)
        if needles:
            a = t + rng.normal() * .6
        u = (x - cx) * math.cos(a) + (y - cy) * math.sin(a)
        v = -(x - cx) * math.sin(a) + (y - cy) * math.cos(a)
        k = np.clip(1 - (u / length) ** 2, 0, 1)
        cover = np.clip((width * k - np.abs(v)) * size * .8 + .5, 0, 1) * (np.abs(u) < length)
        shade = rng.uniform(.30, 1.0) * (1 - .22 * np.exp(-(v / (width * .18)) ** 2))
        tone = tone * (1 - cover) + shade * cover
        alpha = np.maximum(alpha, cover)
    return np.stack([tone, tone, tone, alpha], -1)


def build(folder):
    os.makedirs(folder, exist_ok=True)
    n = 512
    big, fine, grain = noise(n, 2.1, 1), noise(n, 1.35, 2, 3), noise(n, .8, 4, 8)
    ridge = 1 - np.abs(noise(n, 2.2, 3, 2) * 2 - 1)
    save(os.path.join(folder, 'noise.png'), np.stack([big, fine, ridge, grain], -1))
    h = (fine * .7 + grain * .3) * 9
    dx, dy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / 2
    z = 1 / np.sqrt(dx * dx + dy * dy + 1)
    save(os.path.join(folder, 'bumps.png'), np.stack([.5 - dx * z / 2, .5 - dy * z / 2, z, np.ones_like(z)], -1))
    save(os.path.join(folder, 'leaves.png'), np.concatenate([leaves(n // 2, 190, .17, .0075, 1, True), leaves(n // 2, 46, .115, .040, 2, False)], 1))
