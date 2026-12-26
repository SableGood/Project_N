# v081 플레이어 모함 EXODUS (사용자 Vessel.blend) → Resources/Ships/MS01.json
#  블렌더 없이 blendmesh로 직접 읽음. 사용자 재질은 아틀라스 1장(MAT_EXODUS_Flagship_PBR, 임시 폴더 PNG라 파일 없음)
#  → 삼각형마다 UV가 든 아틀라스 칸(UV_PATCH)으로 재질을 나눔
#  v082 v081은 칸마다 정거장 도트 판재(Hull.Skin)를 6배로 입혀 누더기처럼 보였음 → 사용자 아틀라스 칸 그대로(exodus_tex.py가 떼어 내
#       정거장 팔레트로 옮긴 반복 텍스처 ms_<칸>, 1px ≈ 4.6cm) + 사용자 스크립트와 같은 박스 투영(좌우 대칭 |x|, 블렌더 6.25 = 한 장)
#  - 배율 7.5 (블렌더 36 → 270m · 정거장 우물 안쪽 ~38m에 처음 정거장(지름 ~28m)이 들어가고, 캐터펄트 통로 ~18m에 HERO01(15m)이 들어감)
#  - 부품: Hull(움직이지 않는 전부) · Hatch/HatchGlow(함수 해치, 닫힌 자세로 돌려 내보냄 → 게임이 경첩을 축으로 엶)
#          Clamp_FL/FR/BL/BR(우물 도킹 클램프, 정거장 사출 때 바깥으로 물러남) · RailGlow(통로 전자기 레일, 출격 때 밝힘)
#          GuideLight(통로 천장 주황 유도등) · EngineGlow(이온 추진기 고리 4개, 추력에 따라 밝기)
#          v083 BridgeGlass(함교 앞·옆 창 유리, 사용자 MAT_EXODUS_BridgeGlass → 반투명 kind "window")
#  v083 사용자 새 모델: 뒤 선체 안 2층 = 정비창(RepairBay, 아래) · 조병창(Armory, 위) · 함교 안 2층(L1 홀로 탁자·서버 / L2 조타석·함장석)
#  v088 정비창 로봇팔(사용자 RoboArm 받침·아래팔·윗팔) · 우주복 공구 팔 둘(받침·윗팔·아래팔) = 관절 자리를 원점으로 따로 내보냄 → 메뉴에서 움직임 (MenuWeld)
#  v085 방 안 디테일 (vessel_detail.py): 소품 재질(정거장 밀도 소품 텍스처 interior_tex.py) · 화면 그림 · 우주복 행거 · 무기 진열 탁자 · 홀로 투사기 · 배관·등
#  - 기준점(경첩 · 캐터펄트 · 우물 · 분사구 · 함교)은 Unity 좌표로 찍어 줌 → Mothership.cs 상수 (C# 줄 그대로)
#  실행: python ArtSource/Blend/tools/export_vessel.py
import os, sys, json, math
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_ships as bs
from blendmesh import Reader
import vessel_detail as vd

CODE, SCALE = "MS01", 7.5
PATCH = {
    "hull_light": (0.01, 0.49, 0.51, 0.99), "hull_mid": (0.51, 0.99, 0.51, 0.99), "hull_dark": (0.01, 0.49, 0.26, 0.49),
    "cargo_white": (0.51, 0.99, 0.26, 0.49), "nozzle_metal": (0.01, 0.34, 0.01, 0.24), "louver_vent": (0.36, 0.64, 0.01, 0.24),
    "cavity_dark": (0.66, 0.77, 0.01, 0.24), "copper": (0.79, 0.89, 0.01, 0.24), "amber_core": (0.91, 0.99, 0.13, 0.24),
    "thruster_blue": (0.91, 0.99, 0.01, 0.11),
}
# 아틀라스 칸 → 게임 질감 · 색(sRGB) · 발광 (정거장 팔레트: 밝은 회백 외장 · 회색 배관 · 슬레이트 볼트판 · 흰 화물 · 주황/하늘 불빛)
THEME = {
    "hull_light":    ("ms_hull_light", (1.0, 1.0, 1.0), 0.0),
    "hull_mid":      ("ms_hull_mid", (1.0, 1.0, 1.0), 0.0),
    "hull_dark":     ("ms_hull_dark", (1.0, 1.0, 1.0), 0.0),
    "cargo_white":   ("ms_cargo_white", (1.0, 1.0, 1.0), 0.0),
    "nozzle_metal":  ("ms_nozzle_metal", (1.0, 1.0, 1.0), 0.0),
    "louver_vent":   ("ms_louver_vent", (1.0, 1.0, 1.0), 0.0),
    "cavity_dark":   ("dark", (0.10, 0.12, 0.14), 0.0),
    "copper":        ("dark", (0.62, 0.43, 0.26), 0.0),
    "amber_core":    ("glow", (1.0, 0.64, 0.18), 3.0),
    "thruster_blue": ("glow", (0.36, 0.76, 1.0), 3.0),
}
# v083 방 안쪽 면 = 정거장 격납고 실내 텍스처 (바닥판 · 회로 벽 · 천장판, Resources/Hull/hangar_* → Ships/Tex/ms_int_*, 정거장 격납고 모듈과 같은 무늬)
#  방 껍데기 부품(바닥·벽·천장)의 면 중 방 상자 안쪽을 보는 면만 (가구·소품은 선체 판재 그대로)
ROOMS = {   # 블렌더 좌표 (x0, x1, y0, y1, z0, z1)
    "repair": (-3.36, 3.36, 5.0, 10.2, 1.2, 3.12),
    "armory": (-3.36, 3.36, 5.0, 10.2, 3.12, 4.92),
    "bridge": (-1.62, 1.62, 5.65, 8.8, 5.3, 6.86),
}
SHELL = ("Aft_Hull_", "Armory_DeckFloor", "RepairBay_DeckFloor", "Bridge_FloorDeckBase", "Bridge_L1_FloorMat", "Bridge_L2_CockpitFloor",
         "Bridge_FrontLowerWall", "Bridge_LowerSideWall", "Bridge_RearBulkheadWall", "Bridge_UpperSideSill", "Bridge_RoofArmor")
INT = {"floor": ("ms_int_floor", (0.86, 0.88, 0.9)), "wall": ("ms_int_wall", (0.92, 0.93, 0.95)), "ceil": ("ms_int_ceil", (0.8, 0.82, 0.85))}

def interior(name, t, n):
    # 방 껍데기의 안쪽 면이면 "floor" / "wall" / "ceil"
    if not name.startswith(SHELL): return None
    c = (t[0] + t[1] + t[2]) / 3
    for x0, x1, y0, y1, z0, z1 in ROOMS.values():
        if not (x0 <= c[0] <= x1 and y0 <= c[1] <= y1 and z0 <= c[2] <= z1): continue
        mid = np.array([(x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2])
        if np.dot(n, mid - c) <= 0: continue
        return "floor" if n[2] > 0.7 else "ceil" if n[2] < -0.7 else "wall"
    return None

HINGE = np.array([0.0, -17.0, 1.76])

def lin(c): return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]

def patch_of(uv):
    if uv is None: return "hull_dark"
    c = np.mean(np.array(uv, float), axis=0)
    for k, (u0, u1, v0, v1) in PATCH.items():
        if u0 <= c[0] <= u1 and v0 <= c[1] <= v1: return k
    return "hull_dark"

def close_hatch(p):
    # 경첩(블렌더 X축)을 축으로 −90° → 펼친 경사로가 위로 서서 함수 앞을 막음
    d = p - HINGE
    return HINGE + np.array([d[0], d[2], -d[1]])

def part_of(n):
    if n.startswith("Bow_NoseHatch_EMStrip"): return "HatchGlow"
    if n.startswith("Bow_NoseHatch_") and "HingeKnuckle" not in n: return "Hatch"
    if n.startswith("Well_DockingClamp_"): return "Clamp_" + n.split("_")[-1]
    if n.startswith("Catapult_EMRail_Glow"): return "RailGlow"
    if n.startswith("Catapult_BayGuideLight"): return "GuideLight"
    if n.endswith("_IonPlasmaRing"): return "EngineGlow"
    if n.startswith("RepairBay_RoboArm_"): return n[len("RepairBay_"):]   # v088 정비창 로봇팔 (받침 · 아래팔 · 윗팔) = 관절마다 따로 (메뉴에서 움직임)
    return "Hull"

# v088 따로 움직이는 부품의 축(관절) 자리 (블렌더 좌표) → 부품 원점 (없으면 부품 상자 가운데)
PIVOTS = {"RoboArm_Base": (-1.45, 6.65, 1.32), "RoboArm_Lower": (-1.45, 6.65, 1.54), "RoboArm_Upper": (-1.2, 6.72, 2.12)}

def box_uv(p, n):
    # 사용자 스크립트 apply_box_uv_to_patch와 같은 투영 (블렌더 좌표) · 단위 = 게임 m (한 장 = 46.875m)
    #  윗면/밑면 (x, y) · 옆면 (y, z) · 앞뒤면 (x, z)
    #  v147 예전 = 좌우 대칭 |x|: 가운데를 가로지르는 면(갑판·방 바닥·함수 앞면, 겉넓이의 34%)은 양 끝이 같은 u가 돼 텍스처가 한 줄로 늘어났음 → 그냥 x
    ax, ay, az = abs(n[0]), abs(n[1]), abs(n[2])
    x = p[0]
    if az >= ax and az >= ay: u, v = x, p[1]
    elif ax >= ay and ax >= az: u, v = p[1], p[2]
    else: u, v = x, p[2]
    return u * SCALE, v * SCALE

def export(groups, s):
    # build_ships.export와 같되 UV = 사용자 박스 투영 (블렌더 좌표에서 · 아래 groups 점은 Unity 축이라 되돌려 계산)
    allp = np.array([p for t in groups.values() for _, pts, *_ in t for p in pts])
    a, b = allp.min(0), allp.max(0); c = (a + b) * 0.5
    mats, parts = {}, []
    for name, t in sorted(groups.items()):
        pp = np.array([p for _, pts, *_ in t for p in pts]); pc = (pp.min(0) + pp.max(0)) * 0.5
        pv = PIVOTS.get(name, vd.PIVOTS.get(name))
        if pv is not None: pc = bs.U(np.array(pv, float))   # v088 관절 자리
        V, N, UV, subs = [], [], [], {}
        for mat, pts, fn, *ex in t:
            key = mat["name"]
            if key not in mats:
                info = {"name": key, "kind": mat["kind"], "col": bs.srgb(mat["col"]), "emi": mat["emi"]}
                if mat.get("tex"): info["tex"] = mat["tex"]   # v085 화면 그림 모음 (kind "atlas")
                mats[key] = (len(mats), info)
            bi = len(V) // 3
            nf = np.asarray(fn, float); nf = nf / (np.linalg.norm(nf) or 1)
            for vi, p in enumerate(pts):
                q = (p - pc) * s
                V += [round(float(x), 4) for x in q]
                N += [round(float(x), 3) for x in nf]
                if ex and ex[0] is not None: u = ex[0][vi]   # v085 화면: 그림 모음 칸 uv 그대로
                else: u = box_uv(np.array([-p[0], -p[2], p[1]]), np.array([-nf[0], -nf[2], nf[1]]))   # Unity 축 (−x, z, −y) → 블렌더 (x, y, z)
                UV += [round(float(u[0]), 4), round(float(u[1]), 4)]
            subs.setdefault(mats[key][0], []).extend([bi, bi + 2, bi + 1])
        q = (pc - c) * s
        parts.append({"name": name, "pos": [round(float(x), 4) for x in q], "v": V, "n": N, "uv": UV, "subs": [{"m": k, "t": v} for k, v in subs.items()]})
    ml = [info for _, info in sorted(mats.values(), key=lambda x: x[0])]
    path = os.path.join(bs.OUT, CODE + ".json")
    json.dump({"size": [round(float(x), 3) for x in (b - a) * s], "mats": ml, "parts": parts}, open(path, "w", encoding="utf-8"), separators=(",", ":"))
    print(CODE, len(parts), "parts", [round(float(x), 2) for x in (b - a) * s], os.path.getsize(path), "bytes")
    return c

def anchors(c, s):
    def A(p):
        q = (bs.U(np.array(p, float)) - c) * s
        return "new Vector3(%.2ff, %.2ff, %.2ff)" % tuple(float(x) for x in q)
    pts = {
        # 함수 해치 경첩 · 캐터펄트 왕복대 위(기체 바닥이 닿는 높이) · 통로 입구 · 경사로 끝 · 통로 안 높이 가운데
        "Hinge": HINGE, "RailStart": (0, -6.2, 1.96), "Mouth": (0, -17.0, 1.96), "RampTip": (0, -19.28, 1.96), "TunnelMid": (0, -10.6, 2.86),
        # 우물: 정거장 자리 (사령부 = 원점, 위 +7m · 아래 테더 −21m를 우물 높이 가운데에) · 우물 바닥(열린 아래)
        "Seat": (0, 0.65, 3.47), "WellBottom": (0, 0.65, 0.0),
        # 이온 추진기 고리 (뒤로 뿜음) · 함교 앞창 안 눈높이 · 우물 경고등 기둥 끝
        "NozzleLU": (4.45, 15.5, 4.58), "NozzleLL": (4.45, 15.5, 2.02), "NozzleRU": (-4.45, 15.5, 4.58), "NozzleRL": (-4.45, 15.5, 2.02),
        "BridgeEye": (0.0, 6.5, 6.68), "Beacon": (-3.02, -3.05, 6.42),
        # 자세 제어: 함수 위·아래 모서리(앞으로 뿜음 = 감속) · 우물 아래 네 귀(아래로 뿜음 = 떠오름)
        "RcsBowUL": (1.7, -16.9, 5.1), "RcsBowUR": (-1.7, -16.9, 5.1), "RcsBowLL": (2.3, -14.6, 0.3), "RcsBowLR": (-2.3, -14.6, 0.3),
        "RcsBellyFL": (3.3, -3.2, 0.05), "RcsBellyFR": (-3.3, -3.2, 0.05), "RcsBellyBL": (3.3, 4.6, 0.05), "RcsBellyBR": (-3.3, 4.6, 0.05),
    }
    pts.update(vd.anchors())   # v085 우주복 행거 · 무기 탁자 · 홀로그램 · 카메라
    for k, p in pts.items(): print("        public static readonly Vector3 %s = %s;" % (k, A(p)))

def check_winding(groups):
    bad, tot = 0, 0
    for t in groups.values():
        for m, pts, fn, *_ in t:
            c = np.cross(pts[1] - pts[0], pts[2] - pts[0]); tot += 1
            if np.dot(c, fn) > 0: bad += 1
    print("  winding: %d / %d tris flipped" % (bad, tot))

# v085 화면 칸 (이름 → 그림 모음 칸 · 없으면 모양으로: 가로로 길면 띠)
SCREEN_CELL = {"HelmScreen_C": "strip_nav", "HelmScreen_L": "radar", "HelmScreen_R": "graph", "OverheadScreen_+": "text", "OverheadScreen_-": "bars",
               "SideScreen_L": "strip_wave", "SideScreen_R": "strip_nav", "RepairBay_Screen_1": "suit", "RepairBay_Screen_2": "graph",
               "RepairBay_Screen_3": "bars", "RepairBay_Screen_4": "text", "ControlMonitor": "weapon"}

def screen_tris(name, tris):
    # 화면 상자: 가장 넓은 맞은편 두 면 = 화면 그림 · 나머지 = 테두리(콘솔)
    faces = {}
    for t in tris:
        n = np.cross(t[1] - t[0], t[2] - t[0]); l = np.linalg.norm(n)
        if l < 1e-12: continue
        n = n / l; key = tuple(np.round(n, 2))
        f = faces.setdefault(key, [n, 0.0, []]); f[1] += l / 2; f[2].append(t)
    best = max(faces, key=lambda k: faces[k][1])
    nb = faces[best][0]
    cell = next((v for k, v in SCREEN_CELL.items() if k in name), None)
    out = []
    for key, (n, area, ts) in faces.items():
        if abs(np.dot(n, nb)) > 0.95 and area > faces[best][1] * 0.8:
            pts = [p for t in ts for p in t]
            c = cell
            if c is None:
                P = np.array(pts); ext = np.sort(P.max(0) - P.min(0))[::-1]
                c = "strip_wave" if ext[0] / max(1e-6, ext[1]) >= 3.5 else "text"
            f = vd.fit_face(pts, n, c)
            out += [(vd.MAT["screen"], t, n, [f(p) for p in t]) for t in ts]
        else:
            out += [(vd.MAT["console"], t, n, None) for t in ts]
    return out

if __name__ == "__main__":
    r = Reader(os.path.join(bs.BL, "Vessel.blend"))
    groups = {}
    for name, tris in r.meshes():
        part = part_of(name)
        if name == "Bridge_L2_HoloBeam": continue   # v088 탁자 위 하늘색 빛기둥 (메뉴 홀로그램 아래 큰 하늘색 덩어리로 보여 거슬림) → 없앰 (투사 빛줄기는 게임이 그림)
        if vd.is_screen(name):   # v085 화면 그림
            for mi, t, n, uv in screen_tris(name, [[np.array(p, float) for p in t] for _, t in tris]):
                groups.setdefault("Hull", []).append((mi, [bs.U(p) for p in t], bs.U(n), uv))
            continue
        for k, (m, t) in enumerate(tris):
            t = [np.array(p, float) for p in t]
            if "Glass" in (m or {}).get("name", ""):
                n = np.cross(t[1] - t[0], t[2] - t[0]); l = np.linalg.norm(n)
                if l < 1e-12: continue
                mi = {"name": "Mat_MS_glass", "kind": "window", "col": lin((0.06, 0.12, 0.16)), "emi": 0.0}
                groups.setdefault("BridgeGlass", []).append((mi, [bs.U(p) for p in t], bs.U(n / l)))
                continue
            if part in ("Hatch", "HatchGlow"): t = [close_hatch(p) for p in t]
            n = np.cross(t[1] - t[0], t[2] - t[0]); l = np.linalg.norm(n)
            if l < 1e-12: continue
            pk = patch_of(r.uvs[name][k])
            kind, col, emi = THEME[pk]
            mi = {"name": "Mat_MS_" + pk, "kind": kind, "col": lin(col), "emi": emi}
            if name in ("Bridge_L2_HoloScreen", "Bridge_L1_HoloTop") and pk == "thruster_blue":   # v088 홀로 탁자 윗면: 너무 밝은 하늘색 → 어둑한 청록
                mi = {"name": "Mat_MS_holo_table", "kind": "glow", "col": lin((0.12, 0.3, 0.38)), "emi": 0.8}
            room = interior(name, t, n / l) if part == "Hull" else None
            if room is not None:
                kind, col = INT[room]
                mi = {"name": "Mat_MS_int_" + room, "kind": kind, "col": lin(col), "emi": 0.0}
            elif part == "Hull" or part.startswith("RoboArm_"):
                pm = vd.prop_mat(name, n / l)   # v085 방 안 소품 재질
                if pm is not None: mi = vd.MAT[pm]
            groups.setdefault(part, []).append((mi, [bs.U(p) for p in t], bs.U(n / l)))
    def add(key, items, part="Hull"):   # v085 덧붙이는 모델 · v088 part = 따로 움직이는 부품
        for it in items:
            t, n = it[0], it[1]; uv = it[2] if len(it) > 2 else None
            groups.setdefault(part, []).append((vd.MAT[key], [bs.U(np.asarray(p, float)) for p in t], bs.U(np.asarray(n, float)), uv))
    nh = len(groups.get("Hull", []))
    vd.build(add)
    print("  detail +%d tris" % (len(groups["Hull"]) - nh))
    check_winding(groups)
    c = export(groups, SCALE)
    anchors(c, SCALE)
