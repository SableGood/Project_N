using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v202 모함 초광속 도약 (사용자 12-26: 앵글과 모션은 좋은데 워프 효과가 단순 도형 하나 같음)
    //  예전 = 배 전체를 열 배로 늘린 뒤 공 + 별 + 고리 하나. 지금 = 배가 제 모양 그대로 빛줄기로 풀려 뽑혀 나감
    //  - 충전(Spool): 선체를 훑는 끊어진 고리 · 겉면을 타고 흐르는 빛 · 둘레에서 빨려 드는 빛 → 마지막 0.2초 선체가 점점이 달아오름
    //  - 도약(Depart): 겉면 위 230곳에서 빛줄기 (뒤쪽이 늦게 풀림) + 점으로 흩어지는 허상 셋 + 끊어진 충격 고리 둘 + 떠도는 불티 + 멀리 사라진 점의 반짝임
    //  - 도착(Arrive): 거꾸로 — 멀리 반짝임 → 빛줄기가 몰려와 배 모양으로 모임 → 앞으로 밀려 나가는 고리·불티 · 달아오른 선체가 식음
    //  쓰는 곳: 출격 연출 ③ · 정거장 회수 ①③ · 모함 지원 · 모함 호위 (배의 움직임과 카메라는 그대로)
    public static class JumpFx
    {
        public const float Slide = 0.3f;    // 도약·도착에 걸리는 시간 (모함이 미끄러지는 동안)
        private static readonly Color Hot = new Color(0.93f, 0.98f, 1f), Mid = new Color(0.36f, 0.7f, 1f), End = new Color(0.12f, 0.26f, 0.75f);
        private static readonly Color Pale = new Color(0.67f, 0.85f, 1f);
        private static Mesh ghost;
        private static readonly Mesh[] arc = new Mesh[3];
        private static Vector3[] pts;        // 선체 겉면 위 점 (배 기준 · 면적만큼 고르게)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { ghost = null; pts = null; arc[0] = arc[1] = arc[2] = null; }

        private static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);
        private static float R(float a, float b) => Random.Range(a, b);
        private static Vector3 Hull() => pts[Random.Range(0, pts.Length)];
        private static Mesh Arc() => arc[Random.Range(0, 3)];

        // 겉모습 메시 하나로 (재질 칸을 합침 → 조각 하나로 그릴 수 있음) · 겉면 점 · 고리 조각
        private static bool Ready(Mothership m)
        {
            if (m == null) return false;
            if (ghost != null && pts != null) return true;
            MeshFilter hull = null;
            foreach (MeshFilter f in m.GetComponentsInChildren<MeshFilter>(true)) if (f.name == "Hull") { hull = f; break; }
            if (hull == null || hull.sharedMesh == null) return false;
            Vector3 off = hull.transform.localPosition;
            Vector3[] v = hull.sharedMesh.vertices;
            var c = new Color[v.Length];
            for (int i = 0; i < v.Length; i++) { v[i] += off; c[i] = Color.white; }
            int[] t = hull.sharedMesh.triangles;   // 모든 재질 칸을 이어서
            ghost = new Mesh { name = "JumpGhost" };
            if (v.Length > 65000) ghost.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            ghost.vertices = v; ghost.colors = c; ghost.normals = hull.sharedMesh.normals;
            ghost.uv = new Vector2[v.Length];
            ghost.SetTriangles(t, 0);
            ghost.RecalculateBounds();

            var sum = new float[t.Length / 3];
            float all = 0f;
            for (int i = 0; i < sum.Length; i++)
            {
                Vector3 a = v[t[i * 3]], b = v[t[i * 3 + 1]], d = v[t[i * 3 + 2]], g = (a + b + d) / 3f;
                if (Mathf.Abs(g.x) > 8f || Mathf.Abs(g.y) > 12f) all += Vector3.Cross(b - a, d - a).magnitude;   // 배 안쪽 방은 뺌
                sum[i] = all;
            }
            pts = new Vector3[700];
            for (int k = 0; k < pts.Length; k++)
            {
                int i = System.Array.BinarySearch(sum, (k + 0.5f) / pts.Length * all);
                if (i < 0) i = Mathf.Min(~i, sum.Length - 1);
                float p = Random.value, q = Random.value;
                if (p + q > 1f) { p = 1f - p; q = 1f - q; }
                Vector3 a = v[t[i * 3]];
                pts[k] = a + (v[t[i * 3 + 1]] - a) * p + (v[t[i * 3 + 2]] - a) * q;
            }
            float[] deg = { 12f, 24f, 40f };
            for (int i = 0; i < 3; i++) arc[i] = MakeArc(deg[i]);
            return true;
        }

        // 고리 한 조각 (반지름 1 · 가운데 0 · 양 끝이 옅어짐)
        private static Mesh MakeArc(float deg)
        {
            const int n = 4;
            var v = new Vector3[(n + 1) * 2]; var c = new Color[v.Length]; var t = new int[n * 6];
            for (int i = 0; i <= n; i++)
            {
                float u = i / (float)n * 2f - 1f, a = u * deg * 0.5f * Mathf.Deg2Rad, e = 1f - 0.75f * Mathf.Abs(u);
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                v[i * 2] = d * 0.965f; v[i * 2 + 1] = d;
                c[i * 2] = new Color(1f, 1f, 1f, e * 0.7f); c[i * 2 + 1] = new Color(1f, 1f, 1f, e);
                if (i == n) continue;
                int b = i * 2, k = i * 6;
                t[k] = b; t[k + 1] = b + 1; t[k + 2] = b + 3; t[k + 3] = b; t[k + 4] = b + 3; t[k + 5] = b + 2;
            }
            var nm = new Vector3[v.Length]; var uv = new Vector2[v.Length];
            for (int i = 0; i < nm.Length; i++) nm[i] = Vector3.back;
            var m = new Mesh { name = "JumpArc" };
            m.vertices = v; m.colors = c; m.normals = nm; m.uv = uv; m.triangles = t;
            m.RecalculateBounds();
            return m;
        }

        private static FxPiece Line(Vector3 p, Quaternion q, float w0, float l0, float w1, float l1, Color a, Color b, float life) =>
            FxPiece.Spawn(FxKit.Spike, FxKit.AddFlat, p, q, new Vector3(w0, w0, l0), new Vector3(w1, w1, l1), a, b, life);
        private static FxPiece Hoop(Vector3 p, Quaternion rot, float roll, float r0, float r1, Color a, Color b, float life) =>
            FxPiece.Spawn(Arc(), FxKit.AddFlat, p, rot * Quaternion.Euler(0f, 0f, roll), new Vector3(r0, r0, 1f), new Vector3(r1, r1, 1f), a, b, life);

        // 충전: 도약 1초쯤 전부터 매 프레임 · k 0 → 1 · vel = 배가 나아가는 속도 (조각이 뒤처지지 않게)
        private static float nHull, nPull, nHoop;
        public static void Spool(Mothership m, float k, Vector3 vel = default)
        {
            if (k <= 0f || !Ready(m)) return;
            float dt = DotFx.Dt;
            if (dt <= 0f) return;
            Transform s = m.transform;
            Vector3 f = s.forward;
            Quaternion rot = s.rotation;
            nHull = Mathf.Min(nHull + dt * (50f + 420f * k * k), 24f);
            for (; nHull >= 1f; nHull -= 1f)
            {
                Vector3 h = Hull(), p = s.TransformPoint(new Vector3(h.x * 1.04f, h.y * 1.05f, h.z));
                float w = FxKit.S(p, 0.8f, 1.6f), l = FxKit.S(p, 8f + 20f * k, 6f);
                Line(p, rot, w, l * 0.5f, w, l * 1.4f, A(Mid, 0.9f), A(Hot, 0.2f), 0.3f * R(0.7f, 1.3f))?.Move(f * ((40f + 220f * k) * R(0.7f, 1.3f)) + vel);
            }
            nPull = Mathf.Min(nPull + dt * (10f + 46f * k), 8f);
            for (; nPull >= 1f; nPull -= 1f)
            {
                Vector3 d = Random.onUnitSphere;
                float far = R(60f, 130f), life = 0.36f * R(0.8f, 1.2f);
                Vector3 q = s.TransformPoint(new Vector3(d.x * 43f, d.y * 35f, d.z * 112f)), o = s.TransformDirection(new Vector3(d.x * far, d.y * far, d.z * far * 0.5f + R(-90f, 0f)));
                float w = FxKit.S(q, 0.6f, 1.1f), l = FxKit.S(q, 20f, 6f);
                Line(q + o, Quaternion.LookRotation(-o), w, l * 0.5f, w * 0.6f, l * 1.2f, A(Mid, 0.4f), A(Hot, 0.95f), life)?.Move(-o / life + vel);
            }
            nHoop -= dt;
            if (nHoop <= 0f && k > 0.15f)
            {
                nHoop = 0.24f - 0.13f * k;
                float life = 0.4f - 0.18f * k, roll = R(0f, 360f);
                for (int i = 0; i < 10; i++)
                    Hoop(s.position - f * 134f, rot, roll + i * 36f + R(-4f, 4f), 58f, 48f, A(Mid, 0.25f), A(Hot, 0.95f), life)?.Move(f * (268f / life) + vel);
            }
            if (k > 0.78f) JumpShell.On(m, ghost).K = Mathf.InverseLerp(0.78f, 1f, k);
        }

        // 도약: 떠나는 순간 한 번 (배 자리 = 지금)
        public static void Depart(Mothership m)
        {
            if (!Ready(m)) return;
            Transform s = m.transform;
            Vector3 p0 = s.position, f = s.forward;
            Quaternion rot = s.rotation;
            float[] gd = { 0f, 60f, 170f }, ga = { 0.62f, 0.4f, 0.3f }, gl = { 0.62f, 0.34f, 0.26f };
            for (int i = 0; i < 3; i++)
                FxPiece.Spawn(ghost, FxKit.AlphaSoft, p0 + f * gd[i], rot, new Vector3(1f, 1f, 1.05f + 0.2f * i), new Vector3(0.86f, 0.86f, 1.3f + 0.5f * i), A(Pale, ga[i]), A(End, 0f), gl[i])
                    ?.Move(f * (24f + 90f * i), 1.5f).Mid(A(Mid, ga[i] * 0.6f), 0.35f).Delay(Slide * Mathf.Pow(gd[i] / 2500f, 1f / 3f));
            for (int i = 0; i < 230; i++)
            {
                Vector3 h = Hull(), p = s.TransformPoint(h);
                float e = Mathf.Clamp01((h.z + 127f) / 254f), w = FxKit.S(p, R(0.4f, 1.3f), 1.05f), l = R(60f, 190f) * (1f + 1.2f * Mathf.Pow(Random.value, 3f));
                Line(p, rot, w, 14f, w * 0.5f, l * 2f, Hot, A(End, 0f), R(0.26f, 0.62f) + 0.18f * (1f - e))
                    ?.Ease(2f).Mid(A(Mid, 0.9f), 0.45f).Move(f * R(300f, 1500f), 1.6f).Delay(R(0f, 0.05f) + 0.1f * (1f - e));
            }
            for (int i = 0; i < 5; i++)   // 길게 남는 자취
            {
                Vector3 p = s.TransformPoint(new Vector3(R(-30f, 30f), R(-22f, 22f), -60f));
                float w = FxKit.S(p, 0.9f, 1.1f);
                Line(p, rot, w, 300f, w * 0.4f, 1500f, A(Hot, 0.9f), A(End, 0f), R(0.8f, 1.25f))?.Ease(3f).Mid(A(Mid, 0.55f), 0.35f).Delay(0.08f);
            }
            for (int i = 0; i < 12; i++) Hoop(p0 + f * 10f, rot, i * 30f + R(-10f, 10f), 50f, 140f * R(0.88f, 1.12f), Hot, A(End, 0f), 0.7f * R(0.75f, 1.2f))?.Ease(3f).Mid(A(Mid, 0.8f), 0.35f).Move(f * (20f * R(0.7f, 1.3f)), 1.5f).Delay(0.07f);
            for (int i = 0; i < 9; i++) Hoop(p0 + f * 70f, rot, i * 40f + R(-10f, 10f), 40f, 92f * R(0.88f, 1.12f), Hot, A(End, 0f), 0.95f * R(0.75f, 1.2f))?.Ease(3f).Mid(A(Mid, 0.8f), 0.35f).Move(f * (170f * R(0.7f, 1.3f)), 1.5f).Delay(0.12f);
            for (int i = 0; i < 80; i++)
            {
                float d = Mathf.Pow(Random.value, 1.7f) * 560f;
                Drift(p0 + f * (d - 100f), s, 28f, 22f, f * R(5f, 46f), R(0.9f, 2.4f), 0.5f, 0.05f + d / 2500f * 0.3f);
            }
            Vector3 far = p0 + f * 1500f;
            float z = FxKit.S(far, 30f, 17f);
            Quaternion sr = rot * Quaternion.Euler(0f, 0f, 20f);
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, far, sr, Vector3.one * z * 0.25f, Vector3.one * z, Hot, Hot, 0.09f)?.Delay(0.27f);
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, far, sr, Vector3.one * z, Vector3.zero, Hot, A(Mid, 0.9f), 0.42f)?.Delay(0.36f);
            FxLight.Pulse(p0 + f * 40f + Vector3.up * 30f, Mothership.IonBlue, 6f, 420f, 0.5f);
            JumpShell.Off(m);
        }

        // 도착: T초 뒤 at에 섬
        public static void Arrive(Mothership m, Vector3 at, float T)
        {
            if (!Ready(m)) return;
            T = Mathf.Max(0.1f, T);
            Transform s = m.transform;
            Vector3 f = s.forward;
            Quaternion rot = s.rotation;
            Vector3 far = at - f * 1300f;
            float z = FxKit.S(far, 30f, 15f);
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, far, rot * Quaternion.Euler(0f, 0f, 20f), Vector3.one * z * 0.3f, Vector3.one * z, Hot, A(Mid, 0.8f), Mathf.Max(0.12f, T * 0.4f));
            for (int i = 0; i < 190; i++)
            {
                Vector3 p = at + rot * Hull();
                float t = T * R(0.5f, 0.98f), d = R(350f, 1200f), w = FxKit.S(p, R(0.5f, 1.3f), 1.05f);
                Line(p - f * d, rot, w * 0.5f, R(150f, 380f), w, 16f, A(End, 0.35f), Hot, t)?.Mid(A(Mid, 0.8f), 0.5f).Move(f * (d / t));
            }
            float[] gd = { 30f, 120f }, ga = { 0.45f, 0.3f }, gl = { 0.5f, 0.34f };
            for (int i = 0; i < 2; i++)
                FxPiece.Spawn(ghost, FxKit.AlphaSoft, at - f * gd[i], rot, new Vector3(0.92f, 0.92f, 1.3f + 0.3f * i), new Vector3(1f, 1f, 1.05f), A(Pale, ga[i]), A(End, 0f), gl[i])
                    ?.Move(f * (26f + 60f * i), 2f).Mid(A(Mid, ga[i] * 0.6f), 0.35f).Delay(T * 0.82f);
            for (int i = 0; i < 12; i++) Hoop(at + f * 40f, rot, i * 30f + R(-10f, 10f), 52f, 118f * R(0.88f, 1.12f), Hot, A(End, 0f), R(0.55f, 0.9f))?.Ease(3f).Mid(A(Mid, 0.8f), 0.35f).Move(f * R(60f, 190f), 1.8f).Delay(T * 0.95f);
            for (int i = 0; i < 56; i++) Drift(at + f * R(-150f, 130f), s, 32f, 25f, f * R(20f, 110f), R(0.8f, 2.1f), 0.7f, T * R(0.85f, 1.05f));
            JumpShell.On(m, ghost).Cool(T * 0.9f);
        }

        // 떠도는 불티 하나 (배 단면 둘레에 흩어짐)
        private static void Drift(Vector3 c, Transform s, float rx, float ry, Vector3 v, float life, float drag, float delay)
        {
            float a = R(0f, Mathf.PI * 2f), r = Mathf.Sqrt(-2f * Mathf.Log(Mathf.Max(1e-3f, Random.value)));
            Vector3 o = s.TransformDirection(new Vector3(Mathf.Cos(a) * r * rx, Mathf.Sin(a) * r * ry, 0f)), p = c + o;
            v += o.normalized * R(3f, 16f);
            float w = FxKit.S(p, 0.6f, 1.3f), l = FxKit.S(p, 3.6f, 2.6f);
            Line(p, Quaternion.LookRotation(v), w, l, w * 0.8f, l * 0.5f, Hot, A(Mid, 0f), life)?.Move(v, drag).Hold(0.45f).Delay(delay);
        }
    }

    // 달아오른 선체: 배와 똑같은 메시를 점 디더 더하기 빛으로 한 겹 (K = 점의 양)
    public class JumpShell : MonoBehaviour
    {
        public float K;                      // 0 ~ 1 (부르는 쪽이 매 프레임 · Cool이면 저절로 식음)
        private float cool = -1f, wait;
        private MeshRenderer mr;
        private static MaterialPropertyBlock mpb;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public static JumpShell On(Mothership m, Mesh mesh)
        {
            JumpShell j = m.GetComponentInChildren<JumpShell>(true);
            if (j == null)
            {
                var go = new GameObject("JumpShell");
                go.transform.SetParent(m.transform, false);
                go.transform.localScale = Vector3.one * 1.004f;
                go.AddComponent<NoTint>();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                j = go.AddComponent<JumpShell>();
                j.mr = go.AddComponent<MeshRenderer>();
                j.mr.sharedMaterial = FxKit.AddSoft;
                j.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                j.mr.receiveShadows = false;
            }
            j.gameObject.SetActive(true);
            j.cool = -1f;
            j.Apply();
            return j;
        }
        public static void Off(Mothership m) { JumpShell j = m != null ? m.GetComponentInChildren<JumpShell>(true) : null; if (j != null) { j.K = 0f; j.gameObject.SetActive(false); } }
        public void Cool(float after) { cool = 0.6f; wait = after; K = 0f; Apply(); }   // after초 뒤 확 달아올랐다가 식음

        void LateUpdate()
        {
            if (cool >= 0f)
            {
                float dt = DotFx.Dt;
                if (wait > 0f) { wait -= dt; K = wait > 0f ? 0f : 1f; }
                else { K -= dt / cool; if (K <= 0f) { gameObject.SetActive(false); return; } }
            }
            Apply();
        }
        private void Apply()
        {
            if (mr == null) return;
            mr.enabled = K > 0.01f;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            mpb.SetColor(ColorId, new Color(0.18f, 0.35f, 0.5f, 0.6f * Mathf.Clamp01(K)));
            mr.SetPropertyBlock(mpb);
        }
    }
}
