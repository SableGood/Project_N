using UnityEngine;

namespace ProjectN
{
    // 그레이박스용 아주 단순한 이펙트: 파편 튀기기, 잠깐 보이는 선(탄도·불꽃), 연기·불 뭉치(커졌다 작아짐)
    public class GrayboxFx : MonoBehaviour
    {
        private Vector3 vel;
        private float life, maxLife;
        private Vector3 baseScale;
        private bool isLine, isPuff;

        public static void Burst(Vector3 pos, float size, Color c)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(4 + size * 3f), 4, 14);
            Material m = GB.Unlit(c);
            for (int i = 0; i < n; i++)
            {
                float s = Random.Range(0.15f, 0.35f) * Mathf.Max(1f, size * 0.6f);
                GameObject go = GB.Prim(PrimitiveType.Cube, "Frag", null, pos + Random.insideUnitSphere * size * 0.4f, Vector3.one * s, m, Random.rotation.eulerAngles, false);
                var f = go.AddComponent<GrayboxFx>();
                f.vel = Random.onUnitSphere * Random.Range(3f, 9f);
                f.maxLife = f.life = Random.Range(0.5f, 1.1f);
                f.baseScale = go.transform.localScale;
            }
        }

        // 연기·불 뭉치: 천천히 떠가며 커졌다 작아짐
        public static void Puff(Vector3 pos, Vector3 vel, float size, Color c, float life)
        {
            GameObject go = GB.Prim(PrimitiveType.Cube, "Puff", null, pos, Vector3.one * size, GB.Unlit(c), Random.rotation.eulerAngles, false);
            var f = go.AddComponent<GrayboxFx>();
            f.vel = vel;
            f.maxLife = f.life = life;
            f.baseScale = go.transform.localScale;
            f.isPuff = true;
            go.transform.localScale = Vector3.zero;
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
            var go = new GameObject("FxLine");
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.positionCount = pts.Length;
            lr.SetPositions(pts);
            lr.startWidth = lr.endWidth = width;
            lr.sharedMaterial = GB.Unlit(c);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var f = go.AddComponent<GrayboxFx>();
            f.maxLife = f.life = duration;
            f.isLine = true;
        }

        void Update()
        {
            life -= Time.deltaTime;
            if (life <= 0f) { Destroy(gameObject); return; }
            if (isLine) return;
            transform.position += vel * Time.deltaTime;
            float t = life / maxLife;
            transform.localScale = baseScale * (isPuff ? Mathf.Sin(t * Mathf.PI) : t);
        }
    }
}
