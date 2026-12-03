using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 요격 모듈 포탑 = Project_D 포탑 모델 + 강화 부품 (외형까지 Project_D 그대로, 색만 정거장 테마)
    //  - 모델: Resources/Turret/TR010·TR020·TR030.json (프리팹 계층: 이름·부모·로컬 변환·ProBuilder 메시·텍스처), 텍스처는 다시 칠함
    //  - 강화 부품: Resources/Turret/TurretParts.json (Project_D TurretParts에서 요격 갈래만): 숨길 원래 조각 · 머리에 붙는 부품(돌아가는 포신 포함) · 새 총구
    //  - 머리 크기는 Project_D 단계 배율 (1 · 1.06 · 1.12 · 1.2)
    //  - 우주에선 위로도 쏴야 해서 머리를 좌우(Yaw) + 위아래(Pitch, 머리 가운데 높이 기준)로 돌림
    public class TurretRig
    {
        public Transform Root, Yaw, Pitch, Head, PartsRoot;
        public readonly List<Transform> Muzzles = new List<Transform>();
        public readonly List<Transform> Spinners = new List<Transform>();
        public readonly List<Vector3> SpinAxes = new List<Vector3>();
        public readonly List<float> SpinSpeeds = new List<float>();
    }

    public static class TurretArt
    {
        [Serializable] private class SubJ { public string mat; public int[] tri; }
        [Serializable] private class MeshJ { public float[] v; public float[] uv; public SubJ[] subs; }
        [Serializable] private class NodeJ { public string name; public int parent; public float[] p; public float[] r; public float[] s; public MeshJ mesh; }
        [Serializable] private class ModelJ { public string name; public NodeJ[] nodes; public int head; public int[] muzzles; }
        [Serializable] private class PartJ { public string to; public bool spin; public float[] pivot; public float[] axis; public float speed; public MeshJ mesh; }
        [Serializable] private class CopyJ { public MeshJ mesh; }
        [Serializable] private class UpJ { public string code; public string turret; public string[] hide; public float[] muzzle; public PartJ[] parts; public CopyJ[] copy; }
        [Serializable] private class TexJ { public string key; public string png; public bool decal; }
        [Serializable] private class PartsJ { public TexJ[] tex; public UpJ[] nodes; }

        private static readonly float[] StageScale = { 1f, 1f, 1.06f, 1.12f, 1.2f };
        private static readonly Dictionary<string, ModelJ> models = new Dictionary<string, ModelJ>();
        private static Dictionary<string, UpJ> ups;
        private static Dictionary<string, TexJ> upTex;
        private static readonly Dictionary<MeshJ, Mesh> meshes = new Dictionary<MeshJ, Mesh>();
        private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Texture2D> partTex = new Dictionary<string, Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { models.Clear(); ups = null; upTex = null; meshes.Clear(); mats.Clear(); partTex.Clear(); }

        private static ModelJ Model(string name)
        {
            if (models.TryGetValue(name, out ModelJ m)) return m;
            TextAsset ta = Resources.Load<TextAsset>("Turret/" + name);
            m = ta != null ? JsonUtility.FromJson<ModelJ>(ta.text) : null;
            if (m == null) Debug.LogWarning("[TurretArt] Resources/Turret/" + name + ".json 없음");
            models[name] = m;
            return m;
        }

        private static UpJ Up(string code)
        {
            if (ups == null)
            {
                ups = new Dictionary<string, UpJ>();
                upTex = new Dictionary<string, TexJ>();
                TextAsset ta = Resources.Load<TextAsset>("Turret/TurretParts");
                PartsJ p = ta != null ? JsonUtility.FromJson<PartsJ>(ta.text) : null;
                if (p != null)
                {
                    if (p.nodes != null) foreach (UpJ u in p.nodes) if (u != null && u.code != null) { ups[u.code] = u; if (u.code.StartsWith("TR032")) BigBarrel(u); }
                    if (p.tex != null) foreach (TexJ t in p.tex) if (t != null && t.key != null) upTex[t.key] = t;
                }
            }
            return code != null && ups.TryGetValue(code, out UpJ j) ? j : null;
        }

        private static bool HasMesh(MeshJ j) => j != null && j.v != null && j.v.Length >= 9 && j.subs != null && j.subs.Length > 0;

        // v027 대물 저격 줄기(TR032…): 작아서 안 보여 포신(z ≥ 0.45, 포탑 앞쪽)만 길이·굵기 1.5배. 포신 축(y -0.04) 기준으로 키우고 총구도 같이 옮김
        //  옆 조준경 상자(z < 0.4)는 그대로. 한 번만 (불러올 때 자료를 고침)
        private const float BarrelZ0 = 0.45f, BarrelY = -0.04f, BarrelK = 1.5f;
        private static void BigBarrel(UpJ u)
        {
            if (u.parts != null)
                foreach (PartJ p in u.parts)
                {
                    if (p == null || p.mesh == null || p.mesh.v == null) continue;
                    float[] v = p.mesh.v;
                    for (int i = 0; i + 2 < v.Length; i += 3)
                    {
                        if (v[i + 2] < BarrelZ0) continue;
                        v[i] *= BarrelK;
                        v[i + 1] = BarrelY + (v[i + 1] - BarrelY) * BarrelK;
                        v[i + 2] = BarrelZ0 + (v[i + 2] - BarrelZ0) * BarrelK;
                    }
                }
            if (u.muzzle != null)
                for (int i = 0; i + 2 < u.muzzle.Length; i += 3)
                    if (u.muzzle[i + 2] >= BarrelZ0)
                    {
                        u.muzzle[i] *= BarrelK;
                        u.muzzle[i + 1] = BarrelY + (u.muzzle[i + 1] - BarrelY) * BarrelK;
                        u.muzzle[i + 2] = BarrelZ0 + (u.muzzle[i + 2] - BarrelZ0) * BarrelK;
                    }
        }

        private static Mesh MeshOf(MeshJ j)
        {
            if (meshes.TryGetValue(j, out Mesh m) && m != null) return m;
            int n = j.v.Length / 3;
            var v = new Vector3[n];
            var uv = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                v[i] = new Vector3(j.v[i * 3], j.v[i * 3 + 1], j.v[i * 3 + 2]);
                if (j.uv != null && j.uv.Length >= (i + 1) * 2) uv[i] = new Vector2(j.uv[i * 2], j.uv[i * 2 + 1]);
            }
            m = new Mesh { name = "Turret" };
            if (n > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = v;
            m.uv = uv;
            m.subMeshCount = j.subs.Length;
            for (int s = 0; s < j.subs.Length; s++) m.SetTriangles(j.subs[s].tri ?? new int[0], s);
            m.RecalculateNormals();
            m.RecalculateBounds();
            meshes[j] = m;
            return m;
        }

        // 모델 텍스처 재질 (Resources/Turret/이름)
        private static Material TexMat(string tex)
        {
            if (string.IsNullOrEmpty(tex)) tex = "?";
            if (mats.TryGetValue(tex, out Material m) && m != null) return m;
            m = GB.Lit(Color.white, 0.2f);
            Texture2D t = Resources.Load<Texture2D>("Turret/" + tex);
            if (t != null) m.SetTexture("_BaseMap", t);
            else m.SetColor("_BaseColor", new Color(0.7f, 0.72f, 0.75f));
            mats[tex] = m;
            return m;
        }

        // 강화 부품 재질: "텍스처|rrggbb|빛남|불투명도" (빛나는 조각은 빛 안 받음)
        private static Material PartMat(string key, Transform root)
        {
            if (string.IsNullOrEmpty(key)) return TexMat(null);
            if (key.StartsWith("self:"))
            {
                string name = key.Substring(5);
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                    if (r.name == name && r.sharedMaterial != null) return r.sharedMaterial;
                return TexMat(null);
            }
            if (mats.TryGetValue("part:" + key, out Material m) && m != null) return m;
            string[] p = key.Split('|');
            Color c = Color.white;
            if (p.Length > 1 && p[1].Length == 6) ColorUtility.TryParseHtmlString("#" + p[1], out c);
            bool glow = p.Length > 2 && p[2] == "1";
            m = glow ? GB.Unlit(c) : GB.Lit(c, 0.2f);
            if (glow) m = new Material(m);   // GB.Unlit은 색마다 공유 → 텍스처를 넣으려면 복사
            m.SetTexture("_BaseMap", PartTex(p[0]));
            mats["part:" + key] = m;
            return m;
        }

        private static Texture2D PartTex(string key)
        {
            if (partTex.TryGetValue(key, out Texture2D t) && t != null) return t;
            t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Part_" + key };
            if (upTex != null && upTex.TryGetValue(key, out TexJ j) && !string.IsNullOrEmpty(j.png))
            {
                ImageConversion.LoadImage(t, Convert.FromBase64String(j.png), false);
                t.wrapMode = j.decal ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            }
            else { t.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white }); t.Apply(); }
            t.filterMode = FilterMode.Point;
            partTex[key] = t;
            return t;
        }

        private static GameObject MeshObj(string name, Transform parent, Mesh mesh, Material[] m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = m;
            return go;
        }

        // 포탑 하나 만들기: model(TR010/TR020/TR030) + 강화 부품(code). parent 아래 localPos/localRot, 크기 scale
        public static TurretRig Build(string model, string code, int pdStage, Transform parent, Vector3 localPos, Quaternion localRot, float scale)
        {
            var rig = new TurretRig();
            ModelJ mj = Model(model);
            var root = new GameObject("Turret_" + (code ?? model)).transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = localRot;
            root.localScale = Vector3.one * scale;
            rig.Root = root;
            if (mj == null || mj.nodes == null || mj.nodes.Length == 0) { rig.Yaw = rig.Pitch = rig.Head = root; rig.Muzzles.Add(root); return rig; }

            // 프리팹 계층 그대로
            var t = new Transform[mj.nodes.Length];
            for (int i = 0; i < mj.nodes.Length; i++)
            {
                NodeJ n = mj.nodes[i];
                Transform tr = i == 0 ? root : new GameObject(n.name).transform;
                if (i > 0)
                {
                    tr.SetParent(t[Mathf.Clamp(n.parent, 0, i - 1)], false);
                    if (n.p != null && n.p.Length >= 3) tr.localPosition = new Vector3(n.p[0], n.p[1], n.p[2]);
                    if (n.r != null && n.r.Length >= 4) tr.localRotation = new Quaternion(n.r[0], n.r[1], n.r[2], n.r[3]);
                    if (n.s != null && n.s.Length >= 3) tr.localScale = new Vector3(n.s[0], n.s[1], n.s[2]);
                }
                t[i] = tr;
                if (HasMesh(n.mesh))
                {
                    var m = new Material[n.mesh.subs.Length];
                    for (int s = 0; s < m.Length; s++) m[s] = TexMat(n.mesh.subs[s].mat);
                    if (i == 0) MeshObj(n.name + "_Mesh", tr, MeshOf(n.mesh), m).name = n.name;
                    else
                    {
                        tr.gameObject.AddComponent<MeshFilter>().sharedMesh = MeshOf(n.mesh);
                        tr.gameObject.AddComponent<MeshRenderer>().sharedMaterials = m;
                    }
                }
            }
            Transform head = mj.head > 0 && mj.head < t.Length ? t[mj.head] : t[Mathf.Min(1, t.Length - 1)];
            if (mj.muzzles != null) foreach (int k in mj.muzzles) if (k > 0 && k < t.Length) rig.Muzzles.Add(t[k]);
            if (rig.Muzzles.Count == 0) rig.Muzzles.Add(head);

            // 좌우(Yaw: 머리 자리) → 위아래(Pitch: 머리 가운데 높이) → 머리
            Vector3 headScale0 = head.localScale;
            MeshFilter hf = head.GetComponent<MeshFilter>();
            float hc = hf != null && hf.sharedMesh != null ? hf.sharedMesh.bounds.center.y * headScale0.y : 0.3f;
            var yaw = new GameObject("Yaw").transform;
            yaw.SetParent(root, false);
            yaw.localPosition = head.localPosition;
            var pitch = new GameObject("Pitch").transform;
            pitch.SetParent(yaw, false);
            pitch.localPosition = new Vector3(0f, hc, 0f);
            Quaternion hr = head.localRotation;
            head.SetParent(pitch, false);
            head.localPosition = new Vector3(0f, -hc, 0f);
            head.localRotation = hr;
            head.localScale = headScale0 * StageScale[Mathf.Clamp(pdStage, 0, StageScale.Length - 1)];
            rig.Yaw = yaw; rig.Pitch = pitch; rig.Head = head;

            // 강화 부품
            UpJ up = Up(code);
            if (up != null)
            {
                if (up.hide != null && up.hide.Length > 0)
                    foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                        if (Array.IndexOf(up.hide, r.name) >= 0) r.enabled = false;
                var pr = new GameObject("UpgradeParts").transform;
                pr.SetParent(head, false);
                pr.localScale = new Vector3(1f / Mathf.Max(0.01f, headScale0.x), 1f / Mathf.Max(0.01f, headScale0.y), 1f / Mathf.Max(0.01f, headScale0.z));
                rig.PartsRoot = pr;
                if (up.parts != null)
                    foreach (PartJ p in up.parts)
                    {
                        if (!HasMesh(p.mesh)) continue;
                        var m = new Material[p.mesh.subs.Length];
                        for (int s = 0; s < m.Length; s++) m[s] = PartMat(p.mesh.subs[s].mat, root);
                        GameObject g = MeshObj("UpgradePart", p.to == "root" ? root : pr, MeshOf(p.mesh), m);
                        if (p.spin && p.pivot != null && p.pivot.Length >= 3)
                        {
                            g.transform.localPosition = new Vector3(p.pivot[0], p.pivot[1], p.pivot[2]);
                            Vector3 ax = p.axis != null && p.axis.Length >= 3 ? new Vector3(p.axis[0], p.axis[1], p.axis[2]) : Vector3.forward;
                            rig.Spinners.Add(g.transform);
                            rig.SpinAxes.Add(ax.sqrMagnitude > 1e-6f ? ax.normalized : Vector3.forward);
                            rig.SpinSpeeds.Add(p.speed);
                        }
                    }
                if (up.copy != null)
                    foreach (CopyJ c in up.copy)
                    {
                        if (!HasMesh(c.mesh)) continue;
                        var m = new Material[c.mesh.subs.Length];
                        for (int s = 0; s < m.Length; s++) m[s] = PartMat(c.mesh.subs[s].mat, root);
                        MeshObj("UpgradeCopy", pr, MeshOf(c.mesh), m);
                    }
                // 총구를 새 포신 끝으로 (x가 가까운 것끼리)
                if (up.muzzle != null && up.muzzle.Length >= 3)
                {
                    var pts = new List<Vector3>();
                    for (int i = 0; i + 2 < up.muzzle.Length; i += 3) pts.Add(new Vector3(up.muzzle[i], up.muzzle[i + 1], up.muzzle[i + 2]));
                    foreach (Transform mz in rig.Muzzles)
                    {
                        Vector3 cur = pr.InverseTransformPoint(mz.position);
                        Vector3 best = pts[0];
                        foreach (Vector3 q in pts) if (Mathf.Abs(q.x - cur.x) < Mathf.Abs(best.x - cur.x)) best = q;
                        mz.position = pr.TransformPoint(best);
                    }
                }
            }
            return rig;
        }
    }
}
