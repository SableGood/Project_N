# v095 플레이어 함재기 1인승 4종 (사용자 .blend → Resources/Ships/F04·F10·F11·F15.json) · 블렌더 없이 blendmesh로 직접 읽음
#  - 시안 4 (04_ForwardSwept) · 시안 10 (05_Delta): PBR 재질 하나 + 아틀라스 그림(블렌더 UV 그대로) → kind atlas
#    그림: 블렌더에 묶여 있던 Albedo · Emission (2048) → 512 (최근접, PS1 도트) Ships/Tex/f04_atlas.png · f04_atlas_emi.png
#  - 시안 11 (11_Drift) · 시안 15 (15_Lancer): 재질마다 그림이 있지만 .blend에 묶인 그림이 전부 까만색 → v096 재질 뷰포트 색 그대로 (무늬 없는 칠)
#  - 배율 ×6.3 (v099: 격납고에 맞춤 · 폭 ≤ 16m · HERO01 폭 15m)
#  - 캐노피 유리 = glass · 분사구 = glow · Cavity = dark · 부품 = 오브젝트 하나 (게임이 이름으로 찾음: 무장 · 무장창 문 · 미사일 · 가변 추진기)
#  - v114 내보낸 뒤 station_kit.fighters()가 정거장 말투로 바꿈 (F04·F10 아틀라스 견본 색 · F11·F15 재질 kind/col)
#  실행: python ArtSource/Blend/tools/export_fighters.py  (numpy · Pillow)
import io, os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_ships as bs
from blendmesh import Reader
from blendfile import Blend

SCALE = 6.3   # v099 격납고(정거장 20×22×10m · 모함 캐터펄트 통로 폭 19.5m)를 뚫지 않는 가장 큰 배율 = 폭 16m 이하 (v095 4.5 · v098 9)
FIGHTERS = {"F04": "04_ForwardSwept", "F10": "05_Delta", "F11": "11_Drift", "F15": "15_Lancer"}
ATLAS = {"F04": "PlayerFighter", "F10": "StealthDelta"}   # 그림 이름 앞부분

# v096 시안 11 · 15: 묶인 그림(·Temp 폴더 원본)이 까만색 → 사용자 재질의 뷰포트 색(Material.diffuse_color)을 sRGB 값으로 보고 리니어로 (시안 4 아틀라스 색과 같은 계열) · 무늬 없는 칠 (v095의 정거장 도트 판재는 사용자 디자인과 달랐음)
def lin(c): return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]
GLOW = {"ThrusterRim": 2.0, "ThrusterCore": 3.2, "ThrusterHot": 3.6, "ThrusterAmber": 3.0}

def viewport_colors(path):
    b = Blend(path)
    out = {}
    for blk in b.by_code(b'MA\0\0'):
        mb = blk[5]
        out[b.get('ID', b.get('Material', mb, 'id'), 'name')[2:]] = [b.get('Material', mb, c) for c in ('r', 'g', 'b')]
    return out

def groups_of(code, path):
    r = Reader(path)
    vc = viewport_colors(path)
    groups = {}
    for name, tris in r.meshes():
        out = []
        for k, (m, t) in enumerate(tris):
            n = np.cross(t[1] - t[0], t[2] - t[0]); l = np.linalg.norm(n)
            if l < 1e-12: continue
            mname = m["name"] if m else "Material"
            if "Glass" in mname:
                mi = {"name": "Mat_%s_Glass" % code, "col": list(m["col"]), "emi": 0.0, "kind": "glass"}
            elif code in ATLAS:
                tuv = r.uvs[name][k]
                mi = {"name": "Mat_%s_Atlas" % code, "col": [1.0, 1.0, 1.0], "emi": 0.0, "kind": "atlas"}
                if tuv is not None: mi["uv"] = [np.array(u, float) for u in tuv]
            else:
                key = mname.split("_")[-1]
                col = lin(vc.get(mname, [0.42, 0.44, 0.46]) if m else [0.2, 0.21, 0.23])
                kind = "glow" if key in GLOW else "dark" if key == "Cavity" else "paint"
                mi = {"name": "Mat_%s_%s" % (code, key if m else "Base"), "col": list(col), "emi": GLOW.get(key, 0.0), "kind": kind}
            out.append((mi, [bs.U(p) for p in t], bs.U(n / l)))
        if out: groups[name] = out
    return groups

def save_atlas(code, path):
    from PIL import Image
    b = Blend(path)
    tex = os.path.join(bs.OUT, "Tex")
    os.makedirs(tex, exist_ok=True)
    for blk in b.by_code(b'IM\0\0'):
        base = blk[5]
        nm = b.get('ID', b.get('Image', base, 'id'), 'name')[2:]
        pf = b.get('Image', base, 'packedfile')
        if not pf: continue
        suf = "" if nm == ATLAS[code] + "_Albedo" else "_emi" if nm == ATLAS[code] + "_Emission" else None
        if suf is None: continue
        pb = b.byptr[pf][5]
        size = b.get('PackedFile', pb, 'size'); dp = b.get('PackedFile', pb, 'data')
        im = Image.open(io.BytesIO(b.d[b.byptr[dp][5]:b.byptr[dp][5] + size])).convert('RGB')
        im = im.resize((512, 512), Image.NEAREST)
        out = os.path.join(tex, "%s_atlas%s.png" % (code.lower(), suf))
        im.save(out)
        print("  tex", os.path.basename(out))

if __name__ == "__main__":
    if len(sys.argv) > 1: bs.OUT = sys.argv[1]
    for code, fn in FIGHTERS.items():
        path = os.path.join(bs.BL, fn + ".blend")
        g = groups_of(code, path)
        bs.check_winding(g)
        bs.export(code, g, SCALE, lambda n: next((m for t in g.values() for m, _, _ in t if m["name"] == n), {"kind": "Bolted"})["kind"])
        if code in ATLAS: save_atlas(code, path)
    import station_kit   # v114 정거장 말투로 (F04·F10 견본 색 + 판 무늬 · F11·F15 재질 → craftPanel)
    station_kit.fighters(bs.OUT)
