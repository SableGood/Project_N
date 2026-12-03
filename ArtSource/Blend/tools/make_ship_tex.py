# v043 큰 함선·주인공 기체용 매끈한 판재 텍스처 (Resources/Ships/Tex). 흰 바탕(색은 재질이 곱함), 반복 티가 덜 나게 큰 판 + 드문 디테일
#  - panel_light: 밝은 외장 (EN06 흰 선체)   256px = 8m (3.1cm/px)
#  - panel_dark : 기계부·어두운 선체 (EN06 짙은 선체·프레임)   256px = 8m
#  - panel_band : 진영 띠 (판 이음만 조금)   128px = 4m
#  - hero_smooth: 일러스트풍 (주인공 기체) 거의 평평 + 아주 옅은 판 선   128px = 4m
#  밉맵 + 쌍선형 (멀리선 뭉개져 매끈, 가까이선 판 이음·볼트·해치가 보임)
#  실행: python ArtSource/Blend/tools/make_ship_tex.py
import os, uuid
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Resources", "Ships", "Tex")

def tile_noise(n, cells, rng, octaves=3):
    # 이어지는(타일) 값 잡음: 격자 값 → 코사인 보간, 옥타브 합
    out = np.zeros((n, n))
    amp, tot = 1.0, 0.0
    for o in range(octaves):
        c = cells * (2 ** o)
        g = rng.random((c, c))
        x = np.arange(n) * c / n
        i0 = np.floor(x).astype(int) % c; i1 = (i0 + 1) % c; f = x - np.floor(x)
        f = (1 - np.cos(f * np.pi)) * 0.5
        row = g[i0][:, i0] * (1 - f)[None, :] + g[i0][:, i1] * f[None, :]
        row2 = g[i1][:, i0] * (1 - f)[None, :] + g[i1][:, i1] * f[None, :]
        out += amp * (row * (1 - f)[:, None] + row2 * f[:, None])
        tot += amp; amp *= 0.5
    return out / tot

def split_panels(rng, x0, y0, x1, y1, minw, maxw, out):
    # 큰 사각을 나눠 판 목록 (가로·세로 번갈아, 크기가 maxw 아래면 확률로 멈춤)
    w, h = x1 - x0, y1 - y0
    if (w <= maxw and h <= maxw and rng.random() < 0.55) or (w < minw * 2 and h < minw * 2):
        out.append((x0, y0, x1, y1)); return
    if w >= h and w >= minw * 2:
        s = int(rng.integers(x0 + minw, x1 - minw + 1)); s -= s % 2
        split_panels(rng, x0, y0, s, y1, minw, maxw, out); split_panels(rng, s, y0, x1, y1, minw, maxw, out)
    elif h >= minw * 2:
        s = int(rng.integers(y0 + minw, y1 - minw + 1)); s -= s % 2
        split_panels(rng, x0, y0, x1, s, minw, maxw, out); split_panels(rng, x0, s, x1, y1, minw, maxw, out)
    else:
        out.append((x0, y0, x1, y1))

def panel_tex(n, seed, base, seam, minw, maxw, tone, rivet_p, hatch_n, vent_n, grime, pipes=0, dark_p=0.0, dark_amt=0.1, wide=999):
    rng = np.random.default_rng(seed)
    img = np.full((n, n), base, float)
    img += (tile_noise(n, 4, rng) - 0.5) * grime            # 큰 얼룩 (아주 옅게)
    img += (tile_noise(n, 32, rng, 2) - 0.5) * grime * 0.35  # 잔결
    ps = []
    split_panels(rng, 0, 0, n, n, minw, maxw, ps)
    for (x0, y0, x1, y1) in ps:
        img[y0:y1, x0:x1] += rng.uniform(-tone, tone)        # 판마다 톤 조금씩
        if dark_p > 0 and rng.random() < dark_p: img[y0:y1, x0:x1] -= dark_amt * rng.uniform(0.6, 1.0)   # v046 가끔 짙은 판 (멀리서도 보이는 큰 무늬)
    for (x0, y0, x1, y1) in ps:
        # 이음: 위·왼쪽 어두운 1px + 아래·오른쪽 밝은 1px (홈 느낌)
        img[y0, x0:x1] -= seam; img[y0:y1, x0] -= seam
        img[(y0 + 1) % n, x0 + 1:x1] += seam * 0.35; img[y0 + 1:y1, (x0 + 1) % n] += seam * 0.35
        if x1 - x0 >= wide and y1 - y0 >= wide:   # v046 큰 판 이음은 2px (밉맵에서 덜 사라짐)
            img[(y0 + 1) % n, x0:x1] -= seam * 0.8; img[y0:y1, (x0 + 1) % n] -= seam * 0.8
        # 볼트 줄 (일부 이음만)
        if rng.random() < rivet_p:
            step = int(rng.choice([6, 8, 10]))
            if rng.random() < 0.5:
                for x in range(x0 + 3, x1 - 2, step): img[(y0 + 3) % n, x] -= seam * 0.55
            else:
                for y in range(y0 + 3, y1 - 2, step): img[y, (x0 + 3) % n] -= seam * 0.55
    big = [p for p in ps if (p[2] - p[0]) >= 20 and (p[3] - p[1]) >= 20]
    rng.shuffle(big)
    # 해치: 판 안 작은 사각 테두리 + 모서리 볼트
    for (x0, y0, x1, y1) in big[:hatch_n]:
        w = int(rng.integers(8, min(28, x1 - x0 - 6))); h = int(rng.integers(8, min(24, y1 - y0 - 6)))
        hx = int(rng.integers(x0 + 3, x1 - w - 2)); hy = int(rng.integers(y0 + 3, y1 - h - 2))
        img[hy, hx:hx + w] -= seam * 0.8; img[hy + h, hx:hx + w + 1] -= seam * 0.8
        img[hy:hy + h, hx] -= seam * 0.8; img[hy:hy + h + 1, hx + w] -= seam * 0.8
        img[hy + 1:hy + h, hx + 1:hx + w] -= 0.025
        for cx, cy in ((hx + 2, hy + 2), (hx + w - 2, hy + 2), (hx + 2, hy + h - 2), (hx + w - 2, hy + h - 2)): img[cy, cx] -= seam * 0.6
    # 통풍구: 짧은 평행선 묶음
    for (x0, y0, x1, y1) in big[hatch_n:hatch_n + vent_n]:
        w = int(rng.integers(10, min(30, x1 - x0 - 6))); k = int(rng.integers(3, 6))
        vx = int(rng.integers(x0 + 3, x1 - w - 2)); vy = int(rng.integers(y0 + 3, max(y0 + 4, y1 - k * 3 - 2)))
        img[vy - 1:vy + k * 3, vx - 1:vx + w + 1] -= 0.03
        for i in range(k): img[vy + i * 3, vx:vx + w] -= seam * 0.9; img[(vy + i * 3 + 1) % n, vx:vx + w] += seam * 0.25
    # 배관 (어두운 기계부): 긴 띠 두 줄
    for _ in range(pipes):
        if rng.random() < 0.5:
            y = int(rng.integers(0, n - 6)); img[y:y + 4, :] -= 0.05; img[y, :] += seam * 0.4; img[y + 4, :] -= seam * 0.6
        else:
            x = int(rng.integers(0, n - 6)); img[:, x:x + 4] -= 0.05; img[:, x] += seam * 0.4; img[:, x + 4] -= seam * 0.6
    return np.clip(img, 0, 1)

def save(name, a):
    os.makedirs(OUT, exist_ok=True)
    p = os.path.join(OUT, name + ".png")
    Image.fromarray((np.dstack([a, a, a]) * 255).round().astype(np.uint8), "RGB").save(p)
    meta = p + ".meta"
    if not os.path.exists(meta):   # 밉맵 · 쌍선형 · 반복 (guid는 처음 한 번만)
        open(meta, "w", newline="\r\n").write(META.replace("{GUID}", uuid.uuid4().hex))
    print(name, a.shape, round(float(a.mean()), 3), round(float(a.min()), 3))

META = """fileFormatVersion: 2
guid: {GUID}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 4
    mipBias: 0
    wrapU: 0
    wrapV: 0
    wrapW: 0
  nPOTScale: 1
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {x: 0.5, y: 0.5}
  spritePixelsToUnits: 100
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 0
  alphaIsTransparency: 0
  spriteTessellationDetail: -1
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Standalone
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData:
    physicsShape: []
    bones: []
    spriteID:
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""

#  v046 멀리서 밋밋하던 것: 판마다 톤 차이 ±2% → ±6% · 가끔 짙은 판 · 큰 판 이음 2px · 큰 얼룩 2배 (가까이 디테일은 그대로)
if __name__ == "__main__":
    save("panel_light", panel_tex(256, 11, 0.92, 0.18, 18, 90, 0.06, 0.45, 5, 3, 0.11, dark_p=0.14, dark_amt=0.12, wide=40))
    save("panel_dark", panel_tex(256, 23, 0.88, 0.2, 12, 60, 0.07, 0.6, 7, 6, 0.12, pipes=2, dark_p=0.12, dark_amt=0.12, wide=36))
    save("panel_band", panel_tex(128, 31, 0.94, 0.14, 20, 70, 0.04, 0.3, 1, 0, 0.06, wide=40))
    save("hero_smooth", panel_tex(128, 41, 0.97, 0.06, 24, 100, 0.006, 0.15, 1, 0, 0.012))
