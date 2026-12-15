# v082 모함 EXODUS 판재 텍스처: 사용자 아틀라스(Vessel.blend에 든 스크립트가 만드는 2048px PBR 아틀라스)의 칸을 떼어
#  반복 텍스처로 → Resources/Ships/Tex/ms_<칸>.png (ArtModel kind "ms_<칸>", 1px = 46.875/1024m ≈ 4.6cm · 정거장 5cm와 비슷)
#  - 아틀라스 그림 파일은 블렌더 임시 폴더에만 있었음 → 블렌더 안 스크립트(ArtSource/Blend/Vessel_script.py로 꺼내 둠)의
#    generate_exodus_atlas_arrays()를 그대로 돌려 다시 만듦 (블렌더 없이 · numpy)
#  - 색: 칸마다 밝기를 정거장 팔레트(크림빛 흰 판 · 회색 · 슬레이트 · 짙은 이음매)로 옮김 → 판 무늬·이음매는 사용자 것 그대로
#  - 한 칸 = 블렌더 6.25(×7.5 = 46.9m) · 1024px (긴 칸은 1024×512 = 46.9 × 23.4m)
#  v083 방 안쪽 면(바닥·벽·천장)은 정거장 격납고 실내 텍스처 복사본 ms_int_* (interior())
#  실행: python ArtSource/Blend/tools/exodus_tex.py  (그다음 export_vessel.py)
import os, sys, types
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
SCRIPT = os.path.join(ROOT, "ArtSource", "Blend", "Vessel_script.py")
OUT = os.path.join(ROOT, "Assets", "Resources", "Ships", "Tex")

PATCH = {  # (u0, u1, v0, v1) — Vessel_script.py UV_PATCH와 같음
    "hull_light": (0.01, 0.49, 0.51, 0.99), "hull_mid": (0.51, 0.99, 0.51, 0.99), "hull_dark": (0.01, 0.49, 0.26, 0.49),
    "cargo_white": (0.51, 0.99, 0.26, 0.49), "nozzle_metal": (0.01, 0.34, 0.01, 0.24), "louver_vent": (0.36, 0.64, 0.01, 0.24),
}
SIZE = {"hull_light": (1024, 1024), "hull_mid": (1024, 1024), "hull_dark": (1024, 512), "cargo_white": (1024, 512),
        "nozzle_metal": (512, 512), "louver_vent": (512, 512)}
PAD = 0.004
# 밝기(사용자 팔레트 sRGB 휘도) → 정거장 팔레트 (sRGB) : 이음매 · 그늘 · 바탕 · 밝은 판
def H(h): h = h.lstrip("#"); return [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
RAMP = {
    "hull_light":   [("#4A5056", (0.27, 0.28, 0.29)), ("#8F969D", (0.66, 0.66, 0.63)), ("#AEB4BA", (0.80, 0.80, 0.77)), ("#C4C9CE", (0.89, 0.89, 0.86))],
    "hull_mid":     [("#373D43", (0.22, 0.24, 0.26)), ("#636A71", (0.47, 0.49, 0.50)), ("#7D848B", (0.59, 0.61, 0.61)), ("#949BA2", (0.68, 0.70, 0.70))],
    "hull_dark":    [("#202429", (0.15, 0.17, 0.19)), ("#363B41", (0.27, 0.31, 0.34)), ("#4B5158", (0.35, 0.40, 0.44)), ("#5F666E", (0.43, 0.48, 0.52))],
    "cargo_white":  [("#202429", (0.20, 0.21, 0.22)), ("#8F969D", (0.62, 0.62, 0.60)), ("#D0D5DA", (0.86, 0.86, 0.83)), ("#E4E8EC", (0.95, 0.95, 0.92))],
    "nozzle_metal": [("#202429", (0.17, 0.18, 0.19)), ("#3E444B", (0.33, 0.35, 0.37)), ("#575E66", (0.47, 0.50, 0.52)), ("#6E767F", (0.57, 0.60, 0.62))],
    "louver_vent":  [("#15181C", (0.11, 0.12, 0.13)), ("#2C3137", (0.24, 0.26, 0.28)), ("#4B5158", (0.40, 0.43, 0.46)), ("#6E767F", (0.55, 0.58, 0.60))],
}

def lum(c): return 0.2126 * c[..., 0] + 0.7152 * c[..., 1] + 0.0722 * c[..., 2]

def atlas(size=2048):
    for m in ("bpy", "bmesh", "mathutils"): sys.modules.setdefault(m, types.ModuleType(m))
    sys.modules["mathutils"].Euler = sys.modules["mathutils"].Vector = object
    src = open(SCRIPT, encoding="utf-8").read()
    src = src[:src.index("def pack_rgba_image")]   # 블렌더가 필요 없는 앞부분 (팔레트 · UV 칸 · 아틀라스 생성)
    g = {}
    exec(compile(src, "Vessel_script", "exec"), g)
    alb = g["generate_exodus_atlas_arrays"](size)[0]
    return np.flipud(alb[:, :, :3])   # 블렌더 그림은 아래 줄부터 → PNG(위 줄부터)로

def main():
    a = atlas(2048); s = a.shape[0]
    os.makedirs(OUT, exist_ok=True)
    for name, (u0, u1, v0, v1) in PATCH.items():
        x0, x1 = int(round((u0 + PAD) * s)), int(round((u1 - PAD) * s))
        # PNG 위 = v 1
        y0, y1 = int(round((1 - (v1 - PAD)) * s)), int(round((1 - (v0 + PAD)) * s))
        c = a[y0:y1, x0:x1]
        L = lum(c)
        stops = RAMP[name]
        xs = [lum(np.array(H(h))) for h, _ in stops]
        order = np.argsort(xs)
        xs = np.array(xs)[order]
        out = np.zeros_like(c)
        for ch in range(3):
            ys = np.array([stops[i][1][ch] for i in order])
            out[..., ch] = np.interp(L, xs, ys, left=None, right=None)
        # 범위 밖(더 어둡거나 밝은 작은 무늬)은 끝 색에서 기울기를 이어 감
        lo, hi = xs[0], xs[-1]
        k_lo = (np.array(stops[order[1]][1]) - np.array(stops[order[0]][1])) / max(1e-4, xs[1] - xs[0])
        k_hi = (np.array(stops[order[-1]][1]) - np.array(stops[order[-2]][1])) / max(1e-4, xs[-1] - xs[-2])
        m = L < lo; out[m] = np.array(stops[order[0]][1]) + (L[m] - lo)[:, None] * k_lo
        m = L > hi; out[m] = np.array(stops[order[-1]][1]) + (L[m] - hi)[:, None] * k_hi
        im = Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8))
        im = im.resize(SIZE[name], Image.LANCZOS)
        # 위아래로 이어 붙을 때 판 이음매가 끊기지 않게 맨 위 2줄 = 이음매 색 (좌우는 칸 끝이 이미 이음매)
        arr = np.asarray(im).astype(np.float32) / 255
        seam = np.array(stops[order[0]][1], np.float32)
        arr[:2] = arr[:2] * 0.2 + seam * 0.8
        im = Image.fromarray((np.clip(arr, 0, 1) * 255 + 0.5).astype(np.uint8))
        p = os.path.join(OUT, "ms_" + name + ".png")
        im.save(p)
        print("ms_" + name, c.shape[1], "x", c.shape[0], "->", im.size)

def interior():
    # v083 방 안쪽 면: 정거장 격납고 실내 텍스처를 그대로 복사 (Resources/Hull/hangar_* → Ships/Tex/ms_int_*, 1px = MsPx로 거의 같은 밀도)
    hull = os.path.join(ROOT, "Assets", "Resources", "Hull")
    for src, dst in (("hangar_floor", "ms_int_floor"), ("hangar_wall", "ms_int_wall"), ("hangar_ceil", "ms_int_ceil")):
        im = Image.open(os.path.join(hull, src + ".png")).convert("RGB")
        im.save(os.path.join(OUT, dst + ".png"))
        print(dst, im.size)

if __name__ == "__main__":
    main()
    interior()
