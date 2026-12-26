# 우주복 부품 (헬멧 · 배낭 · 장갑) 겉모습 → Resources/Player/gear.json  (v188)
#  - 물건 이름 = 부품코드_번호 (H1_0 …) · parent = 우주복 부위 (SuitHelmet · PlayerBody · SuitForeL/R) · 좌표 = 그 부위 관절 기준 (m)
#  - 재질 = PlayerModel.Mat 열쇠 (plate · shell · band · dark · lens · screen · lamp · orange · cyan · green) · UV = 한 장 0.5m 상자 투영
#  다시 만들기: python3 gen_gear.py <gear.json 자리>
import sys, json, math
import numpy as np
OBJ = []
def nrm(v): v = np.array(v, float); return v / max(1e-9, np.linalg.norm(v))
def frame(z, up=(0, 1, 0)):   # 세로줄 = x y z (z = 앞)
    z = nrm(z); x = np.cross(up, z); x = nrm(x) if np.linalg.norm(x) > 1e-5 else np.array([1., 0, 0]); return np.stack([x, np.cross(z, x), z], 1)
I3 = np.eye(3)
class Obj:
    def __init__(s, name, parent): s.name, s.parent, s.v, s.n, s.uv, s.sub = name, parent, [], [], [], {}; OBJ.append(s)
    def poly(s, pts, out, mat):   # 볼록 면 하나 (앞면 = Cross(b-a, c-a)가 밖)
        p = [np.array(q, float) for q in pts]; n = nrm(np.cross(p[1] - p[0], p[2] - p[0]))
        if n @ np.array(out, float) < 0: p = p[::-1]; n = -n
        k = len(s.v); a = np.argmax(np.abs(n)); ax = [(2, 1), (0, 2), (0, 1)][a]
        for q in p: s.v.append(q); s.n.append(n); s.uv.append((q[ax[0]] / .5, q[ax[1]] / .5))
        s.sub.setdefault(mat, []).extend(sum(([k, k + i, k + i + 1] for i in range(1, len(p) - 1)), []))
    def box(s, c, size, mat, R=I3, bev=0.):   # bev = 앞뒤(z) 둘레 모서리를 깎음
        c = np.array(c, float); x, y, z = np.array(size) / 2; b = min(bev, x * .9, y * .9)
        ring = [(-x + b, -y), (x - b, -y), (x, -y + b), (x, y - b), (x - b, y), (-x + b, y), (-x, y - b), (-x, -y + b)] if b > 0 else [(-x, -y), (x, -y), (x, y), (-x, y)]
        P = lambda q, w: c + R @ np.array([q[0], q[1], w]); m = len(ring)
        for i in range(m):
            a, d = ring[i], ring[(i + 1) % m]; o = R @ np.array([d[1] - a[1], a[0] - d[0], 0.]); s.poly([P(a, -z), P(d, -z), P(d, z), P(a, z)], o, mat)
        s.poly([P(q, z) for q in ring], R[:, 2], mat); s.poly([P(q, -z) for q in ring], -R[:, 2], mat)
    def cyl(s, c, ax, r0, r1, L, mat, cap=None, N=8, cap0=None):   # 가운데 c · 축 ax · 뒤 r0 → 앞 r1
        R = frame(ax, (0, 1, 0) if abs(nrm(ax)[1]) < .95 else (0, 0, 1)); c = np.array(c, float)
        P = lambda i, r, w: c + R @ np.array([math.cos((i + .5) * 2 * math.pi / N) * r, math.sin((i + .5) * 2 * math.pi / N) * r, w])
        for i in range(N):
            o = P(i, 1, 0) + P(i + 1, 1, 0) - 2 * c; s.poly([P(i, r0, -L / 2), P(i + 1, r0, -L / 2), P(i + 1, r1, L / 2), P(i, r1, L / 2)], o, mat)
        if r1 > 1e-4: s.poly([P(i, r1, L / 2) for i in range(N)], R[:, 2], cap or mat)
        if r0 > 1e-4: s.poly([P(i, r0, -L / 2) for i in range(N)], -R[:, 2], cap0 or cap or mat)
def rx(d): a = math.radians(d); return np.array([[1, 0, 0], [0, math.cos(a), -math.sin(a)], [0, math.sin(a), math.cos(a)]])
def ry(d): a = math.radians(d); return np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]])
def rz(d): a = math.radians(d); return np.array([[math.cos(a), -math.sin(a), 0], [math.sin(a), math.cos(a), 0], [0, 0, 1]])

# ── 헬멧 (목 관절 기준 · 껍데기 = 가운데 (0, .14, -.01) 반지름 약 .22 · 바이저 = 앞) ──
def helmets():
    o = Obj('H1_0', 'SuitHelmet')   # 탐사 헬멧: 정수리 뒤 접시 + 옆 안테나
    o.box((0, .355, -.07), (.13, .035, .15), 'plate', bev=.012); o.cyl((0, .40, -.07), (0, 1, 0), .022, .022, .07, 'dark'); D = rx(-32)
    o.cyl((0, .462, -.055), D @ np.array([0, 1., 0]), .035, .125, .045, 'shell', 'band', 12); o.cyl(np.array([0, .462, -.055]) + D @ np.array([0, .055, 0]), D @ np.array([0, 1., 0]), .009, .009, .075, 'dark'); o.box(np.array([0, .462, -.055]) + D @ np.array([0, .098, 0]), (.026, .022, .026), 'orange', D)
    o.box((.228, .17, -.03), (.04, .10, .12), 'plate', bev=.015); o.cyl((.238, .34, -.055), (.08, 1, -.1), .008, .005, .30, 'dark', N=6); o.box((.251, .492, -.071), (.02, .02, .02), 'cyan')
    o = Obj('H2_0', 'SuitHelmet')   # 저격 바이저: 오른눈 앞 망원 조준경 + 이마 레일
    o.box((.045, .315, .125), (.25, .03, .07), 'plate', rx(-38), .01); o.box((.165, .245, .165), (.035, .13, .05), 'dark', rx(-10))
    o.cyl((.088, .155, .268), (0, 0, 1), .052, .052, .10, 'plate', N=10); o.cyl((.088, .155, .335), (0, 0, 1), .044, .060, .045, 'dark', 'cyan', 10); o.box((.150, .165, .235), (.05, .045, .075), 'dark'); o.box((.088, .218, .268), (.022, .02, .07), 'orange')
    o.box((-.226, .15, -.02), (.035, .09, .11), 'plate', bev=.015)
    o = Obj('H3_0', 'SuitHelmet')   # 분석 바이저: 이마 감지기 띠 + 렌즈 넷
    o.box((0, .305, .165), (.27, .065, .06), 'plate', rx(-28), .018)
    for i, m in enumerate(('green', 'cyan', 'cyan', 'green')): o.cyl((-.087 + .058 * i, .298, .204), rx(-12) @ np.array([0, 0, 1.]), .021, .021, .03, 'dark', m, 8)
    for q in (-1, 1): o.box((q * .215, .225, .085), (.03, .05, .15), 'dark', ry(q * -14)); o.box((q * .232, .15, -.03), (.03, .12, .12), 'plate', bev=.015)
    o = Obj('H4_0', 'SuitHelmet')   # 야전 헬멧: 덧댄 장갑판 (정수리 · 이마 · 볼)
    o.box((0, .365, -.03), (.10, .04, .27), 'plate', rx(4), .014); o.box((0, .325, .125), (.25, .10, .035), 'shell', rx(-46), .03); o.box((0, .352, .115), (.05, .045, .045), 'orange', rx(-46))
    for q in (-1, 1): o.box((q * .222, .09, .055), (.035, .17, .17), 'shell', ry(q * -8), .03); o.box((q * .158, .297, -.06), (.05, .035, .15), 'plate', rz(q * -38), .012); o.box((q * .243, .09, .055), (.012, .05, .09), 'dark', ry(q * -8))
    o.box((0, .16, -.235), (.22, .18, .04), 'shell', bev=.04)
    o = Obj('H5_0', 'SuitHelmet')   # 지휘 헬멧: 옆 통신기 둘 + 뒤 안테나 둘 + 정수리 표지등
    for q in (-1, 1): o.box((q * .238, .155, -.01), (.055, .13, .15), 'plate', bev=.02); o.box((q * .268, .155, -.01), (.01, .07, .09), 'dark'); o.box((q * .272, .185, .02), (.008, .014, .03), 'orange'); o.cyl((q * .215, .37, -.10), (q * .12, 1, -.18), .010, .006, .34, 'dark', N=6); o.cyl((q * .197, .245, -.085), (0, 1, 0), .02, .02, .05, 'plate', N=6)
    o.box((0, .358, -.05), (.09, .03, .10), 'plate', bev=.012); o.cyl((0, .385, -.05), (0, 1, 0), .028, .02, .035, 'orange', 'lamp', 8)

# ── 배낭 (몸 기준 · 배낭 등판 z = -.40 · 높이 .66~1.24) ──
def packs():
    o = Obj('P1_0', 'PlayerBody')   # 인양 배낭: 아래 감개 + 주황 줄 + 갈고리
    o.box((0, .70, -.42), (.34, .05, .14), 'plate', bev=.015); o.cyl((0, .765, -.475), (1, 0, 0), .058, .058, .19, 'orange', N=10)
    for q in (-1, 1): o.cyl((q * .11, .765, -.475), (1, 0, 0), .085, .085, .025, 'plate', 'dark', 10); o.box((q * .145, .80, -.43), (.03, .16, .09), 'plate', bev=.01)
    o.box((.115, .93, -.425), (.10, .10, .06), 'dark', bev=.02); o.box((.115, 1.01, -.43), (.03, .08, .03), 'orange'); o.box((.135, 1.05, -.43), (.08, .025, .03), 'plate'); o.box((.165, 1.02, -.43), (.022, .06, .03), 'plate'); o.box((-.115, .95, -.42), (.09, .14, .05), 'plate', bev=.02)
    o = Obj('P2_0', 'PlayerBody')   # 축전 배낭: 세로 축전통 둘 + 청록 띠
    for q in (-1, 1):
        o.box((q * .11, .95, -.415), (.13, .40, .04), 'plate', bev=.02)   # 가운데는 상태등(LED) 자리로 비움
        o.cyl((q * .10, .96, -.475), (0, 1, 0), .062, .062, .40, 'shell', 'dark', 10)
        for y in (.83, .96, 1.09): o.cyl((q * .10, y, -.475), (0, 1, 0), .067, .067, .022, 'cyan', N=10)
        o.cyl((q * .10, 1.18, -.475), (0, 1, 0), .062, .03, .04, 'dark', N=10)
    for q in (-1, 1): o.box((q * .10, .735, -.475), (.05, .05, .05), 'orange')
    o = Obj('P3_0', 'PlayerBody')   # 장거리 감개: 등 가운데 큰 줄 감개
    o.box((0, .79, -.415), (.34, .12, .05), 'plate', bev=.015); o.cyl((0, .79, -.50), (1, 0, 0), .10, .10, .20, 'orange', N=12)
    for q in (-1, 1): o.cyl((q * .115, .79, -.50), (1, 0, 0), .145, .145, .028, 'plate', 'shell', 12); o.cyl((q * .135, .79, -.50), (1, 0, 0), .04, .04, .03, 'dark', N=8); o.box((q * .15, .79, -.44), (.03, .07, .13), 'plate'); o.box((q * .12, 1.05, -.42), (.05, .20, .05), 'plate', bev=.012); o.cyl((q * .12, 1.05, -.455), (0, 1, 0), .02, .02, .16, 'dark', N=6)
    o = Obj('P4_0', 'PlayerBody')   # 고출력 배낭: 큰 분사구 둘 + 옆 연료통
    for q in (-1, 1): o.box((q * .115, .98, -.42), (.13, .15, .06), 'plate', bev=.02)
    for q in (-1, 1): o.cyl((q * .20, .98, -.44), (0, 1, 0), .06, .06, .34, 'shell', 'dark', 8); o.cyl((q * .20, 1.17, -.44), (0, 1, 0), .06, .025, .05, 'dark', N=8); o.cyl((q * .20, .755, -.46), (0, 1, .18), .095, .045, .13, 'dark', N=8, cap0='cyan'); o.box((q * .20, .90, -.502), (.045, .10, .01), 'orange')
    for q in (-1, 1): o.box((q * .10, .98, -.455), (.07, .05, .03), 'dark')
    o = Obj('P5_0', 'PlayerBody')   # 장갑 배낭: 겹친 등 장갑판 셋 + 어깨 가리개
    for i, (y, w) in enumerate(((1.13, .17), (.96, .19), (.79, .16))):
        for q in (-1, 1): o.box((q * (.028 + w / 2), y, -.445 - .012 * (i % 2)), (w, .185, .06), 'shell' if i % 2 == 0 else 'plate', rx(-7), .035); o.box((q * (.028 + w / 2), y - .055, -.478 - .012 * (i % 2)), (w * .55, .018, .02), 'orange' if i == 1 else 'dark', rx(-7))
    for q in (-1, 1): o.box((q * .20, 1.29, -.20), (.18, .045, .24), 'shell', rz(q * -14) @ rx(10), .04)

# ── 장갑 (팔꿈치 기준 · 아래팔이 뻗는 쪽 d · 바깥쪽 o · 양팔 거울) ──
def gloves():
    for side, sg in (('R', 1), ('L', -1)):
        d = nrm((sg * .31, -.53, .09)); R = frame(d, (0, 0, 1)); hand = np.array([sg * .15, -.355, .09]); par = 'SuitFore' + side   # R: x = 바깥/안 · y = 앞(+z 쪽) · z = 손 쪽
        ox = 1 if (R @ np.array([1., 0, 0]))[0] * sg > 0 else -1   # 바깥쪽 부호
        at = lambda a, out, fr: d * a + R @ np.array([ox * out, fr, 0.])
        o = Obj('G1_' + side, par)   # 정비 장갑: 공구 레일 + 작은 용접기 + 작업등
        o.box(at(.17, .105, 0), (.035, .085, .17), 'plate', R, .015); o.cyl(at(.24, .125, .03), d, .016, .016, .15, 'dark', N=6); o.cyl(at(.325, .125, .03), d, .016, .005, .03, 'orange', N=6); o.box(at(.20, .13, -.025), (.03, .035, .07), 'plate', R); o.box(at(.238, .13, -.025), (.022, .026, .008), 'lamp', R); o.cyl(at(.13, 0, 0), d, .108, .108, .03, 'plate', N=10)
        o = Obj('G2_' + side, par)   # 속사 장갑: 팔뚝 탄창 띠
        o.cyl(at(.15, 0, 0), d, .106, .106, .10, 'band', N=10)
        for i in range(3): o.box(at(.15, .118, -.045 + .045 * i), (.030, .034, .115), 'dark', R); o.box(at(.213, .118, -.045 + .045 * i), (.024, .026, .012), 'orange', R)
        o.box(at(.095, .11, 0), (.045, .15, .02), 'plate', R)
        o = Obj('G3_' + side, par)   # 반동 제어 장갑: 양옆 완충기 + 손목 고리
        o.cyl(at(.27, 0, 0), d, .092, .092, .035, 'plate', 'dark', 10); o.cyl(at(.075, 0, 0), d, .112, .112, .035, 'plate', 'dark', 10)
        for q in (-1, 1): o.cyl(at(.14, q * .115, .01), d, .022, .022, .11, 'shell', N=8); o.cyl(at(.225, q * .110, .01), d, .011, .011, .08, 'dark', N=6)
        o.cyl(at(.19, .115, .01), d, .025, .025, .012, 'orange', N=8)
        o = Obj('G4_' + side, par)   # 고전압 장갑: 유도 고리 셋 + 축전지
        for i, a in enumerate((.09, .15, .21)): o.cyl(at(a, 0, 0), d, .122 - .008 * i, .122 - .008 * i, .018, 'cyan', N=10); o.cyl(at(a + .024, 0, 0), d, .116 - .008 * i, .116 - .008 * i, .028, 'dark', N=10)
        o.box(at(.15, .13, 0), (.05, .07, .16), 'plate', R, .015); o.box(at(.15, .158, 0), (.008, .03, .09), 'orange', R)
        o = Obj('G5_' + side, par)   # 생존 장갑: 두꺼운 소매 + 생체 화면
        o.cyl(at(.15, 0, 0), d, .118, .108, .17, 'band', N=10); o.cyl(at(.24, 0, 0), d, .112, .104, .025, 'plate', N=10); o.box(at(.15, .115, .01), (.03, .10, .13), 'plate', R, .015); o.box(at(.15, .133, .01), (.006, .07, .085), 'green', R)
helmets(); packs(); gloves()
out = {'objects': [dict(name=o.name, parent=o.parent, pos=[0, 0, 0], v=[round(float(x), 5) for q in o.v for x in q], n=[round(float(x), 4) for q in o.n for x in q], uv=[round(float(x), 4) for q in o.uv for x in q], subs=[dict(mat=m, tri=t) for m, t in o.sub.items()]) for o in OBJ]}
if __name__ == '__main__':
    p = sys.argv[1]; json.dump(out, open(p, 'w'), separators=(',', ':')); print(len(OBJ), '개', sum(len(o.v) for o in OBJ), '점')
