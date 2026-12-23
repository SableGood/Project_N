# v118 대형 포탑 1인칭 조종석 배치 (사용자: 캐노피·내부가 어색 · 실제 모델의 콕피트와 안 맞음 → 타이탄폴·메크워리어처럼 '타고 있는' 느낌)
#  - 포탑 모델(Turrets/MT_A·B·C.json)의 캐노피 부품을 그대로 조종석 껍데기로 씀: 틀(Gunmetal) = 안에서 보이는 창틀 · 유리(AmberGlass) = 창
#  - 눈 = 캐노피 안 (앞 유리 아래 가장자리보다 조금 위 · 앞뒤 1/3쯤) · 단위: 눈 기준 m (+Z 앞 · +Y 위) · 모델 배율 1.95 (ModuleFactory.MannedModelScale)
#  - 계기판(앞 유리 아래 끝에 붙음 · 화면 셋) · 양옆 턱(캐노피 밑동) · 옆 콘솔(버튼) · 조준 유리 · 양손 조종간(손 · 팔) · 경고등
#  - 출력: Resources/Turrets/Cockpit_A·B·C.json (MK2는 캐노피가 같아 같은 것) — Cockpit.cs가 읽어 만들고 손·화면·흔들림을 움직임
# 사용: python ArtSource/Blend/tools/build_cockpits.py   (numpy)
import os, json
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..'))
TUR = os.path.join(ROOT, 'Assets', 'Resources', 'Turrets')
S = 1.95


def r3(v): return [round(float(x), 4) for x in v]


def build(code):
    j = json.load(open(os.path.join(TUR, 'MT_%s.json' % code), encoding='utf-8'))
    can = [p for p in j['parts'] if p['role'] == 'Canopy'][0]
    v = np.array(can['v'], float).reshape(-1, 3)
    frame, glass = [], []
    for s in can['subs']:
        kind = j['mats'][s['m']]['kind']
        (glass if kind == 'glass' else frame).extend(s['t'])
    h = -v[:, 1].min()
    L = v[:, 2].max()
    W = (v[:, 0].max() - v[:, 0].min()) * S
    gl = v[np.unique(glass)]
    # 앞 유리 아래 끝 (가장 낮은 유리 점)
    gb = gl[np.argmin(gl[:, 1])]
    eye_m = np.array([0.0, gb[1] + 0.15, 0.36 * L])   # 모델 단위 (캐노피 기준): 앞 유리 아래 끝보다 0.15 (≈0.29m) 위 · 앞뒤 36%
    E = lambda p: (np.asarray(p, float) - eye_m) * S   # 모델 → 눈 기준 m
    vv = E(v)
    # 모델 유리는 양면(같은 삼각형 두 번) → 하나만 · 안쪽(조종석)을 보게 감음
    ctr = (vv.min(0) + vv.max(0)) / 2
    def inward(ids):
        seen, out = set(), []
        for t in np.array(ids).reshape(-1, 3):
            k = tuple(sorted(tuple(np.round(vv[i], 3)) for i in t))
            if k in seen: continue
            seen.add(k)
            a, b, c = vv[t]
            if np.dot(np.cross(b - a, c - a), ctr - (a + b + c) / 3) < 0: t = t[[0, 2, 1]]
            out.extend(int(i) for i in t)
        return out
    frame, glass = inward(frame), inward(glass)
    y_gb, z_gb = E(gb)[1], E(gb)[2]
    y_base = E([0, -h, 0])[1]
    half = W / 2
    boxes = []

    def box(name, p, s, e=(0, 0, 0), m='panel'):
        boxes.append({'n': name, 'p': r3(p), 's': r3(s), 'e': r3(e), 'm': m})

    # 계기판 (v118): 눈 → 앞 유리 아래 끝 시선 바로 아래에 눈부심 가리개 · 그 뒤 조종사를 보는 거의 선 판(화면 셋) · 앞으론 코 덩어리가 유리까지 메움
    tanA = -y_gb / z_gb
    zc = min(z_gb - 0.08, 1.25)
    yt = -zc * tanA - 0.015              # 가리개 앞 끝 높이 (시선 바로 아래)
    zg0 = zc - 0.14                       # 가리개 뒤 끝 (판 위 끝)
    yg0 = yt - 0.035
    box('Glare', (0, (yt + yg0) / 2 - 0.02, (zc + zg0) / 2), (W * 0.62, 0.04, zc - zg0 + 0.02), (-np.degrees(np.arctan2(yt - yg0, zc - zg0)), 0, 0), 'rubber')
    box('GlareLip', (0, yg0 - 0.03, zg0 - 0.005), (W * 0.58, 0.018, 0.02), (0, 0, 0), 'accent')
    # 판: 가리개 뒤 끝에서 아래로 0.42 · 뒤로 0.1 (조종사 쪽으로 15° 기움)
    pa, pb = np.array([0, yg0 - 0.01, zg0]), np.array([0, yg0 - 0.5, zg0 - 0.13])
    tilt = np.degrees(np.arctan2(pa[2] - pb[2], pa[1] - pb[1]))   # 위가 앞으로 기운 각
    pc = (pa + pb) / 2 + np.array([0, 0, 0.09])
    box('Panel', pc, (W * 0.66, float(np.linalg.norm(pa - pb)), 0.18), (tilt, 0, 0), 'panel')
    box('Nose', (0, yt - 0.2, (zc + z_gb) / 2 + 0.1), (W * 0.8, 0.36, z_gb - zc + 0.5), (0, 0, 0), 'hull')
    # 화면 셋 (판 위쪽 · 눈을 봄)
    for i, x in enumerate((-0.3, 0.0, 0.3)):
        p = pa + (pb - pa) * 0.22 + np.array([x * min(1.0, W / 1.5), 0, -0.012 - abs(x) * 0.12])
        to = -p / np.linalg.norm(p)   # 눈 쪽
        yaw = np.degrees(np.arctan2(-to[0], -to[2]))
        pitch = np.degrees(np.arcsin(to[1]))
        box('Screen%d' % i, p, (0.25, 0.17, 0.012), (pitch, yaw, 0), 'screen%d' % [1, 0, 2][i])
        box('Bezel%d' % i, p - to * 0.012, (0.29, 0.21, 0.02), (pitch, yaw, 0), 'rubber')
    # 판 아래쪽 버튼 줄
    for i in range(7):
        q = pa + (pb - pa) * 0.72 + np.array([(i - 3) * 0.07, 0, -0.012])
        box('Btn%d' % i, q, (0.04, 0.025, 0.02), (tilt, 0, 0), ['green', 'amber', 'green', 'red', 'green', 'amber', 'green'][i])
    # 조준 유리 (가리개 위 가운데) + 받침 · 경고등 (가리개 위 오른쪽)
    box('Combiner', (0, yt + 0.065, zc - 0.13), (0.2, 0.11, 0.006), (-12, 0, 0), 'glass')
    box('CombinerPostL', (-0.105, yt + 0.02, zc - 0.13), (0.018, 0.1, 0.018), (-12, 0, 0), 'rubber')
    box('CombinerPostR', (0.105, yt + 0.02, zc - 0.13), (0.018, 0.1, 0.018), (-12, 0, 0), 'rubber')
    box('Warn', (W * 0.24, yt - 0.005, zc - 0.08), (0.08, 0.022, 0.04), (0, 0, 0), 'red')
    # 캐노피 밑동 양옆 턱 (창 아래 테두리) · 그 아래 옆 콘솔 · 벽
    zlen = z_gb + 0.6
    for sgn, side in ((-1, 'L'), (1, 'R')):
        box('Sill' + side, (sgn * (half - 0.07), y_base + 0.04, z_gb / 2 - 0.3), (0.14, 0.1, zlen), (0, 0, 0), 'hull')
        box('SillTrim' + side, (sgn * (half - 0.15), y_base + 0.095, z_gb / 2 - 0.3), (0.02, 0.012, zlen * 0.95), (0, 0, 0), 'accent')
        box('Console' + side, (sgn * (half - 0.2), -0.6, 0.2), (0.34, 0.14, 0.8), (0, 0, sgn * -14), 'panel')
        box('Wall' + side, (sgn * (half + 0.02), y_base - 0.6, z_gb / 2 - 0.3), (0.05, 1.2, zlen), (0, 0, 0), 'hull')
        for i in range(6):
            box('Side%s%d' % (side, i), (sgn * (half - 0.2 - (i % 2) * 0.07), -0.52 + 0.012 * (i % 2), 0.48 - i * 0.12), (0.035, 0.012, 0.035), (0, 0, sgn * -14), ['green', 'amber'][i % 3 == 0])
    box('Floor', (0, y_base - 1.2, z_gb / 2 - 0.3), (W, 0.05, zlen), (0, 0, 0), 'hull')
    # 조종간 + 손 + 팔: 'GripL/…' 'GripR/…' = 조종간 축(grips) 기준 자리 (Cockpit.cs가 축에 묶어 마우스·사격에 따라 기울임)
    grips = [r3((-0.34, -0.4, 0.56)), r3((0.34, -0.4, 0.56))]
    for sgn, side in ((-1, 'L'), (1, 'R')):
        g = 'Grip' + side + '/'
        box(g + 'Boot', (0, -0.02, 0), (0.09, 0.04, 0.09), (0, 0, 0), 'rubber')
        box(g + 'Stick', (0, 0.07, 0.01), (0.03, 0.15, 0.03), (8, 0, 0), 'panel')
        box(g + 'Handle', (0, 0.17, 0.025), (0.045, 0.11, 0.05), (8, 0, 0), 'rubber')
        box(g + 'Cap', (0, 0.235, 0.03), (0.05, 0.025, 0.06), (8, 0, 0), 'rubber')
        box(g + 'CapBtn', (0, 0.25, 0.045), (0.02, 0.01, 0.02), (8, 0, 0), 'amber')
        box(g + 'Palm', (sgn * -0.005, 0.17, -0.02), (0.085, 0.1, 0.075), (8, 0, sgn * 6), 'suit')
        box(g + 'Fingers', (sgn * -0.01, 0.165, 0.045), (0.08, 0.085, 0.035), (8, 0, sgn * 6), 'glove')
        box(g + 'Trigger', (0, 0.2, 0.065), (0.022, 0.03, 0.03), (8, 0, 0), 'glove')
        box(g + 'Thumb', (sgn * 0.035, 0.22, 0.01), (0.025, 0.025, 0.05), (20, 0, sgn * -20), 'glove')
        box(g + 'Cuff', (sgn * -0.01, 0.15, -0.075), (0.095, 0.085, 0.05), (20, 0, 0), 'pad')
        box(g + 'Arm', (sgn * 0.04, 0.06, -0.25), (0.1, 0.1, 0.34), (28, sgn * -10, 0), 'suit')
        box(g + 'ArmPad', (sgn * 0.095, 0.075, -0.24), (0.02, 0.06, 0.18), (28, sgn * -10, 0), 'pad')
        box(g + 'ArmLight', (sgn * 0.107, 0.075, -0.2), (0.006, 0.012, 0.05), (28, sgn * -10, 0), 'accent')
    # 창틀: 유리 가장자리(틀과 닿는 변) + 유리끼리 꺾이는 변(12° 넘게) → 막대 (안쪽으로 반 두께 들임)
    struts = []
    tri = np.array(glass).reshape(-1, 3)
    nrm = []
    for a, b, c in tri:
        n = np.cross(vv[b] - vv[a], vv[c] - vv[a]); nrm.append(n / (np.linalg.norm(n) + 1e-9))
    key = lambda p: tuple(np.round(p, 3))
    edges = {}
    for ti, t in enumerate(tri):
        for k in range(3):
            a, b = vv[t[k]], vv[t[(k + 1) % 3]]
            ka, kb = key(a), key(b)
            e = (ka, kb) if ka < kb else (kb, ka)
            edges.setdefault(e, []).append(ti)
    centre = vv.mean(0)
    for (ka, kb), ts in edges.items():
        a, b = np.array(ka), np.array(kb)
        if np.linalg.norm(b - a) < 0.08: continue
        if len(ts) == 2:
            if np.degrees(np.arccos(np.clip(np.dot(nrm[ts[0]], nrm[ts[1]]), -1, 1))) < 12: continue
            # 사각형을 나눈 대각선(두 삼각형 모두에서 가장 긴 변)은 틀 아님
            def longest(ti):
                t = tri[ti]; L = [np.linalg.norm(vv[t[k]] - vv[t[(k + 1) % 3]]) for k in range(3)]
                return max(L)
            el = np.linalg.norm(b - a)
            if el >= longest(ts[0]) - 1e-3 and el >= longest(ts[1]) - 1e-3: continue
        th = 0.07 if len(ts) == 1 else 0.05
        inward = centre - (a + b) / 2; inward /= np.linalg.norm(inward) + 1e-9
        struts.append({'a': r3(a + inward * th * 0.5), 'b': r3(b + inward * th * 0.5), 't': th})
    return {
        'code': code,
        'eye': r3(eye_m),           # 캐노피 기준 모델 단위 (MannedTurret.EyePoint)
        'scale': S,
        'shell': {'v': [round(float(x), 4) for x in vv.ravel()], 'frame': [int(i) for i in frame], 'glass': [int(i) for i in glass]},
        'boxes': boxes,
        'struts': struts,
        'gripL': grips[0],
        'gripR': grips[1],
    }


if __name__ == '__main__':
    for c in ('A', 'B', 'C'):
        d = build(c)
        out = os.path.join(TUR, 'Cockpit_%s.json' % c)
        json.dump(d, open(out, 'w', encoding='utf-8'), separators=(',', ':'))
        print('cockpit', c, 'eye', d['eye'], 'boxes', len(d['boxes']), 'shell tris', (len(d['shell']['frame']) + len(d['shell']['glass'])) // 3)
