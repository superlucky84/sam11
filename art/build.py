"""모든 모델과 깃발 글자를 만든다. art/build.sh로 실행한다."""
import json
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import castle
import city
import engine
import facility
import nature
import post
import ship
import silhouette
import soldier
import textures
import works
from mesh import export, shade

OUT = os.path.join(HERE, '..', 'unity', 'Assets', 'Art', 'Resources')
MODELS = os.path.join(OUT, 'Models')
only = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []


def want(name):
    return not only or any(name.startswith(k) for k in only)


def banners(chars, font_path):
    """깃발 글자를 흰 글씨, 검은 바탕 그림으로 그린다."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    font = bpy.data.fonts.load(font_path)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.light, scene.display.shading.color_type = 'FLAT', 'SINGLE'
    scene.display.shading.single_color = (1, 1, 1)
    scene.display.shading.background_type, scene.display.shading.background_color = 'VIEWPORT', (0, 0, 0)
    scene.view_settings.view_transform = 'Standard'
    scene.render.resolution_x, scene.render.resolution_y = 256, 256
    scene.render.image_settings.color_mode = 'BW'
    cam = bpy.data.cameras.new('cam')
    cam.type, cam.ortho_scale = 'ORTHO', 1.15
    scene.camera = bpy.data.objects.new('cam', cam)
    scene.collection.objects.link(scene.camera)
    for name, char in chars.items():
        curve = bpy.data.curves.new(name, 'FONT')
        curve.font, curve.body, curve.offset = font, char, .008
        obj = bpy.data.objects.new(name, curve)
        scene.collection.objects.link(obj)
        bpy.context.view_layer.update()
        box = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
        scene.camera.location = (sum(p.x for p in box) / 8, sum(p.y for p in box) / 8, 5)
        scene.render.filepath = os.path.join(OUT, 'Banners', f'{name}.png')
        bpy.ops.render.render(write_still=True)
        bpy.data.objects.remove(obj)


os.makedirs(MODELS, exist_ok=True)
if want('textures'):
    textures.build(os.path.join(OUT, 'Textures'))
bpy.ops.wm.read_factory_settings(use_empty=True)
for kind in ('spear', 'halberd', 'bow', 'sword', 'cavalry'):
    for lod in range(3):
        name = f'{kind}_{lod}'
        if want(name):
            m = soldier.soldier(kind, lod)
            export(name, m, MODELS, shade(m, 24, .5, False))
if want('rig'):
    with open(os.path.join(OUT, 'rig.json'), 'w', encoding='utf8') as f:
        json.dump(soldier.RIG, f, indent=1)
for name, make, reach in (('tent', castle.tent, 2.0), ('palisade', castle.palisade, 1.0), ('banner', nature.banner, 1.0)):
    if want(name):
        m = make()
        export(name, m, MODELS, shade(m, 32, reach))
for name in city.CITIES:
    for suffix, far in (('', False), ('_far', True)):
        if want(f'city_{name}{suffix}'):
            m = city.build(name, far)
            export(f'city_{name}{suffix}', m, MODELS, shade(m, 12 if far else 26, 6.0))
for style in city.STYLES:
    if want(f'out_{style}'):
        m = city.build_out(style)
        export(f'out_{style}', m, MODELS, shade(m, 20, 5.0))
for name in facility.SITES:
    if want(f'site_{name}'):
        m = facility.build(name)
        export(f'site_{name}', m, MODELS, shade(m, 26, 4.0))
for name in post.POSTS:
    for suffix, far in (('', False), ('_far', True)):
        if want(f'post_{name}{suffix}'):
            m = post.build(name, far)
            export(f'post_{name}{suffix}', m, MODELS, shade(m, 12 if far else 26, 5.0))
for name in ('port_1', 'port_2'):
    if want(f'post_{name}_field'):
        m = post.field(name)
        export(f'post_{name}_field', m, MODELS, shade(m, 26, 5.0))
for suffix, far in (('', False), ('_far', True)):
    if want(f'ship{suffix}'):
        m = ship.build(far)
        export(f'ship{suffix}', m, MODELS, shade(m, 12 if far else 26, 2.5))
for name, make in works.WORKS.items():
    if want(f'work_{name}'):
        m = make()
        export(f'work_{name}', m, MODELS, shade(m, 26, 3.0))
for name, make in engine.ENGINES.items():
    if want(f'engine_{name}'):
        m = make()
        export(f'engine_{name}', m, MODELS, shade(m, 26, 2.0, name.endswith(('ram', 'belfry'))))
for kind, make in (('pine', nature.pine), ('broad', nature.broad)):
    for seed in range(3):
        for lod in range(3):
            if want(f'{kind}{seed}_{lod}'):
                export(f'{kind}{seed}_{lod}', make(seed, lod), MODELS)
for seed in range(3):
    if want(f'grass{seed}'):
        export(f'grass{seed}', nature.grass(seed), MODELS)
    if want(f'rock{seed}'):
        m = nature.rock(seed)
        export(f'rock{seed}', m, MODELS, shade(m, 24, 1.0))
font = os.environ.get('SAM11_HAN_FONT')
if want('banners') and font:
    with open(os.path.join(HERE, '..', 'unity', 'Assets', 'StreamingAssets', 'Data', 'world-196.json'), encoding='utf8') as f:
        banners({f['id']: f['hanja'] for f in json.load(f)['factions']}, font)
if want('portraits'):
    for name, source, face in (('general', 'gao_shun', (.495, .605, .13, .17)), ('scholar', 'chen_deng', (.49, .575, .15, .165))):
        silhouette.build(os.path.join(OUT, 'Portraits'), name, source, face)
