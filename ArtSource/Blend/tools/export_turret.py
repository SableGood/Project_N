# v056 사용자 유인 포탑 모델(ManTurret_1/2.blend · v057 ManTurret_3 레일건 · ManTurret_1_mk2/2_mk2 강화판) → Assets/Resources/Turrets/<code>.json + Ships/Tex 텍스처 (블렌더 없이 blendmesh로 직접 읽음)
#  - 좌표: 블렌더 (x, y, z) → Unity (-x, z, -y), 삼각형 감김 뒤집음. 블렌더 -Y(조종석 앞) = Unity +Z
#  - 묶음(움직이는 단위): 부모 빈 오브젝트 이름으로 정함
#      Base(고정 받침) · Yaw(선회: 동체·조종석·센서) · Canopy(캐노피 경첩) · Pitch(무장 축) · PodL/PodR(무장 포드, 수납 때 안쪽으로) · SpinL/SpinR(개틀링 포신 묶음)
#      v057: SpinL2/SpinR2(4연 개틀링 위 묶음) · Barrel(레일건 포신, 수납 때 뒤로)
#    묶음마다 메시 하나(재질별 하위 메시), 정점은 묶음 축 기준. 묶음 자리는 부모 축 기준
#  - 미사일(A): 포드 안 18발은 같은 메시 하나(missile)를 자리마다 놓음 (missileSlots, 포드 기준) → 쏘면 숨기고 재장전 때 다시
#  - 총구(B): 포신 끝 (muzzles, 포드 기준) · 레일건(C): 위아래 방출 끝 사이 (포신 기준)
#  - 재질: 텍스처(UV 그대로, 반복) = atlas / 나머지는 색 (dark·glow·glass). v057: 이름에 없는 재질은 블렌더 색(선형 → sRGB), 발광 세기가 있으면 glow
#  - v058 색은 정거장 팔레트로 · 텍스처는 retex_turret.py가 정거장 밀도(1px = 5cm)로 다시 그림 · 레일건 포신 축 = 약실 가운데
#  - UV가 없는 부품은 상자 투영 (1.6m = 한 장)
# 사용: python3 export_turret.py <blend> <code> <out json> <tex dir>
import sys, json, struct, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from blendmesh import Reader
from blendfile import Blend

def U(p): return np.array([-p[0], p[2], -p[1]])

GROUP_OF = {   # 빈 오브젝트 이름 → 묶음
    'Turret_Base_Static': 'Base',
    'Turret_Yaw_Pivot': 'Yaw', 'Cockpit_Hull_Group': 'Yaw', 'Cockpit_Interior_Group': 'Yaw', 'Roof_SensorPod_Group': 'Yaw',
    'Turret_Hull_Group': 'Yaw', 'RearAmmoBox_L_Group': 'Yaw', 'RearAmmoBox_R_Group': 'Yaw',
    'Canopy_Hinge_Pivot': 'Canopy', 'Weapon_Pitch_Pivot': 'Pitch',
    'MissilePod_L_Group': 'PodL', 'MissilePod_R_Group': 'PodR', 'Missiles_L_Group': 'PodL', 'Missiles_R_Group': 'PodR',
    'GatlingPod_L_Group': 'PodL', 'GatlingPod_R_Group': 'PodR', 'Gatling_Spin_L': 'SpinL', 'Gatling_Spin_R': 'SpinR',
    # v057 강화판(MK2) · 레일건(C)
    'MissilePod_MK2_L_Group': 'PodL', 'MissilePod_MK2_R_Group': 'PodR',
    'QuadGatlingPod_MK2_L_Group': 'PodL', 'QuadGatlingPod_MK2_R_Group': 'PodR',
    'Gatling_Spin_L_Dn': 'SpinL', 'Gatling_Spin_R_Dn': 'SpinR', 'Gatling_Spin_L_Up': 'SpinL2', 'Gatling_Spin_R_Up': 'SpinR2',
    'Turret_Chassis_Group': 'Yaw', 'Railgun_Barrel_Group': 'Barrel',
    'Railgun_Barrel_MK2_Group': 'Barrel',   # v059 레일건 강화판 (ManTurret_3_mk2 → MT_C2)
    # v059 보조 모듈 (AUX_1~6, 3단계 유인 포탑에 두 개): 받침 · 선회 · 고저 + 움직이는 부품
    'Aux_Mount_Base_Static': 'Base', 'Aux_Yaw_Pivot': 'Yaw', 'Aux_Pitch_Pivot': 'Pitch',
    'VLS_Hatch_L_Pivot': 'HatchL', 'VLS_Hatch_R_Pivot': 'HatchR', 'Pod_FrontCover_Pivot': 'Cover',
    'Gun_Recoil_Group': 'Recoil', 'Jammer_FrontDish_Group': 'Dish',
    'Barrier_TopWing_Pivot': 'WingT', 'Barrier_BotWing_Pivot': 'WingB',
}
PIVOT_OBJ = {'Base': ('Turret_Base_Static', 'Aux_Mount_Base_Static'), 'Yaw': ('Turret_Yaw_Pivot', 'Aux_Yaw_Pivot'), 'Canopy': 'Canopy_Hinge_Pivot',
             'Pitch': ('Weapon_Pitch_Pivot', 'Aux_Pitch_Pivot'),
             'PodL': ('MissilePod_L_Group', 'GatlingPod_L_Group', 'MissilePod_MK2_L_Group', 'QuadGatlingPod_MK2_L_Group'),
             'PodR': ('MissilePod_R_Group', 'GatlingPod_R_Group', 'MissilePod_MK2_R_Group', 'QuadGatlingPod_MK2_R_Group'),
             'SpinL': ('Gatling_Spin_L', 'Gatling_Spin_L_Dn'), 'SpinR': ('Gatling_Spin_R', 'Gatling_Spin_R_Dn'),
             'SpinL2': 'Gatling_Spin_L_Up', 'SpinR2': 'Gatling_Spin_R_Up', 'Barrel': ('Railgun_Barrel_Group', 'Railgun_Barrel_MK2_Group'),
             'HatchL': 'VLS_Hatch_L_Pivot', 'HatchR': 'VLS_Hatch_R_Pivot', 'Cover': 'Pod_FrontCover_Pivot', 'Recoil': 'Gun_Recoil_Group',
             'Dish': 'Jammer_FrontDish_Group', 'WingT': 'Barrier_TopWing_Pivot', 'WingB': 'Barrier_BotWing_Pivot'}
PARENT = {'Base': '', 'Yaw': '', 'Canopy': 'Yaw', 'Pitch': 'Yaw', 'PodL': 'Pitch', 'PodR': 'Pitch', 'SpinL': 'PodL', 'SpinR': 'PodR',
          'SpinL2': 'PodL', 'SpinR2': 'PodR', 'Barrel': 'Pitch',
          'HatchL': 'Pitch', 'HatchR': 'Pitch', 'Cover': 'Pitch', 'Recoil': 'Pitch', 'Dish': 'Pitch', 'WingT': 'Pitch', 'WingB': 'Pitch'}
ORDER = ['Base', 'Yaw', 'Canopy', 'Pitch', 'PodL', 'PodR', 'SpinL', 'SpinR', 'SpinL2', 'SpinR2', 'Barrel',
         'HatchL', 'HatchR', 'Cover', 'Recoil', 'Dish', 'WingT', 'WingB']
# v059 보조 모듈 총구 (메시 가운데, 앞끝 조금 앞): VLS 덮개 · 소형 미사일 앞 덮개 · 기관포 소염기 · 교란 포드 앞판 · 방벽 가운데 판 · EMP 방전 격자
AUX_MUZZLES = ['MicroPod_FrontCoverLid', 'Gun_MuzzleBrake', 'ChaffPod_FacePlate_L', 'ChaffPod_FacePlate_R',
               'Barrier_CenterPlate', 'EMP_DischargeGridCore']
BLUE = '#1d91e5'   # 정거장 3단계 파랑 (보조 모듈은 3단계에만 붙음)

def srgb(c):
    c = max(0.0, min(1.0, float(c)))
    return round(12.92 * c if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055, 3)

# v058 색은 정거장 텍스처 팔레트에 맞춤 (흰 판 #e5e3d6 · 짙은 틀 #40484a · 가장 어두움 #171520 · 주황 #da5d0f · 황토 #d39e42 · 회색 #898a85)
def H(h): return [round(int(h[i:i + 2], 16) / 255, 3) for i in (1, 3, 5)]

def mat_of(name, m=None):
    n = name
    for pre in ('Mat_TurretBMK2_', 'Mat_TurretCMK2_', 'Mat_TurretMK2_', 'Mat_TurretC_', 'Mat_TurretB_', 'Mat_Turret_',
                'Mat_AuxVLS_', 'Mat_AuxMicro_', 'Mat_AuxGun_', 'Mat_AuxChaff_', 'Mat_AuxBarrier_', 'Mat_AuxEMP_'):
        n = n.replace(pre, '')
    if n == 'Armor': return {'kind': 'atlas', 'tex': '{p}_armor', 'col': [1, 1, 1]}
    if n == 'ArmorMid': return {'kind': 'atlas', 'tex': '{p}_armormid', 'col': [1, 1, 1]}
    if n == 'Hazard': return {'kind': 'atlas', 'tex': '{p}_hazard', 'col': [1, 1, 1]}
    if n in ('ShroudVent', 'TopVent'): return {'kind': 'atlas', 'tex': '{p}_vent', 'col': [1, 1, 1]}
    if n == 'LouverDark': return {'kind': 'atlas', 'tex': '{p}_louver', 'col': [1, 1, 1]}      # v057
    if n == 'SideRadYel': return {'kind': 'atlas', 'tex': '{p}_siderad', 'col': [1, 1, 1]}
    if n == 'Radiator': return {'kind': 'atlas', 'tex': '{p}_radiator', 'col': [1, 1, 1]}
    if n == 'OpticLens': return {'kind': 'glass', 'col': [0.85, 0.62, 0.12]}
    if n == 'RailGlow': return {'kind': 'glow', 'col': [1.0, 0.55, 0.12]}
    if n == 'ArcCyan': return {'kind': 'glow', 'col': [0.45, 0.95, 1.0]}
    if n == 'BarrelGlow': return {'kind': 'glow', 'col': [0.961, 0.769, 0.18]}
    if n == 'GlowYellow': return {'kind': 'glow', 'col': [1.0, 0.824, 0.302]}
    if n == 'CopperCoil': return {'kind': 'dark', 'col': H('#a66338')}
    if n == 'BrassCoil': return {'kind': 'dark', 'col': H('#b3863a')}
    # v059 보조 모듈
    if n == 'Accent': return {'kind': 'dark', 'col': H(BLUE)}
    if n == 'MissileBody': return {'kind': 'dark', 'col': H('#c5c1b6')}
    if n == 'MissileNose': return {'kind': 'dark', 'col': H('#2b2d33')}
    if n == 'Tube': return {'kind': 'dark', 'col': H('#2b2d33')}
    if n == 'DishFace': return {'kind': 'dark', 'col': H('#646867')}
    if n == 'Cable': return {'kind': 'dark', 'col': H('#171520')}
    if n in ('Center', 'Wing', 'CoreGlow', 'Grid'): return {'kind': 'glow', 'col': [0.3, 0.62, 1.0]}
    if n == 'Gunmetal': return {'kind': 'dark', 'col': H('#40484a')}
    if n in ('BarrelSteel', 'Barrel'): return {'kind': 'dark', 'col': H('#525a5c')}
    if n == 'LightSteel': return {'kind': 'dark', 'col': H('#898a85')}
    if n == 'Cavity': return {'kind': 'dark', 'col': H('#171520')}
    if n == 'AmberGlass': return {'kind': 'glass', 'col': [0.78, 0.45, 0.12]}
    if n == 'GlowHUD': return {'kind': 'glow', 'col': [0.25, 1.0, 0.62]}
    if n == 'GlowAmber': return {'kind': 'glow', 'col': [1.0, 0.55, 0.16]}
    if n == 'Orange': return {'kind': 'dark', 'col': H('#da5d0f')}
    if n == 'Yellow': return {'kind': 'dark', 'col': H('#d39e42')}
    if n == 'YellowTube': return {'kind': 'dark', 'col': H('#b3863a')}
    if n == 'SeatPad': return {'kind': 'dark', 'col': H('#634c3c')}
    if m and 'col' in m:   # v057 그 밖: 블렌더 색 (발광 세기가 있으면 발광)
        col = [srgb(x) for x in m['col'][:3]]
        return {'kind': 'glow' if m.get('emi', 0) > 0.5 else 'dark', 'col': col}
    return {'kind': 'dark', 'col': H('#898a85')}

TEXFILES = {'armor': 'Armor_Albedo', 'armormid': 'ArmorMid_Albedo', 'hazard': None, 'vent': 'ShroudVent_Albedo'}

def box_uv(p, n):
    a = np.abs(n)
    if a[0] >= a[1] and a[0] >= a[2]: return (p[2] / 1.6, p[1] / 1.6)
    if a[1] >= a[2]: return (p[0] / 1.6, p[2] / 1.6)
    return (p[0] / 1.6, p[1] / 1.6)

# v060 사용자 피드백으로 정한 보조 모듈 자리 (묶음 기준): 미사일 = 좌우 포드 윗면 · 개틀링 = 포 본체(포드) 윗면 · 레일건 = 뒤쪽 좌우로 더 벌림
AUX_FIXED = {
    'MT_A2': [{'group': 'PodL', 'pos': [0.0, 1.04, 0.45]}, {'group': 'PodR', 'pos': [0.0, 1.04, 0.45]}],
    'MT_B2': [{'group': 'PodL', 'pos': [0.0, 0.74, -0.16]}, {'group': 'PodR', 'pos': [0.0, 0.74, -0.16]}],
    'MT_C2': [{'group': 'Yaw', 'pos': [-1.05, 2.19, -1.75]}, {'group': 'Yaw', 'pos': [1.05, 2.19, -1.75]}],
}

def aux_mounts(bucket):
    """선회 동체 정점(묶음 기준)에서 윗면 높이 지도를 만들어 좌우 뒤쪽의 평평한 자리 두 곳 (x 대칭)"""
    P = np.array([p for lst in bucket.values() for p, n, uv in lst])
    up = np.array([n for lst in bucket.values() for p, n, uv in lst])
    top = P[up[:, 1] > 0.85]   # 위를 보는 면만
    if len(top) < 8: top = P
    xmax = np.abs(P[:, 0]).max(); zmin, zmax = P[:, 2].min(), P[:, 2].max()
    best = None
    for fx in np.linspace(0.35, 0.8, 10):
        for fz in np.linspace(0.05, 0.6, 12):
            x, z = fx * xmax, zmin + fz * (zmax - zmin)
            near = P[(np.abs(P[:, 0] - x) < 0.22) & (np.abs(P[:, 2] - z) < 0.22)]
            if len(near) < 3: continue
            h = near[:, 1].max()
            flat = top[(np.abs(top[:, 0] - x) < 0.2) & (np.abs(top[:, 2] - z) < 0.2)]
            if len(flat) < 3: continue
            rough = h - flat[:, 1].min()
            score = rough * 4 - h * 0.6 + fz * 0.5
            if best is None or score < best[0]: best = (score, x, h, z)
    if best is None: return []
    _, x, h, z = best
    return [{'group': 'Yaw', 'pos': [round(float(-x), 4), round(float(h), 4), round(float(z), 4)]},
            {'group': 'Yaw', 'pos': [round(float(x), 4), round(float(h), 4), round(float(z), 4)]}]

def main(src, code, dst, texdir):
    prefix = code.lower()
    r = Reader(src)
    r.meshes()
    names = {ptr: v[0] for ptr, v in r.objs.items()}
    parent_of = {}
    for ptr, (name, o) in r.objs.items():
        par = r.g('Object', o, 'parent')
        parent_of[name] = names.get(par, '')
    def group(name):
        n = name
        while n:
            if n in GROUP_OF: return GROUP_OF[n]
            n = parent_of.get(n, '')
        return 'Base'
    import re
    LOW_MISSILE = re.compile(r'^Missile_[LR]_R\d+_C\d+$')   # v063 로우폴리판: 미사일 한 발 = 오브젝트 하나 (예전엔 _Root 아래 부품들)
    def missile_root(name):
        n = name
        while n:
            if (n.startswith('Missile_') and n.endswith('_Root')) or LOW_MISSILE.match(n): return n
            n = parent_of.get(n, '')
        return None
    world = {v[0]: r.world(ptr) for ptr, v in r.objs.items()}
    def piv(g):
        o = PIVOT_OBJ[g]
        if isinstance(o, tuple): o = next((x for x in o if x in world), None)
        return U(world[o][:3, 3]) if o in world else None
    pivots = {g: piv(g) for g in ORDER}
    # v058 레일건: 포신 축을 약실 상자 가운데로 (예전엔 동체 속 0.8m 뒤라 포신이 오르내릴 때 약실이 동체 앞면을 따라 미끄러져 보였음)
    breech = next((n for n in ('Railgun_BreechCore', 'Railgun_BreechBlock') if n in r.last_faces), None)   # v063 로우폴리판 = BreechBlock
    if pivots.get('Barrel') is not None and breech:
        P = np.array([U(p) for p in r.last_faces[breech][0]])
        pivots['Pitch'] = (P.min(0) + P.max(0)) * 0.5
    groups = [g for g in ORDER if pivots[g] is not None]
    # v060 보조 모듈: 블렌더에서 피치 축이 아래로 8~32° 기울어 있고, 덮개·날개는 열린 자세로 놓여 있음
    #  → 묶음마다 축 회전을 풀어 (피치 = 수평 정면, 덮개·날개 = 닫힌 자세) 내보냄. 게임에선 이 자세가 기본
    C3 = np.array([[-1.0, 0, 0], [0, 0, 1.0], [0, -1.0, 0]])
    def rot_of(o):
        R = np.array(world[o])[:3, :3]
        R = R / np.linalg.norm(R, axis=0)
        return C3 @ R @ C3.T
    frames = {g: np.eye(3) for g in groups}
    aux = code.startswith('AUX_')
    if aux:
        for g in groups:
            if g in ('Base', 'Yaw'): continue
            o = PIVOT_OBJ[g]
            if isinstance(o, tuple): o = next((x for x in o if x in world), None)
            own = g in ('HatchL', 'HatchR', 'Cover', 'WingT', 'WingB')
            if g == 'Pitch' or own: frames[g] = rot_of(o)
            else: frames[g] = frames.get('Pitch', np.eye(3))
    # VLS: 왼쪽 미사일이 앞으로 튀어나와 있음 (발사 자세) → 오른쪽처럼 발사관 안으로
    vls_shift = None
    if aux and 'VLS_Missile_L' in r.last_faces and 'VLS_Missile_R' in r.last_faces:
        Fp = frames['Pitch']
        zl = (np.array([U(p) for p in r.last_faces['VLS_Missile_L'][0]]) @ Fp)[:, 2].max()
        zr = (np.array([U(p) for p in r.last_faces['VLS_Missile_R'][0]]) @ Fp)[:, 2].max()
        vls_shift = Fp @ np.array([0.0, 0.0, zr - zl])

    mats, mat_index = [], {}
    def mi(m):
        nm = m['name'] if m else 'none'
        if nm not in mat_index:
            d = mat_of(nm, m)
            if 'tex' in d: d['tex'] = d['tex'].format(p=prefix)
            d['name'] = nm; d['emi'] = 0.0
            mat_index[nm] = len(mats); mats.append(d)
        return mat_index[nm]

    buckets = {g: {} for g in groups}   # group → mat → [(p, n, uv)]
    missile_mesh = {}                    # 첫 미사일 하나 (Missile_L_R1_C1)
    missile_slots = []
    first_missile = None
    for name, (wp, faces) in r.last_faces.items():
        tuv = r.uvs.get(name)
        P = np.array([U(p) for p in wp])
        if vls_shift is not None and name == 'VLS_Missile_L': P = P + vls_shift
        mroot = missile_root(name)
        if mroot:
            if first_missile is None: first_missile = mroot
            if mroot != first_missile: continue
            origin = U(world[mroot][:3, 3]); target = missile_mesh
        else:
            g = group(name)
            if g not in buckets: g = 'Base'
            origin = pivots[g]; target = buckets[g]
        Fg = frames.get(g, np.eye(3)) if not mroot else np.eye(3)
        t = 0
        for idx, mat, smooth in faces:
            pts = P[idx]
            nrm = np.zeros(3)
            for i in range(len(pts)):
                a, b = pts[i], pts[(i + 1) % len(pts)]
                nrm += np.cross(a, b)
            nrm = -nrm
            l = np.linalg.norm(nrm)
            nrm = nrm / l if l > 1e-12 else np.array([0, 1.0, 0])
            k = mi(mat)
            lst = target.setdefault(k, [])
            for q in range(1, len(idx) - 1):
                tri = [0, q + 1, q]   # 감김 뒤집음
                uvt = tuv[t] if (tuv and tuv[t] is not None) else None
                order = [0, 2, 1]     # tuv는 (0, q, q+1) 순서
                tv = []
                for j, vi in enumerate(tri):
                    p = pts[vi]
                    uv = tuple(uvt[order[j]]) if uvt is not None else box_uv(p, nrm)
                    tv.append(((p - origin) @ Fg, nrm @ Fg, uv))
                lst.extend(tv)
                # v059 유리는 양면: 캐노피 유리 면이 안쪽을 보고 만들어져(블렌더는 양면으로 그려 멀쩡해 보임) 게임에서 밖에서 안 보이던 것
                if mats[k]['kind'] == 'glass':
                    lst.extend([(tv[0][0], -tv[0][1], tv[0][2]), (tv[2][0], -tv[2][1], tv[2][2]), (tv[1][0], -tv[1][1], tv[1][2])])
                t += 1
    for ptr, (name, o) in r.objs.items():
        if (name.startswith('Missile_') and name.endswith('_Root')) or LOW_MISSILE.match(name):
            side = 'PodL' if '_L_' in name else 'PodR'
            p = U(world[name][:3, 3]) - pivots[side]
            missile_slots.append({'group': side, 'pos': [round(float(x), 4) for x in p]})
    missile_slots.sort(key=lambda s: (s['group'], -s['pos'][1], s['pos'][0]))

    def pack(name, bucket):
        verts, norms, uvs, subs, seen = [], [], [], [], {}
        for k in sorted(bucket):
            tri = []
            for p, n, uv in bucket[k]:
                h = tuple(float(round(float(x), d)) for x, d in ((p[0], 4), (p[1], 4), (p[2], 4), (n[0], 3), (n[1], 3), (n[2], 3), (uv[0], 4), (uv[1], 4)))
                i = seen.get(h)
                if i is None:
                    i = seen[h] = len(verts) // 3
                    verts += [h[0], h[1], h[2]]; norms += [h[3], h[4], h[5]]; uvs += [h[6], h[7]]
                tri.append(i)
            subs.append({'m': k, 't': tri})
        return {'name': name, 'role': name, 'pos': [0, 0, 0], 'v': verts, 'n': norms, 'uv': uvs, 'subs': subs}

    parts, gj = [], []
    for g in groups:
        par = PARENT[g]
        while par and par not in groups: par = PARENT[par]
        pp = (pivots[g] - (pivots[par] if par else 0)) @ (frames[par] if par else np.eye(3))
        gj.append({'name': g, 'parent': par, 'pos': [round(float(x), 4) for x in pp]})
        if buckets[g]: parts.append(pack(g, buckets[g]))
    out = {'mats': mats, 'groups': gj, 'parts': parts, 'missileSlots': missile_slots}
    if missile_mesh: out['missile'] = pack('Missile', missile_mesh)
    # 총구: 개틀링 포신 덮개 앞끝 (포드 기준) · v057 4연(MK2)은 _Dn/_Up 네 개 (왼·오 번갈아)
    muz = []
    for suf in ('', '_Dn', '_Up'):
        for side, g in (('L', 'PodL'), ('R', 'PodR')):
            nm = f'Gatling_MuzzleShroud_{side}{suf}'
            if nm in r.last_faces:
                wp, _ = r.last_faces[nm]
                P = np.array([U(p) for p in wp])
                c = (P.min(0) + P.max(0)) * 0.5; c[2] = P[:, 2].max() + 0.05
                muz.append({'group': g, 'pos': [round(float(x), 4) for x in (c - pivots[g])]})
    # v057 레일건: 위아래 방출 끝 사이, 앞끝 조금 앞 (포신 기준)
    tips = [n for n in ('Railgun_EmitterTip_Upper', 'Railgun_EmitterTip_Lower') if n in r.last_faces] \
        or [n for n in ('Railgun_MuzzleCapTop_Upper', 'Railgun_MuzzleCapTop_Lower') if n in r.last_faces]   # v063 로우폴리판
    if tips and 'Barrel' in groups:
        P = np.array([U(p) for n in tips for p in r.last_faces[n][0]])
        c = (P.min(0) + P.max(0)) * 0.5; c[2] = P[:, 2].max() + 0.1
        muz.append({'group': 'Barrel', 'pos': [round(float(x), 4) for x in (c - pivots['Barrel'])]})
    # v059 보조 모듈 총구
    for nm in AUX_MUZZLES:
        if nm in r.last_faces:
            g = 'Pitch' if nm.startswith('MicroPod') else group(nm)   # 소형 미사일: 덮개가 열려도 발사 자리는 그대로
            if g not in groups: g = 'Pitch'
            L = (np.array([U(p) for p in r.last_faces[nm][0]]) - pivots[g]) @ frames[g]
            c = (L.min(0) + L.max(0)) * 0.5; c[2] = L[:, 2].max() + 0.04
            muz.append({'group': g, 'pos': [round(float(x), 4) for x in c]})
    # v060 VLS: 앞으로 쏘는 상자 발사관 — 미사일 두 발 앞 (피치 기준, 덮개 앞)
    for nm in ('VLS_Missile_L', 'VLS_Missile_R'):
        if aux and nm in r.last_faces:
            P = np.array([U(p) for p in r.last_faces[nm][0]])
            if nm == 'VLS_Missile_L' and vls_shift is not None: P = P + vls_shift
            L = (P - pivots['Pitch']) @ frames['Pitch']
            c = (L.min(0) + L.max(0)) * 0.5; c[2] = L[:, 2].max() + 0.12
            muz.append({'group': 'Pitch', 'pos': [round(float(x), 4) for x in c]})
    out['muzzles'] = muz
    # v059 보조 모듈 장착 자리 (유인 포탑, 선회 동체 기준): 동체 윗면 뒤쪽 좌우의 평평한 곳
    if code.startswith('MT_') and 'Yaw' in buckets and buckets['Yaw']:
        out['auxMounts'] = AUX_FIXED.get(code) or aux_mounts(buckets['Yaw'])
        print('auxMounts', out['auxMounts'])
    json.dump(out, open(dst, 'w'), separators=(',', ':'))
    for g in gj: print('group', g)
    for p in parts: print('part', p['name'], len(p['v']) // 3, 'verts', [ (mats[s['m']]['name'], len(s['t']) // 3) for s in p['subs']])
    if missile_mesh: print('missile verts', len(out['missile']['v']) // 3, 'slots', len(missile_slots))
    print('muzzles', muz)
    # 텍스처: 512로 (최근접) — 도트 그림이라 4배로 그려져 있음
    from PIL import Image
    b = Blend(src)
    os.makedirs(texdir, exist_ok=True)
    for blk in b.by_code(b'IM\0\0'):
        base = blk[5]
        nm = b.get('ID', b.get('Image', base, 'id'), 'name')[2:]
        pf = b.get('Image', base, 'packedfile')
        if not pf: continue
        key = None
        if 'Hazard' in nm: key = 'hazard'
        elif nm.endswith('ArmorMid_Albedo'): key = 'armormid'
        elif nm.endswith('Armor_Albedo'): key = 'armor'
        elif nm.endswith('ShroudVent_Albedo'): key = 'vent'
        elif nm.endswith('LouverDark_Albedo'): key = 'louver'      # v057
        elif nm.endswith('SideRadYel_Albedo'): key = 'siderad'
        elif nm.endswith('Radiator_Albedo'): key = 'radiator'
        if not key: continue
        pb = b.byptr[pf][5]
        size = b.get('PackedFile', pb, 'size'); dp = b.get('PackedFile', pb, 'data')
        data = b.d[b.byptr[dp][5]:b.byptr[dp][5] + size]
        tmp = os.path.join(texdir, f'_{prefix}_{key}.png')
        open(tmp, 'wb').write(data)
        im = Image.open(tmp).convert('RGBA')
        if im.width > 512: im = im.resize((512, 512), Image.NEAREST)
        im.save(os.path.join(texdir, f'{prefix}_{key}.png'))
        os.remove(tmp)
        print('tex', f'{prefix}_{key}.png', im.size)

    # v058 정거장 밀도(1px = 5cm)·팔레트로 다시 그림 (UV는 그대로)
    import retex_turret
    retex_turret.make(code, dst, texdir)

if __name__ == '__main__':
    main(*sys.argv[1:5])
