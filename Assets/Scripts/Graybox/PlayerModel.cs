using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v036 플레이어(우주복) 로우폴리 모델: 블렌더에서 만든 Resources/Player/player.json을 실행 중에 메시로 만듦
    //  - 원본: ArtSource/Player (player.blend · blender_build2.py로 다시 만들고 blender_export.py로 JSON 내보냄)
    //  - 오브젝트: PlayerBody(몸) · 오리온 관절 사슬 OrionBase → OrionArm1 → OrionArm2 → OrionHead → OrionLens (피벗이 관절)
    //  - 재질: 우주복 심리스 텍스처 64×64 (한 장 = 0.5m, 면마다 상자 투영 UV) + 바이저 금속 금색 · 렌즈 · 짙은 분사구
    //  - 발밑이 모델 원점 → 캡슐(키 1.8m, 가운데가 원점)에 맞춰 0.9m 내려 붙임
    public static class PlayerModel
    {
        [Serializable] private class SubJ { public string mat; public int[] tri; }
        [Serializable] private class ObjJ { public string name; public string parent; public float[] pos; public float[] v; public float[] n; public float[] uv; public SubJ[] subs; }
        [Serializable] private class ModelJ { public ObjJ[] objects; }

        public class Rig
        {
            public Transform Root, Body, OrionBase, Arm1, Arm2, Head, Lens;
            public Renderer LensRenderer;
        }

        private static readonly Dictionary<string, string> Tex = new Dictionary<string, string>
        {
            { "fabric", "spacesuit_fabric_white_64x64" }, { "silicone", "spacesuit_silicone_white_64x64" }, { "shell", "spacesuit_metal_white_64x64" },
            { "band", "spacesuit_fabric_lightgrey_64x64" }, { "plate", "spacesuit_metal_lightgrey_64x64" },
        };
        private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        private static ModelJ model;
        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { mats.Clear(); model = null; meshes.Clear(); Last = null; }

        public static bool Has => Load() != null;

        private static ModelJ Load()
        {
            if (model != null) return model;
            TextAsset ta = Resources.Load<TextAsset>("Player/player");
            if (ta == null) { Debug.LogWarning("[PlayerModel] Resources/Player/player.json 없음"); return null; }
            model = JsonUtility.FromJson<ModelJ>(ta.text);
            return model;
        }

        public static Material Mat(string key)
        {
            if (mats.TryGetValue(key, out Material m) && m != null) return m;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(lit) { name = "Suit_" + key };
            if (Tex.TryGetValue(key, out string tn))
            {
                Texture2D t = Resources.Load<Texture2D>("Player/" + tn);
                if (t != null)
                {
                    t.filterMode = FilterMode.Point;
                    t.wrapMode = TextureWrapMode.Repeat;
                    m.SetTexture("_BaseMap", t);
                }
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", key == "shell" || key == "plate" ? 0.35f : 0.12f);
            }
            else if (key == "gold")
            {
                // 우주인 바이저 금박: 금속성 + 매끄러움 → 햇빛 하이라이트. 어두운 우주에선 비출 게 없어 갈색으로 죽으니 은은한 금빛 발광을 조금 섞음
                m.SetColor("_BaseColor", new Color(0.86f, 0.64f, 0.24f));
                m.SetFloat("_Metallic", 0.85f);
                m.SetFloat("_Smoothness", 0.82f);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetColor("_EmissionColor", new Color(0.32f, 0.22f, 0.06f));
            }
            else if (key == "lens")
            {
                m.SetColor("_BaseColor", new Color(0.1f, 0.13f, 0.18f));
                m.SetFloat("_Smoothness", 0.85f);
            }
            else
            {
                m.SetColor("_BaseColor", new Color(0.2f, 0.22f, 0.25f));
                m.SetFloat("_Smoothness", 0.3f);
            }
            mats[key] = m;
            return m;
        }

        private static Mesh MeshOf(ObjJ o)
        {
            if (meshes.TryGetValue(o.name, out Mesh mesh) && mesh != null) return mesh;
            int n = o.v.Length / 3;
            var v = new Vector3[n]; var nm = new Vector3[n]; var uv = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                v[i] = new Vector3(o.v[i * 3], o.v[i * 3 + 1], o.v[i * 3 + 2]);
                nm[i] = new Vector3(o.n[i * 3], o.n[i * 3 + 1], o.n[i * 3 + 2]);
                if (o.uv != null && o.uv.Length >= (i + 1) * 2) uv[i] = new Vector2(o.uv[i * 2], o.uv[i * 2 + 1]);
            }
            mesh = new Mesh { name = "Suit_" + o.name };
            if (n > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = v; mesh.normals = nm; mesh.uv = uv;
            mesh.subMeshCount = o.subs.Length;
            for (int s = 0; s < o.subs.Length; s++) mesh.SetTriangles(o.subs[s].tri, s);
            mesh.RecalculateBounds();
            meshes[o.name] = mesh;
            return mesh;
        }

        // parent 아래에 모델을 붙임 (offset = 모델 원점(발밑)이 놓일 자리). 콜라이더 없음
        public static Rig Build(Transform parent, Vector3 offset)
        {
            ModelJ mj = Load();
            if (mj == null || mj.objects == null) return null;
            var rig = new Rig();
            var root = new GameObject("PlayerModel").transform;
            root.SetParent(parent, false);
            root.localPosition = offset;
            rig.Root = root;
            var made = new Dictionary<string, Transform>();
            foreach (ObjJ o in mj.objects)
            {
                var go = new GameObject(o.name);
                Transform par = !string.IsNullOrEmpty(o.parent) && made.TryGetValue(o.parent, out Transform pt) ? pt : root;
                go.transform.SetParent(par, false);
                go.transform.localPosition = new Vector3(o.pos[0], o.pos[1], o.pos[2]);
                go.AddComponent<MeshFilter>().sharedMesh = MeshOf(o);
                var mr = go.AddComponent<MeshRenderer>();
                var ms = new Material[o.subs.Length];
                for (int s = 0; s < ms.Length; s++) ms[s] = Mat(o.subs[s].mat);
                mr.sharedMaterials = ms;
                made[o.name] = go.transform;
            }
            made.TryGetValue("PlayerBody", out rig.Body);
            made.TryGetValue("OrionBase", out rig.OrionBase);
            made.TryGetValue("OrionArm1", out rig.Arm1);
            made.TryGetValue("OrionArm2", out rig.Arm2);
            made.TryGetValue("OrionHead", out rig.Head);
            made.TryGetValue("OrionLens", out rig.Lens);
            if (rig.Lens != null) rig.LensRenderer = rig.Lens.GetComponent<Renderer>();
            Last = rig;
            return rig;
        }

        public static Rig Last { get; private set; }
    }
}
