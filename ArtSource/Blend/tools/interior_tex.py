# v085 모함 방 안 소품 텍스처 (정거장 도트 밀도: 1px ≈ 4.58cm = MsPx · 정거장 격납고 실내와 같은 납작한 색 + 1px 이음매 + 리벳 + 주황/하늘 포인트)
#  ms_int_console (콘솔·작업대 옆면) · ms_int_desk (작업대 윗면) · ms_int_crate (상자) · ms_int_locker (사물함·문) · ms_int_rack (서버·거치대)
#  ms_int_peg (무기 거치대 뒤판) · ms_int_trim (난간·기둥·배관) · ms_int_grate (통로 발판·계단) · ms_int_yellow (로봇팔·크레인 도장) · ms_hazard (노랑/검정 빗금)
#  ms_screen (+_emi) = 화면 그림 모음 (kind "atlas", 면마다 칸을 맞춰 붙임 · 칸 자리는 SCREEN_CELLS)
#  실행: python ArtSource/Blend/tools/interior_tex.py  → Assets/Resources/Ships/Tex/
import os, random
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "..", "Assets", "Resources", "Ships", "Tex"))

SEAM = (38, 41, 46); RIVET = (150, 154, 158)
ORANGE = (240, 112, 34); CYAN = (92, 196, 255); GREEN = (126, 232, 150); AMBER = (255, 168, 48); RED = (236, 72, 60)

class Img:
    def __init__(s, w, h, c): s.a = np.zeros((h, w, 3), np.uint8); s.a[:] = c; s.w, s.h = w, h
    def rect(s, x, y, w, h, c):
        x0, y0 = max(0, x), max(0, y); x1, y1 = min(s.w, x + w), min(s.h, y + h)
        if x1 > x0 and y1 > y0: s.a[y0:y1, x0:x1] = c
    def px(s, x, y, c):
        if 0 <= x < s.w and 0 <= y < s.h: s.a[y, x] = c
    def frame(s, x, y, w, h, c): s.rect(x, y, w, 1, c); s.rect(x, y + h - 1, w, 1, c); s.rect(x, y, 1, h, c); s.rect(x + w - 1, y, 1, h, c)
    def bevel(s, x, y, w, h, hi, lo):
        s.rect(x, y, w, 1, hi); s.rect(x, y, 1, h, hi); s.rect(x, y + h - 1, w, 1, lo); s.rect(x + w - 1, y, 1, h, lo)
    def rivets(s, x, y, w, h, c=RIVET, m=2):
        for px_, py_ in ((x + m, y + m), (x + w - 1 - m, y + m), (x + m, y + h - 1 - m), (x + w - 1 - m, y + h - 1 - m)): s.px(px_, py_, c)
    def save(s, name):
        Image.fromarray(s.a, "RGB").save(os.path.join(OUT, name + ".png")); print(name, s.w, s.h)

def shade(c, k): return tuple(int(max(0, min(255, round(v * k)))) for v in c)

def console():
    base = (66, 71, 78); im = Img(64, 64, base); rnd = random.Random(3)
    # 위 띠: 조작 단추 줄 · 작은 표시창
    im.rect(0, 0, 64, 22, (58, 62, 69)); im.rect(0, 21, 64, 1, SEAM)
    im.rect(3, 3, 16, 8, (20, 26, 30)); im.frame(2, 2, 18, 10, (44, 48, 54))
    for i in range(14): im.px(4 + i, 9 - (i * 7 % 5), GREEN)
    for row in range(2):
        for k in range(9):
            col = rnd.choice([CYAN, AMBER, (120, 126, 132), (120, 126, 132), GREEN, (170, 176, 180)])
            im.rect(24 + k * 4, 4 + row * 5, 3, 2, col); im.rect(24 + k * 4, 6 + row * 5, 3, 1, shade(col, 0.55))
    for k in range(4): im.rect(4 + k * 5, 15, 3, 3, (40, 44, 50)); im.px(5 + k * 5, 16, rnd.choice([GREEN, RED, AMBER, CYAN]))
    im.rect(44, 15, 16, 2, ORANGE)
    # 아래: 판 두 장 · 환기 창살 · 리벳
    for x0 in (0, 32):
        im.bevel(x0, 22, 32, 42, shade(base, 1.18), shade(base, 0.72)); im.rivets(x0, 22, 32, 42)
    for y in range(30, 44, 2): im.rect(5, y, 22, 1, (36, 39, 44))
    im.rect(37, 28, 22, 10, (54, 58, 64)); im.frame(37, 28, 22, 10, (44, 47, 52))
    for k in range(3): im.px(40 + k * 3, 31, [GREEN, GREEN, AMBER][k])
    im.rect(40, 34, 14, 1, (90, 96, 104))
    im.rect(4, 52, 10, 2, (210, 208, 196)); im.rect(36, 52, 6, 2, ORANGE)
    im.rect(0, 62, 64, 2, (46, 49, 55))   # 발밑 그늘
    im.save("ms_int_console")

def desk():
    base = (98, 103, 108); im = Img(64, 64, base)
    im.bevel(0, 0, 64, 64, (120, 126, 130), (70, 74, 78))
    for k in range(8, 64, 8): im.rect(2, k, 60, 1, (90, 95, 100)); im.rect(k, 2, 1, 60, (90, 95, 100))
    im.rect(6, 6, 20, 12, (78, 84, 90)); im.frame(6, 6, 20, 12, (60, 64, 70))   # 공구 받침
    for k in range(4): im.rect(9 + k * 4, 9, 2, 6, (130, 136, 140))
    im.rect(40, 44, 16, 10, (52, 58, 64)); im.frame(40, 44, 16, 10, (40, 44, 48)); im.rect(42, 46, 12, 1, CYAN)
    im.rect(4, 58, 12, 2, ORANGE)
    im.save("ms_int_desk")

def crate():
    base = (206, 204, 192); im = Img(64, 64, base); fr = (78, 82, 88)
    im.frame(0, 0, 64, 64, fr); im.frame(1, 1, 62, 62, fr)
    im.rect(0, 30, 64, 4, fr); im.rect(30, 0, 4, 64, fr)
    for x0, y0 in ((2, 2), (34, 2), (2, 34), (34, 34)):
        im.bevel(x0, y0, 28, 28, (224, 222, 212), (170, 168, 158)); im.rivets(x0, y0, 28, 28, (140, 142, 140))
    im.rect(6, 8, 16, 4, ORANGE); im.rect(6, 13, 10, 1, (120, 120, 116)); im.rect(6, 15, 13, 1, (120, 120, 116))
    for k in range(4): im.rect(38 + k * 6, 40, 3, 16, (40, 40, 40)) if k % 2 else im.rect(38 + k * 6, 40, 3, 16, (232, 186, 40))
    im.save("ms_int_crate")

def locker():
    base = (176, 178, 170); im = Img(64, 64, base)
    for x0 in (0, 32):
        im.bevel(x0, 0, 32, 64, (204, 206, 198), (120, 122, 118)); im.rect(x0 + 31, 0, 1, 64, SEAM)
        for y in range(5, 15, 2): im.rect(x0 + 6, y, 20, 1, (96, 98, 96))
        im.rect(x0 + 24, 26, 2, 12, (70, 72, 74)); im.rect(x0 + 6, 20, 10, 3, (60, 64, 70)); im.rect(x0 + 7, 21, 8, 1, ORANGE)
        for y in range(48, 58, 2): im.rect(x0 + 6, y, 20, 1, (110, 112, 108))
        im.rivets(x0, 0, 32, 64, (120, 122, 120))
    im.save("ms_int_locker")

def rack():
    base = (46, 50, 56); im = Img(64, 64, base); rnd = random.Random(7)
    for r in range(8):
        y = r * 8; im.rect(2, y + 1, 60, 6, (60, 65, 72)); im.rect(2, y + 1, 60, 1, (76, 82, 90)); im.rect(2, y + 7, 60, 1, (30, 33, 37))
        for k in range(7):
            x = 5 + k * 8; im.rect(x, y + 3, 5, 2, (36, 40, 46))
            if rnd.random() < 0.8: im.px(x + 6, y + 3, rnd.choice([GREEN, GREEN, GREEN, AMBER, CYAN, RED]))
    im.rect(0, 0, 2, 64, (70, 76, 84)); im.rect(62, 0, 2, 64, (70, 76, 84))
    for y in range(4, 64, 8): im.px(0, y, RIVET); im.px(63, y, RIVET)
    im.save("ms_int_rack")

def peg():
    # 무기 거치대 뒤판: 어두운 판 · 구멍 격자 · 걸이 · 칸 이음매
    base = (58, 63, 70); im = Img(64, 64, base)
    im.bevel(0, 0, 64, 64, (78, 84, 92), (40, 44, 50))
    for y in range(4, 64, 6):
        for x in range(4, 64, 6): im.px(x, y, (30, 33, 38))
    for x, y in ((10, 16), (40, 16), (22, 40), (52, 40)):
        im.rect(x, y, 2, 4, (150, 156, 160)); im.rect(x, y + 4, 4, 1, (150, 156, 160))
    im.rect(0, 31, 64, 2, (44, 48, 54)); im.rect(4, 58, 14, 2, ORANGE)
    im.save("ms_int_peg")

def trim():
    base = (122, 127, 132); im = Img(32, 32, base)
    for k in range(0, 32, 8): im.rect(0, k, 32, 1, (150, 155, 160)); im.rect(0, k + 7, 32, 1, (92, 96, 100))
    for k in range(4, 32, 16): im.px(k, 3, RIVET); im.px(k + 8, 11, RIVET)
    im.save("ms_int_trim")

def grate():
    im = Img(32, 32, (36, 39, 43))
    for k in range(0, 32, 4): im.rect(0, k, 32, 1, (86, 91, 96)); im.rect(k, 0, 1, 32, (74, 78, 84))
    for k in range(0, 32, 16): im.rect(0, k, 32, 2, (104, 109, 114))
    im.save("ms_int_grate")

def yellow():
    base = (226, 170, 40); im = Img(32, 32, base)
    im.bevel(0, 0, 32, 32, (246, 198, 78), (170, 120, 24)); im.rivets(0, 0, 32, 32, (120, 90, 30))
    im.rect(0, 15, 32, 1, (176, 128, 28)); im.rect(4, 20, 10, 2, (40, 40, 40))
    im.save("ms_int_yellow")

def hazard():
    im = Img(32, 32, (40, 40, 42))
    for y in range(32):
        for x in range(32):
            if ((x + y) // 8) % 2 == 0: im.a[y, x] = (232, 186, 40)
    im.save("ms_hazard")

# ── 화면 그림 모음 (128×128) · 칸 = (x, y, w, h) 그림 픽셀 · 띠(가로로 긴 화면)와 판(2:1쯤) ──
SCREEN_CELLS = {
    "strip_nav": (0, 0, 128, 16), "strip_wave": (0, 16, 128, 16),
    "radar": (0, 32, 64, 32), "graph": (64, 32, 64, 32),
    "suit": (0, 64, 64, 32), "text": (64, 64, 64, 32),
    "weapon": (0, 96, 64, 32), "bars": (64, 96, 64, 32),
}

def screen():
    BG = (8, 18, 26); im = Img(128, 128, BG); rnd = random.Random(11)
    dimc = (24, 60, 84); mid = (54, 130, 176)
    def cellframe(x, y, w, h):
        im.frame(x, y, w, h, (16, 34, 46)); im.rect(x + 1, y + 1, w - 2, 1, (14, 30, 42))
    # 항법 띠: 눈금 + 진행 막대 + 점
    x, y, w, h = SCREEN_CELLS["strip_nav"]; cellframe(x, y, w, h)
    for k in range(4, 124, 6): im.rect(x + k, y + 11, 1, 3 if k % 24 == 4 else 2, mid)
    im.rect(x + 4, y + 4, 70, 2, CYAN); im.rect(x + 74, y + 4, 40, 2, dimc); im.px(x + 74, y + 3, (220, 250, 255)); im.px(x + 74, y + 6, (220, 250, 255))
    for k in range(6): im.rect(x + 100 + k * 4, y + 8, 2, 1, AMBER if k < 2 else dimc)
    # 파형 띠
    x, y, w, h = SCREEN_CELLS["strip_wave"]; cellframe(x, y, w, h)
    for k in range(2, 126):
        v = int(round(8 + 4 * np.sin(k * 0.21) * np.cos(k * 0.047) + rnd.uniform(-1, 1)))
        im.px(x + k, y + v, GREEN)
    for k in range(4, 124, 16): im.rect(x + k, y + 2, 1, 12, (14, 40, 32))
    # 레이더
    x, y, w, h = SCREEN_CELLS["radar"]; cellframe(x, y, w, h)
    cx, cy = x + 20, y + 16
    for r in (6, 11, 14):
        for t in np.linspace(0, 2 * np.pi, int(r * 7)): im.px(int(round(cx + r * np.cos(t))), int(round(cy + r * np.sin(t))), dimc if r < 14 else mid)
    for k in range(15): im.px(cx + k, cy - k // 2, CYAN)
    for px_, py_, c in ((cx - 6, cy - 5, AMBER), (cx + 8, cy + 4, RED), (cx + 3, cy - 9, GREEN)): im.rect(px_, py_, 2, 2, c)
    for r in range(5): im.rect(x + 40, y + 5 + r * 5, 18 - (r * 3) % 7, 1, mid if r else CYAN)
    # 그래프
    x, y, w, h = SCREEN_CELLS["graph"]; cellframe(x, y, w, h)
    for k in range(4): im.rect(x + 3, y + 6 + k * 6, 58, 1, (14, 34, 46))
    prev = None
    for k in range(3, 61):
        v = int(round(18 - 9 * (k / 60) ** 1.3 + 2 * np.sin(k * 0.6)))
        im.px(x + k, y + v, AMBER); im.rect(x + k, y + v + 1, 1, max(0, 28 - v - 1), (40, 30, 14) if k % 2 else (32, 24, 12))
    # 우주복 상태 (몸 윤곽 + 부위 막대)
    x, y, w, h = SCREEN_CELLS["suit"]; cellframe(x, y, w, h)
    sx, sy = x + 12, y + 4
    for dx, dy, ww, hh, c in ((3, 0, 4, 4, GREEN), (2, 5, 6, 9, GREEN), (0, 5, 2, 8, AMBER), (8, 5, 2, 8, GREEN), (2, 14, 2, 10, GREEN), (6, 14, 2, 10, RED)):
        im.rect(sx + dx, sy + dy, ww, hh, shade(c, 0.45)); im.frame(sx + dx, sy + dy, ww, hh, c)
    for k, c in enumerate((GREEN, GREEN, AMBER, RED, GREEN)):
        im.rect(x + 30, y + 5 + k * 5, 28, 2, (16, 34, 46)); im.rect(x + 30, y + 5 + k * 5, [26, 22, 14, 6, 25][k], 2, c)
    # 글줄
    x, y, w, h = SCREEN_CELLS["text"]; cellframe(x, y, w, h)
    for r in range(6):
        xx = x + 4
        while xx < x + 58:
            ln = rnd.randint(2, 7)
            if xx + ln > x + 60: break
            im.rect(xx, y + 4 + r * 4, ln, 1, CYAN if r == 0 else mid if rnd.random() < 0.8 else AMBER)
            xx += ln + 2
    # 무기 도면 (옆모습 윤곽 + 수치)
    x, y, w, h = SCREEN_CELLS["weapon"]; cellframe(x, y, w, h)
    for dx, dy, ww, hh in ((6, 10, 40, 5), (46, 11, 12, 2), (16, 15, 5, 8), (30, 15, 4, 6), (2, 11, 5, 6)):
        im.frame(x + dx, y + dy, ww, hh, CYAN)
    for k in range(5): im.rect(x + 6 + k * 10, y + 27, 6, 1, mid)
    im.rect(x + 6, y + 4, 22, 1, AMBER)
    # 막대
    x, y, w, h = SCREEN_CELLS["bars"]; cellframe(x, y, w, h)
    for k in range(9):
        hh = [12, 18, 9, 22, 15, 24, 11, 19, 6][k]
        im.rect(x + 5 + k * 6, y + 28 - hh, 4, hh, GREEN if hh < 20 else AMBER); im.rect(x + 5 + k * 6, y + 28 - hh, 4, 1, (220, 255, 230))
    im.save("ms_screen")
    # 발광 = 같은 그림에서 바탕(어두운 칸)은 꺼 둠
    e = im.a.astype(np.int32); dark = e.sum(2) < 120; e[dark] = 0
    Image.fromarray(e.astype(np.uint8), "RGB").save(os.path.join(OUT, "ms_screen_emi.png")); print("ms_screen_emi")

if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    console(); desk(); crate(); locker(); rack(); peg(); trim(); grate(); yellow(); hazard(); screen()
