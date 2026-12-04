# v042 EN06 배틀크루저 · EN06-A 함재 요격기: 사용자 생성 스크립트(ArtSource/Blend/en06_*_blender.py) → Unity JSON (Resources/Ships)
#  블렌더 없이 fakebpy로 스크립트를 그대로 돌림 (블렌더에서 열어 둔 작업을 건드리지 않게). 내보내기 규칙은 blend_export.py export_ship과 같음
#  - 좌표 (x, y, z) → (-x, z, -y), 납작 음영, 박스 UV(미터), 부품 = 오브젝트 하나 (이름 끝 숫자만 다른 작은 장식 3개 이상은 하나로 합침)
#  - 배율: EN06 ×3.6 (v043 두 배, 길이 ~94m) · EN06A ×1.2 (~4.1m)
#  - v043 EN06 재질은 큰 판재 텍스처(panelLight·panelDark·panelBand, make_ship_tex.py) → 작은 정거장 텍스처 반복(블록 느낌)을 없앰
#  - v043 발광 부품 면이 다른 부품 면과 같은 평면이면(분사구 불빛 ↔ 테두리) 법선 쪽으로 조금 띄움 (z-fighting 깜빡임)
#  - v043 주인공 기체 HERO01: 사용자 .blend(ArtSource/Blend/GeneralVessel.blend)를 blendmesh로 직접 읽음 ×2. 링 본체는 x=0 평면으로 잘라 좌우 반쪽(벌어짐) · v046 선체 질감 = 정거장 도트 판재
#  - EN06A 배색은 사용자 이미지 기준으로 바꿈 (흰색 → 연청회 · 주황 띠 → 진영 분홍 · 하늘색 발광 → 주황 발광)
#  - EN06에 2페이즈 '중앙 반응로 코어'를 덧붙임 (발사 통로 뒤 방폭문 안, 열리면 앞으로 밀려 나옴)
#  - v047 EN06은 사용자 새 모델 ArtSource/Blend/EN06.blend(아틀라스 재질 Mat_EN06_Battlecruiser_Atlas, 2048px)를 blendmesh로 직접 읽음
#    배율 (폭 3.6 · 높이 3.96 · 길이 4.32) = 길이 ~114m · 높이 +10%. 격납고·캐터펄트·해치(RampDoor, 열린 자세로 모델링)는 모델 그대로
#    + 2페이즈 반응로 코어(분홍 발광 팔각기둥)를 방폭문(CatapultBay_RearBlastWall) 뒤 Center_Rear_Core 안에 덧붙임
#    아틀라스 → Resources/Ships/Tex/en06_atlas.png(Albedo) · en06_atlas_emi.png(Emission, 1024로 줄임). Metallic·Roughness·Bump는 안 씀
#  - v047 EN06A ×2.4 (~8.3m, 두 배)
#  - v047 HERO01은 사용자 아틀라스 재질(Mat_Hero_RingShip_Atlas, 512px 한 장 + 발광 맵)을 블렌더 UV 그대로 씀 (kind atlas)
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
ATLAS_TEX = {"HERO01": "hero_atlas", "EN06": "en06_atlas"}   # v047 아틀라스 재질 → Resources/Ships/Tex/<이름>.png (+ <이름>_emi.png 발광 맵)
HERO_SKIN = [("Hull_White", "ExtArmor"), ("Hull_Light", "ExtArmor"), ("Hull_Gray", "Bolted"), ("Accent_Red", "Bolted"), ("Hull_Dark", "Manifold")]
def kind_hero(name):
    if "Atlas" in name: return "atlas"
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
    # s: 배율 (수 하나 또는 Unity 축 x·y·z 셋 = 폭·높이·길이). 축마다 다르면 법선은 1/s로 고쳐 다시 정규화
    s = np.array(s, float) * np.ones(3)
    fix_coplanar(groups)
    allp = np.array([p for t in groups.values() for _, pts, _ in t for p in pts])
    a, b = allp.min(0), allp.max(0); c = (a + b) * 0.5
    mats, parts = {}, []
    for name, t in sorted(groups.items()):
        pp = np.array([p for _, pts, _ in t for p in pts]); pc = (pp.min(0) + pp.max(0)) * 0.5
        V, N, UV, subs = [], [], [], {}
        for mat, pts, fn in t:
            key = mat["name"]
            if key not in mats:
                info = {"name": key, "kind": kind_fn(key), "col": srgb(mat["col"]), "emi": mat["emi"]}
                if info["kind"] == "atlas": info["tex"] = ATLAS_TEX.get(code, code.lower() + "_atlas")
                mats[key] = (len(mats), info)
            bi = len(V) // 3
            nf = np.asarray(fn, float) / s; nf = nf / (np.linalg.norm(nf) or 1)
            auv = mat.get("uv")
            for k, p in enumerate(pts):
                q = (p - pc) * s
                V += [round(float(x), 4) for x in q]
                N += [round(float(x), 3) for x in nf]
                u = auv[k] if auv is not None else box_uv(q, nf)
                UV += [round(float(u[0]), 5 if auv is not None else 4), round(float(u[1]), 5 if auv is not None else 4)]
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
        for k, (m, t) in enumerate(tris):
            n = np.cross(t[1] - t[0], t[2] - t[0]); l = np.linalg.norm(n)
            if l < 1e-12: continue
            mi = {"name": m["name"], "col": list(m["col"]), "emi": m["emi"]} if m else {"name": "Material", "col": [0.6, 0.6, 0.6], "emi": 0.0}
            tuv = r.uvs[name][k]
            if tuv is not None and "Atlas" in mi["name"]: mi = dict(mi, uv=[np.array(u, float) for u in tuv])   # v047 아틀라스: 블렌더 UV 그대로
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
        uv = m.get("uv")
        P = [np.r_[p, uv[i]] if uv is not None else np.array(p) for i, p in enumerate(pts)]   # v047 UV도 같이 잘라 보간
        for key, sg in ((left, -1.0), (right, 1.0)):
            Q = clip_poly(P, sg)
            for i in range(1, len(Q) - 1):
                tri = [Q[0], Q[i], Q[i + 1]]
                if np.linalg.norm(np.cross(tri[1][:3] - tri[0][:3], tri[2][:3] - tri[0][:3])) > 1e-9:
                    mm = dict(m, uv=[q[3:5] for q in tri]) if uv is not None else m
                    halves[key].append((mm, [q[:3] for q in tri], fn))
        P = [q[:3] for q in P]
        xs = [p[0] for p in P]
        if min(xs) < -1e-6 and max(xs) > 1e-6:
            for i in range(3):
                a, b = P[i], P[(i + 1) % 3]
                if (a[0] < 0) != (b[0] < 0): cut.append(a + (b - a) * (a[0] / (a[0] - b[0])))
            cut_mat = {k: v for k, v in m.items() if k != "uv"}
    if cut_mat is not None and "Atlas" in cut_mat["name"]: cut_mat["uv"] = [np.array(CUT_UV)] * 3   # 잘린 면: 아틀라스의 짙은 회색 판 한 점
    if not cut:   # v047 꼭짓점이 x=0에 딱 놓인 링 (자르는 삼각형 없음): 그 꼭짓점들로 막음
        for m, pts, fn in src:
            for p in pts:
                if abs(p[0]) < 1e-4: cut.append(np.array(p, float))
            if cut_mat is None and any(abs(p[0]) < 1e-4 for p in pts):
                cut_mat = {k: v for k, v in m.items() if k != "uv"}
                if "Atlas" in cut_mat["name"]: cut_mat["uv"] = [np.array(CUT_UV)] * 3
    # 링은 x=0을 앞·뒤 두 곳에서 지남 → 앞뒤(z)로 나눠 따로 막음 (v047 전엔 한 덩어리 껍질 = 링 안을 가로지르는 큰 판)
    zc = float(np.mean([p[2] for p in cut])) if cut else 0.0
    for grp in ([p for p in cut if p[2] >= zc], [p for p in cut if p[2] < zc]):
        if len(grp) < 3: continue
        Y = np.unique(np.round(np.array([[p[1], p[2]] for p in grp]), 5), axis=0)
        if len(Y) < 3: continue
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

CUT_UV = (0.62, 0.36)

def check_winding(groups):
    # 내보낸 순서([0,2,1])의 외적이 법선 쪽이어야 앞면 (원래 순서 외적이 법선과 같은 쪽이면 뒤집힌 면)
    bad, tot, where = 0, 0, {}
    for name, t in groups.items():
        for m, pts, fn in t:
            c = np.cross(pts[1] - pts[0], pts[2] - pts[0]); tot += 1
            if np.dot(c, fn) > 0: bad += 1; where[name] = where.get(name, 0) + 1
    print("  winding: %d / %d tris flipped" % (bad, tot), where)

# v047 EN06 (EN06.blend): 같은 이름에 번호만 다른 작은 장식 3개 이상은 하나로 (캐터펄트 유도등은 하나씩 켜야 해서 제외)
def merge_numbered(groups, keep=("Catapult_GuideLight",)):
    base = lambda n: re.sub(r"_[+-]?\d+(\.\d+)?$", "", n)
    counts = {}
    for n in groups: counts[base(n)] = counts.get(base(n), 0) + 1
    out = {}
    for n, t in groups.items():
        k = base(n) if counts[base(n)] >= 3 and not n.startswith(keep) else n
        out.setdefault(k, []).extend(t)
    return out

def octa_prism(c, r, z0, z1, roll=np.pi / 8):
    # 블렌더 좌표 세로(z) 팔각기둥 → Unity 좌표 삼각형 [(pts, 법선)]
    ring = lambda z: [np.array([c[0] + r * np.cos(roll + k * np.pi / 4), c[1] + r * np.sin(roll + k * np.pi / 4), z]) for k in range(8)]
    lo, hi = ring(z0), ring(z1)
    out = []
    def quad(a, b, cc, d):
        n = np.cross(b - a, cc - a); n = n / (np.linalg.norm(n) or 1)
        out.append(([U(a), U(b), U(cc)], U(n))); out.append(([U(a), U(cc), U(d)], U(n)))
    for k in range(8):
        j = (k + 1) % 8
        quad(lo[k], lo[j], hi[j], hi[k])
    top, bot = np.array([c[0], c[1], z1]), np.array([c[0], c[1], z0])
    for k in range(8):
        j = (k + 1) % 8
        for (a, b, cc), n in (((top, hi[k], hi[j]), np.array([0, 0, 1.0])), ((bot, lo[j], lo[k]), np.array([0, 0, -1.0]))):
            out.append(([U(a), U(b), U(cc)], U(n)))
    return out

def add_reactor_blend(groups):
    # 2페이즈 반응로: 방폭문(y 9.1~9.3) 바로 뒤 Center_Rear_Core 안 (블렌더 y 9.95, 바닥 0.62 ~ 천장 2.7 가운데). 게임에서 앞(-y)으로 밀려 나옴
    glow = {"name": "Mat_EN06_Reactor_Glow", "col": [1.0, 0.195, 0.262], "emi": 4.0}
    frame = {"name": "Mat_EN06_Reactor_Frame", "col": [0.085, 0.105, 0.125], "emi": 0.0}
    c = (0.0, 9.95)
    groups["Reactor_Core"] = [(glow, pts, n) for pts, n in octa_prism(c, 0.55, 1.08, 2.23)]
    groups["Reactor_FrameTop"] = [(frame, pts, n) for pts, n in octa_prism(c, 0.72, 2.23, 2.39)]
    groups["Reactor_FrameBot"] = [(frame, pts, n) for pts, n in octa_prism(c, 0.72, 0.92, 1.08)]
    # 앞면 규칙 맞춤 (내보내기 [0,2,1]): 원래 순서 외적이 법선 쪽이면 뒤집음
    for k in ("Reactor_Core", "Reactor_FrameTop", "Reactor_FrameBot"):
        groups[k] = [(m, pts if np.dot(np.cross(pts[1] - pts[0], pts[2] - pts[0]), n) < 0 else [pts[0], pts[2], pts[1]], n) for m, pts, n in groups[k]]

def kind_en06(name):
    if "Atlas" in name: return "atlas"
    if "Reactor_Glow" in name: return "glow"
    return "dark"

def en06_textures(src_dir):
    # 사용자 블렌더 이미지(EN06_Battlecruiser_*.png) → Resources/Ships/Tex
    from PIL import Image
    tex = os.path.join(OUT, "Tex")
    Image.open(os.path.join(src_dir, "EN06_Battlecruiser_Albedo.png")).convert("RGBA").save(os.path.join(tex, "en06_atlas.png"))
    e = Image.open(os.path.join(src_dir, "EN06_Battlecruiser_Emission.png")).convert("RGB")
    e.resize((e.width // 2, e.height // 2), Image.NEAREST).save(os.path.join(tex, "en06_atlas_emi.png"))

HERO_SCALE = 2.0
EN06_SCALE = (3.6, 3.96, 4.32)   # v047 폭 · 높이(+10%) · 길이(+20%)
EN06A_SCALE = 2.4                # v047 두 배
HERO_BLEND = "GeneralVessel.blend"
EN06_BLEND = "EN06.blend"   # v047 사용자 새 모델 (예전 en06_battlecruiser_blender.py는 참고용으로 남김)

if __name__ == "__main__":
    en06 = merge_numbered(reader_groups(os.path.join(BL, EN06_BLEND)))
    add_reactor_blend(en06)
    check_winding(en06)
    export("EN06", en06, EN06_SCALE, kind_en06)
    if os.path.isdir(os.path.join(BL, "EN06_tex")): en06_textures(os.path.join(BL, "EN06_tex"))
    export("EN06A", objs_to_groups(run_script(os.path.join(BL, "en06_interceptor_blender.py"), palette=INTERCEPTOR_PALETTE)), EN06A_SCALE)
    hero = reader_groups(os.path.join(BL, HERO_BLEND))
    split_ring(hero, "BoosterRing_MainBody", "Ring_MainBody_L", "Ring_MainBody_R")
    check_winding(hero)
    export("HERO01", hero, HERO_SCALE, kind_hero)
