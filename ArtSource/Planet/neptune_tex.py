# v086 해왕성 텍스처 (절차 생성 · 경도 이음매 없음) → Assets/Resources/Planet/
#  Neptune.png        4096×2048 표면 (등장방형): 짙은 하늘색 바탕 · 위도 띠 · 띠를 휘감는 난류 · 대흑점(+옆 흰 구름) · 작은 흑점 · 남극 둘레 짙은 띠
#  Neptune_Atm.png    4096×2048 높은 메탄 구름 (흰 줄무늬 · 알파 = 구름 짙기) — 알파는 sRGB 변환을 안 받아 값 그대로 읽힘
#  Neptune_Detail.png 512×512 가까이에서 보이는 잔무늬 (양방향 이음매 없음 · 알파 0.5 = 그대로) · 셰이더가 여러 번 반복해 흐르게
#  NeptuneRing.png    1024×256 고리 (가로 = 안 → 밖 반지름 1.6R ~ 2.65R · 세로 = 한 바퀴 각도 · 알파 = 짙기) · 갈레 · 르베리에 · 라셀 · 아라고 · 애덤스(+호 3개)
#  실행: python ArtSource/Planet/neptune_tex.py
import os, math
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Resources", "Planet"))
rng = np.random.default_rng(7)

def vnoise(W, H, nx, ny, seed, wrapy=False):
    # 주기 값 노이즈 (가로는 늘 이어짐 · wrapy면 세로도) · 0..1
    r = np.random.default_rng(seed)
    g = r.random((ny + 1, nx))
    if wrapy: g[ny] = g[0]
    x = np.linspace(0, nx, W, endpoint=False); y = np.linspace(0, ny, H, endpoint=not wrapy) if not wrapy else np.linspace(0, ny, H, endpoint=False)
    x0 = np.floor(x).astype(int); y0 = np.minimum(np.floor(y).astype(int), ny - 1)
    fx = x - x0; fy = y - y0
    fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy)
    x1 = (x0 + 1) % nx
    a = g[y0][:, x0]; b = g[y0][:, x1]; c = g[y0 + 1][:, x0]; d = g[y0 + 1][:, x1]
    top = a + (b - a) * fx[None, :]; bot = c + (d - c) * fx[None, :]
    return top + (bot - top) * fy[:, None]

def fbm(W, H, nx, ny, oct, seed, gain=0.5, wrapy=False, aspect=(2, 2)):
    s, amp, tot = np.zeros((H, W)), 1.0, 0.0
    for o in range(oct):
        s += amp * vnoise(W, H, nx, ny, seed + o, wrapy); tot += amp
        amp *= gain; nx *= aspect[0]; ny *= aspect[1]
    return s / tot

def warp_sample(img, dx, dy):
    # img를 (dx, dy) 픽셀만큼 밀어 읽음 (가로 이어짐 · 세로 끝 고정) — 쌍선형
    H, W = img.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    sx = (xx + dx) % W; sy = np.clip(yy + dy, 0, H - 1.001)
    x0 = np.floor(sx).astype(int); y0 = np.floor(sy).astype(int); fx = sx - x0; fy = sy - y0
    x1 = (x0 + 1) % W; y1 = np.minimum(y0 + 1, H - 1)
    if img.ndim == 3: fx = fx[..., None]; fy = fy[..., None]
    return (img[y0, x0] * (1 - fx) + img[y0, x1] * fx) * (1 - fy) + (img[y1, x0] * (1 - fx) + img[y1, x1] * fx) * fy

def lerp(a, b, t): return a + (b - a) * t

def surface(W=4096, H=2048):
    lat = np.linspace(-90, 90, H)[:, None] * np.ones((1, W))          # 아래(0행)가 남극 → 아래에서 뒤집어 저장
    lon = np.linspace(0, 360, W, endpoint=False)[None, :] * np.ones((H, 1))
    k = H / 2048.0
    # 위도 띠: 여러 사인 합 (부드러운 밝고 어두운 띠)
    band = (0.5 + 0.2 * np.sin(np.radians(lat) * 5.3 + 0.7) + 0.12 * np.sin(np.radians(lat) * 11.7 + 2.1) + 0.06 * np.sin(np.radians(lat) * 23 + 0.3))
    # 두 번 휘감기 (큰 소용돌이 → 띠가 물결치고 말려 들어감)
    q1 = fbm(W, H, 6, 12, 4, 11) - 0.5; q2 = fbm(W, H, 6, 12, 4, 13) - 0.5
    r1 = fbm(W, H, 14, 28, 4, 17) - 0.5; r2 = fbm(W, H, 14, 28, 4, 19) - 0.5
    dx = (q1 * 260 + r1 * 70) * k; dy = (q2 * 70 + r2 * 26) * k
    warped = warp_sample(band[..., None], dx, dy)[..., 0]
    fine = fbm(W, H, 24, 160, 4, 31)                                    # 가는 줄무늬 (구름 결)
    big = fbm(W, H, 4, 4, 3, 37)                                        # 큰 밝기 얼룩
    v = np.clip(warped + (fine - 0.5) * 0.16 + (big - 0.5) * 0.3, 0, 1)
    deep = np.array([24, 52, 128]) / 255; mid = np.array([44, 92, 182]) / 255; light = np.array([100, 156, 222]) / 255
    col = np.where(v[..., None] < 0.5, lerp(deep, mid, (v / 0.5)[..., None]), lerp(mid, light, ((v - 0.5) / 0.5)[..., None]))
    # 남극 둘레 짙은 띠 (-55° ~ -70°) · 극은 조금 밝게
    pc = warp_sample(np.exp(-((lat + 62) / 5) ** 2)[..., None], dx * 0.5, dy * 0.3)
    col = lerp(col, deep[None, None, :] * 0.8, pc * 0.7)
    pole = np.clip((np.abs(lat) - 74) / 16, 0, 1)[..., None]; col = lerp(col, np.array([86, 132, 200]) / 255, pole * 0.55)
    # 흑점: (경도, 위도, 가로 반폭°, 세로 반폭°, 짙기, 색)
    def spot(col, lo, la, ax, ay, k_, c):
        dl = ((lon - lo + 180) % 360) - 180
        d = (dl / ax) ** 2 + ((lat - la) / ay) ** 2
        sw = warp_sample(np.exp(-d * 1.4)[..., None], r1 * 40 * k, r2 * 14 * k)[..., 0]
        return lerp(col, np.array(c) / 255, (np.clip(sw * k_, 0, 1))[..., None])
    col = spot(col, 150, -22, 16, 7.5, 0.9, (14, 30, 80))        # 대흑점
    col = spot(col, 150, -15.5, 10, 1.4, 0.75, (226, 236, 248))  # 대흑점 북쪽 흰 구름 (반짝이는 동반 구름)
    col = spot(col, 162, -29.5, 13, 1.2, 0.8, (226, 236, 248))   # 남쪽 흰 구름
    col = spot(col, 275, -54, 7, 3.2, 0.85, (16, 36, 92))       # 작은 흑점 D2
    col = spot(col, 275, -54, 2, 1.0, 0.9, (220, 232, 248))     # D2 가운데 밝은 핵
    col = spot(col, 232, -42, 4, 1.4, 0.85, (230, 240, 250))    # '스쿠터'
    col = spot(col, 40, 18, 20, 9, 0.35, (20, 44, 110))         # 북반구 옅은 어두운 소용돌이
    col = np.clip(col, 0, 1)
    return (np.flipud(col) * 255).astype(np.uint8)

def clouds(W=4096, H=2048):
    lat = np.linspace(-90, 90, H)[:, None] * np.ones((1, W))
    k = H / 2048.0
    # 가로로 길게 늘어난 흰 새털구름 (위도대별로 많고 적음) · 두 번 휘감아 깃털처럼
    streak = fbm(W, H, 5, 120, 5, 41, gain=0.6)
    feather = fbm(W, H, 20, 300, 3, 47)
    blob = fbm(W, H, 8, 20, 4, 53)
    dens = np.clip((streak - 0.5) * 3.2 + (feather - 0.5) * 0.8, 0, 1) * np.clip((blob - 0.38) * 2.6, 0, 1)
    zone = (np.exp(-((lat - 26) / 10) ** 2) + np.exp(-((lat + 28) / 8) ** 2) * 0.9 + np.exp(-((lat + 68) / 7) ** 2) * 0.8 + np.exp(-((lat - 60) / 9) ** 2) * 0.6 + 0.18)
    dens = np.clip(dens * zone * 1.9, 0, 1)
    q1 = fbm(W, H, 6, 12, 4, 61) - 0.5; q2 = fbm(W, H, 10, 20, 4, 67) - 0.5
    dens = warp_sample(dens[..., None], q1 * 220 * k, q2 * 40 * k)[..., 0]
    dens = np.clip(dens * 1.15, 0, 1) ** 0.85
    g = (np.flipud(dens) * 255).astype(np.uint8)
    w = np.full_like(g, 255)
    return np.stack([w, w, w, g], -1)

def detail(N=512):
    # 양방향 이음매 없음: 가로로 늘어난 난류 줄무늬 · 0.5 기준
    a = fbm(N, N, 4, 32, 5, 71, wrapy=True, aspect=(2, 2))
    b = fbm(N, N, 8, 8, 4, 83, wrapy=True, aspect=(2, 2))
    v = 0.5 + (a - 0.5) * 0.9 + (b - 0.5) * 0.35
    g = (np.clip(v, 0, 1) * 255).astype(np.uint8)
    return np.stack([g, g, g, g], -1)

RING_IN, RING_OUT = 1.6, 2.65
RINGS = [  # (반지름/R, 반폭/R, 짙기)
    (1.69, 0.035, 0.22),    # 갈레 (넓고 옅음)
    (2.15, 0.006, 0.75),    # 르베리에 (좁음)
    (2.24, 0.07, 0.12),     # 라셀 (넓은 판)
    (2.31, 0.004, 0.45),    # 아라고
    (2.54, 0.008, 0.85),    # 애덤스 (좁고 밝음)
]

def ring(W=1024, H=256):
    r = np.linspace(RING_IN, RING_OUT, W)[None, :] * np.ones((H, 1))
    ang = np.linspace(0, 360, H, endpoint=False)[:, None] * np.ones((1, W))
    a = np.zeros((H, W))
    for rc, hw, k in RINGS: a += k * np.exp(-((r - rc) / hw) ** 2)
    a += 0.04 * np.clip(1 - np.abs(r - 2.1) / 0.5, 0, 1)                    # 사이 먼지
    # 애덤스 호 3개 (자유 · 평등 · 박애): 좁은 각도에서 더 밝음
    arcs = np.zeros_like(a)
    for c0, w in ((247, 4), (258, 9), (272, 3)):
        da = ((ang - c0 + 180) % 360) - 180
        arcs += np.exp(-(da / w) ** 2)
    a += 1.6 * arcs * np.exp(-((r - 2.54) / 0.01) ** 2)
    a *= 0.85 + 0.15 * fbm(W, H, 64, 16, 3, 97, wrapy=True)               # 결
    a *= np.clip((r - RING_IN) / 0.03, 0, 1) * np.clip((RING_OUT - r) / 0.03, 0, 1)
    a = np.clip(a, 0, 1)
    col = np.array([196, 188, 176]) / 255                                  # 먼지 (회갈색)
    rgb = (np.ones((H, W, 3)) * col * 255).astype(np.uint8)
    return np.dstack([rgb, (a * 255).astype(np.uint8)])

if __name__ == "__main__":
    import sys
    if len(sys.argv) > 1 and sys.argv[1] == "--small":   # 미리보기 (1024×512)
        Image.fromarray(surface(1024, 512), "RGB").save("/tmp/nep_s.png"); Image.fromarray(clouds(1024, 512)[..., 3], "L").save("/tmp/nep_c.png"); sys.exit()
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray(surface(), "RGB").save(os.path.join(OUT, "Neptune.png")); print("Neptune.png")
    Image.fromarray(clouds(), "RGBA").save(os.path.join(OUT, "Neptune_Atm.png")); print("Neptune_Atm.png")
    Image.fromarray(detail(), "RGBA").save(os.path.join(OUT, "Neptune_Detail.png")); print("Neptune_Detail.png")
    Image.fromarray(ring(), "RGBA").save(os.path.join(OUT, "NeptuneRing.png")); print("NeptuneRing.png")
