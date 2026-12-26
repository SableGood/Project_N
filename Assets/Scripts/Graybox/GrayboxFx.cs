using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 잠깐 보이는 선 (탄도·불꽃·번개·고리) + 조각·연기 부르는 곳
    //  v156 조각·연기는 DotFx (3D 도트) · 선은 대형 포탑과 같은 점 디더 선(FxKit.AddLine): 끝점마다 최소 점 굵기, 사라질 때 가늘어지며 점점이
    //  v040 풀링: 수명이 끝나면 지우지 않고 꺼 두었다가 다시 씀. 장면이 바뀌어 지워진 것은 꺼낼 때 건너뜀
    public class GrayboxFx : MonoBehaviour
    {
        private float life, maxLife, w, r0;
        private LineRenderer lr;
        private Color col;
        private Vector3 center, u, v;
        private float radius;   // > 0 = 고리 (퍼짐)

        private const int PoolMax = 400, RingSeg = 28;
        private static readonly Stack<GrayboxFx> pool = new Stack<GrayboxFx>();
        private static readonly Vector3[] ringPts = new Vector3[RingSeg];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { pool.Clear(); }

        public static void Burst(Vector3 pos, float size, Color c) => DotFx.Burst(pos, size, c);

        // 연기·불 뭉치: 천천히 떠가며 커졌다 작아짐
        public static void Puff(Vector3 pos, Vector3 vel, float size, Color c, float life) => DotFx.Puff(pos, vel, size, c, life);

        public static void Line(Vector3 a, Vector3 b, Color c, float width, float duration)
        {
            Poly(new[] { a, b }, false, c, width, duration);
        }

        // 고리: 짧은 것은 퍼지며 나타남 (장 범위 표시 · 충격파)
        public static void Ring(Vector3 center, Vector3 normal, float radius, Color c, float width, float duration)
        {
            GrayboxFx f = Take(true, RingSeg, c, width, duration);
            f.u = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            f.v = Vector3.Cross(normal, f.u).normalized;
            f.center = center;
            f.radius = Mathf.Max(0.001f, radius);
            f.r0 = duration <= 0.7f ? 0.45f : 1f;
            f.Draw(1f);
        }

        // 지그재그 번개: 색 줄기 + 흰 심 + 닿은 곳 작은 섬광
        public static void Zap(Vector3 a, Vector3 b, Color c, float width, float duration)
        {
            var pts = new Vector3[7];
            float len = Vector3.Distance(a, b), jitter = len * 0.08f;
            for (int i = 0; i < pts.Length; i++)
            {
                float t = i / (pts.Length - 1f);
                pts[i] = Vector3.Lerp(a, b, t) + (i == 0 || i == pts.Length - 1 ? Vector3.zero : Random.insideUnitSphere * jitter);
            }
            Poly(pts, false, c, width * 1.5f, duration);
            Poly(pts, false, Color.Lerp(c, Color.white, 0.8f), width * 0.6f, duration * 0.8f);
            if (len > 0.3f) FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, b, Random.rotation, Vector3.one * FxKit.S(b, width * 7f, 4f), Vector3.one * FxKit.S(b, width * 2f, 2f), Color.white, new Color(c.r, c.g, c.b, 0f), Mathf.Max(0.06f, duration));
        }

        public static void Poly(Vector3[] pts, bool loop, Color c, float width, float duration)
        {
            GrayboxFx f = Take(loop, pts.Length, c, width, duration);
            f.radius = 0f;
            f.lr.SetPositions(pts);
            f.Draw(1f);
        }

        private static GrayboxFx Take(bool loop, int n, Color c, float width, float duration)
        {
            GrayboxFx f = null;
            while (f == null && pool.Count > 0) f = pool.Pop();
            if (f == null)
            {
                var go = new GameObject("FxLine");
                f = go.AddComponent<GrayboxFx>();
                f.lr = go.AddComponent<LineRenderer>();
                f.lr.useWorldSpace = true;
                f.lr.sharedMaterial = FxKit.AddLine;
                f.lr.textureMode = LineTextureMode.Stretch;
                f.lr.alignment = LineAlignment.View;
                f.lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                f.lr.receiveShadows = false;
            }
            else f.gameObject.SetActive(true);
            f.lr.loop = loop;
            f.lr.positionCount = n;
            f.col = c;
            f.w = width;
            f.maxLife = f.life = Mathf.Max(0.001f, duration);
            return f;
        }

        // k = 남은 수명 1 → 0
        private void Draw(float k)
        {
            if (radius > 0f)
            {
                float e = 1f - k, r = radius * Mathf.Lerp(r0, 1f, 1f - (1f - e) * (1f - e) * (1f - e));
                for (int i = 0; i < RingSeg; i++)
                {
                    float a = i * Mathf.PI * 2f / RingSeg;
                    ringPts[i] = center + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * r;
                }
                lr.SetPositions(ringPts);
            }
            // 화면에서 한 점보다 가늘어지지 않게 (양 끝 깊이마다 따로)
            float th = 0.4f + 0.6f * k;
            Vector3 p0 = lr.GetPosition(0), p1 = lr.GetPosition(lr.positionCount - 1);
            lr.startWidth = Mathf.Max(w * th, 1.15f * FxKit.Px(p0));
            lr.endWidth = Mathf.Max(w * th, 1.15f * FxKit.Px(p1));
            Color c = col;
            c.a = Mathf.Clamp01(col.a * Mathf.Min(1f, k * 1.8f));
            lr.startColor = lr.endColor = c;
        }

        void Update()
        {
            life -= DotFx.Dt;
            if (life > 0f) { Draw(life / maxLife); return; }
            if (pool.Count >= PoolMax) { Destroy(gameObject); return; }
            gameObject.SetActive(false);
            pool.Push(this);
        }
    }

    // v157 늘 켜 두는 선(적 조준선·빔): 굵기를 바꾸는 쪽은 그대로 두고, 그리기 직전에 한 점보다 가늘면 그만큼만 굵게
    [DefaultExecutionOrder(650)]
    public class MinLine : MonoBehaviour
    {
        private LineRenderer lr;
        private float s0 = -1f, s1 = -1f, b0, b1;
        void Awake() { lr = GetComponent<LineRenderer>(); }
        void LateUpdate()
        {
            if (lr == null || !lr.enabled || lr.positionCount < 2) return;
            if (lr.startWidth != s0) b0 = lr.startWidth;   // 부르는 쪽이 새로 정한 굵기
            if (lr.endWidth != s1) b1 = lr.endWidth;
            lr.startWidth = s0 = Mathf.Max(b0, 1.2f * FxKit.Px(lr.GetPosition(0)));
            lr.endWidth = s1 = Mathf.Max(b1, 1.2f * FxKit.Px(lr.GetPosition(lr.positionCount - 1)));
            s0 = lr.startWidth; s1 = lr.endWidth;
        }
    }
}
