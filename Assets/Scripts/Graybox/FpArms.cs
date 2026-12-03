using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v038 1인칭 팔: 플레이어 우주복과 같은 재질(PlayerModel)로 로우폴리 팔 두 개
    //  - 오른손 = 손잡이, 왼손 = 총열 덮개 밑 (재장전 땐 탄창을 따라감). 손은 우주복처럼 동그란 장갑
    //  - 팔꿈치는 카메라 기준 화면 밖 자리에 두고, 손(총에 붙음)까지 팔뚝을 이어 늘임 → 반동·흔들림에 팔이 같이 따라감
    public class FpArms
    {
        private readonly GameObject root;
        private readonly Transform[] hand = new Transform[2], arm = new Transform[2], cuff = new Transform[2];
        private static Mesh sleeve, band, glove;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { sleeve = band = glove = null; }

        public FpArms(Transform parent)
        {
            if (sleeve == null) sleeve = Prism(6, 0.036f, 0.05f, 1f, 0.4f, "FpSleeve");
            if (band == null) band = Prism(6, 0.042f, 0.042f, 0.03f, 0.03f, "FpCuff");
            if (glove == null) glove = Ball(8, 5, "FpGlove");
            root = new GameObject("FPArms");
            root.transform.SetParent(parent, false);
            for (int i = 0; i < 2; i++)
            {
                arm[i] = Part("Arm" + i, sleeve, PlayerModel.Mat("fabric"));
                cuff[i] = Part("Cuff" + i, band, PlayerModel.Mat("band"));
                hand[i] = Part("Hand" + i, glove, PlayerModel.Mat("silicone"));
                hand[i].localScale = new Vector3(0.034f, 0.04f, 0.042f);   // 둥근 장갑 (반지름)
            }
        }

        public void SetActive(bool on) { if (root.activeSelf != on) root.SetActive(on); }

        // i = 0 오른팔 · 1 왼팔. 손 가운데 · 팔꿈치 (월드), up = 카메라 위
        public void Pose(int i, Vector3 handPos, Vector3 elbow, Vector3 up)
        {
            Vector3 d = elbow - handPos;
            float len = d.magnitude;
            if (len < 1e-3f) return;
            Vector3 dir = d / len;
            Quaternion q = Quaternion.LookRotation(dir, up);
            hand[i].SetPositionAndRotation(handPos, Quaternion.LookRotation(-dir, up));
            Vector3 wrist = handPos + dir * 0.03f;
            cuff[i].SetPositionAndRotation(wrist, q);
            arm[i].SetPositionAndRotation(wrist + dir * 0.02f, q);
            arm[i].localScale = new Vector3(1f, 1f, Mathf.Max(0.05f, len - 0.05f));
        }

        private Transform Part(string name, Mesh mesh, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        // 납작 음영 삼각형 (밖을 향하게: Unity 앞면 = Cross(b-a, c-a) 쪽)
        private static void Tri(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 outward)
        {
            Vector3 fn = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(fn, outward) < 0f) { (b, c) = (c, b); (ub, uc) = (uc, ub); fn = -fn; }
            fn.Normalize();
            int k = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            n.Add(fn); n.Add(fn); n.Add(fn);
            uv.Add(ua); uv.Add(ub); uv.Add(uc);
            t.Add(k); t.Add(k + 1); t.Add(k + 2);
        }

        // 각기둥 (+z 방향, 길이 len, 굵기 r0 → r1). 우주복과 같은 질감 밀도 (한 장 0.5m), uvLen = 늘어나기 전 길이로 잡은 세로
        private static Mesh Prism(int sides, float r0, float r1, float len, float uvLen, string name)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            float arc = 2f * Mathf.PI * r1 / sides / 0.5f, vl = uvLen / 0.5f;
            for (int i = 0; i < sides; i++)
            {
                float a0 = (i + 0.5f) * Mathf.PI * 2f / sides, a1 = (i + 1.5f) * Mathf.PI * 2f / sides;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f), d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f);
                Vector3 p0 = d0 * r0, p1 = d1 * r0, p2 = d1 * r1 + Vector3.forward * len, p3 = d0 * r1 + Vector3.forward * len;
                Vector3 o = d0 + d1;
                Vector2 u0 = new Vector2(i * arc, 0f), u1 = new Vector2((i + 1) * arc, 0f), u2 = new Vector2((i + 1) * arc, vl), u3 = new Vector2(i * arc, vl);
                Tri(v, n, uv, t, p0, p1, p2, u0, u1, u2, o);
                Tri(v, n, uv, t, p0, p2, p3, u0, u2, u3, o);
            }
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        // 반지름 1 로우폴리 공 (위도 rings · 경도 segs)
        private static Mesh Ball(int segs, int rings, string name)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            Vector3 P(int i, int j)
            {
                float th = Mathf.PI * j / rings, ph = Mathf.PI * 2f * i / segs;
                return new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
            }
            Vector2 UV(int i, int j) => new Vector2(i * 0.12f, j * 0.12f);
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < segs; i++)
                {
                    Vector3 a = P(i, j), b = P(i + 1, j), c = P(i + 1, j + 1), d = P(i, j + 1);
                    Vector3 o = a + b + c + d;
                    if (j > 0) Tri(v, n, uv, t, a, b, c, UV(i, j), UV(i + 1, j), UV(i + 1, j + 1), o);
                    if (j < rings - 1) Tri(v, n, uv, t, a, c, d, UV(i, j), UV(i + 1, j + 1), UV(i, j + 1), o);
                }
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
