# v061 주인공 기체 HERO01 아틀라스를 정거장 팔레트로 (유인 포탑 v058과 같은 방향, UV·그림 배치는 사용자 그림 그대로)
#  - 밀도는 이미 비슷함 (4.2cm/px, 정거장 5cm/px) → 크기는 그대로, 색만 바꿈
#  - 푸른 회색·남색 → 정거장 중성 회색 (밝기 순서 유지) · 진홍 띠 → 정거장 주황 #da5d0f · 갈색 녹 점 → 정거장 때(옅은 회색)
#    경고 빗금(갈색 주황) → 정거장 황토 #d39e42 · 흰 판은 정거장 흰 판 #e5e3d6 계열
#  - 흰 판 사이 짙은 이음새(2px)는 정거장 벽처럼 옅은 회색 이음새로 (둘레가 흰 판인 얇은 선만) · 큰 짙은 판·틀은 그대로 짙게
#  - 분사구 주황·노랑 (발광 맵이 빛나게 하는 곳)과 캐노피 유리 남색은 그대로
#  사용: python3 retex_hero.py <원본 png> <출력 png>   (원본 = ArtSource/Ships/hero_atlas_src.png)
import sys
import numpy as np
from PIL import Image


def C(h): return np.array([int(h[1:3], 16), int(h[3:5], 16), int(h[5:7], 16)], np.uint8)


MAP = {
    (234, 233, 227): C('#e5e3d6'),   # 흰 판
    (247, 246, 242): C('#eceade'),   # 흰 판 밝은 줄
    (207, 208, 201): C('#cfcbbf'),   # 흰 판 그늘
    (142, 149, 156): C('#9d998e'),
    (131, 139, 148): C('#898a85'),
    (120, 126, 132): C('#7f7b72'),
    (104, 111, 119): C('#7a7871'),   # 회색 판 (넓음) — 정거장 회색 판보다 조금 어둡게
    (74, 80, 88): C('#5b6062'),
    (51, 57, 64): C('#40484a'),
    (42, 47, 54): C('#2b2d33'),      # 짙은 틀 (흰 판 사이 얇은 선은 아래에서 따로)
    (27, 32, 38): C('#171520'),
    (156, 66, 68): C('#da5d0f'),     # 진홍 띠 → 정거장 주황
    (122, 49, 51): C('#ad4c10'),
    (201, 138, 58): C('#d39e42'),    # 경고 빗금 → 황토
    (155, 122, 99): C('#c5c1b6'),    # 녹 점 → 때
}
WHITE = {(234, 233, 227), (247, 246, 242), (207, 208, 201), (155, 122, 99)}
SEAM = (42, 47, 54)


def main(src, dst):
    im = np.array(Image.open(src).convert('RGB'))
    h, w, _ = im.shape
    key = im[:, :, 0].astype(np.int32) * 65536 + im[:, :, 1].astype(np.int32) * 256 + im[:, :, 2]
    def k(c): return c[0] * 65536 + c[1] * 256 + c[2]
    white = np.zeros((h, w), bool)
    for c in WHITE: white |= key == k(c)
    out = im.copy()
    for c, n in MAP.items(): out[key == k(c)] = n
    # 흰 판 사이 얇은 짙은 이음새 → 옅은 회색 (5×5 둘레의 40% 넘게 흰 판이면)
    seam = key == k(SEAM)
    pad = np.pad(white.astype(np.float32), 2)
    frac = sum(pad[dy:dy + h, dx:dx + w] for dy in range(5) for dx in range(5)) / 25.0
    thin = seam & (frac > 0.4)
    out[thin] = C('#898a85')
    Image.fromarray(out, 'RGB').save(dst)
    left = {tuple(c) for c in im.reshape(-1, 3)} - set(MAP) - {SEAM}
    print('바꾼 색', len(MAP), '· 그대로 둔 색', sorted(left), '· 옅은 이음새', int(thin.sum()), 'px')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
