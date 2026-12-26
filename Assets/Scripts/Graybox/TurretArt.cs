using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v151 요격 모듈 포탑 27종 (사용자 12-25: 지상 전차 포탑 셋을 돌려쓰던 것 → 진지한 근미래, 실제 함정의 근접 방어 포처럼)
    //  - 모델: Resources/Turret/T/<코드>.json — mesh[0] 받침 · mesh[1] 좌우로 도는 몸통 · mesh[2] 위아래로 도는 포 · spin = 회전 총열 · piv = 포 축 · muz = 총구 (포 축 기준)
    //  - 그림: Resources/Turret/TurretAtlas.json 한 장 (PNG를 글자로 담음 → 가져오기 설정과 상관없이 점 필터) · 1도트 = 5cm
    //  - 만드는 도구: ArtSource/Blend/tools/turrets/ (kit2.py · tur2.py · export.py)
    //  - 포(Gun)는 Pitch 아래 따로 → 쏠 때 뒤로 밀리는 반동 (TurretModule)
    public class TurretRig
    {
        public Transform Root, Yaw, Pitch, Gun;
        public readonly List<Transform> Muzzles = new List<Transform>();
        public readonly List<Transform> Spinners = new List<Transform>();
        public readonly List<float> SpinSpeeds = new List<float>();
    }

    public static class TurretArt
    {
        [Serializable] private class GlowJ { public string c; public int[] t; }
        [Serializable] private class MeshJ { public float[] v; public float[] uv; public int[] t; public GlowJ[] g; }
        [Serializable] private class SpinJ { public float[] piv; public float speed; public MeshJ mesh; }
        [Serializable] private class ModelJ { public string code; public float[] piv; public float[] muz; public MeshJ[] mesh; public SpinJ[] spin; }
        [Serializable] private class AtlasJ { public string png; }

        public const string Fallback = "TR010";
        private static readonly Dictionary<string, ModelJ> models = new Dictionary<string, ModelJ>();
        private static readonly Dictionary<MeshJ, Mesh> meshes = new Dictionary<MeshJ, Mesh>();
        private static Material atlas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { models.Clear(); meshes.Clear(); atlas = null; }

        private static ModelJ Model(string code)
        {
            if (models.TryGetValue(code, out ModelJ m)) return m;
            TextAsset ta = Resources.Load<TextAsset>("Turret/T/" + code);
            m = ta != null ? JsonUtility.FromJson<ModelJ>(ta.text) : null;
            if (m == null || m.mesh == null || m.mesh.Length < 3)
            {
                Debug.LogWarning("[TurretArt] Resources/Turret/T/" + code + ".json 없음");
                m = code == Fallback ? null : Model(Fallback);
            }
            models[code] = m;
            return m;
        }

        private static Material Atlas()
        {
            if (atlas != null) return atlas;
            atlas = GB.Lit(Color.white, 0.2f);
            TextAsset ta = Resources.Load<TextAsset>("Turret/TurretAtlas");
            AtlasJ j = ta != null ? JsonUtility.FromJson<AtlasJ>(ta.text) : null;
            if (j != null && !string.IsNullOrEmpty(j.png))
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "TurretAtlas" };
                ImageConversion.LoadImage(t, Convert.FromBase64String(j.png), true);
                t.filterMode = FilterMode.Point;
                t.wrapMode = TextureWrapMode.Clamp;
                atlas.SetTexture("_BaseMap", t);
            }
            else atlas.SetColor("_BaseColor", new Color(0.7f, 0.69f, 0.66f));
            return atlas;
        }

        private static Vector3 V(float[] a, int i) => a != null && a.Length >= i * 3 + 3 ? new Vector3(a[i * 3], a[i * 3 + 1], a[i * 3 + 2]) : Vector3.zero;

        private static Mesh MeshOf(MeshJ j)
        {
            if (meshes.TryGetValue(j, out Mesh m) && m != null) return m;
            int n = j.v.Length / 3, glows = j.g != null ? j.g.Length : 0;
            var v = new Vector3[n];
            var uv = new Vector2[n];
            for (int i = 0; i < n; i++) { v[i] = V(j.v, i); uv[i] = new Vector2(j.uv[i * 2], j.uv[i * 2 + 1]); }
            m = new Mesh { name = "Turret", vertices = v, uv = uv, subMeshCount = 1 + glows };
            m.SetTriangles(j.t ?? new int[0], 0);
            for (int i = 0; i < glows; i++) m.SetTriangles(j.g[i].t, 1 + i);
            m.RecalculateNormals();   // 면마다 점을 따로 두어 각진 명암
            m.RecalculateBounds();
            meshes[j] = m;
            return m;
        }

        private static Transform Part(string name, Transform parent, MeshJ j)
        {
            Transform t = Node(name, parent, Vector3.zero);
            if (j == null || j.v == null || j.v.Length < 9) return t;
            var mats = new Material[1 + (j.g != null ? j.g.Length : 0)];
            mats[0] = Atlas();
            for (int i = 1; i < mats.Length; i++) mats[i] = GB.Unlit(ColorUtility.TryParseHtmlString("#" + j.g[i - 1].c, out Color c) ? c : Color.white);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = MeshOf(j);
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return t;
        }

        private static Transform Node(string name, Transform parent, Vector3 at)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        // 포탑 하나 (parent 아래 · 받침 바닥 = 원점 · 앞 = +z)
        public static TurretRig Build(string code, Transform parent)
        {
            var rig = new TurretRig { Root = Node("Turret_" + code, parent, Vector3.zero) };
            ModelJ m = Model(string.IsNullOrEmpty(code) ? Fallback : code);
            if (m == null) { rig.Yaw = rig.Pitch = rig.Gun = rig.Root; rig.Muzzles.Add(rig.Root); return rig; }
            Part("Base", rig.Root, m.mesh[0]);
            rig.Yaw = Part("Yaw", rig.Root, m.mesh[1]);
            rig.Pitch = Node("Pitch", rig.Yaw, V(m.piv, 0));
            rig.Gun = Part("Gun", rig.Pitch, m.mesh[2]);
            if (m.spin != null)
                foreach (SpinJ s in m.spin)
                {
                    Transform t = Part("Rotor", rig.Gun, s.mesh);
                    t.localPosition = V(s.piv, 0);
                    rig.Spinners.Add(t);
                    rig.SpinSpeeds.Add(s.speed);
                }
            for (int i = 0; m.muz != null && i < m.muz.Length / 3; i++) rig.Muzzles.Add(Node("Muzzle", rig.Gun, V(m.muz, i)));
            if (rig.Muzzles.Count == 0) rig.Muzzles.Add(rig.Gun);
            return rig;
        }
    }
}
