using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v038 1인칭 팔: 플레이어 우주복과 같은 재질(PlayerModel)로 로우폴리 팔 두 개
    //  - 오른손 = 손잡이, 왼손 = 총열 덮개 밑 (재장전 땐 탄창을 따라감). 손은 우주복처럼 동그란 장갑
    //  - 팔꿈치는 카메라 기준 화면 밖 자리에 두고, 손(총에 붙음)까지 팔뚝을 이어 늘임 → 반동·흔들림에 팔이 같이 따라감
    //  - v057 3인칭 우주복 모델(Player_2)의 팔 메시(SuitArmR/L: 소매·팔꿈치 띠·장갑)를 그대로 복사해 씀 → 1·3인칭 손이 같은 모양
    //         팔은 한 덩어리(어깨 관절 축)라 장갑이 손잡이에 오고 팔이 화면 밖 팔꿈치 쪽으로 뻗게 돌림. 모델이 없으면 예전 로우폴리 팔
    public class FpArms
    {
        private readonly GameObject root;
        private readonly Transform[] hand = new Transform[2], arm = new Transform[2], cuff = new Transform[2];
        private static Mesh sleeve, band, glove;
        private readonly Transform[] model = new Transform[2];   // v057 우주복 팔 복사본 (어깨 관절 축)
        private bool modelTried, useModel;
        private int modelVer = -1;   // v063 슈트를 바꾸면 다시 복사
        // 팔 관절 기준 장갑 가운데 (PlayerAnim.HandLocal과 같음) · 왼팔은 거울
        private static readonly Vector3[] HandAt = { new Vector3(0.31f, -0.53f, 0.09f), new Vector3(-0.31f, -0.53f, 0.09f) };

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

        // v057 우주복 팔 복사 (처음 쓸 때 한 번, 플레이어 모델이 만들어진 뒤)
        private void TryModel()
        {
            if (modelTried && modelVer == PlayerModel.Version) return;
            PlayerModel.Rig rig = PlayerModel.Last;
            if (rig == null) return;
            if (modelTried)
                for (int i = 0; i < 2; i++) if (model[i] != null) { Object.Destroy(model[i].gameObject); model[i] = null; }
            modelTried = true;
            modelVer = PlayerModel.Version;
            Transform[] src = { rig.ArmR, rig.ArmL };
            if (src[0] == null || src[1] == null) return;
            // v167 3인칭 팔이 굽혀져 있어도 1인칭 팔은 곧은 모양에서 베낌
            Quaternion fr = rig.ForeR != null ? rig.ForeR.localRotation : Quaternion.identity, fl = rig.ForeL != null ? rig.ForeL.localRotation : Quaternion.identity;
            if (rig.ForeR != null) rig.ForeR.localRotation = Quaternion.identity;
            if (rig.ForeL != null) rig.ForeL.localRotation = Quaternion.identity;
            for (int i = 0; i < 2; i++)
            {
                var pivot = new GameObject(i == 0 ? "SuitArmR_FP" : "SuitArmL_FP").transform;
                pivot.SetParent(root.transform, false);
                Matrix4x4 inv = src[i].worldToLocalMatrix;
                foreach (MeshRenderer r in src[i].GetComponentsInChildren<MeshRenderer>(true))
                {
                    MeshFilter f = r.GetComponent<MeshFilter>();
                    if (f == null || f.sharedMesh == null) continue;
                    Matrix4x4 rel = inv * r.localToWorldMatrix;
                    var go = new GameObject(r.name + "_FP");
                    go.transform.SetParent(pivot, false);
                    go.transform.localPosition = rel.GetColumn(3);
                    go.transform.localRotation = rel.rotation;
                    go.transform.localScale = rel.lossyScale;
                    go.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = r.sharedMaterials;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
                model[i] = pivot;
            }
            if (rig.ForeR != null) rig.ForeR.localRotation = fr;
            if (rig.ForeL != null) rig.ForeL.localRotation = fl;
            useModel = true;
            for (int i = 0; i < 2; i++) { arm[i].gameObject.SetActive(false); cuff[i].gameObject.SetActive(false); hand[i].gameObject.SetActive(false); }
        }

        // i = 0 오른팔 · 1 왼팔. 손 가운데 · 팔꿈치 (월드), up = 카메라 위
        public void Pose(int i, Vector3 handPos, Vector3 elbow, Vector3 up)
        {
            TryModel();
            if (useModel && model[i] != null)
            {
                // 장갑 가운데가 손 자리에, 팔은 팔꿈치(화면 밖) 쪽으로 곧게. 팔의 앞(+Z)이 카메라 위를 보게 (총을 앞으로 든 팔)
                Vector3 hl = HandAt[i];
                Vector3 dW = handPos - elbow;
                if (dW.sqrMagnitude < 1e-6f) return;
                dW.Normalize();
                Quaternion qm = Quaternion.LookRotation(dW, up) * Quaternion.Inverse(Quaternion.LookRotation(hl.normalized, Vector3.forward));
                model[i].SetPositionAndRotation(handPos - qm * hl, qm);
                return;
            }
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
