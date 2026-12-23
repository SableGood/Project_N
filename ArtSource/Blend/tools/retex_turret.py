# v058 유인 포탑 텍스처를 정거장 밀도·팔레트로 다시 그림 (UV는 블렌더 그대로)
#  - 정거장: 1px = 5cm (Hull.Px). 포탑은 사령부 위에서 1.95배 (ModuleFactory.MannedModelScale)
#    → JSON에서 재질마다 'UV 한 장 = 몇 m'(넓이 가중 가운데값)를 재서 그 길이 / 5cm 칸으로 그림 (4의 배수)
#  - 색은 정거장 텍스처에서 뽑은 팔레트만 씀: 흰 판 #e5e3d6 · 회색 틀 #898a85 · 짙은 틀 #40484a · 가장 어두움 #171520
#    1단계(A·B·C) 포인트 = 주황 #da5d0f (추진기 옆 줄무늬) · 강화판(A2·B2·C2) = 황토 #d39e42 (정거장 경고 띠)
#    v059 강화판은 3단계용 파랑 #1d91e5 판(_t3)도 · 보조 모듈(AUX_1~6, aux_n_*)은 파랑만
#  - 판 이음새·아래 그늘·리벳·작은 표시·때 (정거장 벽과 같은 그림 말투)
#  - v114 끝에 station_kit.turrets()가 판(armor·armormid)·경고 띠·루버를 정거장 텍스처 조각으로 다시 그림 (사용자: 정거장과 따로 놂)
# 사용: python3 retex_turret.py <code> <json> <tex dir>   (export_turret.py 끝에서 자동으로 부름)
import sys, os, json, random
import numpy as np
from PIL import Image

PX = 0.05
SCALE = 1.95

def C(h): return (int(h[1:3], 16), int(h[3:5], 16), int(h[5:7], 16), 255)

W0, W1, W2, W3, W4 = C('#eceade'), C('#e5e3d6'), C('#ddd9cd'), C('#cfcbbf'), C('#c5c1b6')
G1, G2, G3, G4 = C('#b7b5aa'), C('#9d998e'), C('#898a85'), C('#7f7b72')
D1, D2, D3, D4, D5 = C('#646867'), C('#525a5c'), C('#40484a'), C('#2b2d33'), C('#171520')
ORANGE = (C('#ed7124'), C('#da5d0f'), C('#ad4c10'))
OCHRE = (C('#e2b45e'), C('#d39e42'), C('#a8782c'))
BLUE = (C('#34a6f8'), C('#1d91e5'), C('#1670b4'))   # v059 정거장 3단계 파랑 (3단계 유인 포탑 · 보조 모듈)


def tile_meters(j, kind_tex):
    """재질(tex 이름)별 UV 한 장의 길이 (m, 넓이 가중 가운데값)"""
    out = {}
    parts = list(j['parts']) + ([j['missile']] if j.get('missile') else [])
    for p in parts:
        v = np.array(p['v'], float).reshape(-1, 3) * SCALE
        uv = np.array(p['uv'], float).reshape(-1, 2)
        for s in p['subs']:
            m = j['mats'][s['m']]
            if m.get('kind') != 'atlas': continue
            t = np.array(s['t']).reshape(-1, 3)
            a, b, c = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]
            A = np.linalg.norm(np.cross(b - a, c - a), axis=1) / 2
            ua, ub, uc = uv[t[:, 0]], uv[t[:, 1]], uv[t[:, 2]]
            UA = np.abs((ub - ua)[:, 0] * (uc - ua)[:, 1] - (ub - ua)[:, 1] * (uc - ua)[:, 0]) / 2
            ok = (A > 1e-5) & (UA > 1e-9)
            lst = out.setdefault(m['tex'], ([], []))
            lst[0].extend(np.sqrt(A[ok] / UA[ok]))
            lst[1].extend(A[ok])
    res = {}
    for k, (mp, w) in out.items():
        mp, w = np.array(mp), np.array(w)
        o = np.argsort(mp)
        cw = np.cumsum(w[o]) / w.sum()
        res[k] = float(mp[o][np.searchsorted(cw, 0.5)])
    return res


class Canvas:
    def __init__(self, n, fill):
        self.n = n
        self.a = np.zeros((n, n, 4), np.uint8)
        self.a[:, :] = fill

    def px(self, x, y, c):
        self.a[y % self.n, x % self.n] = c

    def rect(self, x0, y0, x1, y1, c):   # [x0, x1) × [y0, y1)
        for y in range(y0, y1):
            for x in range(x0, x1): self.px(x, y, c)

    def hline(self, x0, x1, y, c): self.rect(x0, y, x1, y + 1, c)
    def vline(self, x, y0, y1, c): self.rect(x, y0, x + 1, y1, c)

    def save(self, path):
        Image.fromarray(self.a, 'RGBA').save(path)


def rows_for(n):
    """판 줄: 위 큰 줄 · 레일(4px) · 아래 큰 줄 (64px 기준을 n에 맞춤, 정거장 벽처럼 판이 큼)"""
    k = n / 64.0
    a = round(27 * k)
    rail = (a, a + max(3, round(4 * k)))
    return [0, a], rail, [rail[1], n]


def panel(cv, rnd, x0, y0, x1, y1, pal, acc, busy):
    """판 하나: 바탕 · 위 밝은 줄 · 아래 그늘 두 줄 · 회색 안쪽 판(정거장 벽의 ㄱ자 회색) · 리벳 · 표시 · 때"""
    hi, base, s1, s2, s3, rv, seam, grime = pal
    cv.rect(x0, y0, x1, y1, base)
    cv.hline(x0, x1, y0, hi)
    w, h = x1 - x0, y1 - y0
    if w >= 16 and h >= 14 and rnd.random() < 0.5 * busy:   # 안쪽 회색 판 (한쪽 구석에 붙음)
        iw, ih = rnd.randint(w // 3, w // 2), rnd.randint(h // 3, h * 2 // 3)
        ix = x0 + 2 if rnd.random() < 0.5 else x1 - 2 - iw
        iy = y1 - 3 - ih
        cv.rect(ix, iy, ix + iw, iy + ih, s3 if pal[1] == W1 else D1)
        cv.hline(ix, ix + iw, iy, seam)
        cv.vline(ix, iy, iy + ih, seam)
        cv.hline(ix + 1, ix + iw, iy + 1, s2 if pal[1] == W1 else G4)
    if h >= 8:
        cv.hline(x0, x1, y1 - 2, s1)
        cv.hline(x0, x1, y1 - 1, s2)
    if w >= 10 and h >= 9 and rnd.random() < 0.6:   # 리벳
        for xx in (x0 + 2, x1 - 3):
            for yy in (y0 + 2, y1 - 4):
                cv.px(xx, yy, rv)
    r = rnd.random()
    if r < 0.45 * busy and w >= 12:   # 포인트 줄 (정거장 벽의 주황 띠)
        L = rnd.randint(5, min(12, w - 5))
        xx = rnd.randint(x0 + 3, x1 - L - 2)
        yy = y0 + 3 if rnd.random() < 0.6 else y1 - 5
        cv.hline(xx, xx + L, yy, acc[1])
        cv.hline(xx, xx + L, yy + 1, acc[2])
    elif r < 0.7 * busy and w >= 8 and h >= 8:   # 짙은 표지 (작은 글자판)
        xx = rnd.randint(x0 + 3, x1 - 7)
        yy = rnd.randint(y0 + 3, max(y0 + 3, y1 - 7))
        cv.rect(xx, yy, xx + 5, yy + 2, D4)
        cv.px(xx + 5, yy, acc[1])
    for _ in range(int(w * h * 0.02)):   # 때 (아래쪽에 더)
        xx = rnd.randint(x0, x1 - 1)
        yy = y0 + int((y1 - y0) * (rnd.random() ** 0.5))
        cv.px(xx, min(yy, y1 - 1), grime if rnd.random() < 0.75 else s3)


def plates(n, seed, acc, mid):
    rnd = random.Random(seed)
    if mid:   # 회색 판 (정거장 틀 회색)
        pal = (G2, C('#8d8e89'), G3, G4, D1, G1, D2, G4)
        fill = C('#8d8e89')
    else:
        pal = (W0, W1, W2, W3, W4, G2, G3, W4)
        fill = W1
    cv = Canvas(n, fill)
    r1, rail, r2 = rows_for(n)
    for rows in (r1, r2):
        y0, y1 = rows
        xs, x = [0], 0
        while True:   # 칸 나누기 (넓은 판 2~3장)
            step = rnd.randint(max(18, n * 3 // 10), max(19, n // 2 + 4))
            if x + step > n - 18: break
            x += step
            xs.append(x)
        xs.append(n)
        off = rnd.randint(0, n - 1)   # 줄마다 이음새를 엇갈림
        for a, b in zip(xs, xs[1:]):
            panel_wrapped(cv, rnd, a + off, y0, b + off, y1, pal, acc, 0.6 if mid else 1.0)
    # 가운데 레일: 짙은 틀 + 볼트 + 포인트
    y0, y1 = rail
    cv.rect(0, y0, n, y1, D3)
    cv.hline(0, n, y0, D2)
    cv.hline(0, n, y1 - 1, D4)
    for x in range(2, n, 8):
        cv.px(x, y0 + 1, G3)
    for x in range(rnd.randint(0, 7), n, 24):
        cv.hline(x, x + 4, y1 - 2, acc[1])
    cv.hline(0, n, n - 1, pal[6])   # 아래 줄 판 이음새 (감기면 위 줄 위)
    return cv


def panel_wrapped(cv, rnd, x0, y0, x1, y1, pal, acc, busy):
    """가로로 감기는 판: 오른쪽 끝을 넘으면 왼쪽에서 이어 그림 (반복 무늬가 이어지게)"""
    sub = _SubCanvas(cv, x0, y0)
    panel(sub, rnd, 0, 0, x1 - x0, y1 - y0, pal, acc, busy)
    # 판 왼쪽 이음새 (세로) + 그 오른쪽 밝은 줄
    sub.vline(0, 0, y1 - y0, pal[6])
    sub.vline(1, 1, y1 - y0 - 2, pal[0])


class _SubCanvas(Canvas):
    def __init__(self, parent, ox, oy):
        self.p, self.ox, self.oy, self.n = parent, ox, oy, parent.n

    def px(self, x, y, c):
        self.p.px(x + self.ox, y + self.oy, c)


def hazard(n, seed, acc):
    rnd = random.Random(seed)
    cv = Canvas(n, D4)
    period = 8
    for y in range(n):
        for x in range(n):
            q = (x + y) % period
            if q < 4:
                cv.px(x, y, acc[0] if q == 0 else acc[2] if q == 3 else acc[1])
            else:
                cv.px(x, y, D3 if q == 4 else D4)
    for _ in range(int(n * n * 0.012)):   # 벗겨짐·때
        x, y = rnd.randrange(n), rnd.randrange(n)
        cv.px(x, y, D2 if (x + y) % period < 4 else D5)
    return cv


def vent(n, seed):
    cv = Canvas(n, D3)
    cv.hline(0, n, 0, D2); cv.hline(0, n, n - 1, D4)
    half = n // 2
    for y0 in (2, half + 1):
        y1 = y0 + half - 3
        for x in range(2, n - 1, 4):
            cv.rect(x, y0, x + 2, y1, D5)
            cv.hline(x, x + 2, y0, D4)
            cv.vline(x + 2, y0, y1, D2)
    return cv


def louver(n, seed, acc=None):
    cv = Canvas(n, D3)
    pat = [G3, D2, D4, D5] if acc is None else [acc[0], acc[1], acc[2], D5]
    for y in range(n):
        cv.hline(0, n, y, pat[y % 4])
    return cv


def radiator(n, seed):
    cv = Canvas(n, D3)
    pat = [G3, D2, D4, D5]
    for x in range(n):
        cv.vline(x, 0, n, pat[x % 4])
    cv.hline(0, n, 0, D2)
    return cv


def snap(m, lo=8, hi=128):
    return int(max(lo, min(hi, round(m / PX / 4) * 4)))


def make(code, json_path, texdir):
    j = json.load(open(json_path))
    aux = code.startswith('AUX_')
    mk2 = code.endswith('2') and not aux
    _make(code, j, texdir, BLUE if aux else OCHRE if mk2 else ORANGE, '')
    if mk2: _make(code, j, texdir, BLUE, '_t3')   # v059 3단계(Lv5): 노랑 → 파랑 (TurretModel이 _t3을 씀)
    import station_kit   # v114 판·경고 띠·루버를 정거장 텍스처 조각으로 다시 (크기는 위에서 정한 그대로 · siderad는 그대로)
    station_kit.turrets(texdir, code.lower() + '_')


def _make(code, j, texdir, acc, suffix):
    prefix = code.lower()
    seed = sum(map(ord, code))
    sizes = tile_meters(j, 'atlas')
    os.makedirs(texdir, exist_ok=True)
    for tex, m in sorted(sizes.items()):
        key = tex[len(prefix) + 1:]
        n = snap(m)
        if key == 'armor': cv = plates(n, seed, acc, False)
        elif key == 'armormid': cv = plates(n, seed + 7, acc, True)
        elif key == 'hazard':
            n = max(16, (n + 4) // 8 * 8)   # 줄무늬 주기(8)로 나눠떨어지게 → 감겨도 이어짐
            cv = hazard(n, seed, acc)
        elif key == 'vent': cv = vent(max(12, n), seed)
        elif key == 'louver': cv = louver(max(8, n), seed)
        elif key == 'siderad': cv = louver(max(8, n), seed, acc if acc is BLUE else OCHRE)
        elif key == 'radiator': cv = radiator(max(8, n), seed)
        else: continue
        cv.save(os.path.join(texdir, tex + suffix + '.png'))
        print('retex', tex + suffix, f'{m:.2f}m/장 →', f'{cv.n}px', f'({m / cv.n * 100:.1f}cm/px)')


if __name__ == '__main__':
    make(*sys.argv[1:4])
