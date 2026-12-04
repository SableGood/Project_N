using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 그레이박스용 아주 단순한 이펙트: 파편 튀기기, 잠깐 보이는 선(탄도·불꽃), 연기·불 뭉치(커졌다 작아짐)
    //  v040 풀링: 수명이 끝나면 지우지 않고 꺼 두었다가 다시 씀 (상자 조각 · 선 따로). 화재·불꽃·연기가 초당 수십 개씩 나와도
    //  오브젝트를 새로 만들지 않음. 풀이 PoolMax를 넘으면 그때만 지움. 장면이 바뀌어 지워진 것은 꺼낼 때 건너뜀
    public class GrayboxFx : MonoBehaviour
    {
        private Vector3 vel;
        private float life, maxLife;
        private Vector3 baseScale;
        private bool isLine, isPuff;
        private MeshRenderer mr;
        private LineRenderer lr;

        private const int PoolMax = 600;
        private static readonly Stack<GrayboxFx> cubes = new Stack<GrayboxFx>();
        private static readonly Stack<GrayboxFx> lines = new Stack<GrayboxFx>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { cubes.Clear(); lines.Clear(); }

        public static void Burst(Vector3 pos, float size, Color c)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(4 + size * 3f), 4, 14);
            Material m = GB.Unlit(c);
            for (int i = 0; i < n; i++)
            {
                float s = Random.Range(0.15f, 0.35f) * Mathf.Max(1f, size * 0.6f);
                GrayboxFx f = Cube(pos + Random.insideUnitSphere * size * 0.4f, Random.rotation, Vector3.one * s, m);
                f.vel = Random.onUnitSphere * Random.Range(3f, 9f);
                f.maxLife = f.life = Random.Range(0.5f, 1.1f);
                f.baseScale = f.transform.localScale;
            }
        }

        // 연기·불 뭉치: 천천히 떠가며 커졌다 작아짐
        public static void Puff(Vector3 pos, Vector3 vel, float size, Color c, float life)
        {
            GrayboxFx f = Cube(pos, Random.rotation, Vector3.one * size, GB.Unlit(c));
            f.vel = vel;
            f.maxLife = f.life = life;
            f.baseScale = f.transform.localScale;
            f.isPuff = true;
            f.transform.localScale = Vector3.zero;
        }

        public static void Line(Vector3 a, Vector3 b, Color c, float width, float duration)
        {
            Poly(new[] { a, b }, false, c, width, duration);
        }

        // 고리 (장 범위 표시)
        public static void Ring(Vector3 center, Vector3 normal, float radius, Color c, float width, float duration)
        {
            Vector3 u = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 v = Vector3.Cross(normal, u);
            var pts = new Vector3[40];
            for (int i = 0; i < pts.Length; i++)
            {
                float a = i * Mathf.PI * 2f / pts.Length;
                pts[i] = center + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * radius;
            }
            Poly(pts, true, c, width, duration);
        }

        // 지그재그 번개 (전기장)
        public static void Zap(Vector3 a, Vector3 b, Color c, float width, float duration)
        {
            var pts = new Vector3[6];
            float jitter = Vector3.Distance(a, b) * 0.08f;
            for (int i = 0; i < pts.Length; i++)
            {
                float t = i / (pts.Length - 1f);
                pts[i] = Vector3.Lerp(a, b, t) + (i == 0 || i == pts.Length - 1 ? Vector3.zero : Random.insideUnitSphere * jitter);
            }
            Poly(pts, false, c, width, duration);
        }

        public static void Poly(Vector3[] pts, bool loop, Color c, float width, float duration)
        {
            GrayboxFx f = null;
            while (f == null && lines.Count > 0) f = lines.Pop();
            if (f == null)
            {
                var go = new GameObject("FxLine");
                f = go.AddComponent<GrayboxFx>();
                f.lr = go.AddComponent<LineRenderer>();
                f.lr.useWorldSpace = true;
                f.lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                f.lr.receiveShadows = false;
            }
            else f.gameObject.SetActive(true);
            LineRenderer lr = f.lr;
            lr.loop = loop;
            lr.positionCount = pts.Length;
            lr.SetPositions(pts);
            lr.startWidth = lr.endWidth = width;
            BeamTex.Auto(lr, c, width);   // v047 단색 → 도트 무늬 (굵으면 흐르는 빔, 가늘면 가운데 심 + 흐린 가장자리)
            f.maxLife = f.life = duration;
            f.isLine = true;
            f.isPuff = false;
        }

        // 상자 조각 하나 (풀에서 꺼내거나 새로)
        private static GrayboxFx Cube(Vector3 pos, Quaternion rot, Vector3 scale, Material m)
        {
            GrayboxFx f = null;
            while (f == null && cubes.Count > 0) f = cubes.Pop();
            if (f == null)
            {
                GameObject go = GB.Prim(PrimitiveType.Cube, "Frag", null, pos, scale, m, rot.eulerAngles, false);
                f = go.AddComponent<GrayboxFx>();
                f.mr = go.GetComponent<MeshRenderer>();
            }
            else
            {
                f.transform.SetPositionAndRotation(pos, rot);
                f.transform.localScale = scale;
                f.mr.sharedMaterial = m;
                f.gameObject.SetActive(true);
            }
            f.isLine = false;
            f.isPuff = false;
            return f;
        }

        // 수명 끝: 꺼서 풀에 돌려놓음 (풀이 가득하면 지움)
        private void Recycle()
        {
            Stack<GrayboxFx> pool = isLine ? lines : cubes;
            if (pool.Count >= PoolMax) { Destroy(gameObject); return; }
            gameObject.SetActive(false);
            pool.Push(this);
        }

        void Update()
        {
            life -= Time.deltaTime;
            if (life <= 0f) { Recycle(); return; }
            if (isLine) return;
            transform.position += vel * Time.deltaTime;
            float t = life / maxLife;
            transform.localScale = baseScale * (isPuff ? Mathf.Sin(t * Mathf.PI) : t);
        }
    }
}
