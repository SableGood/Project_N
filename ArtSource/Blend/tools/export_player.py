# v053 사용자 플레이어 모델(Player_2.blend) → Assets/Resources/Player/player.json (블렌더 없이 blendmesh로 직접 읽음)
#  - 좌표: 블렌더 (x, y, z) → Unity (-x, z, -y), 삼각형 감김은 뒤집음 (거울 변환)
#  - 부위: 오브젝트 이름으로 나눔 → PlayerBody(몸통·배낭·목 칼라) · SuitHelmet · SuitArmL/R(팔·손) · SuitLegL/R(다리·부츠)
#          OR-10N 스캐너 팔: OrionBase(소켓) → OrionArm1(아래 마디) → OrionArm2(팔꿈치·위 마디) → OrionHead(손목·머리) → OrionLens(렌즈)
#    각 부위 정점은 관절 자리(pos) 기준. PlayerModel.Build가 이미 나뉜 부위를 그대로 씀 (SplitBody 안 함)
#  - 재질 키: 사용자 재질 + 부품 이름 → fabric · silicone · shell · band · plate · gold · dark · screen (PlayerModel.Mat)
#  - UV: 상자 투영, 한 장 = 0.5m (64px 심리스 우주복 텍스처)
#  - 법선: 매끈한 면은 같은 오브젝트 안 같은 정점끼리 평균, 각진 면은 면 법선
# 사용: python3 export_player.py ../Player_2.blend ../../../Assets/Resources/Player/player.json
#  v063 슈트 3종: ../Player_2_Engineer.blend → suit_engineer.json · _Heavy → suit_heavy.json · _Mobility → suit_mobility.json (부위 이름이 같아 게임에서 메시만 바꿔 끼움)
import sys, json, math
import numpy as np
sys.path.insert(0, __file__.rsplit('/', 1)[0] if '/' in __file__ else '.')
from blendmesh import Reader

PIVOT = {
    'SuitHelmet': (0.0, 1.30, 0.0),
    'SuitArmL': (-0.27, 1.13, 0.0), 'SuitArmR': (0.27, 1.13, 0.0),
    'SuitLegL': (-0.158, 0.78, 0.0), 'SuitLegR': (0.158, 0.78, 0.0),
}
PARENT = {'PlayerBody': '', 'SuitHelmet': 'PlayerBody', 'SuitArmL': 'PlayerBody', 'SuitArmR': 'PlayerBody', 'SuitLegL': 'PlayerBody', 'SuitLegR': 'PlayerBody',
          'OrionBase': 'PlayerBody', 'OrionArm1': 'OrionBase', 'OrionArm2': 'OrionArm1', 'OrionHead': 'OrionArm2', 'OrionLens': 'OrionHead'}
ORDER = ['PlayerBody', 'SuitHelmet', 'SuitArmL', 'SuitArmR', 'SuitLegL', 'SuitLegR', 'OrionBase', 'OrionArm1', 'OrionArm2', 'OrionHead', 'OrionLens']

def U(p):  # 블렌더 → Unity
    return np.array([-p[0], p[2], -p[1]])

def part_of(n):
    if n.startswith('Scanner'):
        if n == 'ScannerArm_Socket': return 'OrionBase'
        if n == 'ScannerArm_LowerLink': return 'OrionArm1'
        if n in ('ScannerArm_ElbowJoint', 'ScannerArm_UpperLink'): return 'OrionArm2'
        if n == 'ScannerHead_LensGlass': return 'OrionLens'
        return 'OrionHead'
    if n.startswith('Helmet_') and not n.startswith('Helmet_Neck'): return 'SuitHelmet'
    side = 'L' if (n.endswith('_L') or '_L_' in n) else 'R' if (n.endswith('_R') or '_R_' in n) else None
    if side and (n.startswith('Arm_') or n.startswith('Hand_')): return 'SuitArm' + side
    if side and (n.startswith('Leg_') or n.startswith('Boot_')): return 'SuitLeg' + side
    return 'PlayerBody'

def mat_key(obj, mat):
    m = mat['name'] if mat else ''
    if 'GoldVisor' in m: return 'gold'
    if 'WorkLight' in m: return 'lamp'   # v063 정비형 헬멧 작업등
    if 'Gunmetal' in m: return 'dark'
    if 'CamScreen' in m: return 'screen'
    if 'ArmorGrey' in m:
        return 'band' if any(k in obj for k in ('Strap', 'Belt', 'Collar', 'Gasket', 'Cuff', 'KneeStrap', 'AnkleCollar', 'StrapBand')) else 'plate'
    # SuitWhite
    if any(k in obj for k in ('JointBall', 'Gusset', 'DeltoidBase', 'NeckSealCore')): return 'silicone'
    if any(k in obj for k in ('Helmet_Shell', 'Helmet_EarPod', 'Helmet_ChinRim', 'Backpack_', 'ChestArmorPlate', 'PelvisShield', 'AbPad', 'Boot_Upper', 'ScannerHead_Body', 'WristGauntlet')): return 'shell'
    # v063 슈트 3종의 단단한 부품 (전투형 장갑판 · 기동형 부스터 덮개 · 정비형 작업 팔·장비)
    if any(k in obj for k in ('Heavy', 'Pauldron', 'Vambrace', 'Greave', 'Cuisse', 'Gorget', 'Carapace', 'Tasset', 'ChestPlate', 'SternumPlate',
                              'Fairing', 'BoosterPod', 'Claw', 'Canister', 'CenterModule', 'WorkLightBody', 'Holster')): return 'shell'
    return 'fabric'

def box_uv(p, n):
    a = np.abs(n)
    if a[0] >= a[1] and a[0] >= a[2]: return (p[2] / 0.5, p[1] / 0.5)
    if a[1] >= a[2]: return (p[0] / 0.5, p[2] / 0.5)
    return (p[0] / 0.5, p[1] / 0.5)

def main(src, dst):
    r = Reader(src)
    r.meshes()
    parts = {k: {} for k in ORDER}   # part → matkey → list of (p, n, uv) corners
    pivots = dict(PIVOT)
    # 스캐너 관절 자리: 부품 범위 가운데 (Unity 좌표)
    def center(name):
        wp, faces = r.last_faces[name]
        idx = np.unique(np.concatenate([f[0] for f in faces]))
        P = np.array([U(wp[i]) for i in idx])
        return (P.min(0) + P.max(0)) * 0.5
    pivots['OrionBase'] = tuple(center('ScannerArm_Socket'))
    pivots['OrionArm1'] = pivots['OrionBase']
    pivots['OrionArm2'] = tuple(center('ScannerArm_ElbowJoint'))
    pivots['OrionHead'] = tuple(center('ScannerArm_WristJoint'))
    pivots['OrionLens'] = tuple(center('ScannerHead_LensGlass'))
    pivots['PlayerBody'] = (0.0, 0.0, 0.0)

    flips = 0; total = 0
    for name, (wp, faces) in r.last_faces.items():
        part = part_of(name)
        P = np.array([U(p) for p in wp])
        # 면 법선 (Unity 좌표, 감김 뒤집은 뒤)
        fn = []
        for idx, mat, smooth in faces:
            pts = P[idx]
            # 뉴웰 법선 (볼록 다각형) — 블렌더 CCW → 거울 뒤 CW가 되므로 부호 반대
            nrm = np.zeros(3)
            for i in range(len(pts)):
                a, b = pts[i], pts[(i + 1) % len(pts)]
                nrm += np.cross(a, b)
            nrm = -nrm
            l = np.linalg.norm(nrm)
            fn.append(nrm / l if l > 1e-12 else np.array([0, 1.0, 0]))
        vsum = np.zeros_like(P)
        for (idx, mat, smooth), n in zip(faces, fn):
            if smooth: vsum[idx] += n
        piv = np.array(pivots[part])
        c = P.mean(0)
        for (idx, mat, smooth), n in zip(faces, fn):
            key = mat_key(name, mat)
            lst = parts[part].setdefault(key, [])
            for k in range(1, len(idx) - 1):
                tri = [idx[0], idx[k + 1], idx[k]]   # 감김 뒤집음
                for vi in tri:
                    vn = vsum[vi] if smooth else n
                    ln = np.linalg.norm(vn)
                    vn = vn / ln if ln > 1e-9 else n
                    p = P[vi]
                    lst.append((p - piv, vn, box_uv(p, n)))
                # 확인: 삼각형 법선이 몸 바깥(오브젝트 가운데 반대)을 보나
                a, b, d = P[tri[0]], P[tri[1]], P[tri[2]]
                cn = np.cross(b - a, d - a)
                total += 1
                if np.dot(cn, (a + b + d) / 3 - c) < 0: flips += 1

    objs = []
    for part in ORDER:
        subs_in = parts[part]
        if not subs_in: continue
        verts, norms, uvs, subs = [], [], [], []
        seen = {}
        for key in sorted(subs_in):
            tri = []
            for p, n, uv in subs_in[key]:
                h = (round(p[0], 4), round(p[1], 4), round(p[2], 4), round(n[0], 3), round(n[1], 3), round(n[2], 3), round(uv[0], 4), round(uv[1], 4))
                i = seen.get(h)
                if i is None:
                    i = seen[h] = len(verts) // 3
                    verts += [h[0], h[1], h[2]]; norms += [h[3], h[4], h[5]]; uvs += [h[6], h[7]]
                tri.append(i)
            subs.append({'mat': key, 'tri': tri})
        par = PARENT[part]
        pp = np.array(pivots[part]) - (np.array(pivots[par]) if par else 0)
        objs.append({'name': part, 'parent': par, 'pos': [round(float(x), 4) for x in pp], 'v': verts, 'n': norms, 'uv': uvs, 'subs': subs})
        print(f"{part:11s} pos {np.round(pp, 3)} verts {len(verts)//3} tris {sum(len(s['tri']) for s in subs)//3} mats {[s['mat'] for s in subs]}")
    print(f"inward-facing tris (heuristic, concave parts expected): {flips}/{total}")
    json.dump({'objects': objs}, open(dst, 'w'), separators=(',', ':'))

if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
