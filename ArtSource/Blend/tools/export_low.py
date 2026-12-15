# v078 사용자 로우폴리 적 함선 (EN03-LOW · EN04-LOW · EN05-LOW · EN06-LOW .blend) → Resources/Ships/EN0x.json
#  블렌더 없이 blendmesh로 직접 읽음 (열린 블렌더 작업을 건드리지 않게). 내보내기 규칙은 예전과 같음:
#  - EN03~05: blend_export.py export_ship 규칙 (배율 EN03 1.56 · EN04 1.5 · EN05 2.6, 재질 이름 → 질감 kind, 박스 UV(미터)) · 납작 음영
#  - EN06: build_ships.py 규칙 (배율 폭 3.6 · 높이 3.96 · 길이 4.32, 아틀라스 UV 그대로, 번호 붙은 작은 장식 합침, 2페이즈 반응로 덧붙임)
#  게임 코드가 부품 이름에 기대는 곳 맞춤:
#  - EN03 방출구 불빛(Cryo_Emitter_Glow)이 로우폴리에선 포신(Cryo_Emitter_Barrel) 앞면 하늘색 면 → 따로 떼어 Cryo_Emitter_Glow 부품으로
#  - EN06 캐터펄트 유도등이 통로 끝까지 긴 막대 하나(L/R) → 예전과 같은 자리 작은 불빛 7개씩(Catapult_GuideLight_L_1 ...)으로 나눔 (차례로 켜지는 연출)
#  v080 EN01 교란 드론 · EN02 외벽 침투병 (사용자 EN01.blend · EN02.blend): 재질을 게임 적 진영 색으로 바꿔 내보냄
#   (올리브 군복색·검은 건메탈 + 임시 폴더 텍스처(없음) → 다른 적 함선과 같은 흰 선체 · 짙은 선체 · 슬레이트 프레임 · 진영 분홍 · 주황 발광)
#   작은 적이라 부품을 몇 덩어리로 합침 (몸 · 약점 · 절단기) → 오브젝트·그리기 수를 줄임
#  실행: python ArtSource/Blend/tools/export_low.py  (numpy 필요)
import os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_ships as bs

SHIPS = {"EN03": 1.56, "EN04": 1.5, "EN05": 2.6}
SHIP_KIND = [("Glow_Cyan", "glowBlue"), ("Glow_Blue", "glowBlue"), ("Glow", "glowOrange"), ("Cavity", "dark"), ("Bore", "dark"),
             ("Hull_Main", "ExtArmor"), ("Armor_White", "ExtArmor"), ("Hull_Dark", "Manifold"), ("Frame_Slate", "Bolted"),
             ("Faction", "Bolted"), ("Cryo_Tank", "IntBulkhead"), ("Polymer", "Manifold"), ("Steel", "Bolted"),
             ("IceBlue", "Bolted"), ("Grey", "Bolted"), ("Gray", "Bolted")]

def kind_small(name):
    for k, v in SHIP_KIND:
        if k in name: return v
    return "ExtArmor"

def plain_groups(path):
    # 아틀라스 없는 작은 함선: 부품 = 오브젝트 하나 · 재질은 이름·색·발광만
    g = bs.reader_groups(path)
    return {n: [({k: v for k, v in m.items() if k != "uv"}, pts, fn) for m, pts, fn in t] for n, t in g.items()}

def split_glow(groups, src, dst, key):
    t = groups.get(src)
    if not t: return
    glow = [x for x in t if key in x[0]["name"]]
    if not glow: return
    groups[src] = [x for x in t if key not in x[0]["name"]]
    groups[dst] = glow
    print("  split", src, "→", dst, len(glow), "tris")

def box(lo, hi, mat):
    # 블렌더 좌표 상자 → Unity 좌표 삼각형 (앞면 규칙: build_ships.add_reactor_blend와 같게 뒤집음)
    lo, hi = np.array(lo, float), np.array(hi, float)
    c = [np.array([x, y, z]) for z in (lo[2], hi[2]) for y in (lo[1], hi[1]) for x in (lo[0], hi[0])]
    faces = [((0, 1, 3, 2), (0, 0, -1)), ((4, 6, 7, 5), (0, 0, 1)), ((0, 4, 5, 1), (0, -1, 0)), ((2, 3, 7, 6), (0, 1, 0)), ((0, 2, 6, 4), (-1, 0, 0)), ((1, 5, 7, 3), (1, 0, 0))]
    out = []
    for (a, b, cc, d), n in faces:
        for tri in ((c[a], c[b], c[cc]), (c[a], c[cc], c[d])):
            pts = [bs.U(p) for p in tri]; nn = bs.U(np.array(n, float))
            if np.dot(np.cross(pts[1] - pts[0], pts[2] - pts[0]), nn) > 0: pts = [pts[0], pts[2], pts[1]]
            out.append((mat, pts, nn))
    return out

def split_guide_lights(groups):
    # 예전 EN06.blend 유도등 자리 (블렌더 y, 길이 0.65) · 5~7번은 지붕 밑이라 없음 (게임이 같은 간격으로 채움)
    ys = [-10.52, -9.35, -8.17, -6.98, -2.27, -1.08, 0.09]
    for side, x0, x1 in (("L", 1.75, 1.89), ("R", -1.89, -1.75)):
        t = groups.pop("Catapult_GuideLight_" + side, None)
        if not t: continue
        m = t[0][0]
        uv0 = m["uv"][0] if "uv" in m else None
        mm = dict(m, uv=[np.array(uv0)] * 3) if uv0 is not None else m
        for k, y in enumerate(ys):
            groups["Catapult_GuideLight_%s_%d" % (side, k + 1)] = box((x0, y, 0.73), (x1, y + 0.65, 0.87), mm)
    print("  guide lights → 7 + 7 boxes")

# 진영 색 (sRGB · EN03~05와 같음)
THEME = {
    "Hull_Main":   ("ExtArmor", (0.7922, 0.8588, 0.8706), 0.0),
    "Hull_Dark":   ("Manifold", (0.5608, 0.6431, 0.6784), 0.0),
    "Frame_Slate": ("Bolted", (0.3216, 0.3765, 0.4196), 0.0),
    "Frame_Deep":  ("Bolted", (0.235, 0.275, 0.31), 0.0),
    "Faction_Pink": ("Bolted", (0.9451, 0.6157, 0.6392), 0.0),
    # 작은 몸의 불빛(분사구·바이저·렌즈)은 육각 분사구 그림(glowOrange) 대신 단색 발광(glow)
    "Glow_Orange": ("glow", (1.0, 0.6196, 0.1725), 3.2),
    "Glow_Core":   ("glow", (1.0, 0.78, 0.45), 3.6),
    "Glow_Lens":   ("glow", (1.0, 0.42, 0.3), 3.0),
}
# 사용자 재질 이름(뒷부분) → 진영 색
REMAP = {
    "EN01": {"OliveArmor": "Hull_Main", "HullFront": "Hull_Main", "Gunmetal": "Hull_Dark", "FrameSteel": "Frame_Slate",
             "HullTop": "Faction_Pink", "HullHazard": "Faction_Pink", "LensGlass": "Glow_Lens", "GlowOrange": "Glow_Orange", "GlowCore": "Glow_Core"},
    "EN02": {"OliveArmor": "Hull_Main", "ChestLower": "Hull_Main", "OliveDark": "Hull_Dark", "CutterSteel": "Hull_Dark", "Gunmetal": "Frame_Slate",
             "FrameSteel": "Frame_Deep", "ChestUpper": "Faction_Pink", "GlowOrange": "Glow_Orange", "GlowCore": "Glow_Core"},
}
SMALL = {"EN01": 1.4, "EN02": 1.0}   # EN01 폭 ~1.7m (예전 상자 드론과 같게) · EN02 키 ~1.77m
# 덩어리: 이름 → 부품 고르기 (위에서부터, 나머지는 Body)
# v084 파괴될 때 머리·팔·다리가 떨어져 나가게 부위별로 나눔 (EN01 다리 4 · EN02 머리·팔 2·다리 2)
MERGE = {
    "EN01": [("Camera", lambda n: n.startswith("Camera_")),                     # 약점 = 렌즈 머리
             ("LegFL", lambda n: n.startswith("Leg_FL_")), ("LegFR", lambda n: n.startswith("Leg_FR_")),
             ("LegBL", lambda n: n.startswith("Leg_BL_")), ("LegBR", lambda n: n.startswith("Leg_BR_"))],
    "EN02": [("Back", lambda n: n.startswith("Back")), ("Cutter", lambda n: n.startswith("BoxCutter_")),   # 약점 = 추진팩 · 절단기 끝 = 사격 자리
             ("Head", lambda n: n.startswith("Head_") or n.startswith("Neck_")),
             ("ArmL", lambda n: n.startswith("Arm_L_")), ("ArmR", lambda n: n.startswith("Arm_R_")),
             ("LegL", lambda n: n.startswith("Leg_L_")), ("LegR", lambda n: n.startswith("Leg_R_"))],
}

def lin(c): return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]

def themed(code, groups):
    out = {}
    for n, t in groups.items():
        key = next((k for k, f in MERGE[code] if f(n)), "Body")
        for m, pts, fn in t:
            src = m["name"].split("_")[-1]
            tgt = REMAP[code].get(src)
            if tgt is None: print("  ! 재질 표에 없음:", m["name"]); tgt = "Hull_Main"
            kind, col, emi = THEME[tgt]
            out.setdefault(key, []).append(({"name": "Mat_%s_%s" % (code, tgt), "col": lin(col), "emi": emi, "kind": kind}, pts, fn))
    return out

def kind_theme(name):
    return THEME[name.split("_", 2)[2]][0]

if __name__ == "__main__":
    for code, s in SMALL.items():
        g = themed(code, plain_groups(os.path.join(bs.BL, code + ".blend")))
        bs.check_winding(g)
        bs.export(code, g, s, kind_theme)
    if "--small" in sys.argv: sys.exit(0)
    BL = bs.BL
    for code, s in SHIPS.items():
        g = plain_groups(os.path.join(BL, code + "-LOW.blend"))
        if code == "EN03": split_glow(g, "Cryo_Emitter_Barrel", "Cryo_Emitter_Glow", "Glow")
        bs.check_winding(g)
        bs.export(code, g, s, kind_small)
    en06 = bs.reader_groups(os.path.join(BL, "EN06-LOW.blend"))
    split_guide_lights(en06)
    en06 = bs.merge_numbered(en06)
    bs.add_reactor_blend(en06)
    bs.check_winding(en06)
    bs.export("EN06", en06, bs.EN06_SCALE, bs.kind_en06)
