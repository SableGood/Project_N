# v114 포탑·함재기 텍스처를 정거장 그림 말투로 (사용자 12-22: "터렛과 전투기 - 정거장 사이의 아트 스타일 갭" → 시안 A 채택)
#  - 밀도는 이미 비슷했음 (정거장 1px = 5cm). 차이는 그림 내용 → 정거장 텍스처 조각을 그대로 잘라 붙여 같은 말투로
#  - 포탑(mt_* · aux_*): armor = 정거장 외벽(ext_wall_01_armor_t1) 줄을 엇갈려 쌓음 · armormid = 같은 것을 회색 판으로
#    hazard = 정거장 경고 띠 색의 사선 줄무늬 · vent·radiator·louver = 정거장 루버 판 · siderad는 그대로
#    포인트 색: 1단계(mt_a·b·c) 주황 · 강화판(mt_a2·b2·c2) 황토 · 3단계(_t3)·보조 모듈(aux_) 파랑 — retex_turret.py와 같은 규칙
#  - 함재기 F04·F10 (색 견본 아틀라스): 견본 칸마다 정거장 색 + 정거장 판 무늬 (밝고 어두운 짜임은 기체 그대로)
#    F04 = 흰 판 · 회색 · 주황 포인트 / F10 = 짙은 회색 스텔스 · 빨강 포인트 유지
#  - 함재기 F11·F15 (재질 색만): 재질을 craftPanel(정거장 외벽에서 색 표시를 뺀 차분한 판 무늬 · 3.2m 한 장) + 회색 틴트로
#    주황 경고 재질 = 정거장 Hazard 껍데기 · F15 연두 포인트 = 정거장 파랑
#  - UV·모델은 그대로 · 그림 크기도 원래 파일 크기 그대로
# 사용: python ArtSource/Blend/tools/station_kit.py [turrets|fighters|all]   (numpy · Pillow)
#       retex_turret.py(포탑 내보내기 끝)와 export_fighters.py(함재기 내보내기 끝)가 자동으로 부름
import os, sys, glob, json
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..'))
HULL = os.path.join(ROOT, 'Assets', 'Resources', 'Hull')
SHIPS = os.path.join(ROOT, 'Assets', 'Resources', 'Ships')
TEX = os.path.join(SHIPS, 'Tex')


def hexc(h): return np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)], np.float32) / 255.0


ACC = {'orange': [hexc('#ed7124'), hexc('#da5d0f'), hexc('#ad4c10')],
       'ochre': [hexc('#e2b45e'), hexc('#d39e42'), hexc('#a8782c')],
       'blue': [hexc('#34a6f8'), hexc('#1d91e5'), hexc('#1670b4')]}
DARK = [hexc('#40484a'), hexc('#2b2d33'), hexc('#171520')]
_cache = {}


def load(path):
    if path not in _cache: _cache[path] = np.asarray(Image.open(path).convert('RGB')).astype(np.float32) / 255.0
    return _cache[path]


def hull(name): return load(os.path.join(HULL, name + '.png'))


def save(img, path):
    Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8)).save(path)


def hsv(img):
    mx = img.max(2); mn = img.min(2)
    s = np.where(mx > 1e-4, (mx - mn) / np.maximum(mx, 1e-4), 0)
    r, g, b = img[..., 0], img[..., 1], img[..., 2]
    d = np.maximum(mx - mn, 1e-6)
    h = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
    return h, s, mx


def recolor_accent(img, acc):
    # 정거장 주황(·파랑) 표시 → 이 판의 포인트 색 (밝기 세 단계)
    h, s, v = hsv(img)
    m = (s > 0.45) & (v > 0.35) & (((h >= 8) & (h <= 48)) | ((h >= 195) & (h <= 220)))
    pal = ACC[acc]
    out = img.copy()
    L = v[m]
    out[m] = np.where((L > 0.85)[:, None], pal[0], np.where((L > 0.7)[:, None], pal[1], pal[2]))
    return out


def kitbash(h, w, seed, srcs):
    # 정거장 판 줄(32px 높이)을 엇갈려 쌓음 · 가로는 감아서 이어짐
    out = np.zeros((h, w, 3), np.float32)
    y, k = 0, 0
    while y < h:
        src = srcs[k % len(srcs)]
        sh, sw = src.shape[:2]
        n = min(sh, h - y)
        cols = (np.arange(w) + (seed * 37 + k * 53)) % sw
        out[y:y + n] = src[:n][:, cols]
        y += n; k += 1
    return out


def to_gray(img):
    # 흰 판 → 정거장 회색 판 (틀·짙은 곳·포인트는 그대로)
    h, s, v = hsv(img)
    m = (s < 0.2) & (v > 0.55)
    out = img.copy()
    g = 0.36 + (v[m] - 0.55) * 0.62
    tint = hexc('#8d8e89') / hexc('#8d8e89').mean()
    out[m] = g[:, None] * tint
    return out


def walls():
    w = hull('ext_wall_01_armor_t1')
    return [w, w[:, ::-1]]   # 외벽 판만 (볼트·장치 줄을 섞으면 너무 바빴음)


def hazard(h, w, acc):
    # 사선 줄무늬 (주기 8 · 원래 크기가 8의 배수라 감겨도 이어짐) · 줄 앞 가장자리 밝게 · 뒤 어둡게
    pal = ACC[acc]
    out = np.zeros((h, w, 3), np.float32)
    yy, xx = np.mgrid[0:h, 0:w]
    p = (xx + yy) % 8
    out[:] = DARK[1]
    out[p < 4] = pal[1]
    out[p == 0] = pal[0]
    out[p == 3] = pal[2]
    out[p == 4] = DARK[2]
    rnd = np.random.default_rng(h * 131 + w)
    grime = rnd.random((h, w)) < 0.05
    out[grime] = out[grime] * 0.82
    return out


def louver(h, w):
    lv = hull('panel_02_louver_t1')[6:26, 6:26]
    iy = np.arange(h) * lv.shape[0] // h
    ix = np.arange(w) * lv.shape[1] // w
    return lv[iy][:, ix]


def accent_of(name):
    if name.startswith('aux_') or name.endswith('_t3'): return 'blue'
    code = name.split('_')[1]
    return 'ochre' if code.endswith('2') else 'orange'


def turret_tex(path):
    name = os.path.splitext(os.path.basename(path))[0]
    base = name[:-3] if name.endswith('_t3') else name
    kind = base.split('_')[-1]
    if kind == 'siderad': return False   # 옆 방열판(포인트 색 핀)은 그대로
    w, h = Image.open(path).size
    acc = accent_of(name)
    seed = sum(map(ord, base))
    if kind == 'armor': img = recolor_accent(kitbash(h, w, seed, walls()), acc)
    elif kind == 'armormid': img = recolor_accent(to_gray(kitbash(h, w, seed + 7, walls()[::-1])), acc)
    elif kind == 'hazard': img = hazard(h, w, acc)
    elif kind in ('vent', 'radiator', 'louver'): img = louver(h, w)
    else: return False
    save(img, path)
    return True


def turrets(texdir=TEX, prefix=''):
    n = 0
    for p in sorted(glob.glob(os.path.join(texdir, prefix + '*.png'))):
        b = os.path.basename(p)
        if not (b.startswith('mt_') or b.startswith('aux_')): continue
        if turret_tex(p): n += 1
    print('station_kit: 포탑 텍스처', n, '장')


# ── 함재기 ──
def detail_map(n, seed):
    k = kitbash(n, n, seed, walls())
    L = k.mean(2)
    h, s, v = hsv(k)
    L = np.where(s > 0.45, np.median(L), L)   # 주황 표시는 무늬에서 뺌 (색은 견본이 정함)
    return L / np.median(L)


def rng(c, m): c = np.array(c, np.float32) / 255.0; return c - m / 255.0, c + m / 255.0


# 견본 색 (원본 아틀라스 · sRGB 0~255) → (정거장 바탕색, 무늬 세기)
ATLAS = {
    'f04_atlas': (25.3, [((143, 148, 127), 8, '#dcd9cc', 0.9),    # 큰 올리브 = 주 선체 → 흰 판
                         ((104, 109, 93), 8, '#898a85', 0.8),     # 짙은 올리브 → 회색 판
                         ((217, 221, 208), 8, '#eceade', 0.5),    # 흰색
                         ((203, 216, 70), 9, '#da5d0f', 0.25),    # 연두 포인트 → 정거장 주황
                         ((59, 64, 69), 7, '#40484a', 0.6)]),     # 짙은 회색
    'f10_atlas': (45.3, [((74, 78, 83), 5, '#5b6062', 0.7),       # 스텔스 회색 → 정거장 짙은 회색
                         ((47, 51, 55), 4, '#40484a', 0.6),
                         ((105, 110, 116), 6, '#898a85', 0.75),
                         ((183, 41, 48), 8, '#c0412c', 0.2),      # 빨강 포인트 유지 (정거장 톤으로 조금)
                         ((38, 41, 45), 4, '#2b2d33', 0.5)]),
}


def fighter_atlas(name, texdir=TEX):
    path = os.path.join(texdir, name + '.png')
    if not os.path.exists(path): return
    dens, table = ATLAS[name]
    src = np.asarray(Image.open(path).convert('RGB')).astype(np.float32) / 255.0
    H, W = src.shape[:2]
    scale = dens / 20.0   # 아틀라스 px/m ÷ 정거장 20 px/m
    D = detail_map(128, 7)
    yy, xx = np.mgrid[0:H, 0:W]
    Dm = D[(yy / scale).astype(int) % 128, (xx / scale).astype(int) % 128][..., None]
    out = src.copy()
    hit = 0
    for col, margin, base, amp in table:
        lo, hi = rng(col, margin)
        m = np.all((src >= lo) & (src <= hi), axis=2)
        hit += m.sum()
        c = hexc(base)[None, None, :] * (1 + (Dm - 1) * amp)
        out[m] = np.clip(c[m], 0, 1)
    if hit < 0.2 * H * W:
        print('station_kit:', name, '원본 견본 색이 아님 (이미 바꿨거나 그림이 다름) → 건너뜀'); return
    save(out, path)
    print('station_kit:', name, f'견본 {hit / (H * W) * 100:.0f}% 바꿈')


def craft_panel(texdir=TEX, n=64, seed=11):
    # 페인트 기체용 차분한 판 무늬: 정거장 외벽에서 색 표시를 빼고 밝기만 (흰 · 중성) · ArtModel kind "craftPanel" = 3.2m 한 장
    k = kitbash(n, n, seed, walls())
    h, s, v = hsv(k)
    L = k.mean(2)
    L = np.where(s > 0.35, np.median(L), L)
    L = L / np.median(L)
    L = 1 + (L - 1) * 0.7
    save(np.repeat(np.clip(L * 0.92, 0, 1)[..., None], 3, 2), os.path.join(texdir, 'craft_panel.png'))


P = 'craftPanel'
PAINT = {
    'F11': {'Mat_F11_OliveDark': (P, 0.40), 'Mat_F11_Gunmetal': (P, 0.30), 'Mat_F11_Base': (P, 0.27),
            'Mat_F11_Slate': (P, 0.58), 'Mat_F11_Olive': (P, 0.52), 'Mat_F11_Cream': (P, 1.0),
            'Mat_F11_HazardOrange': ('Hazard', 1.0), 'Mat_F11_HazardBlack': (P, 0.18)},
    'F15': {'Mat_F15_HullMid': (P, 0.62), 'Mat_F15_HullLight': (P, 1.0), 'Mat_F15_Base': (P, 0.27),
            'Mat_F15_Gunmetal': (P, 0.24), 'Mat_F15_Slate': (P, 0.72), 'Mat_F15_HullDark': (P, 0.36),
            'Mat_F15_Lime': ('paint', tuple(round(float(x), 4) for x in hexc('#1d91e5')))},
}


def paint_to_panel(code, ships=SHIPS):
    path = os.path.join(ships, code + '.json')
    if not os.path.exists(path): return
    raw = open(path, encoding='utf-8').read()
    j = json.loads(raw)
    n = 0
    for m in j['mats']:
        if m['name'] in PAINT[code]:
            kind, g = PAINT[code][m['name']]
            col = list(g) if isinstance(g, tuple) else [g, g, g]
            if m['kind'] != kind or m['col'] != col: m['kind'] = kind; m['col'] = col; n += 1
    if n == 0: print('station_kit:', code, '이미 바꿈'); return
    # 같은 꼴로 다시 씀 (재질 줄만 바뀌게)
    i = raw.index('"mats"')
    j0 = raw.index('[', i)
    depth = 0
    for k in range(j0, len(raw)):
        if raw[k] == '[': depth += 1
        elif raw[k] == ']':
            depth -= 1
            if depth == 0: end = k + 1; break
    open(path, 'w', encoding='utf-8', newline='').write(raw[:j0] + json.dumps(j['mats'], ensure_ascii=False, separators=(',', ':')) + raw[end:])
    print('station_kit:', code, '재질', n, '개 → 정거장 판')


def fighters(ships=SHIPS):
    texdir = os.path.join(ships, 'Tex')
    for a in ATLAS: fighter_atlas(a, texdir)
    craft_panel(texdir)
    for c in PAINT: paint_to_panel(c, ships)


if __name__ == '__main__':
    what = sys.argv[1] if len(sys.argv) > 1 else 'all'
    if what in ('turrets', 'all'): turrets()
    if what in ('fighters', 'all'): fighters()
