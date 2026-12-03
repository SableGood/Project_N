# JSON(총) → 미리보기 PNG: 면 앞쪽만 그림(뒤집힌 면 확인), 재질 색 × 조명
import json, sys, numpy as np
from PIL import Image
def render(meshes, mats, W=520, H=300, yaw=-90, pitch=10, scale=None, backface=True):
    tris = []
    for m, org in meshes:
        v = np.array(m['v']).reshape(-1, 3) + org
        n = np.array(m['n']).reshape(-1, 3)
        for s in m['subs']:
            t = np.array(s['t']).reshape(-1, 3)
            col = np.array(mats[s['m']]['col']); k = mats[s['m']]['kind']
            for a, b, c in t: tris.append((v[a], v[b], v[c], n[a] + n[b] + n[c], col, k))
    cy, sy = np.cos(np.radians(yaw)), np.sin(np.radians(yaw)); cp, sp = np.cos(np.radians(pitch)), np.sin(np.radians(pitch))
    Ry = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]]); Rx = np.array([[1, 0, 0], [0, cp, -sp], [0, sp, cp]])
    R = Rx @ Ry
    P = np.array([[R @ p for p in t[:3]] for t in tris])
    lo, hi = P.reshape(-1, 3).min(0), P.reshape(-1, 3).max(0)
    sc = scale or 0.9 * min(W / (hi[0] - lo[0]), H / (hi[1] - lo[1]))
    cx, cyy = (lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2
    img = np.full((H, W, 3), 60, np.uint8); zb = np.full((H, W), 1e9)
    L = np.array([0.4, 0.8, -0.45]); L /= np.linalg.norm(L)
    for (a, b, c), t in zip(P, tris):
        nn = R @ t[3]; nn /= (np.linalg.norm(nn) or 1)
        fn = np.cross(b - a, c - a)
        # Unity 앞면 = Cross(b-a,c-a) 쪽 (왼손 좌표, 카메라는 +z를 봄): 카메라 쪽(-z)을 보면 앞면
        if backface and fn[2] > 0: continue
        sh = 0.35 + 0.65 * max(0, nn @ L)
        col = t[4] * (1.6 if t[5] in ('glow', 'lens') else sh)
        col = np.clip(col * 255, 0, 255).astype(np.uint8)
        pts = [((p[0] - cx) * sc + W / 2, H / 2 - (p[1] - cyy) * sc, p[2]) for p in (a, b, c)]
        xs = [p[0] for p in pts]; ys = [p[1] for p in pts]
        x0, x1 = max(0, int(min(xs))), min(W - 1, int(max(xs)) + 1); y0, y1 = max(0, int(min(ys))), min(H - 1, int(max(ys)) + 1)
        if x1 < x0 or y1 < y0: continue
        X, Y = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        (ax, ay, az), (bx, by, bz), (qx, qy, qz) = pts
        d = (by - qy) * (ax - qx) + (qx - bx) * (ay - qy)
        if abs(d) < 1e-9: continue
        w0 = ((by - qy) * (X - qx) + (qx - bx) * (Y - qy)) / d; w1 = ((qy - ay) * (X - qx) + (ax - qx) * (Y - qy)) / d; w2 = 1 - w0 - w1
        m = (w0 >= 0) & (w1 >= 0) & (w2 >= 0)
        z = w0 * az + w1 * bz + w2 * qz
        sub = zb[y0:y1 + 1, x0:x1 + 1]; m &= z < sub
        sub[m] = z[m]; img[y0:y1 + 1, x0:x1 + 1][m] = col
    return Image.fromarray(img)

if __name__ == "__main__":
    ims = []
    for f in sys.argv[2:]:
        d = json.load(open(f))
        meshes = [(d['body'], 0)]
        if 'mag' in d: meshes.append((d['mag'], 0))
        spp = np.array(d.get('spp', [0, 0, 0]))
        for p in d.get('parts', []): meshes.append((p, spp if p['role'] == 'spin' else 0))
        row = [render(meshes, d['mats'], yaw=-90, pitch=0), render(meshes, d['mats'], yaw=-140, pitch=20)]
        ims.append(row)
    W, H = 520, 300
    out = Image.new('RGB', (W * 2, H * len(ims)))
    for i, row in enumerate(ims):
        for j, im in enumerate(row): out.paste(im, (j * W, i * H))
    out.save(sys.argv[1])
