# v2 플레이어 로우폴리 — 단면을 이어 붙인(로프트) 다각형 팔다리·몸통, 열린 헬멧 + 들어앉은 바이저
# 좌표는 Unity 기준으로 적고(오른쪽 +X, 위 +Y, 앞 +Z) 꼭짓점 만들 때 블렌더(앞 -Y, 위 Z)로 바꿈
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

OUT = r"C:\Users\sabre\Desktop\Project_D\Project_N\ArtSource\Player"
MAT = {'white': (0.90, 0.91, 0.92), 'light': (0.80, 0.81, 0.83), 'gray': (0.62, 0.64, 0.67),
       'dark': (0.22, 0.24, 0.27), 'gold': (0.95, 0.70, 0.26), 'lens': (0.12, 0.15, 0.2),
       # 질감 재질 (색은 텍스처가 냄 → 흰색)
       'fabric': (1, 1, 1), 'silicone': (1, 1, 1), 'shell': (1, 1, 1), 'band': (1, 1, 1), 'plate': (1, 1, 1)}
TEX = {'fabric': 'spacesuit_fabric_white_64x64', 'silicone': 'spacesuit_silicone_white_64x64', 'shell': 'spacesuit_metal_white_64x64',
       'band': 'spacesuit_fabric_lightgrey_64x64', 'plate': 'spacesuit_metal_lightgrey_64x64'}
TILE = 0.5   # 텍스처 한 장 = 0.5m (64px → 1px ≈ 8mm)
# 부품 이름 → 질감 재질
REMAP = {'P_leg': 'fabric', 'P_torso': 'fabric', 'P_arm': 'fabric', 'P_deltoid': 'fabric',
         'P_boot': 'silicone', 'P_hand': 'silicone',
         'P_helmet': 'shell', 'P_pack': 'shell', 'P_tank': 'shell', 'P_chest': 'shell', 'P_chestplate': 'shell', 'O_cam': 'shell', 'O_seg1': 'shell', 'O_seg2': 'shell',
         'P_ankleband': 'band', 'P_shinband': 'band', 'P_thighband': 'band', 'P_belt': 'band', 'P_bracer': 'band', 'P_cuff': 'band', 'P_collar': 'band', 'P_tankband': 'band',
         'P_sole': 'plate', 'P_knee': 'plate', 'P_shoulder': 'plate', 'P_strap': 'plate', 'P_packbase': 'plate', 'P_packside': 'plate', 'P_buckle': 'plate',
         'P_visorrim': 'plate', 'O_base': 'plate', 'O_j1': 'plate', 'O_j2': 'plate', 'O_neck': 'plate', 'O_lensring': 'plate', 'O_camtop': 'plate'}


def B(p): return Vector((-p[0], -p[2], p[1]))
def U(*a): return Vector(a)


for o in list(bpy.data.objects):
    if o.name.startswith(('Player', 'Orion', 'P_')) or o.name == 'Cube': bpy.data.objects.remove(o, do_unlink=True)
for m in list(bpy.data.meshes):
    if m.users == 0: bpy.data.meshes.remove(m)
mats = {}
for k, c in MAT.items():
    m = bpy.data.materials.get('PN_' + k) or bpy.data.materials.new('PN_' + k)
    m.use_nodes = True
    b = m.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (c[0] ** 2.2, c[1] ** 2.2, c[2] ** 2.2, 1)
    b.inputs['Roughness'].default_value = 0.22 if k == 'gold' else 0.62
    b.inputs['Metallic'].default_value = 0.75 if k == 'gold' else 0.0
    if k in TEX:
        nt = m.node_tree
        img = bpy.data.images.load(os.path.join(OUT, 'tex', TEX[k] + '.png'), check_existing=True)
        tn = nt.nodes.get('SuitTex') or nt.nodes.new('ShaderNodeTexImage')
        tn.name = 'SuitTex'; tn.image = img; tn.interpolation = 'Closest'
        nt.links.new(tn.outputs['Color'], b.inputs['Base Color'])
        b.inputs['Roughness'].default_value = 0.4 if k in ('shell', 'plate') else 0.75
    mats[k] = m

objs = {}   # group -> [objects]


def finish(bm, mat, group='Body', name='P_part'):
    mat = REMAP.get(name, mat)
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me); bm.free()
    me.materials.append(mats[mat])
    for p in me.polygons: p.use_smooth = False
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    objs.setdefault(group, []).append(ob)
    return ob


def frame_at(t, ref=None):
    t = t.normalized()
    ref = ref or U(1, 0, 0)
    if abs(t.dot(ref)) > 0.95: ref = U(0, 0, 1)
    u = (ref - t * t.dot(ref)).normalized()
    v = t.cross(u)
    return u, v


def loft(sections, mat, n=6, group='Body', caps=True, ref=None, phase=None, name='P_loft'):
    """sections: [(center(U), rx, ry)] — 단면을 이어 붙임. rx는 ref 쪽(기본 X), ry는 그에 수직"""
    bm = bmesh.new()
    rings = []
    ph = math.pi / n if phase is None else phase
    for i, (c, rx, ry) in enumerate(sections):
        a = sections[max(0, i - 1)][0]; b = sections[min(len(sections) - 1, i + 1)][0]
        u, v = frame_at(b - a, ref)
        ring = []
        for k in range(n):
            ang = ph + 2 * math.pi * k / n
            ring.append(bm.verts.new(B(c + u * (math.cos(ang) * rx) + v * (math.sin(ang) * ry))))
        rings.append(ring)
    for r0, r1 in zip(rings, rings[1:]):
        for k in range(n):
            bm.faces.new((r0[k], r0[(k + 1) % n], r1[(k + 1) % n], r1[k]))
    if caps:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return finish(bm, mat, group, name)


def bbox(c, s, mat, bevel=0.0, group='Body', rot=None, name='P_box'):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        p = U(v.co.x * s[0], v.co.y * s[1], v.co.z * s[2])
        if rot is not None: p = rot @ p
        v.co = B(c + p)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect='EDGES', profile=0.5)
    return finish(bm, mat, group, name)


def seg_points(pts, t):
    """폴리라인 위 t(0~1) 지점"""
    L = [0.0]
    for a, b in zip(pts, pts[1:]): L.append(L[-1] + (b - a).length)
    d = t * L[-1]
    for i in range(len(pts) - 1):
        if d <= L[i + 1] or i == len(pts) - 2:
            f = (d - L[i]) / max(1e-6, L[i + 1] - L[i])
            return pts[i].lerp(pts[i + 1], f)


def limb(path, radii, mat, n=6, group='Body', ref=None, flat=1.0, name='P_limb'):
    """path 폴리라인을 따라 radii [(t, r)] 단면 (flat < 1이면 앞뒤로 납작)"""
    secs = [(seg_points(path, t), r, r * flat) for t, r in radii]
    return loft(secs, mat, n, group, ref=ref, name=name)


# ═════ 다리 ═════
for sx in (-1, 1):
    x = 0.135 * sx
    leg = [U(x, 0.16, 0.0), U(x, 0.5, 0.015), U(x * 1.04, 0.9, 0.0)]
    limb(leg, [(0.0, 0.095), (0.12, 0.104), (0.3, 0.118), (0.47, 0.11), (0.55, 0.118), (0.75, 0.138), (0.92, 0.143), (1.0, 0.138)], 'white', n=6, ref=U(1, 0, 0), name='P_leg')
    # 부츠: 앞이 긴 단면, 바닥 회색
    loft([(U(x, 0.0, 0.04), 0.122, 0.18), (U(x, 0.05, 0.04), 0.124, 0.182), (U(x, 0.11, 0.025), 0.114, 0.15), (U(x, 0.19, 0.0), 0.105, 0.11)],
         'white', n=6, ref=U(1, 0, 0), name='P_boot')
    loft([(U(x, -0.002, 0.04), 0.128, 0.188), (U(x, 0.035, 0.04), 0.13, 0.19)], 'gray', n=6, ref=U(1, 0, 0), name='P_sole')
    loft([(U(x, 0.175, 0.002), 0.11, 0.114), (U(x, 0.215, 0.0), 0.109, 0.113)], 'gray', n=6, ref=U(1, 0, 0), name='P_ankleband')
    loft([(U(x, 0.4, 0.012), 0.12, 0.118), (U(x, 0.44, 0.013), 0.12, 0.118)], 'gray', n=6, ref=U(1, 0, 0), name='P_shinband')
    # 무릎 패드: 앞으로 볼록한 팔각 판
    bbox(U(x, 0.52, 0.11), (0.14, 0.13, 0.05), 'gray', 0.012, name='P_knee')   # 사각 무릎 패드
    loft([(U(x, 0.8, 0.0), 0.149, 0.146), (U(x, 0.83, 0.0), 0.149, 0.146)], 'gray', n=6, ref=U(1, 0, 0), name='P_thighband')

# ═════ 골반·몸통 (타원 단면 12각) ═════
loft([(U(0, 0.78, 0.0), 0.19, 0.13), (U(0, 0.86, 0.005), 0.235, 0.15), (U(0, 0.96, 0.005), 0.235, 0.155), (U(0, 1.02, 0.0), 0.225, 0.152),
      (U(0, 1.14, 0.0), 0.245, 0.165), (U(0, 1.26, 0.0), 0.262, 0.172), (U(0, 1.35, -0.005), 0.25, 0.165), (U(0, 1.41, -0.01), 0.19, 0.14)],
     'white', n=8, ref=U(1, 0, 0), name='P_torso')
loft([(U(0, 0.955, 0.004), 0.245, 0.163), (U(0, 1.0, 0.002), 0.24, 0.161)], 'gray', n=8, ref=U(1, 0, 0), name='P_belt')
bbox(U(0, 0.978, 0.165), (0.11, 0.06, 0.03), 'light', 0.008, name='P_buckle')
for sx in (-1, 1):
    pass
# 가슴 보호대: 몸통 앞을 감싸는 판 (단면 앞쪽 반만 두껍게) — 위아래 두 줄 판
for y0, y1, w in ((1.13, 1.3, 1.0), (1.05, 1.13, 0.92)):
    pts = []
    loft([(U(0, y0, 0.02), 0.25 * w, 0.168), (U(0, y1, 0.02), 0.268 * w, 0.176)], 'light' if y0 > 1.1 else 'white', n=8, ref=U(1, 0, 0), caps=True, name='P_chest')
bbox(U(0, 1.24, 0.175), (0.2, 0.09, 0.03), 'white', 0.01, name='P_chestplate')
for sx in (-1, 1):
    bbox(U(0.11 * sx, 1.21, 0.17), (0.035, 0.2, 0.03), 'gray', 0.006, rot=Matrix.Rotation(0.12 * sx, 3, 'Z'), name='P_strap')
# 목 고리 (헬멧 받침)
loft([(U(0, 1.38, -0.01), 0.2, 0.17), (U(0, 1.43, -0.01), 0.19, 0.162), (U(0, 1.46, -0.01), 0.165, 0.145)], 'gray', n=8, ref=U(1, 0, 0), name='P_collar')

# ═════ 팔 ═════
for sx in (-1, 1):
    sh = U(0.265 * sx, 1.3, -0.005); el = U(0.35 * sx, 1.06, 0.02); wr = U(0.41 * sx, 0.86, 0.06)
    arm = [sh, el, wr]
    limb(arm, [(0.0, 0.105), (0.18, 0.102), (0.4, 0.092), (0.5, 0.09), (0.62, 0.095), (0.85, 0.081), (1.0, 0.072)], 'white', n=6, ref=U(0, 0, 1), name='P_arm')
    # 어깨 이음(삼각근): 몸통 어깨 윗면·옆구리 단면과 위팔 첫 단면들을 볼록 껍질로 이어 빈틈을 메움 (흰색)
    bm = bmesh.new()
    pts = []
    for cy, cxk, rx, rz in ((1.37, 0.17, 0.06, 0.15), (1.2, 0.215, 0.03, 0.15)):
        for j in range(8):
            ph = 2 * math.pi * (j + 0.5) / 8
            pts.append(U(cxk * sx + math.cos(ph) * rx, cy, -0.005 + math.sin(ph) * rz))
    for tt in (0.0, 0.16):
        pc = seg_points(arm, tt)
        u, v = frame_at(el - sh, U(0, 0, 1))
        for j in range(6):
            ph = math.pi / 6 + 2 * math.pi * j / 6
            pts.append(pc + u * (math.cos(ph) * 0.104) + v * (math.sin(ph) * 0.104))
    vs = [bm.verts.new(B(p)) for p in pts]
    bmesh.ops.convex_hull(bm, input=vs)
    bmesh.ops.dissolve_limit(bm, angle_limit=0.02, verts=list(bm.verts), edges=list(bm.edges))
    finish(bm, 'white', name='P_deltoid')
    # 어깨 받이: 이음 위를 덮는 낮은 반구 (몸에 붙게)
    c = U(0.245 * sx, 1.35, -0.005)
    bm = bmesh.new()
    pts = []
    for i in range(0, 4):            # 위 반구만 (깔끔한 볼록 껍질)
        t = (math.pi / 2) * i / 3
        for j in range(8):
            ph = 2 * math.pi * (j + 0.5) / 8
            pts.append(U(math.cos(ph) * math.cos(t) * 0.14, math.sin(t) * 0.075, math.sin(ph) * math.cos(t) * 0.16))
    pts.append(U(0, 0.075, 0))
    vs = [bm.verts.new(B(c + Matrix.Rotation(-0.42 * sx, 3, 'Z') @ p)) for p in pts]
    bmesh.ops.convex_hull(bm, input=vs)
    bmesh.ops.dissolve_limit(bm, angle_limit=0.02, verts=list(bm.verts), edges=list(bm.edges))
    finish(bm, 'gray', name='P_shoulder')
    # 팔 보호대 · 손목 고리
    limb([seg_points(arm, 0.6), seg_points(arm, 0.83)], [(0.0, 0.104), (1.0, 0.097)], 'gray', n=6, ref=U(0, 0, 1), name='P_bracer')
    limb([seg_points(arm, 0.95), seg_points(arm, 1.0) + (wr - el).normalized() * 0.02], [(0.0, 0.085), (1.0, 0.085)], 'gray', n=6, ref=U(0, 0, 1), name='P_cuff')
    # 장갑: 손바닥(납작한 다각) + 엄지
    d = (wr - el).normalized()
    h0 = wr + d * 0.01
    # 손: 엄지 없이 둥근 주먹 (낮은 다각 공)
    loft([(h0 + d * 0.0, 0.05, 0.05), (h0 + d * 0.03, 0.07, 0.07), (h0 + d * 0.085, 0.078, 0.078), (h0 + d * 0.135, 0.06, 0.06), (h0 + d * 0.16, 0.03, 0.03)],
         'white', n=6, ref=U(0, 0, 1), name='P_hand')

# ═════ 헬멧: 구에서 바이저 자리를 뚫고, 가장자리를 안쪽으로 접어 두께 → 그 안에 금빛 바이저 ═════
HC = U(0, 1.6, 0.01); HR = 0.205
VN = U(0, -0.12, 1).normalized()          # 바이저가 보는 쪽 (앞, 살짝 아래)
VZ = 0.085                                # 중심에서 자르는 면까지 (작을수록 구멍이 큼)
def sphere_bm(sc, us=8, vs=6):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=us, v_segments=vs, radius=1.0)
    for v in bm.verts:
        v.co = B(HC + U(v.co.x * sc[0], v.co.z * sc[1], v.co.y * sc[2]))
    return bm
def cut(bm, dist, keep_front):
    pc = B(HC + VN * dist); pn = B(VN) - B(U(0, 0, 0))
    geom = list(bm.verts) + list(bm.edges) + list(bm.faces)
    bmesh.ops.bisect_plane(bm, geom=geom, plane_co=pc, plane_no=pn, clear_outer=not keep_front, clear_inner=keep_front)
cb = B(HC)
# 헬멧: 앞을 평면으로 잘라 둥근 구멍 → 가장자리를 안쪽으로 접어 두께(테두리)
bm = sphere_bm((HR, HR * 1.04, HR * 1.03))
cut(bm, VZ, keep_front=False)
edges = [e for e in bm.edges if e.is_boundary]
res = bmesh.ops.extrude_edge_only(bm, edges=edges)
for v in [g for g in res['geom'] if isinstance(g, bmesh.types.BMVert)]:
    v.co = cb + (v.co - cb) * 0.86
finish(bm, 'white', name='P_helmet')
# 테두리 띠 (회색 얇은 고리: 구멍 가장자리 바로 바깥)
bm = sphere_bm((HR * 1.012, HR * 1.052, HR * 1.042))
cut(bm, VZ - 0.012, keep_front=True)
cut(bm, VZ + 0.004, keep_front=False)
for f in bm.faces: pass
finish(bm, 'light', name='P_visorrim')
# 바이저: 조금 작은 구의 앞부분 (가장자리는 테두리 안쪽 뒤로 숨음)
bm = sphere_bm((HR * 0.9, HR * 0.93, HR * 0.93))
cut(bm, VZ * 0.55, keep_front=True)
finish(bm, 'gold', name='P_visor')

# ═════ 등짐: 몸에 붙은 흰 상자 + 도드라진 탱크 2개 + 회색 받침 · 네 귀퉁이 대각 방향 분사구 ═════
PZ = -0.215   # 등짐 가운데 z (앞면이 몸통 등에 파묻히게)
bbox(U(0, 1.17, PZ), (0.36, 0.42, 0.14), 'white', 0.025, name='P_pack')
bbox(U(0, 0.95, PZ + 0.005), (0.34, 0.06, 0.13), 'gray', 0.015, name='P_packbase')
for sx in (-1, 1):
    bbox(U(0.04 * sx, 0.95, PZ - 0.07), (0.05, 0.035, 0.012), 'dark', 0.004, name='P_packvent')
for sx in (-1, 1):
    tx = 0.085 * sx
    tz = PZ - 0.1
    loft([(U(tx, 0.99, tz), 0.055, 0.045), (U(tx, 1.3, tz), 0.055, 0.045), (U(tx, 1.34, tz + 0.003), 0.045, 0.036), (U(tx, 1.36, tz + 0.01), 0.025, 0.02)],
         'white', n=8, ref=U(1, 0, 0), name='P_tank')
    for y in (1.05, 1.22):
        loft([(U(tx, y - 0.018, tz), 0.06, 0.05), (U(tx, y + 0.018, tz), 0.06, 0.05)], 'gray', n=8, ref=U(1, 0, 0), name='P_tankband')
    bbox(U(0.19 * sx, 1.17, PZ), (0.025, 0.36, 0.1), 'gray', 0.006, name='P_packside')
# 분사구 4개: 등짐 뒷면 네 귀퉁이에서 대각 바깥(위·아래 · 좌·우)과 뒤로
for sx in (-1, 1):
    for sy in (-1, 1):
        base = U(0.17 * sx, 1.17 + 0.2 * sy, PZ - 0.05)
        d = U(sx, sy, -0.7).normalized()
        loft([(base, 0.024, 0.024), (base + d * 0.035, 0.026, 0.026), (base + d * 0.07, 0.04, 0.04)], 'dark', n=6, ref=U(0, 0, 1), name='P_thruster')

# ═════ 오리온: 등짐 오른쪽 위 받침 → 관절 팔 → 카메라 머리 ═════
OB = U(0.215, 1.3, -0.205); J1 = U(0.235, 1.78, -0.225); J2 = U(0.2, 1.97, -0.08); HD = U(0.17, 1.95, 0.12)
bbox(OB + U(0, 0.0, 0.0), (0.09, 0.08, 0.09), 'gray', 0.012, group='OrionBase', name='O_base')
limb([OB, J1], [(0.0, 0.046), (1.0, 0.042)], 'white', n=6, group='OrionArm1', name='O_seg1')
limb([J1 + U(-0.035, 0, 0), J1 + U(0.035, 0, 0)], [(0.0, 0.034), (1.0, 0.034)], 'gray', n=6, group='OrionArm1', ref=U(0, 1, 0), name='O_j1')
limb([J1, J2], [(0.0, 0.04), (1.0, 0.037)], 'white', n=6, group='OrionArm2', name='O_seg2')
limb([J2 + U(-0.032, 0, 0), J2 + U(0.032, 0, 0)], [(0.0, 0.03), (1.0, 0.03)], 'gray', n=6, group='OrionArm2', ref=U(0, 1, 0), name='O_j2')
limb([J2, HD + U(0, 0, -0.07)], [(0.0, 0.03), (1.0, 0.028)], 'gray', n=6, group='OrionHead', name='O_neck')
bbox(HD, (0.09, 0.085, 0.17), 'white', 0.02, group='OrionHead', name='O_cam')
bbox(HD + U(0, 0.055, -0.02), (0.06, 0.03, 0.09), 'light', 0.008, group='OrionHead', name='O_camtop')
limb([HD + U(0, 0, 0.08), HD + U(0, 0, 0.105)], [(0.0, 0.04), (1.0, 0.036)], 'gray', n=6, group='OrionHead', name='O_lensring')
limb([HD + U(0, 0, 0.095), HD + U(0, 0, 0.112)], [(0.0, 0.026), (1.0, 0.026)], 'lens', n=8, group='OrionLens', name='O_lens')

# ═════ 묶기: 그룹마다 한 오브젝트, 오리온은 관절에 피벗 + 부모 사슬 ═════
created = {}
for g, lst in objs.items():
    bpy.ops.object.select_all(action='DESELECT')
    for o in lst: o.select_set(True)
    bpy.context.view_layer.objects.active = lst[0]
    if len(lst) > 1: bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = 'PlayerBody' if g == 'Body' else g
    ob.data.name = ob.name
    created[g] = ob
def set_origin(ob, world):
    d = world - ob.location
    ob.data.transform(Matrix.Translation(-d)); ob.location = world
for g, piv in (('OrionBase', OB), ('OrionArm1', OB), ('OrionArm2', J1), ('OrionHead', J2), ('OrionLens', HD + U(0, 0, 0.1))):
    set_origin(created[g], B(piv))
bpy.context.view_layer.update()
for g, par in (('OrionBase', 'PlayerBody'), ('OrionArm1', 'OrionBase'), ('OrionArm2', 'OrionArm1'), ('OrionHead', 'OrionArm2'), ('OrionLens', 'OrionHead')):
    ob = created[g]; p = created['Body'] if par == 'PlayerBody' else created[par]
    ob.parent = p; ob.matrix_parent_inverse = p.matrix_world.inverted()
for ob in created.values():
    me = ob.data
    uvl = me.uv_layers.get('UVMap') or me.uv_layers.new(name='UVMap')
    mw = ob.matrix_world
    for poly in me.polygons:
        n = (mw.to_3x3() @ poly.normal)
        ax = max(range(3), key=lambda i: abs(n[i]))
        for li in poly.loop_indices:
            p = mw @ me.vertices[me.loops[li].vertex_index].co
            a, b = ((p.y, p.z) if ax == 0 else (p.x, p.z) if ax == 1 else (p.x, p.y))
            uvl.data[li].uv = (a / TILE, b / TILE)
print({k: (len(v.data.vertices), len(v.data.polygons)) for k, v in created.items()})

if globals().get('SAVE', False):
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'player.blend'), copy=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in created.values(): o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'player.fbx'), use_selection=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False)
    print('saved')
