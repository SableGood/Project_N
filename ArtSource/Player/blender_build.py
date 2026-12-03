# 플레이어(우주복) 로우폴리 — 각진 볼록 덩어리(볼록 껍질)들을 모아 만듦. 단위 m, Y 위, 앞 = +Z (Unity), 오른쪽 = +X
import numpy as np, json, sys

MAT = {
    'white': (0.90, 0.91, 0.92), 'light': (0.78, 0.80, 0.82), 'gray': (0.60, 0.62, 0.65),
    'dark': (0.22, 0.24, 0.27), 'gold': (0.86, 0.64, 0.16), 'lens': (0.15, 0.18, 0.22),
}
parts = []   # (group, mat, verts(N,3), faces[list of idx lists])


def hull(points, mat, group='Body'):
    parts.append((group, mat, np.array(points, float), None))


def box(c, s, mat, bevel=0.0, group='Body', rot=None):
    c = np.array(c, float); h = np.array(s, float) / 2
    pts = []
    b = bevel
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                if b <= 0:
                    pts.append([sx * h[0], sy * h[1], sz * h[2]])
                else:   # 모서리를 깎음 (각 꼭짓점을 세 방향으로 들임)
                    pts.append([sx * (h[0] - b), sy * h[1], sz * h[2]])
                    pts.append([sx * h[0], sy * (h[1] - b), sz * h[2]])
                    pts.append([sx * h[0], sy * h[1], sz * (h[2] - b)])
    P = np.array(pts)
    if rot is not None: P = P @ rot.T
    hull(P + c, mat, group)


def ngon(n, r, phase=0.0):
    a = np.arange(n) * 2 * np.pi / n + phase
    return np.stack([np.cos(a) * r, np.sin(a) * r], 1)


def frame(d):
    d = np.array(d, float); d /= np.linalg.norm(d)
    up = np.array([0, 1, 0.]) if abs(d[1]) < 0.9 else np.array([1, 0, 0.])
    u = np.cross(up, d); u /= np.linalg.norm(u)
    v = np.cross(d, u)
    return u, v, d


def tube(p0, p1, r0, r1, mat, n=8, group='Body', sx=1.0, phase=None):
    p0 = np.array(p0, float); p1 = np.array(p1, float)
    u, v, d = frame(p1 - p0)
    ph = np.pi / n if phase is None else phase
    pts = []
    for p, r in ((p0, r0), (p1, r1)):
        for a, b in ngon(n, r, ph):
            pts.append(p + u * a * sx + v * b)
    hull(pts, mat, group)


def taper(y0, y1, s0, s1, mat, cz0=0.0, cz1=None, cx=0.0, bev=0.25, group='Body'):
    # 위아래 단면이 모서리 깎은 사각형인 기둥 (몸통·허벅지·정강이)
    cz1 = cz0 if cz1 is None else cz1
    pts = []
    for y, s, cz in ((y0, s0, cz0), (y1, s1, cz1)):
        w, d = s[0] / 2, s[1] / 2
        bw, bd = w * bev, d * bev
        for x, z in ((w, d - bd), (w - bw, d), (-w + bw, d), (-w, d - bd), (-w, -d + bd), (-w + bw, -d), (w - bw, -d), (w, -d + bd)):
            pts.append([cx + x, y, cz + z])
    hull(pts, mat, group)


def lowsphere(c, r, mat, lat=5, lon=8, sy=1.0, clip=None, group='Body', scale=(1, 1, 1)):
    c = np.array(c, float)
    pts = []
    for i in range(1, lat):
        t = np.pi * i / lat
        for j in range(lon):
            p = 2 * np.pi * (j + 0.5) / lon
            pts.append([np.sin(t) * np.cos(p), np.cos(t) * sy, np.sin(t) * np.sin(p)])
    pts += [[0, sy, 0], [0, -sy, 0]]
    P = np.array(pts) * r * np.array(scale)
    if clip is not None: P = clip(P)
    hull(P + c, mat, group)


# ── 다리 ──
for sx in (-1, 1):
    x = 0.135 * sx
    box([x, 0.08, 0.035], [0.23, 0.16, 0.33], 'white', 0.04)              # 부츠
    box([x, 0.025, 0.035], [0.245, 0.05, 0.345], 'gray', 0.015)            # 밑창
    box([x, 0.16, 0.0], [0.235, 0.04, 0.235], 'gray', 0.012)               # 부츠 테두리
    taper(0.15, 0.47, (0.2, 0.2), (0.22, 0.22), 'white', cx=x)           # 정강이
    for y in (0.4,):
        taper(y - 0.022, y + 0.022, (0.232, 0.232), (0.232, 0.232), 'gray', cx=x)   # 띠
    box([x, 0.5, 0.11], [0.16, 0.15, 0.06], 'gray', 0.04)     # 무릎 패드
    taper(0.47, 0.83, (0.22, 0.22), (0.26, 0.25), 'white', cx=x)           # 허벅지

# ── 골반·몸통 ──
taper(0.78, 0.98, (0.46, 0.28), (0.48, 0.3), 'white')
taper(0.95, 1.01, (0.5, 0.32), (0.5, 0.32), 'gray')                       # 허리띠
box([0.0, 0.92, 0.165], [0.13, 0.08, 0.04], 'light', 0.01)                 # 버클
taper(1.0, 1.4, (0.46, 0.3), (0.56, 0.34), 'white', cz0=0.0, cz1=-0.01)    # 몸통
box([0.0, 1.22, 0.16], [0.44, 0.32, 0.06], 'light', 0.03)                  # 가슴판
box([0.0, 1.22, 0.183], [0.33, 0.22, 0.03], 'white', 0.02)                 # 가슴판 안쪽
for sx in (-1, 1):
    box([0.13 * sx, 1.3, 0.0], [0.05, 0.22, 0.36], 'gray', 0.01)           # 멜빵 (가슴판 옆 → 등)
taper(1.37, 1.44, (0.38, 0.32), (0.34, 0.29), 'gray')                       # 목 고리

# ── 어깨·팔 (A 자세) ──
for sx in (-1, 1):
    sh = np.array([0.31 * sx, 1.33, 0.0])
    el = np.array([0.4 * sx, 1.07, 0.01])
    wr = np.array([0.46 * sx, 0.87, 0.03])
    pad_rot = np.array([[np.cos(-0.35 * sx), -np.sin(-0.35 * sx), 0], [np.sin(-0.35 * sx), np.cos(-0.35 * sx), 0], [0, 0, 1]])
    box(sh + [0.04 * sx, 0.06, 0], [0.27, 0.15, 0.33], 'gray', 0.05, rot=pad_rot)   # 어깨 받이
    tube(sh, el, 0.09, 0.082, 'white')                                       # 위팔
    lowsphere(el, 0.08, 'white', lat=4, lon=8)                               # 팔꿈치
    tube(el, wr, 0.08, 0.072, 'white')                                      # 아래팔
    tube(el + (wr - el) * 0.35, el + (wr - el) * 0.8, 0.1, 0.096, 'gray')  # 팔 보호대
    hd = wr + (wr - el) / np.linalg.norm(wr - el) * 0.08
    box(hd, [0.08, 0.13, 0.11], 'white', 0.02)                                # 장갑
    box(hd + [-0.04 * sx, 0.02, 0.04], [0.04, 0.06, 0.035], 'white', 0.01)   # 엄지
    box(wr + (wr - el) / np.linalg.norm(wr - el) * 0.015, [0.1, 0.035, 0.11], 'gray', 0.01)   # 손목 고리

# ── 헬멧 ──
H = np.array([0.0, 1.58, 0.01])
lowsphere(H, 0.245, 'white', lat=6, lon=10, scale=(1, 0.96, 1.02))
def visor_clip(P):
    P = P.copy(); P[:, 2] = np.maximum(P[:, 2], 0.0); return P
lowsphere(H + [0, -0.005, 0.05], 0.232, 'gold', lat=6, lon=10, clip=visor_clip, scale=(0.93, 0.85, 1.0))   # 금빛 바이저
for sx in (-1, 1):
    tube(H + [0.225 * sx, 0.0, -0.02], H + [0.262 * sx, 0.0, -0.02], 0.07, 0.058, 'gray', n=8)   # 귀 덮개
box(H + [0, 0.225, -0.03], [0.13, 0.04, 0.17], 'light', 0.015)             # 정수리 판

# ── 등짐 (산소 탱크 2개) ──
box([0.0, 1.18, -0.2], [0.42, 0.46, 0.08], 'light', 0.02)                  # 등판
for sx in (-1, 1):
    tx = 0.105 * sx
    tube([tx, 0.96, -0.3], [tx, 1.4, -0.3], 0.105, 0.105, 'white', n=8)  # 탱크
    for y in (1.03, 1.2, 1.34):
        tube([tx, y - 0.022, -0.3], [tx, y + 0.022, -0.3], 0.114, 0.114, 'gray', n=8)   # 띠
    tube([tx, 1.4, -0.3], [tx, 1.45, -0.3], 0.07, 0.035, 'white', n=8)    # 탱크 윗목
    tube([tx, 0.96, -0.3], [tx, 0.89, -0.3], 0.055, 0.075, 'gray', n=8)   # 분사구
    box([tx * 2.1, 1.45, -0.22], [0.07, 0.1, 0.06], 'gray', 0.01)          # 어깨 위 밸브

# ── 오리온 (등 오른쪽에서 솟아 머리 위로 앞을 내다보는 관절 팔 + 카메라 머리) ──
B0 = np.array([0.27, 1.32, -0.26])
B_ = None
J1 = np.array([0.28, 1.82, -0.26])
J2 = np.array([0.26, 2.0, -0.06])
HEAD = np.array([0.23, 1.99, 0.15])
box(B0 + [0, -0.03, 0.03], [0.1, 0.12, 0.1], 'gray', 0.015, group='OrionBase')        # 받침
tube(B0, J1, 0.042, 0.04, 'white', group='OrionArm1')                                   # 아래 마디
tube(J1 + [-0.055, 0, 0], J1 + [0.055, 0, 0], 0.06, 0.06, 'gray', group='OrionArm1')  # 관절 1
tube(J1, J2, 0.038, 0.036, 'white', group='OrionArm2')                                 # 위 마디
tube(J2 + [-0.05, 0, 0], J2 + [0.05, 0, 0], 0.055, 0.055, 'gray', group='OrionArm2')  # 관절 2
box(HEAD + [0, 0.0, 0.0], [0.11, 0.1, 0.2], 'white', 0.025, group='OrionHead')        # 카메라 몸
box(HEAD + [0, 0.07, -0.02], [0.07, 0.04, 0.1], 'light', 0.01, group='OrionHead')     # 위 덮개
tube(HEAD + [0, 0, 0.1], HEAD + [0, 0, 0.125], 0.045, 0.042, 'gray', group='OrionHead')   # 렌즈 테
tube(HEAD + [0, 0, 0.115], HEAD + [0, 0, 0.13], 0.03, 0.03, 'lens', group='OrionHead')    # 렌즈
tube(J2, HEAD + [0, 0, -0.08], 0.03, 0.03, 'gray', group='OrionHead')                # 목


import bpy, bmesh
from mathutils import Vector, Matrix
def B(p): return Vector((-p[0], -p[2], p[1]))   # Unity(x,y,z) → Blender(-x,-z,y): 앞 -Y, 위 Z
for o in list(bpy.data.objects):
    if o.name.startswith(('Player', 'Orion')) or o.name in ('Cube',): bpy.data.objects.remove(o, do_unlink=True)
mats = {}
for k, c in MAT.items():
    m = bpy.data.materials.get('PN_' + k) or bpy.data.materials.new('PN_' + k)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = (c[0] ** 2.2, c[1] ** 2.2, c[2] ** 2.2, 1)
    bsdf.inputs['Roughness'].default_value = 0.25 if k == 'gold' else 0.6
    bsdf.inputs['Metallic'].default_value = 0.8 if k == 'gold' else 0.0
    mats[k] = m
groups = {}
for g, mk, P, _ in parts:
    groups.setdefault(g, []).append((mk, P))
created = {}
for g, items in groups.items():
    bm = bmesh.new()
    mlist = []
    for mk, P in items:
        if mk not in mlist: mlist.append(mk)
        vs = [bm.verts.new(B(p)) for p in P]
        res = bmesh.ops.convex_hull(bm, input=vs)
        geom = res['geom']
        faces = [f for f in geom if isinstance(f, bmesh.types.BMFace)]
        bmesh.ops.dissolve_limit(bm, angle_limit=0.0175, verts=[v for v in geom if isinstance(v, bmesh.types.BMVert)], edges=[e for e in geom if isinstance(e, bmesh.types.BMEdge)])
        for f in bm.faces:
            if f.material_index == 0 and not f.tag:
                f.material_index = mlist.index(mk); f.tag = True
        for v in res.get('geom_unused', []) + res.get('geom_interior', []):
            if isinstance(v, bmesh.types.BMVert) and v.is_valid and not v.link_faces: bm.verts.remove(v)
    name = 'Player' + g if g == 'Body' else g
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    for mk in mlist: me.materials.append(mats[mk])
    for p in me.polygons: p.use_smooth = False
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    created[g] = ob
# 오리온 관절: 받침 → 아래 마디(B) → 위 마디(J1) → 머리(J2), 피벗을 관절에
def set_origin(ob, world):
    d = world - ob.location
    ob.data.transform(Matrix.Translation(-d)); ob.location = world
chain = [('OrionBase', 'PlayerBody', B0), ('OrionArm1', 'OrionBase', B0), ('OrionArm2', 'OrionArm1', J1), ('OrionHead', 'OrionArm2', J2)]
names = {'Body': 'PlayerBody'}
for g, parent, piv in chain:
    ob = created[g]; set_origin(ob, B(piv))
bpy.context.view_layer.update()
for g, parent, piv in chain:
    ob = created[g]; par = bpy.data.objects[parent]
    ob.parent = par; ob.matrix_parent_inverse = par.matrix_world.inverted()
print({k: (len(v.data.vertices), len(v.data.polygons)) for k, v in created.items()})

# 저장: .blend + FBX (Unity: 앞 -Y, 위 Z → Unity 축 변환은 FBX 내보내기 설정으로)
import os
d = r"C:\Users\sabre\Desktop\Project_D\Project_N\ArtSource\Player"
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(d, 'player.blend'), copy=True)
bpy.ops.object.select_all(action='DESELECT')
for o in bpy.data.objects:
    if o.name.startswith(('Player', 'Orion')): o.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(d, 'player.fbx'), use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False)
print('saved')
