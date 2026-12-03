# v042 EN06 배틀크루저 · EN06-A 함재 요격기: 사용자 생성 스크립트(ArtSource/Blend/en06_*_blender.py) → Unity JSON (Resources/Ships)
#  블렌더 없이 fakebpy로 스크립트를 그대로 돌림 (블렌더에서 열어 둔 작업을 건드리지 않게). 내보내기 규칙은 blend_export.py export_ship과 같음
#  - 좌표 (x, y, z) → (-x, z, -y), 납작 음영, 박스 UV(미터), 부품 = 오브젝트 하나 (이름 끝 숫자만 다른 작은 장식 3개 이상은 하나로 합침)
#  - 배율: EN06 ×3.6 (v043 두 배, 길이 ~94m) · EN06A ×1.2 (~4.1m)
#  - v043 EN06 재질은 큰 판재 텍스처(panelLight·panelDark·panelBand, make_ship_tex.py) → 작은 정거장 텍스처 반복(블록 느낌)을 없앰
#  - v043 발광 부품 면이 다른 부품 면과 같은 평면이면(분사구 불빛 ↔ 테두리) 법선 쪽으로 조금 띄움 (z-fighting 깜빡임)
#  - v043 주인공 기체 HERO01: 사용자 .blend(ArtSource/Blend/GeneralVessel.blend)를 blendmesh로 직접 읽음 ×2. 링 본체는 x=0 평면으로 잘라 좌우 반쪽(벌어짐) · v046 선체 질감 = 정거장 도트 판재
#  - EN06A 배색은 사용자 이미지 기준으로 바꿈 (흰색 → 연청회 · 주황 띠 → 진영 분홍 · 하늘색 발광 → 주황 발광)
#  - EN06에 2페이즈 '중앙 반응로 코어'를 덧붙임 (발사 통로 뒤 방폭문 안, 열리면 앞으로 밀려 나옴)
#  실행: python ArtSource/Blend/tools/build_ships.py  (numpy·scipy 필요)
import json, os, re, sys, types
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import fakebpy
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
BL = os.path.join(ROOT, "ArtSource", "Blend")
OUT = os.path.join(ROOT, "Assets", "Resources", "Ships")

SHIP_KIND = [("Reactor", "glow"), ("Glow_Cyan", "glowBlue"), ("Glow_Blue", "glowBlue"), ("Glow", "glowOrange"), ("Cavity", "dark"), ("Bore", "dark"),
             ("Hull_Main", "ExtArmor"), ("Armor_White", "ExtArmor"), ("Hull_Dark", "Manifold"), ("Frame_Slate", "Bolted"),
             ("Faction", "Bolted"), ("Polymer", "Manifold"), ("Steel", "Bolted"), ("Grey", "Bolted"), ("Gray", "Bolted")]

def kind_of(name):
    for k, v in SHIP_KIND:
        if k in name: return v
    return "ExtArmor"

# v043 큰 함선: 흰 선체 → panelLight, 짙은 선체·프레임 → panelDark, 진영 띠 → panelBand (8m·4m 한 장, 밉맵)
BIG_KIND = {"ExtArmor": "panelLight", "Manifold": "panelDark", "Bolted": "panelDark"}
def kind_big(name):
    if "Faction" in name: return "panelBand"
    k = kind_of(name)
    return BIG_KIND.get(k, k)

# v043 주인공 기체: 캐노피 유리 · 발광 / v046 선체는 정거장과 같은 도트 판재(Hull 질감, 1px = 5cm, 색은 그대로 곱함)
#  흰·밝은 회색 → ExtArmor · 회색 · 붉은 띠 → Bolted · 짙은 회색 → Manifold (v043 toon = 거의 민무늬라 밋밋함)
HERO_SKIN = [("Hull_White", "ExtArmor"), ("Hull_Light", "ExtArmor"), ("Hull_Gray", "Bolted"), ("Accent_Red", "Bolted"), ("Hull_Dark", "Manifold")]
def kind_hero(name):
    if "Glow" in name: return "glow"
    if "Glass" in name: return "glass"
    if "Cavity" in name: return "dark"
    for k, v in HERO_SKIN:
        if k in name: return v
    return "ExtArmor"

INTERCEPTOR_PALETTE = {
    "hull_white":    ("Mat_EN06A_Hull_Main",    "#C9D6DB", 0.08, 0.50, 0.0),
    "hull_gray":     ("Mat_EN06A_Frame_Slate",  "#6F7D88", 0.22, 0.52, 0.0),
    "hull_dark":     ("Mat_EN06A_Hull_Dark",    "#56626C", 0.38, 0.46, 0.0),
    "cavity_dark":   ("Mat_EN06A_Cavity_Dark",  "#1F252B", 0.15, 0.35, 0.0),
    "canopy_glass":  ("Mat_EN06A_Cavity_Glass", "#22303A", 0.25, 0.14, 0.0),
    "accent_orange": ("Mat_EN06A_Faction_Pink", "#F19DA3", 0.05, 0.45, 0.0),
    "glow_cyan":     ("Mat_EN06A_Glow_Orange",  "#FF9E2C", 0.00, 0.18, 4.5),
}

def run_script(path, palette=None, extra=None):
    bpy = fakebpy.install()
    src = open(path, encoding="utf-8").read()
    g = {"__name__": "en06_build"}
    exec(compile(src, path, "exec"), g)
    if palette: g["PALETTE"].clear(); g["PALETTE"].update(palette)
    fn = next(v for k, v in g.items() if k.startswith("build_en06") and callable(v))
    root = fn()
    if extra: extra(g, root)
    return [o for o in bpy.data.objects.values() if isinstance(o.data, fakebpy.Mesh) and o.data.faces]

def add_reactor(g, root):
    # 중앙 반응로 코어 (2페이즈): 방폭문(LaunchTrench_RearDoor*, y 1.6~1.7) 바로 뒤 선체 안. 게임에서 앞(-y)으로 1.5m 밀려 나와 통로에 드러남
    col = g["bpy"].data.collections[g["COLLECTION_NAME"]]
    mats = g["build_materials"]()
    m = g["bpy"].data.materials.new("Mat_EN06_Reactor_Glow")
    m.node_tree.nodes[0].inputs["Base Color"].default_value = g["hex_to_linear_rgba"]("#FF7A8C")
    m.node_tree.nodes[0].inputs["Emission Color"].default_value = g["hex_to_linear_rgba"]("#FF7A8C")
    m.node_tree.nodes[0].inputs["Emission Strength"].default_value = 4.0
    g["make_cylinder"]("Reactor_Core", radius_bottom=0.55, radius_top=0.55, depth=1.15, segments=8, location=(0.0, 2.45, 2.05), roll=3.14159 / 8, mat=m, col=col, parent=root)
    for nm, z in (("Reactor_FrameTop", 2.70), ("Reactor_FrameBot", 1.40)):
        g["make_cylinder"](nm, radius_bottom=0.72, radius_top=0.72, depth=0.16, segments=8, location=(0.0, 2.45, z), roll=3.14159 / 8, mat=mats["frame_slate"], col=col, parent=root)

def srgb(c): return [round(1.055 * (x ** (1 / 2.4)) - 0.055 if x > 0.0031308 else 12.92 * x, 4) for x in c]

def mat_info(mat):
    # fakebpy 재질 → {name, col(선형), emi}
    if mat is None: return {"name": "Material", "col": [0.6, 0.6, 0.6], "emi": 0.0}
    n = mat.node_tree.nodes[0]
    c = list(n.inputs["Base Color"].default_value)[:3]
    ec = n.inputs["Emission Color"].default_value; es = n.inputs["Emission Strength"].default_value
    return {"name": mat.name, "col": c, "emi": round(es, 3) if max(ec[:3]) > 0.01 else 0.0}

def U(p): return np.array([-p[0], p[2], -p[1]])

def tris_of(o):
    off = o.world_offset()
    V = [np.array(v) + off for v in o.data.verts]
    mat = mat_info(o.data.materials[0] if o.data.materials else None)
    out = []
    for f in o.data.faces:
        P = [V[i] for i in f]
        N = fakebpy._newell(P)
        for i in range(1, len(P) - 1):
            out.append((mat, [U(P[0]), U(P[i]), U(P[i + 1])], U(N)))
    return out

def objs_to_groups(objs):
    # 부품 = 오브젝트 하나. 이름 끝 숫자만 다른 것이 3개 이상이면 하나로 합침
    base = lambda n: re.sub(r"_\d+$", "", n)
    counts, groups = {}, {}
    for o in objs: counts[base(o.name)] = counts.get(base(o.name), 0) + 1
    for o in objs:
        k = base(o.name) if counts[base(o.name)] >= 3 else o.name
        groups.setdefault(k, []).extend(tris_of(o))
    return groups

def is_glow(m): return m["emi"] > 0.01 or "Glow" in m["name"] or "Reactor" in m["name"]

def fix_coplanar(groups, eps=0.004, push=0.03):
    # 발광 부품 면이 다른 부품의 같은 쪽을 보는 면과 한 평면에 겹치면 → 그 법선 쪽으로 부품째 push만큼 띄움
    names, T, Nn, D = [], [], [], []
    for name, t in groups.items():
        for m, pts, fn in t:
            if is_glow(m): continue
            n = fn / (np.linalg.norm(fn) or 1)
            names.append(name); T.append(np.array(pts)); Nn.append(n); D.append(n @ pts[0])
    if not T: return
    T = np.array(T); Nn = np.array(Nn); D = np.array(D); names = np.array(names)
    lo, hi = T.min(1), T.max(1)
    for name, t in groups.items():
        shift = np.zeros(3); hits = 0
        for m, pts, fn in t:
            if not is_glow(m): continue
            n = fn / (np.linalg.norm(fn) or 1); d = n @ pts[0]
            P = np.array(pts); plo, phi = P.min(0) - 1e-3, P.max(0) + 1e-3
            sel = (Nn @ n > 0.999) & (np.abs(D - d) < eps) & (names != name) & np.all(lo <= phi, 1) & np.all(hi >= plo, 1)
            if sel.any(): shift += n; hits += 1
        if hits:
            v = shift / (np.linalg.norm(shift) or 1) * push
            groups[name] = [(m, [p + v for p in pts], fn) for m, pts, fn in t]
            print("  coplanar fix:", name, hits, "faces → push", np.round(v, 3))

def box_uv(p, fn):
    ax, ay, az = abs(fn[0]), abs(fn[1]), abs(fn[2])
    if ax >= ay and ax >= az: return (p[2] * (1 if fn[0] > 0 else -1), p[1])
    if ay >= az: return (p[2], p[0] * (1 if fn[1] > 0 else -1))
    return (p[0] * (-1 if fn[2] > 0 else 1), p[1])

def export(code, groups, s, kind_fn=kind_of):
    fix_coplanar(groups)
    allp = np.array([p for t in groups.values() for _, pts, _ in t for p in pts])
    a, b = allp.min(0), allp.max(0); c = (a + b) * 0.5
    mats, parts = {}, []
    for name, t in sorted(groups.items()):
        pp = np.array([p for _, pts, _ in t for p in pts]); pc = (pp.min(0) + pp.max(0)) * 0.5
        V, N, UV, subs = [], [], [], {}
        for mat, pts, fn in t:
            key = mat["name"]
            if key not in mats: mats[key] = (len(mats), {"name": key, "kind": kind_fn(key), "col": srgb(mat["col"]), "emi": mat["emi"]})
            bi = len(V) // 3
            for p in pts:
                q = (p - pc) * s
                V += [round(float(x), 4) for x in q]
                N += [round(float(x), 3) for x in fn]
                u = box_uv(q, fn); UV += [round(float(u[0]), 4), round(float(u[1]), 4)]
            subs.setdefault(mats[key][0], []).extend([bi, bi + 2, bi + 1])
        q = (pc - c) * s
        parts.append({"name": name, "pos": [round(float(x), 4) for x in q], "v": V, "n": N, "uv": UV, "subs": [{"m": k, "t": v} for k, v in subs.items()]})
    sz = (b - a) * s
    ml = [info for _, info in sorted(mats.values(), key=lambda x: x[0])]
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, code + ".json")
    json.dump({"size": [round(float(x), 3) for x in sz], "mats": ml, "parts": parts}, open(path, "w", encoding="utf-8"), separators=(",", ":"))
    print(code, len(groups), "groups →", len(parts), "parts", [round(float(x), 2) for x in sz], os.path.getsize(path), "bytes")
    return path

# ── v043 주인공 기체 (GeneralVessel.blend) ──
def reader_groups(path):
    from blendmesh import Reader
    r = Reader(path)
    groups = {}
    for name, tris in r.meshes():
        out = []
        for m, t in tris:
            n = np.cross(t[1] - t[0], t[2] - t[0]); l = np.linalg.norm(n)
            if l < 1e-12: continue
            mi = {"name": m["name"], "col": list(m["col"]), "emi": m["emi"]} if m else {"name": "Material", "col": [0.6, 0.6, 0.6], "emi": 0.0}
            out.append((mi, [U(p) for p in t], U(n / l)))
        groups[name] = out
    return groups

def clip_poly(P, sgn):
    # 다각형 P를 sgn·x >= 0 쪽만 남김 (Sutherland–Hodgman)
    out = []
    for i in range(len(P)):
        a, b = P[i], P[(i + 1) % len(P)]
        da, db = sgn * a[0], sgn * b[0]
        if da >= 0: out.append(a)
        if (da >= 0) != (db >= 0):
            t = da / (da - db); out.append(a + (b - a) * t)
    return out

def split_ring(groups, name, left, right):
    # 링 본체를 x=0 평면으로 반 자름 (Unity -x = 기체 왼쪽 = 블렌더 +x '_L'). 잘린 면은 단면 볼록 껍질로 막음
    from scipy.spatial import ConvexHull
    src = groups.pop(name)
    halves = {left: [], right: []}
    cut, cut_mat = [], None
    for m, pts, fn in src:
        P = [np.array(p) for p in pts]
        for key, sg in ((left, -1.0), (right, 1.0)):
            Q = clip_poly(P, sg)
            for i in range(1, len(Q) - 1):
                tri = [Q[0], Q[i], Q[i + 1]]
                if np.linalg.norm(np.cross(tri[1] - tri[0], tri[2] - tri[0])) > 1e-9: halves[key].append((m, tri, fn))
        xs = [p[0] for p in P]
        if min(xs) < -1e-6 and max(xs) > 1e-6:
            for i in range(3):
                a, b = P[i], P[(i + 1) % 3]
                if (a[0] < 0) != (b[0] < 0): cut.append(a + (b - a) * (a[0] / (a[0] - b[0])))
            cut_mat = m
    if len(cut) >= 3:
        Y = np.array([[p[1], p[2]] for p in cut])
        h = ConvexHull(Y)
        loop = [np.array([0.0, Y[i][0], Y[i][1]]) for i in h.vertices]
        c = sum(loop) / len(loop)
        for key, nx in ((left, 1.0), (right, -1.0)):   # 왼쪽 반쪽의 잘린 면은 +x를 봄
            fn = np.array([nx, 0.0, 0.0])
            for i in range(len(loop)):
                a, b = loop[i], loop[(i + 1) % len(loop)]
                tri = [c, a, b]
                # 앞면 규칙(Unity): 내보낼 때 [0,2,1] 순서 → 그 순서의 외적이 fn 쪽 (= 원래 순서 외적은 fn 반대)
                if np.dot(np.cross(tri[1] - tri[0], tri[2] - tri[0]), fn) > 0: tri = [c, b, a]
                halves[key].append((cut_mat, tri, fn))
    groups.update(halves)
    print("  ring split:", {k: len(v) for k, v in halves.items()}, "cap", len(cut))

def check_winding(groups):
    # 내보낸 순서([0,2,1])의 외적이 법선 쪽이어야 앞면 (원래 순서 외적이 법선과 같은 쪽이면 뒤집힌 면)
    bad, tot, where = 0, 0, {}
    for name, t in groups.items():
        for m, pts, fn in t:
            c = np.cross(pts[1] - pts[0], pts[2] - pts[0]); tot += 1
            if np.dot(c, fn) > 0: bad += 1; where[name] = where.get(name, 0) + 1
    print("  winding: %d / %d tris flipped" % (bad, tot), where)

HERO_SCALE = 2.0

if __name__ == "__main__":
    export("EN06", objs_to_groups(run_script(os.path.join(BL, "en06_battlecruiser_blender.py"), extra=add_reactor)), 3.6, kind_big)
    export("EN06A", objs_to_groups(run_script(os.path.join(BL, "en06_interceptor_blender.py"), palette=INTERCEPTOR_PALETTE)), 1.2)
    hero = reader_groups(os.path.join(BL, "GeneralVessel.blend"))
    split_ring(hero, "BoosterRing_MainBody", "Ring_MainBody_L", "Ring_MainBody_R")
    check_winding(hero)
    export("HERO01", hero, HERO_SCALE, kind_hero)
