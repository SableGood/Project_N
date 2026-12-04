# v058 대형 격납고 안쪽 텍스처 (정거장 밀도 1px = 5cm, 정거장 팔레트) → Assets/Resources/Hull/hangar_*.png
#  hangar_wall  96×96 (4.8m): 기둥 사이 칸 둘 · 칸마다 위 주황 등 · 초록 회로 기판 · 분전함 · 배선 · 아래 경고 띠
#  hangar_floor 64×64 (3.2m): 짙은 갈색빛 바닥판 · 리벳 · 닳은 자국
#  hangar_ceil  64×64 (3.2m): 회색 천장판 · 짙은 이음새 · 등 틀
#  (따뜻한 주황 조명 느낌은 재질 색으로 곱함 — ModuleFactory.HangarBody)
# 사용: python3 hangar_tex.py <out dir>
import sys, os, random
import numpy as np
from PIL import Image

def C(h): return (int(h[1:3], 16), int(h[3:5], 16), int(h[5:7], 16), 255)

W0, W1, W2, W3, W4 = C('#eceade'), C('#e5e3d6'), C('#ddd9cd'), C('#cfcbbf'), C('#c5c1b6')
G1, G2, G3, G4 = C('#b7b5aa'), C('#9d998e'), C('#898a85'), C('#7f7b72')
D1, D2, D3, D4, D5 = C('#646867'), C('#525a5c'), C('#40484a'), C('#2b2d33'), C('#171520')
O1, O2, O3 = C('#ed7124'), C('#da5d0f'), C('#ad4c10')
Y1, Y2, Y3 = C('#e2b45e'), C('#d39e42'), C('#a8782c')
PCB0, PCB1, PCB2, PCB3 = C('#23402c'), C('#2f5a3a'), C('#4c8a4f'), C('#7fc272')
B0, B1, B2 = C('#3a3330'), C('#4a4848'), C('#5a5450')


class Cv:
    def __init__(self, w, h, fill):
        self.w, self.h = w, h
        self.a = np.zeros((h, w, 4), np.uint8)
        self.a[:, :] = fill

    def px(self, x, y, c):
        self.a[y % self.h, x % self.w] = c

    def rect(self, x0, y0, x1, y1, c):
        for y in range(y0, y1):
            for x in range(x0, x1): self.px(x, y, c)

    def frame(self, x0, y0, x1, y1, c):
        self.rect(x0, y0, x1, y0 + 1, c); self.rect(x0, y1 - 1, x1, y1, c)
        self.rect(x0, y0, x0 + 1, y1, c); self.rect(x1 - 1, y0, x1, y1, c)

    def save(self, p):
        Image.fromarray(self.a, 'RGBA').save(p)


def wall(rnd):
    n = 96
    cv = Cv(n, n, W3)
    bay = 48
    for b in range(2):
        x0 = b * bay
        # 기둥 (6px): 짙은 틀 + 볼트
        cv.rect(x0, 0, x0 + 6, n, D3)
        cv.rect(x0, 0, x0 + 1, n, D2)
        cv.rect(x0 + 5, 0, x0 + 6, n, D4)
        for y in range(4, n, 10): cv.px(x0 + 3, y, G3)
        # 칸 판: 위 = 흰 판, 가운데 = 회색 판, 아래 = 경고 띠
        px0, px1 = x0 + 6, x0 + bay
        cv.rect(px0, 0, px1, 30, W2)
        cv.rect(px0, 0, px1, 1, W0)
        cv.rect(px0, 28, px1, 30, W4)
        cv.rect(px0, 30, px1, 78, G2)
        cv.rect(px0, 30, px1, 31, G1)
        cv.rect(px0, 76, px1, 78, G4)
        # 위 주황 등 (긴 등 두 개)
        for lx in (px0 + 4, px0 + 23):
            cv.rect(lx, 6, lx + 15, 11, D4)
            cv.rect(lx + 1, 7, lx + 14, 10, O1)
            cv.rect(lx + 1, 9, lx + 14, 10, O2)
        # 위 판 작은 표지 · 리벳
        cv.rect(px0 + 4, 17, px0 + 12, 19, D4); cv.px(px0 + 12, 17, O2)
        for xx in (px0 + 2, px1 - 3):
            for yy in (3, 25): cv.px(xx, yy, G2)
        # 회로 기판 (초록)
        bx0, by0, bx1, by1 = px0 + 4, 36, px0 + 30, 60
        cv.rect(bx0 - 1, by0 - 1, bx1 + 1, by1 + 1, D4)
        cv.rect(bx0, by0, bx1, by1, PCB1)
        for _ in range(9):   # 배선 (가로·세로로 꺾임)
            x, y = rnd.randint(bx0 + 1, bx1 - 2), rnd.randint(by0 + 1, by1 - 2)
            for _ in range(rnd.randint(4, 10)):
                cv.px(x, y, PCB2)
                if rnd.random() < 0.5: x = min(bx1 - 2, max(bx0 + 1, x + rnd.choice((-1, 1))))
                else: y = min(by1 - 2, max(by0 + 1, y + rnd.choice((-1, 1))))
        for _ in range(4):   # 칩
            cx, cy = rnd.randint(bx0 + 2, bx1 - 7), rnd.randint(by0 + 2, by1 - 5)
            cv.rect(cx, cy, cx + 5, cy + 3, D5)
            cv.rect(cx, cy, cx + 5, cy + 1, D4)
            for k in range(cx, cx + 5, 2): cv.px(k, cy + 3, Y2)
        for _ in range(6): cv.px(rnd.randint(bx0 + 1, bx1 - 2), rnd.randint(by0 + 1, by1 - 2), PCB3)
        cv.frame(bx0, by0, bx1, by1, PCB0)
        # 분전함 (오른쪽)
        jx0, jy0 = px0 + 33, 40
        cv.rect(jx0, jy0, jx0 + 10, jy0 + 14, G3)
        cv.frame(jx0, jy0, jx0 + 10, jy0 + 14, D2)
        cv.rect(jx0 + 2, jy0 + 3, jx0 + 8, jy0 + 5, D4)
        cv.px(jx0 + 7, jy0 + 9, O1)
        cv.px(jx0 + 2, jy0 + 9, PCB3)
        # 배선: 기판·분전함에서 아래로
        for x in (bx0 + 6, bx0 + 14, jx0 + 4):
            cv.rect(x, by1 + 1 if x < jx0 else jy0 + 14, x + 2, 78, D2)
            cv.rect(x, 78 - 2, x + 2, 78, D3)
        # 아래: 짙은 띠 + 경고 줄무늬 + 걸레받이
        cv.rect(px0, 78, px1, 80, D3)
        for y in range(80, 90):
            for x in range(px0, px1):
                cv.px(x, y, Y2 if (x + y) % 8 < 4 else D4)
        cv.rect(px0, 90, px1, 96, D3)
        cv.rect(px0, 90, px1, 91, D2)
        for x in range(px0 + 3, px1, 8): cv.px(x, 93, G3)
        # 때
        for _ in range(60):
            x, y = rnd.randint(px0, px1 - 1), rnd.randint(0, 77)
            c = cv.a[y, x]
            if tuple(c) in (W2, G2): cv.px(x, y, W4 if tuple(c) == W2 else G4)
    return cv


def floor(rnd):
    n = 64
    cv = Cv(n, n, B1)
    for y0 in (0, 32):
        for x0 in (0, 32):
            cv.rect(x0, y0, x0 + 32, y0 + 1, B2)
            cv.rect(x0, y0, x0 + 1, y0 + 32, B2)
            cv.rect(x0, y0 + 31, x0 + 32, y0 + 32, D4)
            cv.rect(x0 + 31, y0, x0 + 32, y0 + 32, D4)
            for xx in (x0 + 3, x0 + 28):
                for yy in (y0 + 3, y0 + 28): cv.px(xx, yy, G4)
            # 미끄럼 방지 무늬 (판 가운데 점선)
            for yy in range(y0 + 8, y0 + 25, 4):
                for xx in range(x0 + 8 + (yy // 4) % 2 * 2, x0 + 25, 4): cv.px(xx, yy, B2)
    for _ in range(140):
        x, y = rnd.randrange(n), rnd.randrange(n)
        cv.px(x, y, B0 if rnd.random() < 0.6 else B2)
    return cv


def ceil(rnd):
    n = 64
    cv = Cv(n, n, D1)
    for y0 in (0, 32):
        cv.rect(0, y0, n, y0 + 2, D3)
        cv.rect(0, y0, n, y0 + 1, D2)
        for x in range(4, n, 8): cv.px(x, y0 + 1, G3)
        for x0 in (0, 32):
            cv.rect(x0, y0 + 2, x0 + 1, y0 + 32, D3)
            cv.rect(x0 + 1, y0 + 2, x0 + 32, y0 + 3, G3)
            # 통풍구
            cv.rect(x0 + 8, y0 + 12, x0 + 24, y0 + 22, D4)
            for yy in range(y0 + 13, y0 + 22, 2): cv.rect(x0 + 9, yy, x0 + 23, yy + 1, D5)
    for _ in range(80):
        x, y = rnd.randrange(n), rnd.randrange(n)
        if tuple(cv.a[y, x]) == D1: cv.px(x, y, G4 if rnd.random() < 0.5 else D2)
    return cv


if __name__ == '__main__':
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    wall(random.Random(58)).save(os.path.join(out, 'hangar_wall.png'))
    floor(random.Random(59)).save(os.path.join(out, 'hangar_floor.png'))
    ceil(random.Random(60)).save(os.path.join(out, 'hangar_ceil.png'))
    print('ok')
