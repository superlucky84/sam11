"""모델을 코드로 쌓는 도구. 앞은 +x, 왼쪽은 +y, 위는 +z, 단위는 미터다.

정점마다 뼈 두 개까지의 가중치를, 면마다 재질 번호를 갖는다. 내보낼 때 UV에 적는다.
  uv0 = 무늬 좌표, uv1 = (재질 번호, 첫째 뼈), uv2 = (둘째 뼈, 둘째 뼈의 비율), uv3 = (그늘, 0)
"""
import math

import bpy
import numpy as np
import openvdb
from mathutils import Vector
from mathutils.bvhtree import BVHTree


class Model:
    def __init__(self):
        self.v, self.f, self.mat, self.uv, self.smooth = [], [], [], [], []
        self.bone, self.normals = [], []

    def add(self, verts, faces, mat, uv=None, smooth=False, bone=0, normals=None):
        """bone은 뼈 번호이거나 (뼈1, 뼈2, 뼈2 비율), 또는 정점 좌표를 받아 그 셋을 돌려주는 함수다."""
        base = len(self.v)
        for i, p in enumerate(verts):
            p = tuple(map(float, p))
            self.v.append(p)
            self.bone.append(bone(p) if callable(bone) else bone if isinstance(bone, tuple) else (bone, bone, 0.0))
            self.normals.append(None if normals is None else tuple(normals[i]))
        for face in faces:
            self.f.append([base + i for i in face])
            self.mat.append(mat)
            self.smooth.append(smooth)
            self.uv.extend([uv[i] if uv is not None else (0, 0) for i in face])

    def merge(self, other, scale=1.0, rz=0.0, at=(0, 0, 0)):
        base, c, s = len(self.v), math.cos(rz), math.sin(rz)
        for x, y, z in other.v:
            self.v.append(((x * c - y * s) * scale + at[0], (x * s + y * c) * scale + at[1], z * scale + at[2]))
        self.normals += [None if n is None else (n[0] * c - n[1] * s, n[0] * s + n[1] * c, n[2]) for n in other.normals]
        self.f += [[base + i for i in face] for face in other.f]
        self.mat += other.mat
        self.uv += other.uv
        self.smooth += other.smooth
        self.bone += other.bone

    def box(self, c, d, mat, rz=0.0, taper=0.0, bone=0):
        x, y, z = (k / 2 for k in d)
        t, cr, sr = 1 - taper, math.cos(rz), math.sin(rz)
        p = [(-x, -y, -z), (x, -y, -z), (x, y, -z), (-x, y, -z),
             (-x * t, -y * t, z), (x * t, -y * t, z), (x * t, y * t, z), (-x * t, y * t, z)]
        p = [(c[0] + a * cr - b * sr, c[1] + a * sr + b * cr, c[2] + e) for a, b, e in p]
        self.add(p, [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], mat, bone=bone)

    def tube(self, a, b, r1, r2, mat, n=10, cap=True, bone=0):
        a, b = Vector(a), Vector(b)
        q = (b - a).to_track_quat('Z', 'Y')
        p = [c + q @ Vector((r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), 0))
             for c, r in ((a, r1), (b, r2)) for i in range(n)]
        self.add(p, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)], mat, smooth=n > 4, bone=bone)
        if cap:
            self.add(p, [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))], mat, bone=bone)

    def ball(self, c, r, mat, n=12, k=8, z0=-1.0, z1=1.0, bone=0):
        t0, t1 = math.asin(z0), math.asin(z1)
        r = r if hasattr(r, '__len__') else (r, r, r)
        p = [(c[0] + r[0] * math.cos(t) * math.cos(a), c[1] + r[1] * math.cos(t) * math.sin(a), c[2] + r[2] * math.sin(t))
             for t in np.linspace(t0, t1, k + 1) for a in np.arange(n) * 2 * math.pi / n]
        self.add(p, [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i)
                     for j in range(k) for i in range(n)], mat, smooth=True, bone=bone)

    def sheet(self, rows, mat, uv=None, bone=0):
        """점을 행과 열로 늘어놓은 곡면"""
        n = len(rows[0])
        p = [q for row in rows for q in row]
        self.add(p, [(j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i)
                     for j in range(len(rows) - 1) for i in range(n - 1)], mat, uv, True, bone)

    def triangles(self):
        return sum(len(f) - 2 for f in self.f)


def smooth_min(a, b, k):
    h = np.clip(.5 + .5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)


class Clay:
    """캡슐과 타원체를 부드럽게 이어 붙여 몸을 빚는다."""

    def __init__(self, lo, hi, step):
        self.lo, self.step, self.d = np.array(lo, float), step, None
        axes = [np.arange(a, b, step) for a, b in zip(lo, hi)]
        self.p = np.stack(np.meshgrid(*axes, indexing='ij'), -1)

    def _union(self, d, k):
        self.d = d if self.d is None else smooth_min(self.d, d, k)

    def capsule(self, a, b, r1, r2, k=.04, flat=1.0):
        """flat이 1보다 크면 좌우로 넓다."""
        a, b = np.array(a, float), np.array(b, float)
        p, ab = self.p - a, b - a
        t = np.clip((p @ ab) / (ab @ ab), 0, 1)
        d = p - t[..., None] * ab
        d[..., 1] /= flat
        self._union(np.linalg.norm(d, axis=-1) - (r1 + (r2 - r1) * t), k)

    def ellipsoid(self, c, r, k=.05):
        r = np.array(r, float)
        self._union((np.linalg.norm((self.p - np.array(c)) / r, axis=-1) - 1) * r.min(), k)

    def into(self, model, mat, triangles, bone):
        grid = openvdb.FloatGrid(1.0)
        grid.copyFromArray(np.clip(self.d / self.step, -3, 3).astype(np.float32))
        points, quads = grid.convertToQuads(isovalue=0.0)
        mesh = bpy.data.meshes.new('clay')
        mesh.from_pydata((points * self.step + self.lo).tolist(), [], quads.tolist())
        obj = bpy.data.objects.new('clay', mesh)
        bpy.context.scene.collection.objects.link(obj)
        mod = obj.modifiers.new('less', 'DECIMATE')
        mod.ratio = min(1.0, triangles / (2 * len(quads)))
        done = obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        verts = [tuple(v.co) for v in done.vertices]
        faces = [tuple(p.vertices) for p in done.polygons]
        # 면의 앞뒤가 뒤집혀 있으면 바로잡는다.
        volume = sum(Vector(verts[f[0]]).dot(Vector(verts[f[1]]).cross(Vector(verts[f[2]]))) for f in faces)
        if volume < 0:
            faces = [f[::-1] for f in faces]
        model.add(verts, faces, mat, smooth=True, bone=bone)
        bpy.data.objects.remove(obj)


def shade(model, rays=28, reach=1.2, ground=True):
    """정점마다 하늘이 얼마나 트였는지 재서 구석을 어둡게 한다."""
    rng = np.random.default_rng(5)
    dirs = rng.normal(size=(rays, 3))
    dirs /= np.linalg.norm(dirs, axis=1)[:, None]
    dirs = [Vector(d) for d in dirs]
    tree = BVHTree.FromPolygons(model.v, model.f)
    mesh = bpy.data.meshes.new('ao')
    mesh.from_pydata(model.v, [], model.f)
    result = []
    for co, vn in zip(model.v, mesh.vertex_normals):
        n, co = vn.vector, Vector(co)
        start, open_, total = co + n * (.01 * reach), 0.0, 0.0
        for d in dirs:
            w = d.dot(n)
            d = d if w > 0 else -d
            w = abs(w)
            total += w
            if ground and d.z < 0 and start.z + d.z * reach < 0:
                open_ += w * .35
                continue
            hit = tree.ray_cast(start, d, reach)
            open_ += w * (1 if hit[0] is None else hit[3] / reach * .6)
        result.append(open_ / max(total, 1e-6))
    return result


def export(name, model, folder, ao=None):
    """Unity에서 앞이 +z, 위가 +y가 되도록 돌려 FBX로 내보낸다."""
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    mesh = bpy.data.meshes.new(name)
    # Unity에서 앞이 +z, 오른쪽이 +x가 되게 돌려서 내보낸다.
    mesh.from_pydata([(-y, x, z) for x, y, z in model.v], [], model.f)
    mesh.polygons.foreach_set('use_smooth', model.smooth)
    corner = np.empty(len(mesh.loops), np.int32)
    mesh.loops.foreach_get('vertex_index', corner)
    sizes = [len(f) for f in model.f]
    mats = np.repeat(np.array(model.mat, np.float32), sizes)
    bones = np.array(model.bone, np.float32)[corner]
    light = np.ones(len(model.v), np.float32) if ao is None else np.array(ao, np.float32)
    layers = (np.array(model.uv, np.float32), np.stack([mats, bones[:, 0]], 1), bones[:, 1:3],
              np.stack([light[corner], np.zeros(len(corner), np.float32)], 1))
    for i, data in enumerate(layers):
        mesh.uv_layers.new(name=f'uv{i}').data.foreach_set('uv', data.astype(np.float32).ravel())
    if any(n is not None for n in model.normals):
        auto = [tuple(c.vector) for c in mesh.corner_normals]
        mesh.normals_split_custom_set([
            auto[i] if model.normals[k] is None else (-model.normals[k][1], model.normals[k][0], model.normals[k][2])
            for i, k in enumerate(corner)])
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    bpy.ops.export_scene.fbx(
        filepath=f'{folder}/{name}.fbx', object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
        apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, mesh_smooth_type='OFF',
        use_mesh_modifiers=False, bake_anim=False, add_leaf_bones=False)
    print(f'MODEL {name} {model.triangles()}')
