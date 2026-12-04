# v039 사용자 블렌더 총 모델 → Unity 1인칭 JSON (블렌더 없이 .blend를 직접 읽음: blendmesh.Reader)
#  좌표: 블렌더(앞 -Y, 위 Z) → Unity 총 좌표(x 오른쪽 · y 위 · z 총구, 원점 = 개머리 끝 총열 축): (x, y, z) → (-x, z, -y). 삼각형 순서 뒤집음
#  면마다 꼭짓점 나눔. 부드러운 면(sharp_face 0)은 같은 꼭짓점을 쓰는 부드러운 면 법선 평균, 나머지는 면 법선
#  재질 kind: metal · poly · gold · lens · glow · heat(발열 금속: 발광 켤 수 있음) · dark
#  parts: 움직이는 부품 (bolt 노리쇠·슬라이드 / spin 회전 척 / glow 발광 조절)
import json, sys, os, math
import numpy as np
from blendmesh import Reader

GUN_KIND = [("Cavity", "dark"), ("Bore", "dark"), ("SightOrange", "glow"), ("Glow", "glow"), ("LED", "glow"), ("Lens", "lens"), ("Optic", "lens"),
            ("Gold", "gold"), ("Copper", "heat"), ("Polymer", "poly"), ("Rubber", "poly"), ("Orange", "poly")]

def kind_of(name):
    for k, v in GUN_KIND:
        if k in name: return v
    return "metal"

def srgb(c): return [round(1.055 * (x ** (1 / 2.4)) - 0.055 if x > 0.0031308 else 12.92 * x, 4) for x in c]

def U(p): return np.array([-p[0], p[2], -p[1]])

def box_uv(q, fn):
    ax, ay, az = abs(fn[0]), abs(fn[1]), abs(fn[2])
    if ax >= ay and ax >= az: return (q[2] * (1 if fn[0] > 0 else -1), q[1])
    if ay >= az: return (q[2], q[0] * (1 if fn[1] > 0 else -1))
    return (q[0] * (-1 if fn[2] > 0 else 1), q[1])

class Gun:
    def __init__(self, path):
        self.r = Reader(path)
        self.r.meshes()
        self.obj = {}   # name -> (unity verts, faces)
        for name, (wp, faces) in self.r.last_faces.items():
            self.obj[name] = (np.array([U(p) for p in wp]), faces)
        self.mats = {}

    def pts(self, names):
        return np.concatenate([self.obj[n][0] for n in names if n in self.obj])

    def pack(self, names, xf, origin=np.zeros(3)):
        V, N, UV, subs = [], [], [], {}
        for nm in names:
            if nm not in self.obj: continue
            vs, faces = self.obj[nm]
            q = np.array([xf(v) for v in vs])
            # 면 법선 (Unity 좌표, 크기 = 넓이)
            fns = []
            for idx, mat, sm in faces:
                p0 = q[idx[0]]; acc = np.zeros(3)
                for k in range(1, len(idx) - 1): acc += np.cross(q[idx[k]] - p0, q[idx[k + 1]] - p0)
                fns.append(acc)
            # (-x,z,-y)는 거울 변환이라 블렌더 반시계 → 법선이 안쪽: 뒤집음
            fns = [-f for f in fns]
            vn = np.zeros((len(q), 3))
            for (idx, mat, sm), fn in zip(faces, fns):
                if sm:
                    for i in idx: vn[i] += fn
            for (idx, mat, sm), fn in zip(faces, fns):
                key = mat['name'] if mat else 'Material'
                if key not in self.mats:
                    col = mat['col'] if mat else [0.6, 0.6, 0.6]
                    self.mats[key] = (len(self.mats), {"name": key, "kind": kind_of(key), "col": srgb(col), "emi": mat['emi'] if mat else 0.0})
                mi = self.mats[key][0]
                fu = fn / (np.linalg.norm(fn) or 1)
                for k in range(1, len(idx) - 1):
                    tri = [idx[0], idx[k], idx[k + 1]]
                    base = len(V) // 3
                    for i in tri:
                        p = q[i] - origin
                        n = vn[i] / np.linalg.norm(vn[i]) if (sm and np.linalg.norm(vn[i]) > 1e-12) else fu
                        V += [round(float(x), 4) for x in p]
                        N += [round(float(x), 3) for x in n]
                        u = box_uv(q[i], fu)
                        UV += [round(float(u[0]), 4), round(float(u[1]), 4)]
                    subs.setdefault(mi, []).extend([base, base + 2, base + 1])
        return {"v": V, "n": N, "uv": UV, "subs": [{"m": k, "t": t} for k, t in subs.items()]}

def export(path, cfg, outdir):
    g = Gun(path)
    names = list(g.obj.keys())
    allp = g.pts(names)
    lo, hi = allp.min(0), allp.max(0)
    s = cfg.get("scale") or cfg["length"] / (hi[2] - lo[2])
    bore = g.pts(cfg["bore"])
    axis_y = (bore[:, 1].min() + bore[:, 1].max()) * 0.5
    org = np.array([0.0, axis_y, lo[2]])
    xf = lambda v: (v - org) * s
    length = (hi[2] - lo[2]) * s
    match = lambda n, pats: any(n.startswith(p) if p.endswith('*') is False and p.endswith('_') else (p.rstrip('*') in n if p.endswith('*') else n == p) for p in pats)
    def pick(pats, excl=()):
        out = []
        for n in names:
            if any(e in n for e in excl): continue
            if any((n.startswith(p[:-1]) if p.endswith('*') else n == p) for p in pats): out.append(n)
        return out
    magn = pick(cfg.get("mag", []), cfg.get("mag_excl", ()))
    roles = {}
    for role, pats in cfg.get("parts", {}).items():
        for n in pick(pats): roles[n] = role
    bodyn = [n for n in names if n not in magn and n not in roles]
    P = lambda ns: np.array([xf(v) for v in g.pts(ns)])
    d = {"scale": round(s, 4), "muzzle": [0.0, 0.0, round(length, 4)], "style": cfg.get("style", "mag")}
    # 손잡이 위 (오른손 기준)
    gp = P(cfg["grip"] if isinstance(cfg["grip"], list) else [cfg["grip"]])
    gt = gp[:, 1].max(); sel = gp[gp[:, 1] > gt - 0.006]
    grip = sel.mean(0); grip[0] = 0.0
    d["grip"] = [round(float(x), 4) for x in grip]
    # 탄창
    if magn:
        if "mag_pivot" in cfg:
            mp = P(cfg["mag_pivot"]); mpv = (mp.min(0) + mp.max(0)) * 0.5
        else:
            mb = P([n for n in magn if any(k in n for k in cfg.get("mag_top", ["Body"]))] or magn)
            top = mb[:, 1].max(); mpv = mb[mb[:, 1] > top - 0.004].mean(0)
        mpv[0] = 0.0
        if "mag_dir" in cfg: md = np.array(cfg["mag_dir"], float)
        else:
            fp = P([n for n in magn if any(k in n for k in cfg.get("mag_bottom", ["Floorplate", "Basepad"]))] or magn)
            md = (fp.min(0) + fp.max(0)) * 0.5 - mpv
        md /= np.linalg.norm(md)
        d["mp"] = [round(float(x), 4) for x in mpv]; d["md"] = [round(float(x), 4) for x in md]
    if cfg.get("eject"):
        ep = P([cfg["eject"]]); ea, eb = ep.min(0), ep.max(0); ej = (ea + eb) * 0.5; ej[0] = max(abs(ea[0]), abs(eb[0]))
        d["ej"] = [round(float(x), 4) for x in ej]
    if cfg.get("hl"):
        hp = P(cfg["hl"]); h = (hp.min(0) + hp.max(0)) * 0.5 + np.array(cfg.get("hl_off", [0, 0, 0]))
        d["hl"] = [round(float(x), 4) for x in h]
    if cfg.get("hold"): d["hold"] = cfg["hold"]
    if "spin" in cfg.get("parts", {}):
        sp = P(cfg.get("spin_pivot", [n for n, r in roles.items() if r == "spin"]))
        c = (sp.min(0) + sp.max(0)) * 0.5
        d["spp"] = [0.0, round(float(c[1]), 4), round(float(c[2]), 4)]
    d["body"] = g.pack(bodyn, xf)
    if magn: d["mag"] = g.pack(magn, xf)
    parts = []
    for role in cfg.get("parts", {}):
        ns = [n for n, r in roles.items() if r == role]
        if role == "glow":   # 발광은 부품마다 (밝기를 따로 조절)
            for n in ns:
                pk = g.pack([n], xf); pk["name"] = n; pk["role"] = role; parts.append(pk)
        else:
            org2 = np.array(d["spp"]) if role == "spin" else np.zeros(3)
            pk = g.pack(ns, xf, org2); pk["name"] = role; pk["role"] = role; parts.append(pk)
    d["parts"] = parts
    d["mats"] = [info for _, info in sorted(g.mats.values(), key=lambda x: x[0])]
    out = os.path.join(outdir, cfg["out"] + ".json")
    json.dump(d, open(out, "w"), separators=(",", ":"))
    info = {k: d.get(k) for k in ("scale", "muzzle", "grip", "mp", "md", "ej", "hl", "spp", "style")}
    info["parts"] = [(p["name"], len(p["v"]) // 9) for p in parts]
    info["mats"] = [m["name"].split("_", 2)[-1] + ":" + m["kind"] for m in d["mats"]]
    info["size"] = os.path.getsize(out)
    return info

GUNS = {
    "K-44": dict(out="WP01_k44", length=0.66, grip="Pistol_Grip_White", bore=["Muzzle_Bore_Cavity"], eject="EjectionPort_Recess", style="mag",
                 mag=["Magazine*", "Mag_Rib*"], parts={"bolt": ["Bolt_Carrier_Gold"]}),
    "AKM": dict(out="WP06_akm_v2", length=0.75, grip="AK_Pistol_Grip", bore=["AK_Muzzle_DeepBore"], eject="AK_Bolt_Carrier", style="rock",
                mag=["AK_Magazine*", "AK_Mag_Rib*"], parts={"bolt": ["AK_Bolt_Carrier", "AK_Charging_Knob", "AK_Charging_Stem"]}),
    "RevolvingShot": dict(out="WP02_rs8", scale=0.8, grip="Pistol_Grip_White", bore=["Barrel_Inner_BorePlug"], style="drum",
                          mag=["Drum_*"], mag_excl=("Release",), mag_pivot=["Drum_Center_Hub"], mag_dir=[-0.8, -0.6, 0.0],
                          hl=["Foregrip_RubberPad"], hl_off=[-0.004, 0.0, 0.0],
                          parts={"bolt": ["Orange_SlideBlock_*"]}),   # v057 총열 주황 블록 = 펌프 노리쇠 (쏠 때 왕복 · 재장전 땐 뒤로 고정 → 앞으로)
    "Railgun": dict(out="WP03_rail", scale=0.8, grip="Main_PistolGrip_White", bore=["Projectile_Launch_Bore"], style="cell",
                    mag=["EnergyCell_*"], mag_top=["TopMount"], mag_dir=[0.0, -0.45, -0.89], hl=["Foregrip_White_Body"], hl_off=[-0.004, 0.006, 0.0],
                    parts={"glow": ["Accelerator_GlowCore_Inner", "Projectile_Launch_GlowRing", "Optic_Glass_Cyan", "Optic_SideLED_L", "Optic_SideLED_R"]}),
    "Marker": dict(out="WP05_marker", scale=0.85, grip="Grip_White_Shell", bore=["Muzzle_Barrel_GoldCore"], style="pistol",
                   mag=["Magazine_*"], mag_top=["Extended_Body"], mag_bottom=["Basepad"], hold=[-0.05, 0.035, 0.1],
                   parts={"bolt": ["Slide_IceBlue_Cap", "Front_Sight_Blade", "Front_Sight_RedDot"],
                          "glow": ["Muzzle_LED_Red", "Muzzle_LED_Amber", "Muzzle_Laser_Lens", "Rear_Status_LED_L", "Rear_Status_LED_R"]}),
    "RepairTool": dict(out="WP04_tool", scale=0.85, grip="Grip_DarkRubber_Core", bore=["Prong_CopperCore_Top", "Prong_CopperCore_BotLeft", "Prong_CopperCore_BotRight"],
                       style="none", hold=[-0.045, 0.01, 0.09],
                       parts={"spin": ["Front_Chuck_Dark", "Chuck_SideRib_L", "Chuck_SideRib_R", "Chuck_WorkLight_LED", "Prong_*"],
                              "glow": ["Status_LED_Cyan_L", "Status_LED_Cyan_R"]},
                       spin_pivot=["Prong_CopperCore_Top", "Prong_CopperCore_BotLeft", "Prong_CopperCore_BotRight"]),
}

if __name__ == "__main__":
    # 사용법: python export_guns.py [출력 폴더]  (기본: 프로젝트 Assets/Resources/Weapons). .blend는 이 폴더의 상위(ArtSource/Blend)
    here = os.path.dirname(os.path.abspath(__file__))
    blend_dir = os.path.dirname(here)
    src = {k: os.path.join(blend_dir, k + ".blend") for k in GUNS}
    outdir = sys.argv[1] if len(sys.argv) > 1 else os.path.join(blend_dir, "..", "..", "Assets", "Resources", "Weapons")
    for k, cfg in GUNS.items():
        print(k, export(src[k], cfg, outdir))
