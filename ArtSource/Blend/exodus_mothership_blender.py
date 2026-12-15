"""
EXODUS — 플레이어 모함 시안 (Project_N) · 로우폴리 (Blender 3.6 ~ 4.x)
=============================================================================
사용자 시안(EXODUS Modular Mothership, revised)을 바탕으로 바꾼 점:
  - 함수(앞) 전방 격납고 해치 → 안쪽으로 캐터펄트 통로(레일 · 유도등 · 사출 썰매 · 방폭판) → 그 뒤 격납고(전투기 3기 · 천장 크레인 · 조명)
  - 함선 가운데 = 위아래가 뚫린 정거장 우물(도킹 클램프 4 · 아래 도킹 고리) · 안에는 정거장 자리 표시(Station_Placeholder_*, 게임에선 실제 정거장 모델)
  - 양옆 = 트러스 틀 안의 흰 육각 He-3 화물 포드 (주황 위험 띠)
  - 뒤 = 함교 탑(안테나·레이더) + 크게 키운 팔각 엔진 4기 (속이 빈 팔각 분사구, 깊은 곳만 주황 불빛)
  - 함수는 창·무장·아래 갈퀴 없는 통짜 장갑 · 배 밑은 막힘 (우물만 열림)

좌표 (블렌더): 앞 = -Y · 위 = +Z · 1 단위 = 게임 10m 예정 (길이 ~42 → 게임 ~420m, 정거장이 우물 11×13에 들어감)
부품 이름 규칙: Bow_* 함수 · Hangar_* 격납고 · Catapult_* 캐터펄트 · Well_* 정거장 우물 · Cargo_* 화물 · Bridge_* 함교 · Engine_* 엔진 · Station_Placeholder_* (지워도 됨)

사용법:
  1. 블렌더 → Scripting → 이 파일 열기 → Run Script (Alt+P)
  2. 다시 실행하면 'EXODUS_Mothership' 컬렉션만 지우고 새로 만듦 (다른 작업은 건드리지 않음)
"""

import math
import bpy
import bmesh
from mathutils import Euler, Vector

COLLECTION_NAME = "EXODUS_Mothership"
CLEAR_EXISTING = True
SHOW_STATION_PLACEHOLDER = True

# 이름 · 색(sRGB) · 금속성 · 거칠기 · 발광 (게임 정거장·HERO01 팔레트에 맞춤)
PALETTE = {
    "hull":    ("Mat_MS_Hull_Main",    "#C9D2D6", 0.10, 0.55, 0.0),
    "hull2":   ("Mat_MS_Hull_Dark",    "#8E9AA2", 0.20, 0.50, 0.0),
    "frame":   ("Mat_MS_Frame_Slate",  "#525F69", 0.35, 0.45, 0.0),
    "deck":    ("Mat_MS_Steel_Deck",   "#3C454D", 0.40, 0.50, 0.0),
    "accent":  ("Mat_MS_Accent_Red",   "#C8524A", 0.05, 0.50, 0.0),
    "pod":     ("Mat_MS_Cargo_White",  "#E9ECEA", 0.05, 0.60, 0.0),
    "hazard":  ("Mat_MS_Faction_Hazard", "#E89A2C", 0.05, 0.50, 0.0),
    "cavity":  ("Mat_MS_Cavity_Dark",  "#1C2126", 0.20, 0.60, 0.0),
    "glass":   ("Mat_MS_Cavity_Glass", "#22303A", 0.30, 0.15, 0.0),
    "glow":    ("Mat_MS_Glow_Orange",  "#FF9E2C", 0.00, 0.20, 4.0),
    "glow2":   ("Mat_MS_Glow_Cyan",    "#8CF4FF", 0.00, 0.20, 3.0),
    "station": ("Mat_MS_Station_Stand", "#B8C4CC", 0.10, 0.55, 0.0),
}


def hex_to_linear_rgba(h, a=1.0):
    h = h.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c) + (a,)


def get_or_create_collection(name, clear=True):
    if name in bpy.data.collections:
        col = bpy.data.collections[name]
        if clear:
            for obj in list(col.objects):
                bpy.data.objects.remove(obj, do_unlink=True)
        return col
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def build_materials():
    mats = {}
    for key, (name, hx, metal, rough, em) in PALETTE.items():
        mat = bpy.data.materials.get(name)
        if mat is None:
            mat = bpy.data.materials.new(name=name)
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = nt.nodes.get("Principled BSDF")
        if bsdf is None:
            nt.nodes.clear()
            bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
            out = nt.nodes.new("ShaderNodeOutputMaterial")
            nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
        rgba = hex_to_linear_rgba(hx)
        bsdf.inputs["Base Color"].default_value = rgba
        bsdf.inputs["Metallic"].default_value = metal
        bsdf.inputs["Roughness"].default_value = rough
        if em > 0.0:
            ei = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
            if ei is not None:
                ei.default_value = rgba
            es = bsdf.inputs.get("Emission Strength")
            if es is not None:
                es.default_value = em
        mats[key] = mat
    return mats


def create_empty(name, location=(0.0, 0.0, 0.0), parent=None, col=None):
    emp = bpy.data.objects.new(name, None)
    emp.empty_display_type = "PLAIN_AXES"
    emp.empty_display_size = 1.0
    emp.location = Vector(location)
    col.objects.link(emp)
    if parent is not None:
        emp.parent = parent
    return emp


def finalize(name, bm, mat, col, parent=None, location=(0.0, 0.0, 0.0)):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.smooth = False
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = Vector(location)
    if mat is not None:
        obj.data.materials.append(mat)
    col.objects.link(obj)
    if parent is not None:
        obj.parent = parent
    return obj


# ── 도형 (회전은 메시에 구워 넣음 → 오브젝트 회전 없음) ──
class Kit:
    def __init__(self, mats, col, parent):
        self.m, self.col, self.parent = mats, col, parent

    def box(self, name, size, loc, mat="hull", rot=(0.0, 0.0, 0.0), bevel=0.0):
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        sx, sy, sz = size
        bmesh.ops.scale(bm, vec=(sx, sy, sz), verts=bm.verts)
        if bevel > 0.0:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, min(sx, sy, sz) * 0.35), segments=1, affect="EDGES", clamp_overlap=True)
        if rot != (0.0, 0.0, 0.0):
            bmesh.ops.transform(bm, matrix=Euler(rot, "XYZ").to_matrix().to_4x4(), verts=bm.verts)
        return finalize(name, bm, self.m[mat], self.col, self.parent, loc)

    def cyl(self, name, r0, r1, depth, loc, mat="hull", seg=8, rot=(0.0, 0.0, 0.0), roll=0.0):
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r0, radius2=r1, depth=depth)
        if roll != 0.0:
            bmesh.ops.transform(bm, matrix=Euler((0.0, 0.0, roll), "XYZ").to_matrix().to_4x4(), verts=bm.verts)
        if rot != (0.0, 0.0, 0.0):
            bmesh.ops.transform(bm, matrix=Euler(rot, "XYZ").to_matrix().to_4x4(), verts=bm.verts)
        return finalize(name, bm, self.m[mat], self.col, self.parent, loc)

    # Y 방향 원기둥 (앞뒤로 누운) · seg 8 = 팔각 · roll로 평평한 면을 위로
    def cyl_y(self, name, r0, r1, y0, y1, x, z, mat="hull", seg=8, roll=math.pi / 8):
        d = y1 - y0
        return self.cyl(name, r0, r1, abs(d), (x, (y0 + y1) * 0.5, z), mat, seg, rot=(math.pi / 2, 0.0, 0.0), roll=roll)

    # 같은 점 수의 단면(y마다 [(x, z), ...])을 Y로 이은 닫힌 덩어리
    def loft(self, name, rings, mat="hull"):
        bm = bmesh.new()
        rv = [[bm.verts.new((x, y, z)) for (x, z) in pts] for (y, pts) in rings]
        n = len(rv[0])
        for i in range(len(rv) - 1):
            a, b = rv[i], rv[i + 1]
            for k in range(n):
                j = (k + 1) % n
                bm.faces.new((a[k], a[j], b[j], b[k]))
        bm.faces.new(list(reversed(rv[0])))
        bm.faces.new(rv[-1])
        return finalize(name, bm, self.m[mat], self.col, self.parent)

    # Y 방향 속 빈 고리 (분사구)
    def ring_y(self, name, y0, y1, ro0, ro1, ri0, ri1, x, z, mat="frame", seg=8, roll=math.pi / 8):
        bm = bmesh.new()

        def loop(y, r):
            return [bm.verts.new((x + r * math.cos(roll + 2 * math.pi * k / seg), y, z + r * math.sin(roll + 2 * math.pi * k / seg))) for k in range(seg)]

        o0, o1, i0, i1 = loop(y0, ro0), loop(y1, ro1), loop(y0, ri0), loop(y1, ri1)
        for k in range(seg):
            n = (k + 1) % seg
            bm.faces.new((o0[k], o0[n], o1[n], o1[k]))
            bm.faces.new((i1[k], i1[n], i0[n], i0[k]))
            bm.faces.new((i0[k], i0[n], o0[n], o0[k]))
            bm.faces.new((o1[k], o1[n], i1[n], i1[k]))
        return finalize(name, bm, self.m[mat], self.col, self.parent)

    # Z 방향(가로로 누운) 속 빈 고리 (도킹 고리)
    def ring_z(self, name, z0, z1, ro, ri, x, y, mat="frame", seg=8, roll=math.pi / 8):
        bm = bmesh.new()

        def loop(z, r):
            return [bm.verts.new((x + r * math.cos(roll + 2 * math.pi * k / seg), y + r * math.sin(roll + 2 * math.pi * k / seg), z)) for k in range(seg)]

        o0, o1, i0, i1 = loop(z0, ro), loop(z1, ro), loop(z0, ri), loop(z1, ri)
        for k in range(seg):
            n = (k + 1) % seg
            bm.faces.new((o0[k], o0[n], o1[n], o1[k]))
            bm.faces.new((i1[k], i1[n], i0[n], i0[k]))
            bm.faces.new((i0[k], i0[n], o0[n], o0[k]))
            bm.faces.new((o1[k], o1[n], i1[n], i1[k]))
        return finalize(name, bm, self.m[mat], self.col, self.parent)


# 바깥 단면: 반폭 hw · 아래 zb · 위 zt · 모서리 깎기 c (위 모서리 c, 아래 모서리 c*0.7)
def hull_ring(hw, zb, zt, c):
    cb = c * 0.7
    return [(-hw + cb, zb), (hw - cb, zb), (hw, zb + cb), (hw, zt - c), (hw - c, zt), (-hw + c, zt), (-hw, zt - c), (-hw, zb + cb)]


# ── 함수: 통짜 장갑 · 앞 격납고 해치 → 캐터펄트 통로 → 격납고 ──
HULL_W = 6.4                                  # 몸통 반폭 (함수 끝 2.9에서 넓어짐)
TUN_W, TUN_Z0, TUN_Z1 = 1.8, 1.3, 3.1        # 통로 반폭 · 바닥 · 천장
HAN_W, HAN_Z0, HAN_Z1 = 4.4, 0.8, 3.8        # 격납고 반폭 · 바닥 · 천장
Y_BOW, Y_HAN0, Y_HAN1, Y_MID = -21.0, -13.0, -8.6, -8.0


def bow_profile(y):
    # 앞 끝 → 몸통으로 넓어짐 (반폭 · 아래 · 위)
    t = (y - Y_BOW) / (Y_MID - Y_BOW)
    t = max(0.0, min(1.0, t))
    e = 1.0 - (1.0 - t) ** 1.6
    return 2.9 + (HULL_W - 2.9) * e, 0.9 * (1.0 - e), 3.6 + (5.0 - 3.6) * e


def build_bow(k):
    ys = [Y_BOW, -18.5, -16.0, Y_HAN0, Y_HAN0 + 0.01, -11.0, Y_HAN1, Y_HAN1 + 0.01, Y_MID]

    def inner(y):
        return (HAN_W, HAN_Z0, HAN_Z1) if Y_HAN0 < y < Y_HAN1 + 0.005 else (TUN_W, TUN_Z0, TUN_Z1)

    lower, upper, left, right = [], [], [], []
    for y in ys:
        hw, zb, zt = bow_profile(y)
        iw, iz0, iz1 = inner(y)
        if y >= Y_HAN1 + 0.005:   # 격납고 뒤 벽: 통로 없음 (막힘)
            iw, iz0, iz1 = 0.01, 2.3, 2.31
        c = 0.9
        cb = c * 0.7
        lower.append((y, [(-hw + cb, zb), (hw - cb, zb), (hw, zb + cb), (hw, iz0), (-hw, iz0), (-hw, zb + cb)]))
        upper.append((y, [(-hw, iz1), (hw, iz1), (hw, zt - c), (hw - c, zt), (-hw + c, zt), (-hw, zt - c)]))
        right.append((y, [(iw, iz0), (hw, iz0), (hw, iz1), (iw, iz1)]))
        left.append((y, [(-hw, iz0), (-iw, iz0), (-iw, iz1), (-hw, iz1)]))
    k.loft("Bow_Lower_Armor", lower, "hull")
    k.loft("Bow_Upper_Armor", upper, "hull")
    k.loft("Bow_Side_R", right, "hull2")
    k.loft("Bow_Side_L", left, "hull2")
    # 함수 장갑 판 · 빨간 띠
    hw, zb, zt = bow_profile(-15.0)
    k.box("Bow_Accent_Band_Top", (hw * 1.6, 0.5, 0.06), (0.0, -15.0, zt + 0.02), "accent")
    k.box("Bow_DorsalPlate_1", (3.2, 2.6, 0.12), (0.0, -11.0, bow_profile(-11.0)[2] + 0.05), "hull2", bevel=0.04)
    k.box("Bow_DorsalPlate_2", (2.4, 2.0, 0.12), (0.0, -18.0, bow_profile(-18.0)[2] + 0.05), "hull2", bevel=0.04)


def build_hatch_and_catapult(k):
    # 함수 해치: 입구 테두리 + 위로 열린 해치 문
    fw, z0, z1 = TUN_W + 0.35, TUN_Z0 - 0.25, TUN_Z1 + 0.25
    y = Y_BOW - 0.05
    k.box("Bow_HatchFrame_Top", (fw * 2, 0.3, 0.25), (0.0, y, z1), "frame")
    k.box("Bow_HatchFrame_Bot", (fw * 2, 0.3, 0.25), (0.0, y, z0), "frame")
    k.box("Bow_HatchFrame_L", (0.3, 0.3, z1 - z0), (-fw, y, (z0 + z1) * 0.5), "frame")
    k.box("Bow_HatchFrame_R", (0.3, 0.3, z1 - z0), (fw, y, (z0 + z1) * 0.5), "frame")
    k.box("Bow_HatchDoor", (TUN_W * 2 - 0.1, 0.18, 1.6), (0.0, y - 0.45, z1 + 0.55), "hull2", rot=(math.radians(62), 0.0, 0.0))
    for s in (-1, 1):
        k.box("Bow_HatchHinge_%s" % ("R" if s > 0 else "L"), (0.25, 0.4, 0.25), (s * (TUN_W - 0.2), y - 0.1, z1 + 0.05), "frame")
    # 캐터펄트: 바닥 · 레일 2 · 유도등 · 사출 썰매 · 방폭판 · 천장 조명
    yA, yB = Y_BOW + 0.2, Y_HAN0 - 0.1
    L = yB - yA
    k.box("Catapult_Runway", (TUN_W * 2 - 0.2, L, 0.1), (0.0, (yA + yB) * 0.5, TUN_Z0 + 0.05), "deck")
    for s in (-1, 1):
        sn = "R" if s > 0 else "L"
        k.box("Catapult_Rail_%s" % sn, (0.12, L, 0.12), (s * 0.55, (yA + yB) * 0.5, TUN_Z0 + 0.16), "frame")
        n = 8
        for i in range(n):
            yy = yA + 0.6 + i * (L - 1.2) / (n - 1)
            k.box("Catapult_GuideLight_%s_%d" % (sn, i + 1), (0.14, 0.4, 0.08), (s * (TUN_W - 0.3), yy, TUN_Z0 + 0.12), "glow")
        k.box("Catapult_CeilingLight_%s" % sn, (0.18, L * 0.9, 0.06), (s * 0.9, (yA + yB) * 0.5, TUN_Z1 - 0.04), "glow2")
    k.box("Catapult_Shuttle", (0.9, 0.7, 0.18), (0.0, yB - 0.8, TUN_Z0 + 0.3), "frame", bevel=0.04)
    k.box("Catapult_BlastDeflector", (2.6, 0.12, 0.9), (0.0, yB - 0.1, TUN_Z0 + 0.45), "frame", rot=(math.radians(-55), 0.0, 0.0))


def build_hangar(k):
    y0, y1 = Y_HAN0, Y_HAN1
    yc = (y0 + y1) * 0.5
    L = y1 - y0
    k.box("Hangar_Deck", (HAN_W * 2 - 0.2, L - 0.1, 0.08), (0.0, yc, HAN_Z0 + 0.04), "deck")
    # 바닥 유도선 (통로 쪽으로)
    k.box("Hangar_DeckLine", (0.12, L - 0.4, 0.02), (0.0, yc, HAN_Z0 + 0.09), "hazard")
    # 천장 크레인 · 조명
    for i, yy in enumerate((y0 + 1.0, y1 - 1.0)):
        k.box("Hangar_GantryBeam_%d" % (i + 1), (HAN_W * 2 - 0.3, 0.25, 0.25), (0.0, yy, HAN_Z1 - 0.2), "frame")
    for s in (-1, 1):
        k.box("Hangar_CeilingLight_%s" % ("R" if s > 0 else "L"), (0.18, L - 0.8, 0.05), (s * 2.6, yc, HAN_Z1 - 0.03), "glow2")
        k.box("Hangar_WallRack_%s" % ("R" if s > 0 else "L"), (0.25, L - 0.6, 1.6), (s * (HAN_W - 0.15), yc, HAN_Z0 + 1.0), "frame")
    # 전투기 3기 (자리 표시: HERO01 / 함재기 크기)
    for i, (x, yy) in enumerate(((0.0, yc - 0.2), (-2.6, yc + 0.6), (2.6, yc + 0.6))):
        z = HAN_Z0 + 0.45
        k.box("Hangar_Fighter_%d_Body" % (i + 1), (0.7, 1.7, 0.4), (x, yy, z), "hull", bevel=0.08)
        k.box("Hangar_Fighter_%d_Wing" % (i + 1), (1.8, 0.7, 0.1), (x, yy + 0.3, z - 0.05), "hull2")
        k.box("Hangar_Fighter_%d_Canopy" % (i + 1), (0.35, 0.5, 0.18), (x, yy - 0.35, z + 0.25), "glass")
        k.box("Hangar_Fighter_%d_Stripe" % (i + 1), (0.72, 0.12, 0.41), (x, yy + 0.4, z), "accent")


# ── 가운데: 정거장 우물 (위아래 뚫림) · 도킹 클램프 · 도킹 고리 ──
WELL_W, WELL_Y0, WELL_Y1 = 4.6, -5.8, 5.8   # 안쪽 9.2 × 11.6 (게임 정거장 ~80m가 들어감)
Y_REAR = 8.0


def build_midship(k):
    hw, zb, zt, c = HULL_W, 0.0, 5.0, 0.9
    ring = hull_ring(hw, zb, zt, c)
    k.loft("Well_FrontWall", [(Y_MID, ring), (WELL_Y0, ring)], "hull")
    k.loft("Well_RearWall", [(WELL_Y1, ring), (Y_REAR, ring)], "hull")
    for s in (-1, 1):
        sn = "R" if s > 0 else "L"
        cb = c * 0.7
        if s > 0:
            pts = [(WELL_W, zb), (hw - cb, zb), (hw, zb + cb), (hw, zt - c), (hw - c, zt), (WELL_W, zt)]
        else:
            pts = [(-hw + cb, zb), (-WELL_W, zb), (-WELL_W, zt), (-hw + c, zt), (-hw, zt - c), (-hw, zb + cb)]
        k.loft("Well_SideHull_%s" % sn, [(WELL_Y0, pts), (WELL_Y1, pts)], "hull")
        k.box("Well_Accent_%s" % sn, (0.06, WELL_Y1 - WELL_Y0, 0.45), (s * (hw + 0.01), 0.0, 3.9), "accent")
        # 도킹 클램프 (옆벽 → 우물 안)
        k.box("Well_Clamp_%s_Arm" % sn, (1.6, 0.8, 0.5), (s * (WELL_W - 0.8), 0.0, 2.6), "frame", bevel=0.06)
        k.box("Well_Clamp_%s_Pad" % sn, (0.3, 1.4, 1.0), (s * (WELL_W - 1.65), 0.0, 2.6), "hull2")
    for s in (-1, 1):
        sn = "F" if s < 0 else "B"
        yw = WELL_Y0 if s < 0 else WELL_Y1
        k.box("Well_Clamp_%s_Arm" % sn, (0.8, 1.6, 0.5), (0.0, yw - s * 0.8, 2.6), "frame", bevel=0.06)
        k.box("Well_Clamp_%s_Pad" % sn, (1.4, 0.3, 1.0), (0.0, yw - s * 1.65, 2.6), "hull2")
    # 우물 테두리 (위 · 아래) · 아래 도킹 고리 · 벽 조명
    for zz, nm in ((5.0, "Top"), (0.0, "Bot")):
        k.box("Well_Rim_%s_F" % nm, (WELL_W * 2 + 0.4, 0.3, 0.2), (0.0, WELL_Y0 - 0.15, zz), "frame")
        k.box("Well_Rim_%s_B" % nm, (WELL_W * 2 + 0.4, 0.3, 0.2), (0.0, WELL_Y1 + 0.15, zz), "frame")
        k.box("Well_Rim_%s_L" % nm, (0.3, WELL_Y1 - WELL_Y0, 0.2), (-WELL_W - 0.15, 0.0, zz), "frame")
        k.box("Well_Rim_%s_R" % nm, (0.3, WELL_Y1 - WELL_Y0, 0.2), (WELL_W + 0.15, 0.0, zz), "frame")
    k.ring_z("Well_DockRing", 0.25, 0.75, 2.8, 2.25, 0.0, 0.0, "hull2", seg=8)
    for i in range(4):
        a = math.pi / 4 + i * math.pi / 2
        r0, r1 = 2.7, 5.4   # 고리 → 우물 모서리
        k.box("Well_DockStrut_%d" % (i + 1), (r1 - r0, 0.3, 0.3), (math.cos(a) * (r0 + r1) * 0.5, math.sin(a) * (r0 + r1) * 0.5, 0.5), "frame", rot=(0.0, 0.0, a))
    for s in (-1, 1):
        k.box("Well_WallLight_%s" % ("R" if s > 0 else "L"), (0.05, 7.0, 0.12), (s * (WELL_W - 0.03), 0.0, 4.3), "glow")


def build_cargo(k):
    # 양옆 트러스 틀 · 흰 육각 He-3 포드 2단 × 3칸
    x0, x1 = HULL_W, HULL_W + 3.1
    xc = (x0 + x1) * 0.5
    bays = [(-7.2, -3.0), (-2.6, 1.6), (2.0, 6.2)]
    for s in (-1, 1):
        sn = "R" if s > 0 else "L"
        for b, (ya, yb) in enumerate(bays):
            yc, L = (ya + yb) * 0.5, yb - ya
            # 틀: 기둥 4 · 위아래 보 · 대각 버팀
            for yy in (ya, yb):
                k.box("Cargo_%s_Post_%d_%s" % (sn, b + 1, "A" if yy == ya else "B"), (0.25, 0.25, 4.6), (s * x1, yy, 2.4), "frame")
            k.box("Cargo_%s_RailTop_%d" % (sn, b + 1), (0.22, L, 0.22), (s * x1, yc, 4.65), "frame")
            k.box("Cargo_%s_RailBot_%d" % (sn, b + 1), (0.22, L, 0.22), (s * x1, yc, 0.15), "frame")
            ang = math.atan2(4.4, L)
            k.box("Cargo_%s_Brace_%d" % (sn, b + 1), (0.14, math.hypot(L, 4.4) - 0.2, 0.14), (s * x1, yc, 2.4), "frame", rot=(ang * (1 if b % 2 == 0 else -1), 0.0, 0.0))
            for row, zz in enumerate((1.25, 3.55)):
                nm = "Cargo_%s_Pod_%d_%d" % (sn, b + 1, row + 1)
                k.cyl_y(nm, 1.05, 1.05, ya + 0.2, yb - 0.2, s * xc, zz, "pod", seg=6, roll=0.0)
                k.cyl_y(nm + "_Band", 1.08, 1.08, yc - 0.25, yc + 0.25, s * xc, zz, "hazard", seg=6, roll=0.0)
        # 틀을 선체에 붙이는 받침 (칸 사이 가로대 · 위에서 포드가 보이게 얇게)
        for b, (ya, yb) in enumerate(bays):
            for yy, t in ((ya, "A"), (yb, "B")):
                k.box("Cargo_%s_Strut_%d_%s_Top" % (sn, b + 1, t), (x1 - x0, 0.22, 0.22), (s * xc, yy, 4.65), "frame")
                k.box("Cargo_%s_Strut_%d_%s_Bot" % (sn, b + 1, t), (x1 - x0, 0.22, 0.22), (s * xc, yy, 0.15), "frame")


# ── 뒤: 몸통 · 함교 탑 · 팔각 엔진 4기 ──
def build_stern(k):
    rings = [(Y_REAR, hull_ring(HULL_W, 0.0, 5.0, 0.9)), (12.0, hull_ring(HULL_W - 0.4, 0.3, 4.8, 0.9)), (19.5, hull_ring(HULL_W - 1.6, 0.8, 4.2, 0.9))]
    k.loft("Stern_Hull", rings, "hull")
    k.box("Stern_Accent_Band", (HULL_W * 1.7, 0.5, 0.06), (0.0, 12.6, 4.83), "accent")
    k.box("Stern_EnginePlate", (HULL_W * 1.4, 0.3, 3.0), (0.0, 19.6, 2.5), "frame")
    k.cyl_y("Stern_CenterNozzle", 1.2, 1.4, 19.5, 20.6, 0.0, 2.5, "frame", seg=8)
    k.cyl_y("Stern_CenterNozzle_Core", 0.85, 0.85, 20.1, 20.62, 0.0, 2.5, "cavity", seg=8)
    # 함교 탑
    k.box("Bridge_Base", (4.2, 4.0, 1.0), (0.0, 10.6, 5.4), "hull2", bevel=0.15)
    k.box("Bridge_Tower", (3.0, 2.6, 1.6), (0.0, 10.4, 6.6), "hull", bevel=0.18)
    k.box("Bridge_Visor", (2.6, 0.1, 0.35), (0.0, 9.08, 6.9), "glass")
    k.box("Bridge_Roof", (2.2, 1.9, 0.4), (0.0, 10.5, 7.6), "hull2", bevel=0.1)
    k.cyl("Bridge_Radar", 0.55, 0.55, 0.2, (0.0, 10.9, 7.95), "frame", seg=8)
    k.cyl("Bridge_Mast", 0.06, 0.04, 2.6, (0.7, 11.2, 9.0), "frame", seg=6)
    k.cyl("Bridge_NavLight", 0.1, 0.1, 0.1, (0.7, 11.2, 10.35), "glow2", seg=6)
    # 팔각 엔진 4기 (위·아래 × 좌·우) + 받침
    for s in (-1, 1):
        sn = "R" if s > 0 else "L"
        for zz, zn in ((3.7, "Upper"), (1.3, "Lower")):
            x = s * (HULL_W + 1.5)
            nm = "Engine_%s_%s" % (sn, zn)
            k.cyl_y(nm + "_Nacelle", 1.35, 1.35, 11.0, 18.6, x, zz, "hull", seg=8)
            k.cyl_y(nm + "_Intake", 1.15, 1.35, 10.2, 11.0, x, zz, "hull2", seg=8)
            k.cyl_y(nm + "_Band", 1.4, 1.4, 13.0, 13.5, x, zz, "accent", seg=8)
            k.ring_y(nm + "_Nozzle", 18.6, 21.0, 1.45, 1.65, 1.0, 1.3, x, zz, "frame", seg=8)
            k.cyl_y(nm + "_NozzleCore", 1.0, 1.0, 18.7, 19.0, x, zz, "cavity", seg=8)
            k.cyl_y(nm + "_Glow", 0.75, 0.75, 18.98, 19.05, x, zz, "glow", seg=8)
        k.box("Engine_%s_Pylon" % sn, (1.6, 6.0, 3.4), (s * (HULL_W + 0.2), 14.5, 2.5), "frame", bevel=0.1)


def build_station_placeholder(k):
    # 게임에선 실제 정거장 모델이 들어갈 자리 (가운데 사령부 + 척추 모듈 4 + 아래로 채집관)
    k.cyl("Station_Placeholder_Core", 1.3, 1.3, 2.2, (0.0, 0.0, 2.6), "station", seg=8)
    k.cyl("Station_Placeholder_CoreCap", 0.9, 0.5, 0.5, (0.0, 0.0, 3.95), "station", seg=8)
    for i in range(4):
        a = i * math.pi / 2
        x, y = math.cos(a) * 2.4, math.sin(a) * 2.4
        rot = (0.0, math.pi / 2, 0.0) if i % 2 == 0 else (math.pi / 2, 0.0, 0.0)
        k.cyl("Station_Placeholder_Module_%d" % (i + 1), 0.5, 0.5, 2.0, (x, y, 2.6), "station", seg=8, rot=rot)
    k.cyl("Station_Placeholder_Tether", 0.12, 0.12, 9.0, (0.0, 0.0, -3.0), "frame", seg=6)


def build_exodus():
    col = get_or_create_collection(COLLECTION_NAME, CLEAR_EXISTING)
    mats = build_materials()
    root = create_empty("EXODUS_Root", (0.0, 0.0, 0.0), None, col)
    k = Kit(mats, col, root)
    build_bow(k)
    build_hatch_and_catapult(k)
    build_hangar(k)
    build_midship(k)
    build_cargo(k)
    build_stern(k)
    if SHOW_STATION_PLACEHOLDER:
        build_station_placeholder(k)
    print("[OK] EXODUS 모함 시안: '%s' 컬렉션 (%d 오브젝트)" % (COLLECTION_NAME, len(col.objects)))
    return root


if __name__ == "__main__":
    build_exodus()
