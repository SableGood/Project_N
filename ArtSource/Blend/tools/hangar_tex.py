# v058 대형 격납고 안쪽 텍스처 (정거장 밀도 1px = 5cm, 정거장 팔레트) → Assets/Resources/Hull/hangar_*.png
#  hangar_wall  96×96 (4.8m): 기둥 사이 칸 둘 · 칸마다 위 주황 등 · (v059 단순하게: 밝은 판 / 회색 판 / 걸레받이)
#  hangar_floor 64×64 (3.2m): 짙은 갈색빛 바닥판 · 리벳 (v059 무늬·얼룩 뺌)
#  hangar_ceil  64×64 (3.2m): 회색 천장판 · 짙은 이음새 (v059 통풍구 뺌)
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
    # v059 단순하게: 기둥 + 큰 판 두 장(위 밝은 판 · 아래 회색 판) · 위 주황 등 한 줄 · 걸레받이. 회로 기판·분전함·배선·경고 띠 뺌
    n = 96
    cv = Cv(n, n, W3)
    bay = 48
    for b in range(2):
        x0 = b * bay
        cv.rect(x0, 0, x0 + 4, n, D3)
        cv.rect(x0 + 3, 0, x0 + 4, n, D4)
        px0, px1 = x0 + 4, x0 + bay
        cv.rect(px0, 0, px1, 44, W2)
        cv.rect(px0, 0, px1, 1, W1)
        cv.rect(px0, 43, px1, 44, W4)
        cv.rect(px0, 44, px1, 88, G1)
        cv.rect(px0, 44, px1, 45, G2)
        cv.rect(px0, 87, px1, 88, G4)
        # 위 주황 등 한 줄
        cv.rect(px0 + 6, 7, px1 - 6, 11, D4)
        cv.rect(px0 + 7, 8, px1 - 7, 10, O1)
        # 리벳 네 귀퉁이
        for xx in (px0 + 2, px1 - 3):
            for yy in (3, 40, 48, 84): cv.px(xx, yy, G3)
        # 걸레받이
        cv.rect(px0, 88, px1, 96, D2)
        cv.rect(px0, 88, px1, 89, D1)
    return cv


def floor(rnd):
    # v059 단순하게: 큰 판 네 장 · 이음새 · 귀퉁이 리벳만 (점선 무늬·얼룩 뺌)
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
    return cv


def ceil(rnd):
    # v059 단순하게: 회색 판 · 짙은 이음새 (통풍구·얼룩 뺌)
    n = 64
    cv = Cv(n, n, D1)
    for y0 in (0, 32):
        cv.rect(0, y0, n, y0 + 1, D3)
        for x0 in (0, 32):
            cv.rect(x0, y0, x0 + 1, y0 + 32, D3)
            cv.rect(x0 + 1, y0 + 1, x0 + 32, y0 + 2, D1 if False else G4)
    return cv


if __name__ == '__main__':
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    wall(random.Random(58)).save(os.path.join(out, 'hangar_wall.png'))
    floor(random.Random(59)).save(os.path.join(out, 'hangar_floor.png'))
    ceil(random.Random(60)).save(os.path.join(out, 'hangar_ceil.png'))
    print('ok')
