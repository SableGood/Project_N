# v085 모함 방 안 디테일 (export_vessel.py가 부름) — 블렌더 좌표(1 = 7.5m)로 만든 삼각형을 내보내기 묶음에 더함
#  1) 소품 재질: 방 안 물건 이름 → 정거장 밀도 소품 텍스처 (interior_tex.py) · 작업대 윗면은 desk, 옆면은 console …
#  2) 화면: *Screen*/*Monitor* 상자의 가장 넓은 두 면 = 화면 그림 모음(ms_screen, kind "atlas")의 칸을 면에 맞춰 붙임 · 나머지 면 = 테두리
#  3) 덧붙이는 모델 (사용자 모델은 그대로): 정비창 우주복 로봇팔 행거 · 조병창 무기 진열 탁자 · 함교 홀로 탁자 투사기 ·
#     벽 배관 · 등 · 바닥 안내선 · 통로 아래 등 (모두 방 안쪽 → 배 바깥 크기·기준점은 그대로)
#  - 기준점(우주복 · 공구 끝 · 무기 자리 · 카메라 · 홀로그램)은 ANCHORS → Mothership.cs 상수
import math
import numpy as np
from interior_tex import SCREEN_CELLS

S = 7.5   # 블렌더 1 = 7.5m

def lin(c): return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]

def M(key, kind, col=(1, 1, 1), emi=0.0, tex=None):
    m = {"name": "Mat_MS_" + key, "kind": kind, "col": lin(col), "emi": emi}
    if tex: m["tex"] = tex
    return m

MAT = {
    "console": M("int_console", "ms_int_console"), "desk": M("int_desk", "ms_int_desk"), "crate": M("int_crate", "ms_int_crate"),
    "locker": M("int_locker", "ms_int_locker"), "rack": M("int_rack", "ms_int_rack"), "peg": M("int_peg", "ms_int_peg"), "trim": M("int_trim", "ms_int_trim"),
    "grate": M("int_grate", "ms_int_grate"), "yellow": M("int_yellow", "ms_int_yellow"), "hazard": M("hazard", "ms_hazard"),
    "screen": M("screen", "atlas", tex="ms_screen"),
    "dark": M("cavity_dark", "dark", (0.10, 0.12, 0.14)),                 # export_vessel THEME와 같은 이름·값 (한 재질로 합쳐짐)
    "amber": M("amber_core", "glow", (1.0, 0.64, 0.18), 3.0), "blue": M("thruster_blue", "glow", (0.36, 0.76, 1.0), 3.0),
    "lamp": M("lamp", "glow", (1.0, 0.93, 0.8), 2.2),
}

# ── 1) 소품 재질 ──
ROOM_PREFIX = ("RepairBay_", "Armory_", "Bridge_")

def prop_mat(name, n):
    # 이 면에 입힐 소품 재질 이름 (None = 원래 판재 그대로)
    if not name.startswith(ROOM_PREFIX): return None
    up = n[2] > 0.7
    if "BenchPad" in name or "Glass" in name or "Holo" in name and ("Screen" in name or "Beam" in name or "Top" in name): return None
    if any(k in name for k in ("Workstation", "ControlDesk", "HelmCenter", "HelmWing", "SideConsole", "Armory_Bench")):
        return "desk" if up else "console"
    if "HoloBase" in name or "HoloPedestal" in name: return None if up else "console"
    if "CargoCrate" in name or "AmmoBox" in name: return "crate"
    if "Locker" in name or "SuitBay" in name or "FwdAirlock" in name or "AftPropulsionDoor" in name: return "locker"
    if "WeaponRack" in name: return "peg"
    if "ServerRack" in name or "WallShelf" in name: return "rack"
    if "TopBar" in name: return "hazard"
    if ("Catwalk_" in name and "Rail" not in name) or "Step" in name: return "grate" if up else "trim"
    if any(k in name for k in ("RoboArm_Lower", "RoboArm_Upper", "GantryBridge", "HoistTrolley")): return "yellow"
    if any(k in name for k in ("MidBar", "Post", "Rail", "WallRib", "CeilingBeam", "RoboArm_Base", "GantryHoist", "Mullion")): return "trim"
    return None

def is_screen(name): return name.startswith(ROOM_PREFIX) and ("Screen" in name or "Monitor" in name) and "Holo" not in name

# ── 도형 (블렌더 좌표 · 반시계 = 바깥) ──
def _tri(a, b, c):
    n = np.cross(b - a, c - a); l = np.linalg.norm(n)
    return None if l < 1e-12 else ([a, b, c], n / l)

def quad(a, b, c, d):
    return [t for t in (_tri(a, b, c), _tri(a, c, d)) if t]

def box(c, h, R=None):
    R = np.eye(3) if R is None else np.asarray(R, float)
    c = np.asarray(c, float); h = np.asarray(h, float); out = []
    for i in range(3):
        j, k = (i + 1) % 3, (i + 2) % 3
        for s in (1, -1):
            n = R[:, i] * s; fc = c + n * h[i]
            a, b = R[:, j] * h[j], R[:, k] * h[k]
            if s < 0: a, b = b, a
            out += quad(fc - a - b, fc + a - b, fc + a + b, fc - a + b)
    return out

def basis(d):
    d = d / np.linalg.norm(d)
    t = np.array([0, 0, 1.0]) if abs(d[2]) < 0.9 else np.array([1.0, 0, 0])
    e1 = np.cross(t, d); e1 /= np.linalg.norm(e1); e2 = np.cross(d, e1)
    return d, e1, e2

def cyl(p0, p1, r, n=8, caps=True):
    p0, p1 = np.asarray(p0, float), np.asarray(p1, float)
    d, e1, e2 = basis(p1 - p0); out = []
    for k in range(n):
        t0, t1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        v0 = r * (math.cos(t0) * e1 + math.sin(t0) * e2); v1 = r * (math.cos(t1) * e1 + math.sin(t1) * e2)
        out += quad(p0 + v0, p0 + v1, p1 + v1, p1 + v0)
        if caps:
            for t in (_tri(p1, p1 + v0, p1 + v1), _tri(p0, p0 + v1, p0 + v0)):
                if t: out.append(t)
    return out

def seg(p0, p1, w, d, hint=(1, 0, 0)):
    # p0→p1 막대 (단면 w × d · w는 hint 쪽)
    p0, p1 = np.asarray(p0, float), np.asarray(p1, float)
    ax = p1 - p0; L = np.linalg.norm(ax); ax /= L
    h = np.asarray(hint, float); side = h - ax * np.dot(h, ax); side /= np.linalg.norm(side)
    up = np.cross(ax, side)
    return box((p0 + p1) / 2, (L / 2, w / 2, d / 2), np.column_stack([ax, side, up]))

def rotz(a):
    c, s = math.cos(a), math.sin(a)
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1.0]])

# 화면 면: 가운데 c · 바깥 법선 n · 위 up · 크기 w × h → (삼각형, 법선, uv) — uv는 그림 모음 칸에 맞춤
def cell_uv(cell, u, v):
    x, y, w, h = SCREEN_CELLS[cell]
    return ((x + 0.5 + u * (w - 1)) / 128.0, 1.0 - (y + 0.5 + (1 - v) * (h - 1)) / 128.0)

def fit_face(pts, n, cell):
    # 면 위 점들 → (u, v) 0..1 (보는 쪽에서 오른쪽 = u, 위 = v) → 칸 uv
    n = np.asarray(n, float)
    up = np.array([0, 0, 1.0]) - n * n[2]
    if np.linalg.norm(up) < 0.3: up = np.array([0, 1.0, 0]) - n * n[1]
    up /= np.linalg.norm(up); right = np.cross(up, n)
    P = np.array(pts, float); us, vs = P @ right, P @ up
    u0, u1, v0, v1 = us.min(), us.max(), vs.min(), vs.max()
    return lambda p: cell_uv(cell, (p @ right - u0) / max(1e-9, u1 - u0), (p @ up - v0) / max(1e-9, v1 - v0))

def screen_quad(c, n, w, h, cell):
    c, n = np.asarray(c, float), np.asarray(n, float); n /= np.linalg.norm(n)
    up = np.array([0, 0, 1.0]) - n * n[2]; up /= np.linalg.norm(up); right = np.cross(up, n)
    a, b = right * w / 2, up * h / 2
    pts = [c - a - b, c + a - b, c + a + b, c - a + b]
    f = fit_face(pts, n, cell)
    return [(t, nn, [f(p) for p in t]) for t, nn in quad(*pts)]

# ── 3) 덧붙이는 모델 ──
def L(base, x, y, z): return np.asarray(base, float) + np.array([x, y, z]) / S   # m 단위 → 블렌더

PIVOTS = {}   # v088 따로 내보내는 부품의 관절 자리 (suit_hanger가 채움)
SUIT_BASE = (0.0, 5.95, 1.32)      # 정비창 바닥 (우주복 발밑 · 에어록 쪽 앞 = −y)
SUIT_LIFT = 0.35                    # 우주복 발이 바닥에서 뜬 높이 (m)
TABLE_BASE = (-2.35, 6.35, 3.19)    # 조병창 무기 진열 탁자 바닥 가운데
HOLO = (0.0, 7.26, 6.56)            # 함교 L2 홀로 탁자 위 홀로그램 가운데

def suit_hanger(add):
    B = SUIT_BASE
    P = lambda x, y, z: L(B, x, y, z)
    # 정비 받침: 노랑·검정 빗금 테두리 + 발판 격자
    add("hazard", box(P(0, 0.2, 0.06), np.array([1.3, 1.4, 0.06]) / S))
    add("grate", box(P(0, 0.2, 0.125), np.array([1.05, 1.15, 0.006]) / S))
    # 큰 로봇팔 (뒤 바닥 → 위로 꺾여 → 등 쪽 고정틀)
    add("trim", cyl(P(0, 1.65, 0), P(0, 1.65, 0.12), 0.7 / S, 12))
    add("yellow", cyl(P(0, 1.65, 0.12), P(0, 1.65, 0.55), 0.55 / S, 12))
    add("yellow", box(P(0, 1.65, 0.75), np.array([0.36, 0.42, 0.2]) / S))
    add("trim", cyl(P(-0.42, 1.65, 0.86), P(0.42, 1.65, 0.86), 0.28 / S, 10))
    add("yellow", seg(P(0, 1.65, 0.86), P(0, 1.95, 3.1), 0.42 / S, 0.36 / S))
    for s in (-1, 1):
        add("trim", cyl(P(0.3 * s, 1.8, 0.95), P(0.3 * s, 1.95, 2.3), 0.09 / S, 6))
        add("trim", cyl(P(0.3 * s, 1.95, 2.3), P(0.3 * s, 2.02, 2.75), 0.055 / S, 6))
    add("trim", cyl(P(-0.36, 1.95, 3.1), P(0.36, 1.95, 3.1), 0.3 / S, 10))
    add("amber", box(P(0.37, 1.95, 3.1), np.array([0.012, 0.09, 0.09]) / S))
    add("amber", box(P(-0.37, 1.95, 3.1), np.array([0.012, 0.09, 0.09]) / S))
    # 우주복(발 0.35m 위 · 키 1.66m · 어깨 1.70m · 등짐 뒤 0.40m) 뒤 = +y
    add("yellow", seg(P(0, 1.95, 3.1), P(0, 0.74, 1.58), 0.34 / S, 0.3 / S))
    add("trim", cyl(P(-0.22, 0.74, 1.58), P(0.22, 0.74, 1.58), 0.18 / S, 8))
    add("trim", box(P(0, 0.62, 1.5), np.array([0.12, 0.08, 0.1]) / S))
    add("console", box(P(0, 0.5, 1.38), np.array([0.28, 0.05, 0.38]) / S))              # 등 고정틀
    for s in (-1, 1):
        add("trim", box(P(0.22 * s, 0.28, 1.79), np.array([0.06, 0.2, 0.04]) / S))      # 어깨 걸쇠 (위로 넘어 앞으로)
        add("yellow", box(P(0.22 * s, 0.06, 1.71), np.array([0.05, 0.03, 0.1]) / S))
        add("trim", box(P(0.39 * s, 0.24, 1.15), np.array([0.035, 0.24, 0.05]) / S))    # 허리 고정
    add("trim", box(P(0, 0.47, 1.15), np.array([0.42, 0.04, 0.06]) / S))
    add("dark", cyl(P(0.14, 0.55, 1.1), P(0.22, 1.35, 0.45), 0.05 / S, 6))             # 탯줄 배선
    add("dark", cyl(P(-0.12, 0.55, 1.3), P(-0.26, 1.42, 0.6), 0.04 / S, 6))
    # 작은 공구 팔 두 개 (왼쪽 = 하늘색 용접 · 오른쪽 = 주황 절단) · v088 받침 · 윗팔 · 아래팔(공구)을 따로 (메뉴에서 우주복 여기저기를 찾아 용접)
    for s, glow, side in ((1, "blue", "L"), (-1, "amber", "R")):
        nm = "ToolArm" + side + "_"
        PIVOTS[nm + "Base"] = P(1.35 * s, 0.2, 0.0); PIVOTS[nm + "Upper"] = P(1.35 * s, 0.2, 0.42); PIVOTS[nm + "Fore"] = P(1.45 * s, 0.35, 1.7)
        add("yellow", cyl(P(1.35 * s, 0.2, 0.0), P(1.35 * s, 0.2, 0.42), 0.25 / S, 10), nm + "Base")
        add("yellow", seg(P(1.35 * s, 0.2, 0.42), P(1.45 * s, 0.35, 1.7), 0.17 / S, 0.17 / S), nm + "Upper")
        add("trim", box(P(1.45 * s, 0.35, 1.7), np.array([0.13, 0.13, 0.13]) / S), nm + "Upper")
        add("trim", seg(P(1.45 * s, 0.35, 1.7), P(0.9 * s, -0.1, 1.32), 0.12 / S, 0.12 / S, (0, 0, 1)), nm + "Fore")
        add("console", box(P(0.84 * s, -0.13, 1.29), np.array([0.08, 0.06, 0.06]) / S), nm + "Fore")
        add(glow, box(P(0.75 * s, -0.15, 1.27), np.array([0.025, 0.025, 0.025]) / S), nm + "Fore")
    # 조명대 두 개 (받침 위 비춤)
    for s in (-1, 1):
        add("trim", cyl(P(1.95 * s, 1.25, 0), P(1.95 * s, 1.25, 3.55), 0.07 / S, 6))
        add("console", box(P(1.75 * s, 1.0, 3.62), np.array([0.28, 0.2, 0.1]) / S, rotz(0.6 * s)))
        add("lamp", box(P(1.75 * s, 1.0, 3.51), np.array([0.22, 0.15, 0.012]) / S, rotz(0.6 * s)))
    # 진단 화면 받침대 (카메라 쪽을 봄)
    mc = P(-1.95, -0.55, 0)
    add("trim", cyl(mc, P(-1.95, -0.55, 1.25), 0.06 / S, 6))
    add("trim", box(P(-1.95, -0.55, 0.03), np.array([0.3, 0.3, 0.03]) / S))
    nrm = np.array([0.82, -0.57, 0.0]); R = rotz(math.atan2(nrm[1], nrm[0]))
    sc = P(-1.95, -0.55, 1.55)
    add("console", box(sc - nrm * 0.03 / S, np.array([0.03, 0.46, 0.3]) / S, R))
    add("screen", screen_quad(sc + nrm * 0.002 / S, nrm, 0.84 / S, 0.5 / S, "suit"))
    # 공구 수레
    add("locker", box(P(1.95, 0.9, 0.55), np.array([0.4, 0.3, 0.5]) / S))
    add("desk", box(P(1.95, 0.9, 1.07), np.array([0.42, 0.32, 0.02]) / S))
    # 바닥 안내선 (에어록 → 받침)
    for s in (-1, 1): add("yellow", box(P(1.45 * s, -3.6, 0.004), np.array([0.07, 2.2, 0.004]) / S))

def weapon_table(add):
    B = TABLE_BASE
    P = lambda x, y, z: L(B, x, y, z)
    add("desk", box(P(0, 0, 0.95), np.array([0.65, 1.25, 0.05]) / S))
    for s in (-1, 1):
        add("blue", box(P(0.655 * s, 0, 0.95), np.array([0.008, 1.18, 0.012]) / S))
        add("console", box(P(0, 0.85 * s, 0.45), np.array([0.45, 0.18, 0.45]) / S))
    add("trim", box(P(0, 0, 0.03), np.array([0.6, 1.15, 0.03]) / S))
    add("blue", cyl(P(0, 0.15, 1.0), P(0, 0.15, 1.03), 0.59 / S, 16))                   # 회전판 둘레 빛
    add("console", cyl(P(0, 0.15, 1.0), P(0, 0.15, 1.045), 0.55 / S, 16))               # 회전판 (무기는 게임이 이 위에 올려 천천히 돌림)
    # 매단 등
    add("dark", cyl(P(0, 0.15, 3.35), P(0, 0.15, 11.6), 0.03 / S, 4, False))
    add("console", cyl(P(0, 0.15, 2.92), P(0, 0.15, 3.35), 0.45 / S, 10))
    add("lamp", cyl(P(0, 0.15, 2.9), P(0, 0.15, 2.92), 0.4 / S, 10))
    # 공구 받침 · 탄약 상자
    add("trim", box(P(0.95, -0.65, 0.85), np.array([0.26, 0.36, 0.03]) / S))
    add("trim", cyl(P(0.95, -0.65, 0), P(0.95, -0.65, 0.82), 0.05 / S, 6))
    add("crate", box(P(1.05, 1.15, 0.3), np.array([0.36, 0.26, 0.3]) / S))
    add("crate", box(P(1.1, 0.6, 0.24), np.array([0.3, 0.22, 0.24]) / S, rotz(0.35)))
    # 벽 화면 (거치대 위)
    add("console", box((-3.205, 6.4, 4.1), np.array([0.03, 1.6, 0.68]) / S))
    add("screen", screen_quad((-3.198, 6.4, 4.1), (1, 0, 0), 2.9 / S, 1.2 / S, "weapon"))

def holo_emitter(add):
    c = np.array(HOLO); top = 6.28
    for k in range(3):
        a = math.radians(90 + 120 * k); p = np.array([0.235 * math.cos(a), 7.26 + 0.235 * math.sin(a), 0])
        add("trim", box((p[0], p[1], top + 0.02), (0.012, 0.012, 0.022)))
        add("blue", box((p[0], p[1], top + 0.045), (0.009, 0.009, 0.005)))

def room_dress(add):
    # 정비창: 벽 배관 (통로 위) · 배관 걸이 · 통로 아래 등 · 천장 등
    for s in (-1, 1):
        x = 3.235 * s
        for k, (z, r) in enumerate(((2.62, 0.013), (2.67, 0.01), (2.71, 0.013))):
            add("trim" if k != 1 else "yellow", cyl((x - 0.015 * s * k, 5.12, z), (x - 0.015 * s * k, 9.0, z), r, 6, False))
        for y in np.arange(5.4, 9.0, 0.6): add("console", box((x, y, 2.67), (0.03, 0.012, 0.07)))
        add("lamp", box((2.68 * s, 7.25, 2.142), (0.008, 2.0, 0.004)))
        for y in (5.8, 7.0, 8.2): add("lamp", box((1.3 * s, y, 3.075), (0.2, 0.06, 0.008)))
        # 조병창: 벽 등 띠 · 천장 배관 · 바닥 안내선
        add("lamp", box((3.245 * s, 7.25, 4.6), (0.006, 2.0, 0.01)))
        for k in range(3): add("trim", cyl((2.2 * s + 0.03 * k * s, 5.15, 4.72 - 0.02 * k), (2.2 * s + 0.03 * k * s, 9.4, 4.72 - 0.02 * k), 0.012, 6, False))
        add("yellow", box((0.55 * s, 6.6, 3.1915), (0.012, 1.4, 0.0015)))
        # 함교: 천장 등 띠 · 천장 모서리 배관
        add("lamp", box((0.8 * s, 7.4, 6.815), (0.03, 1.0, 0.004)))
        add("trim", cyl((1.45 * s, 6.35, 6.79), (1.45 * s, 8.7, 6.79), 0.012, 6, False))
    # 에어록 둘레 빗금 틀
    for x, w in ((-0.66, 0.06), (0.66, 0.06)): add("hazard", box((x, 5.16, 1.9), (w / 2, 0.02, 0.6)))
    add("hazard", box((0, 5.16, 2.5), (0.72, 0.02, 0.03)))

def build(add):
    suit_hanger(add); weapon_table(add); holo_emitter(add); room_dress(add)

def anchors():
    sb = np.array(SUIT_BASE); tb = np.array(TABLE_BASE)
    return {
        # 정비창: 우주복 모델 뿌리(발밑 + 뜬 높이) · 공구 끝 (불꽃) · 카메라 · 보는 곳
        "SuitHang": L(sb, 0, 0, SUIT_LIFT), "ToolTipL": L(sb, 0.73, -0.16, 1.26), "ToolTipR": L(sb, -0.73, -0.16, 1.26),
        "SuitCam": L(sb, 2.3, -4.4, 1.95), "SuitLook": L(sb, 0, 0.4, 1.55),
        # 조병창: 회전판 위 (무기 놓는 높이) · 카메라 · 보는 곳
        "WeaponSpot": L(tb, 0, 0.15, 1.05), "WeaponCam": L(tb, 2.75, -1.95, 1.95), "WeaponLook": L(tb, -0.4, 0.45, 1.1),
        # 함교: 홀로그램 가운데 · 카메라 (함장석 옆 · 홀로그램 너머 앞창)
        "Holo": np.array(HOLO), "HoloCam": np.array((0.36, 8.2, 6.5)), "HoloLook": np.array((0.0, 6.6, 6.6)),
    }
