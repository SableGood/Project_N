using UnityEngine;

namespace ProjectN
{
    // v060 유인 레일건 이펙트: 레이저 포처럼 보이던 굵은 빔(2배) 대신 '쏘아 보낸 탄자' 느낌
    //  - 총구: 충격파 고리 둘 + 섬광 + 앞으로 튀는 불티
    //  - 탄자: 흰 심 + 청록 꼬리가 1,600m/s로 날아감 (지나간 자리에 나선 궤적 점이 남고 잠깐 뒤 흩어짐)
    //  - 10m마다 얇은 충격파 고리 · 지나간 길엔 옅은 이온 자국 (0.7초)
    //  - 끝(정거장 벽·사거리): 고리 + 섬광
    //  scale = 크기 (일반 2 · 급속 3연사 ~1.1) — 맞히는 판정은 MannedTurret이 이미 함 (그림만)
    public class RailFx : MonoBehaviour
    {
        private const float Speed = 1600f, HelixStep = 2.4f, RingStep = 10f;
        private Vector3 a, dir, r, u;
        private float len, head, k, nextHelix, nextRing;
        private Color col;

        public static void Play(Vector3 from, Vector3 to, float scale, Color c)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.5f) return;
            d /= len;
            GrayboxFx.Ring(from + d * 1.2f * scale, d, 1.1f * scale, c, 0.16f * scale, 0.2f);
            GrayboxFx.Ring(from + d * 2.6f * scale, d, 0.7f * scale, Color.white, 0.1f * scale, 0.14f);
            PixelFx.Play(PixelFx.Starburst, from, Vector3.zero, 0.035f * scale, null, 1.5f, 1f, c);
            for (int i = 0; i < 6; i++)
                GrayboxFx.Puff(from + d * scale, (d * Random.Range(5f, 12f) + Random.insideUnitSphere * 4f) * 0.5f * scale, 0.18f * scale, c, 0.35f);
            GrayboxFx.Line(from, to, new Color(c.r, c.g, c.b, 0.28f), 0.06f * scale, 0.7f);   // 옅은 이온 자국
            var fx = new GameObject("RailFx").AddComponent<RailFx>();
            fx.a = from; fx.dir = d; fx.len = len; fx.k = scale; fx.col = c;
            fx.r = Vector3.Cross(d, Mathf.Abs(d.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            fx.u = Vector3.Cross(fx.r, d);
            fx.nextHelix = 1f; fx.nextRing = RingStep;
        }

        void Update()
        {
            head = Mathf.Min(len, head + Speed * Time.deltaTime);
            Vector3 hp = a + dir * head;
            // 탄자: 흰 심 (짧게) + 청록 꼬리 (길게)
            GrayboxFx.Line(a + dir * Mathf.Max(0f, head - 6f * k), hp, Color.white, 0.22f * k, 0.035f);
            GrayboxFx.Line(a + dir * Mathf.Max(0f, head - 22f * k), hp, col, 0.4f * k, 0.05f);
            // 나선 궤적 (지나간 자리)
            int n = 0;
            while (nextHelix <= head && n++ < 24)
            {
                float th = nextHelix * 0.6f;
                Vector3 off = (r * Mathf.Cos(th) + u * Mathf.Sin(th)) * 0.45f * k;
                GrayboxFx.Puff(a + dir * nextHelix + off, off * 1.2f, 0.16f * k, col, 0.5f);
                nextHelix += HelixStep;
            }
            while (nextRing <= head) { GrayboxFx.Ring(a + dir * nextRing, dir, 0.55f * k, col, 0.05f * k, 0.18f); nextRing += RingStep; }
            if (head < len) return;
            GrayboxFx.Ring(hp, -dir, 1.3f * k, col, 0.14f * k, 0.28f);
            PixelFx.Play(PixelFx.Starburst, hp, Vector3.zero, 0.03f * k, null, 1.4f, 1f, Color.Lerp(col, Color.white, 0.5f));
            Destroy(gameObject);
        }
    }
}
