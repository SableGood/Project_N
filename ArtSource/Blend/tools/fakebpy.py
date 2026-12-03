# v042 블렌더 없이 사용자 생성 스크립트(en06_*_blender.py)를 그대로 돌리기 위한 아주 작은 bpy·bmesh·mathutils 대역
#  - 스크립트가 쓰는 것만: 상자·원뿔(원기둥) 만들기, 늘이기, 돌리기·옮기기, 모서리 깎기(bevel, 볼록 도형만), 면 법선 맞추기, 빈 오브젝트·부모, 재질(Principled BSDF 값)
#  - bevel은 볼록 도형에서 '깎는 모서리마다 양쪽 면을 offset만큼 안으로 줄인 점들의 볼록 껍질'로 만듦 (segments=1과 같음)
#  - 원뿔 꼭짓점 시작 각도는 블렌더와 같게 (x = r·sin φ, y = r·cos φ)
import math, sys, types
import numpy as np
from scipy.spatial import ConvexHull

# ── mathutils ──
class Vector:
    def __init__(self, v=(0.0, 0.0, 0.0)):
        self.v = np.array([float(x) for x in v][:3])
    x = property(lambda s: s.v[0]); y = property(lambda s: s.v[1]); z = property(lambda s: s.v[2])
    def __sub__(s, o): return Vector(s.v - (o.v if isinstance(o, Vector) else np.array(o)))
    def __add__(s, o): return Vector(s.v + (o.v if isinstance(o, Vector) else np.array(o)))
    def __getitem__(s, i): return s.v[i]
    def __iter__(s): return iter(s.v)
    def to_track_quat(s, *a): return Euler((0, 0, 0))
class Matrix:
    def __init__(s, m): s.m = np.array(m, float)
    def to_4x4(s):
        if s.m.shape == (4, 4): return s
        m = np.eye(4); m[:3, :3] = s.m; return Matrix(m)
class Euler:
    def __init__(s, a=(0, 0, 0), order="XYZ"): s.a = [float(x) for x in a]
    def to_matrix(s):
        x, y, z = s.a
        Rx = np.array([[1, 0, 0], [0, math.cos(x), -math.sin(x)], [0, math.sin(x), math.cos(x)]])
        Ry = np.array([[math.cos(y), 0, math.sin(y)], [0, 1, 0], [-math.sin(y), 0, math.cos(y)]])
        Rz = np.array([[math.cos(z), -math.sin(z), 0], [math.sin(z), math.cos(z), 0], [0, 0, 1]])
        return Matrix(Rz @ Ry @ Rx)
    def to_euler(s): return s

# ── bmesh ──
class BMVert:
    def __init__(s, co): s.co = Vector(co)
class BMFace:
    def __init__(s, verts): s.verts = list(verts); s.smooth = False
class BMEdge:
    def __init__(s, a, b): s.verts = (a, b)
class _List(list):
    def __init__(s, maker): super().__init__(); s.maker = maker
    def new(s, *a):
        o = s.maker(*a); s.append(o); return o
class BMesh:
    def __init__(s):
        s.verts = _List(lambda co: BMVert(co))
        s.faces = _List(lambda vs: BMFace(vs))
    @property
    def edges(s):
        seen = {}
        for f in s.faces:
            n = len(f.verts)
            for i in range(n):
                a, b = f.verts[i], f.verts[(i + 1) % n]
                k = (min(id(a), id(b)), max(id(a), id(b)))
                if k not in seen: seen[k] = BMEdge(a, b)
        return list(seen.values())
    def to_mesh(s, mesh):
        idx = {id(v): i for i, v in enumerate(s.verts)}
        mesh.verts = [v.co.v.copy() for v in s.verts]
        mesh.faces = [[idx[id(v)] for v in f.verts] for f in s.faces]
    def free(s): pass

def _create_cube(bm, size=1.0):
    h = size * 0.5
    P = [bm.verts.new((sx * h, sy * h, sz * h)) for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
    q = lambda a, b, c, d: bm.faces.new([P[a], P[b], P[c], P[d]])
    # 인덱스: (sx,sy,sz) → 4*ix + 2*iy + iz
    q(0, 1, 3, 2); q(4, 6, 7, 5); q(0, 4, 5, 1); q(2, 3, 7, 6); q(0, 2, 6, 4); q(1, 5, 7, 3)
    _orient(bm)
def _create_cone(bm, cap_ends=True, cap_tris=False, segments=8, radius1=1.0, radius2=1.0, depth=1.0):
    h = depth * 0.5
    ph = [2 * math.pi * i / segments for i in range(segments)]
    B = [bm.verts.new((radius1 * math.sin(p), radius1 * math.cos(p), -h)) for p in ph]
    T = [bm.verts.new((radius2 * math.sin(p), radius2 * math.cos(p), h)) for p in ph]
    for i in range(segments):
        j = (i + 1) % segments
        bm.faces.new([B[i], B[j], T[j], T[i]])
    if cap_ends:
        bm.faces.new(list(reversed(B))); bm.faces.new(list(T))
    _orient(bm)
def _scale(bm, vec=(1, 1, 1), verts=None):
    for v in (verts if verts is not None else bm.verts): v.co = Vector(v.co.v * np.array(vec, float))
def _transform(bm, matrix=None, verts=None):
    M = matrix.m if isinstance(matrix, Matrix) else np.array(matrix)
    for v in (verts if verts is not None else bm.verts): v.co = Vector(M[:3, :3] @ v.co.v + M[:3, 3])
def _newell(pts):
    n = np.zeros(3)
    for i in range(len(pts)):
        a, b = pts[i], pts[(i + 1) % len(pts)]
        n += np.array([(a[1] - b[1]) * (a[2] + b[2]), (a[2] - b[2]) * (a[0] + b[0]), (a[0] - b[0]) * (a[1] + b[1])])
    l = np.linalg.norm(n)
    return n / l if l > 1e-12 else n
def _orient(bm, faces=None):
    # 닫힌 도형: 부호 있는 부피가 음수면 모두 뒤집음
    vol = 0.0
    for f in bm.faces:
        p = [v.co.v for v in f.verts]
        for i in range(1, len(p) - 1): vol += np.dot(p[0], np.cross(p[i], p[i + 1]))
    if vol < 0:
        for f in bm.faces: f.verts.reverse()
def _bevel(bm, geom=None, offset=0.0, segments=1, affect="EDGES", clamp_overlap=True):
    if offset <= 0 or not geom: return
    bev = set()
    for e in geom:
        a, b = e.verts; bev.add((min(id(a), id(b)), max(id(a), id(b))))
    pts = []
    for f in bm.faces:
        P = [v.co.v for v in f.verts]; n = len(P); N = _newell(P)
        for i in range(n):
            vp, v, vn = P[i - 1], P[i], P[(i + 1) % n]
            ep = (min(id(f.verts[i - 1]), id(f.verts[i])), max(id(f.verts[i - 1]), id(f.verts[i])))
            en = (min(id(f.verts[i]), id(f.verts[(i + 1) % n])), max(id(f.verts[i]), id(f.verts[(i + 1) % n])))
            a = offset if ep in bev else 0.0   # 앞 모서리 쪽 안으로
            b = offset if en in bev else 0.0   # 뒤 모서리 쪽 안으로
            t1 = vp - v; t1 /= np.linalg.norm(t1); t2 = vn - v; t2 /= np.linalg.norm(t2)
            n1 = np.cross(N, -t1); n1 /= np.linalg.norm(n1)    # 앞 모서리(v←vp)의 안쪽 법선
            n2 = np.cross(N, t2); n2 /= np.linalg.norm(n2)     # 뒤 모서리(v→vn)의 안쪽 법선
            if np.dot(n1, (vn - v)) < 0: n1 = -n1
            if np.dot(n2, (vp - v)) < 0: n2 = -n2
            d21, d12 = np.dot(t2, n1), np.dot(t1, n2)
            p = v.copy()
            if a > 0 and abs(d21) > 1e-9: p = p + t2 * (a / d21)
            if b > 0 and abs(d12) > 1e-9: p = p + t1 * (b / d12)
            pts.append(p)
    pts = np.array(pts)
    hull = ConvexHull(pts)
    c = pts.mean(0)
    bm.verts.clear(); bm.faces.clear()
    V = [bm.verts.new(p) for p in pts]
    for s, eq in zip(hull.simplices, hull.equations):
        a, b, cc = s
        if np.dot(np.cross(pts[b] - pts[a], pts[cc] - pts[a]), eq[:3]) < 0: b, cc = cc, b
        bm.faces.new([V[a], V[b], V[cc]])
def _recalc(bm, faces=None): _orient(bm)

bmesh_mod = types.ModuleType("bmesh")
bmesh_mod.new = BMesh
bmesh_mod.types = types.SimpleNamespace(BMesh=BMesh)
bmesh_mod.ops = types.SimpleNamespace(create_cube=_create_cube, create_cone=_create_cone, scale=_scale, transform=_transform,
                                      bevel=_bevel, recalc_face_normals=_recalc)

# ── bpy ──
class _Input:
    def __init__(s, v): s.default_value = v
class _Inputs(dict):
    def get(s, k, d=None): return dict.get(s, k, d)
class _Node:
    def __init__(s):
        s.type = "BSDF_PRINCIPLED"
        s.inputs = _Inputs({"Base Color": _Input((0.8, 0.8, 0.8, 1)), "Metallic": _Input(0.0), "Roughness": _Input(0.5),
                            "Emission Color": _Input((0, 0, 0, 1)), "Emission Strength": _Input(0.0)})
        s.outputs = {"BSDF": None}
class _Nodes(list):
    def get(s, k): return s[0] if (k == "Principled BSDF" and s) else None
    def new(s, t): n = _Node(); s.append(n); return n
class _NodeTree:
    def __init__(s): s.nodes = _Nodes([_Node()]); s.links = types.SimpleNamespace(new=lambda *a: None)
class Material:
    def __init__(s, name): s.name = name; s.use_nodes = False; s.node_tree = _NodeTree()
class Mesh:
    def __init__(s, name): s.name = name; s.verts = []; s.faces = []; s.materials = []
class Obj:
    def __init__(s, name, data):
        s.name = name; s.data = data; s.location = Vector(); s.parent = None; s.scale = (1.0, 1.0, 1.0)
        s.empty_display_type = ""; s.empty_display_size = 1.0; s.rotation_euler = Euler()
    def world_offset(s):
        o = np.array(s.location.v); p = s.parent
        while p is not None: o = o + p.location.v; p = p.parent
        return o
class _Store(dict):
    def __init__(s, maker): super().__init__(); s.maker = maker
    def new(s, name, *a):
        o = s.maker(name, *a); s[name] = o; return o
    def remove(s, o, do_unlink=True): s.pop(o.name, None)
class Collection:
    def __init__(s, name): s.name = name; s.objects = _ColObjs()
class _ColObjs(list):
    def link(s, o): s.append(o)

def make_bpy():
    bpy = types.ModuleType("bpy")
    data = types.SimpleNamespace()
    data.collections = _Store(lambda n: Collection(n))
    data.materials = _Store(lambda n: Material(n))
    data.meshes = _Store(lambda n: Mesh(n))
    data.objects = _Store(lambda n, d=None: Obj(n, d))
    data.lights = _Store(lambda n, type=None: types.SimpleNamespace(name=n, energy=0, size=0))
    bpy.data = data
    scene_col = types.SimpleNamespace(children=types.SimpleNamespace(link=lambda c: None))
    bpy.context = types.SimpleNamespace(scene=types.SimpleNamespace(collection=scene_col))
    bpy.ops = types.SimpleNamespace(object=types.SimpleNamespace(select_all=lambda **k: None),
                                    export_scene=types.SimpleNamespace(gltf=lambda **k: None))
    return bpy

def install():
    bpy = make_bpy()
    mu = types.ModuleType("mathutils"); mu.Vector = Vector; mu.Euler = Euler; mu.Matrix = Matrix
    sys.modules["bpy"] = bpy; sys.modules["bmesh"] = bmesh_mod; sys.modules["mathutils"] = mu
    return bpy
