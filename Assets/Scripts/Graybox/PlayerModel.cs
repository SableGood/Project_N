using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v053 사용자 모델(ArtSource/Blend/Player_2.blend)을 tools/export_player.py가 부위별로 나눠 내보냄 → 이미 나뉜 부위(SuitHelmet·SuitArmL/R·SuitLegL/R)가 있으면 SplitBody 안 함
    //      OR-10N 스캐너 팔(왼쪽 어깨 뒤) = OrionBase(소켓) → Arm1 → Arm2(팔꿈치) → Head(손목·화면) → Lens. 배낭 생명선 받침 = Port, 등 LED = Led(i)
    // v036 플레이어(우주복) 로우폴리 모델: 블렌더에서 만든 Resources/Player/player.json을 실행 중에 메시로 만듦
    //  - 원본: ArtSource/Player (player.blend · blender_build2.py로 다시 만들고 blender_export.py로 JSON 내보냄)
    //  - 오브젝트: PlayerBody(몸) · 오리온 관절 사슬 OrionBase → OrionArm1 → OrionArm2 → OrionHead → OrionLens (피벗이 관절)
    //  - 재질: 우주복 심리스 텍스처 64×64 (한 장 = 0.5m, 면마다 상자 투영 UV) + 바이저 금속 금색 · 렌즈 · 짙은 분사구
    //  - 발밑이 모델 원점 → 캡슐(키 1.8m, 가운데가 원점)에 맞춰 0.9m 내려 붙임
    //  - v041 3인칭 움직임: 몸(PlayerBody)을 떨어진 부품 덩어리별로 헬멧·팔·다리로 나눠 관절 자리(어깨·엉덩이·목)를 축으로 둠 (PlayerAnim이 움직임)
    //    맨 위에 몸 가운데를 축으로 하는 PlayerPose를 끼움 (몸 전체 기울기·떠오름)
    //  v063 슈트 종류(정비형·전투형·기동형) = 같은 부위 이름의 다른 모델(suit_engineer/heavy/mobility.json) → ApplySuit가 메시·재질만 바꿔 끼움 (관절·OR-10N 그대로)
    public static class PlayerModel
    {
        [Serializable] private class SubJ { public string mat; public int[] tri; }
        [Serializable] private class ObjJ { public string name; public string parent; public float[] pos; public float[] v; public float[] n; public float[] uv; public SubJ[] subs; }
        [Serializable] private class ModelJ { public ObjJ[] objects; }

        public class Rig
        {
            public Transform Root, Body, OrionBase, Arm1, Arm2, Head, Lens;
            public Renderer LensRenderer;
            public Transform Pose, Helmet, ArmL, ArmR, LegL, LegR;   // v041 (없으면 null)
            public Transform ForeL, ForeR, ShinL, ShinR;             // v167 팔꿈치 아래 · 무릎 아래
            public int Paint;                                        // v195 도장 (Paints)
        }

        private static readonly Dictionary<string, string> Tex = new Dictionary<string, string>
        {
            { "fabric", "spacesuit_fabric_white_64x64" }, { "silicone", "spacesuit_silicone_white_64x64" }, { "shell", "spacesuit_metal_white_64x64" },
            { "band", "spacesuit_fabric_lightgrey_64x64" }, { "plate", "spacesuit_metal_lightgrey_64x64" },
        };
        private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        private static ModelJ model;
        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, ModelJ> suits = new Dictionary<string, ModelJ>();
        public static int Version { get; private set; }   // v063 슈트를 바꿀 때마다 +1 (1인칭 팔 복사본이 다시 만듦)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { mats.Clear(); keyOf.Clear(); model = null; meshes.Clear(); suits.Clear(); Last = null; Version = 0; gearJ = null; gearTried = false; }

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
            else if (key == "screen")
            {
                // v053 OR-10N 스캐너 화면: 옅은 청록 발광
                m.SetColor("_BaseColor", new Color(0.15f, 0.45f, 0.5f));
                m.SetFloat("_Smoothness", 0.7f);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetColor("_EmissionColor", new Color(0.3f, 0.95f, 1f) * 1.1f);
            }
            else if (key == "lamp")
            {
                // v063 정비형 헬멧 작업등: 따뜻한 흰 발광
                m.SetColor("_BaseColor", new Color(1f, 0.95f, 0.8f));
                m.SetFloat("_Smoothness", 0.6f);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetColor("_EmissionColor", new Color(1f, 0.92f, 0.7f) * 1.4f);
            }
            else if (key == "cyan" || key == "green")
            {
                // v188 부품 불빛 (축전 띠 · 감지기 렌즈 · 생체 화면)
                Color c = key == "cyan" ? new Color(0.35f, 0.95f, 1f) : new Color(0.4f, 1f, 0.55f);
                m.SetColor("_BaseColor", c * 0.4f);
                m.SetFloat("_Smoothness", 0.6f);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetColor("_EmissionColor", c * 1.2f);
            }
            else if (key == "orange")
            {
                m.SetColor("_BaseColor", new Color(0.93f, 0.47f, 0.13f));   // v188 부품 포인트 색 (정거장 1단계 주황)
                m.SetFloat("_Smoothness", 0.25f);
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
            keyOf[m] = key;
            return m;
        }

        private static Mesh MeshOf(ObjJ o, string tag = "")
        {
            if (meshes.TryGetValue(tag + o.name, out Mesh mesh) && mesh != null) return mesh;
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
            meshes[tag + o.name] = mesh;
            return mesh;
        }

        // ── v167 팔꿈치·무릎 ──
        //  팔·다리 메시는 부품 덩어리(천·둥근 관절·띠·장갑)로 되어 있어, 둥근 관절(회색 실리콘 공)보다 아래 덩어리만 떼면 이음매 없이 굽힘
        public static readonly Vector3 ElbowR = new Vector3(0.16f, -0.175f, 0f), ElbowL = new Vector3(-0.16f, -0.175f, 0f);
        public static readonly Vector3 KneeR = new Vector3(0.025f, -0.395f, 0f), KneeL = new Vector3(-0.025f, -0.395f, 0f);
        private static bool Limb(string name, out Vector3 joint, out Vector3 axis, out string low)
        {
            bool r = name.EndsWith("R");
            joint = axis = Vector3.zero; low = null;
            if (name == "SuitArmL" || name == "SuitArmR") { joint = r ? ElbowR : ElbowL; axis = new Vector3(r ? 0.31f : -0.31f, -0.53f, 0.09f).normalized; low = r ? "SuitForeR" : "SuitForeL"; return true; }
            if (name == "SuitLegL" || name == "SuitLegR") { joint = r ? KneeR : KneeL; axis = new Vector3(r ? 0.02f : -0.02f, -1f, 0.03f).normalized; low = r ? "SuitShinR" : "SuitShinL"; return true; }
            return false;
        }

        // 위(원래 관절 기준)·아래(팔꿈치·무릎 기준) 메시. 재질 칸은 둘 다 원래 순서 그대로 (빈 칸이 있어도 됨)
        private static void SplitLimb(ObjJ o, string tag, Vector3 joint, Vector3 axis, out Mesh upper, out Mesh lower)
        {
            string ku = tag + o.name + "/up", kl = tag + o.name + "/low";
            if (meshes.TryGetValue(ku, out upper) && upper != null && meshes.TryGetValue(kl, out lower) && lower != null) return;
            int n = o.v.Length / 3;
            var pos = new Vector3[n];
            for (int i = 0; i < n; i++) pos[i] = new Vector3(o.v[i * 3], o.v[i * 3 + 1], o.v[i * 3 + 2]);
            var par = new int[n];
            for (int i = 0; i < n; i++) par[i] = i;
            int Find(int a) { while (par[a] != a) { par[a] = par[par[a]]; a = par[a]; } return a; }
            void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) par[a] = b; }
            var mat = new string[n];
            foreach (SubJ sj in o.subs)
                for (int t = 0; t + 2 < sj.tri.Length; t += 3)
                {
                    Union(sj.tri[t], sj.tri[t + 1]); Union(sj.tri[t + 1], sj.tri[t + 2]);
                    mat[sj.tri[t]] = mat[sj.tri[t + 1]] = mat[sj.tri[t + 2]] = sj.mat;
                }
            var weld = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < n; i++)
            {
                var q = new Vector3Int(Mathf.RoundToInt(pos[i].x * 10000f), Mathf.RoundToInt(pos[i].y * 10000f), Mathf.RoundToInt(pos[i].z * 10000f));
                if (weld.TryGetValue(q, out int j)) Union(i, j); else weld[q] = i;
            }
            var lo = new Dictionary<int, float>(); var hi = new Dictionary<int, float>();
            for (int i = 0; i < n; i++)
            {
                int r = Find(i);
                float s = Vector3.Dot(pos[i], axis);
                lo[r] = lo.TryGetValue(r, out float a) ? Mathf.Min(a, s) : s;
                hi[r] = hi.TryGetValue(r, out float b) ? Mathf.Max(b, s) : s;
            }
            float ball = Vector3.Dot(joint, axis);
            var low = new Dictionary<int, bool>();
            for (int i = 0; i < n; i++)
            {
                int r = Find(i);
                if (low.ContainsKey(r)) continue;
                float c = (lo[r] + hi[r]) * 0.5f;
                bool cloth = mat[i] == "fabric" || mat[i] == "band";
                low[r] = !(mat[i] == "silicone" && Mathf.Abs(c - ball) < 0.05f) && c > ball + (cloth ? 0.02f : -0.01f);
            }
            Mesh Make(bool below)
            {
                var map = new int[n];
                for (int i = 0; i < n; i++) map[i] = -1;
                var v = new List<Vector3>(); var nm = new List<Vector3>(); var uv = new List<Vector2>();
                var subs = new List<int>[o.subs.Length];
                for (int m = 0; m < o.subs.Length; m++)
                {
                    subs[m] = new List<int>();
                    int[] tri = o.subs[m].tri;
                    for (int t = 0; t + 2 < tri.Length; t += 3)
                    {
                        if (low[Find(tri[t])] != below) continue;
                        for (int k = 0; k < 3; k++)
                        {
                            int vi = tri[t + k];
                            if (map[vi] < 0)
                            {
                                map[vi] = v.Count;
                                v.Add(below ? pos[vi] - joint : pos[vi]);
                                nm.Add(new Vector3(o.n[vi * 3], o.n[vi * 3 + 1], o.n[vi * 3 + 2]));
                                uv.Add(o.uv != null && o.uv.Length >= (vi + 1) * 2 ? new Vector2(o.uv[vi * 2], o.uv[vi * 2 + 1]) : Vector2.zero);
                            }
                            subs[m].Add(map[vi]);
                        }
                    }
                }
                var mesh = new Mesh { name = "Suit_" + o.name + (below ? "_low" : "_up") };
                mesh.SetVertices(v); mesh.SetNormals(nm); mesh.SetUVs(0, uv);
                mesh.subMeshCount = o.subs.Length;
                for (int m = 0; m < o.subs.Length; m++) mesh.SetTriangles(subs[m], m);
                mesh.RecalculateBounds();
                return mesh;
            }
            upper = meshes[ku] = Make(false);
            lower = meshes[kl] = Make(true);
        }

        // v063 슈트 바꿔 입기: 지금 모델(Last)의 같은 이름 부위에 그 슈트의 메시·재질을 끼움 (관절 자리·애니메이션 그대로)
        public static bool ApplySuit(string path) => ApplySuit(Last, path);

        // v088 아무 모델에나 (메뉴 정비창 행거의 우주복)
        public static bool ApplySuit(Rig rig, string path)
        {
            if (rig == null || rig.Root == null || string.IsNullOrEmpty(path)) return false;
            if (!suits.TryGetValue(path, out ModelJ mj) || mj == null)
            {
                TextAsset ta = Resources.Load<TextAsset>(path);
                if (ta == null) { Debug.LogWarning($"[PlayerModel] {path}.json 없음"); return false; }
                mj = JsonUtility.FromJson<ModelJ>(ta.text);
                suits[path] = mj;
            }
            if (mj == null || mj.objects == null) return false;
            var byName = new Dictionary<string, Transform>();
            foreach (Transform t in rig.Root.GetComponentsInChildren<Transform>(true)) if (!byName.ContainsKey(t.name)) byName[t.name] = t;
            foreach (ObjJ o in mj.objects)
            {
                if (!byName.TryGetValue(o.name, out Transform t)) continue;
                var mf = t.GetComponent<MeshFilter>();
                var mr = t.GetComponent<MeshRenderer>();
                if (mf == null || mr == null) continue;
                var ms = new Material[o.subs.Length];
                for (int s = 0; s < ms.Length; s++) ms[s] = Mat(o.subs[s].mat);
                mr.sharedMaterials = ms;
                if (Limb(o.name, out Vector3 jt, out Vector3 ax, out string ln) && byName.TryGetValue(ln, out Transform lt))   // v167
                {
                    SplitLimb(o, path + "/", jt, ax, out Mesh um, out Mesh lm);
                    mf.sharedMesh = um;
                    lt.GetComponent<MeshFilter>().sharedMesh = lm;
                    lt.GetComponent<MeshRenderer>().sharedMaterials = ms;
                    continue;
                }
                mf.sharedMesh = MeshOf(o, path + "/");
            }
            if (rig == Last) Version++;
            if (rig.Paint > 0) ApplyPaint(rig, rig.Paint);   // v195 새로 끼운 재질에도
            return true;
        }

        private readonly struct Repaint : IDisposable { private readonly Rig r; public Repaint(Rig rig) { r = rig; } public void Dispose() { if (r.Paint > 0) ApplyPaint(r, r.Paint); } }
        // ── v195 도장: 재질을 색을 곱한 사본으로 바꿈 (OR-10N은 그대로) ──
        private static readonly Dictionary<Material, string> keyOf = new Dictionary<Material, string>();
        public static void ApplyPaint(Rig rig, int paint)
        {
            if (rig == null || rig.Root == null) return;
            if (paint < 0 || paint >= Paints.All.Length) paint = 0;
            rig.Paint = paint;
            foreach (MeshRenderer r in rig.Root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (rig.OrionBase != null && r.transform.IsChildOf(rig.OrionBase)) continue;
                Material[] ms = r.sharedMaterials;
                bool any = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null || !keyOf.TryGetValue(ms[i], out string key)) continue;
                    Material want = Painted(key, paint);
                    if (want != ms[i]) { ms[i] = want; any = true; }
                }
                if (any) r.sharedMaterials = ms;
            }
            if (rig == Last) Version++;   // 1인칭 팔이 다시 베낌
        }
        private static Material Painted(string key, int paint)
        {
            Material m = Mat(key);
            Color? c = Paints.Of(paint, key);
            if (c == null) return m;
            string pk = key + "#" + paint;
            if (mats.TryGetValue(pk, out Material p) && p != null) return p;
            p = new Material(m) { name = "Suit_" + pk };
            p.SetColor("_BaseColor", key == "orange" ? c.Value : m.GetColor("_BaseColor") * c.Value);
            if (key == "gold") p.SetColor("_EmissionColor", m.GetColor("_EmissionColor") * c.Value);
            mats[pk] = p;
            keyOf[p] = key;
            return p;
        }

        // ── v188 우주복 부품 (헬멧 · 배낭 · 장갑): gear.json의 물건을 부위 관절에 붙임 (슈트가 바뀌어도 그대로) ──
        //  gear = SuitParts.Gear (4비트씩) · 만드는 곳: ArtSource/Blend/tools/gear/gen_gear.py
        private static ModelJ gearJ;
        private static bool gearTried;
        public const string GearTag = "Gear_";
        public static void ApplyGear(Rig rig, int gear)
        {
            if (rig == null || rig.Root == null) return;
            var old = new List<GameObject>();
            var byName = new Dictionary<string, Transform>();
            foreach (Transform t in rig.Root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith(GearTag, StringComparison.Ordinal)) old.Add(t.gameObject);
                else if (!byName.ContainsKey(t.name)) byName[t.name] = t;
            foreach (GameObject g in old) { g.transform.SetParent(null, false); g.SetActive(false); UnityEngine.Object.Destroy(g); }
            if (rig == Last) Version++;   // 1인칭 팔이 다시 베낌
            if ((gear & 0xFFF) == 0) return;
            using var after = new Repaint(rig);   // v195 끝나면 부품에도 같은 도장
            if (!gearTried)
            {
                gearTried = true;
                TextAsset ta = Resources.Load<TextAsset>("Player/gear");
                if (ta != null) gearJ = JsonUtility.FromJson<ModelJ>(ta.text);
                else Debug.LogWarning("[PlayerModel] Resources/Player/gear.json 없음");
            }
            if (gearJ == null || gearJ.objects == null) return;
            for (int s = 0; s < 3; s++)
            {
                int i = gear >> 4 * s & 15;
                if (i == 0) continue;
                string pre = "HPG"[s].ToString() + i + "_";
                foreach (ObjJ o in gearJ.objects)
                {
                    if (!o.name.StartsWith(pre, StringComparison.Ordinal) || !byName.TryGetValue(o.parent, out Transform par)) continue;
                    var go = new GameObject(GearTag + o.name);
                    go.transform.SetParent(par, false);
                    go.layer = par.gameObject.layer;
                    MeshRenderer mr = AddMesh(go, MeshOf(o, "gear/"), o);
                    MeshRenderer pr = par.GetComponent<MeshRenderer>();
                    if (pr != null) { mr.enabled = pr.enabled; mr.shadowCastingMode = pr.shadowCastingMode; }
                }
            }
        }

        // ── v041 몸 나누기 ──
        //  몸 메시는 따로 떨어진 부품 덩어리(헬멧·소매·장갑·다리·부츠·띠 …)로 되어 있음 → 덩어리 가운데 자리로 부위를 정함 (v036 모델 치수 기준)
        //  0 몸통(나머지) · 1 헬멧 · 2 왼팔 · 3 오른팔 · 4 왼다리 · 5 오른다리. 관절 자리 = 덩어리 위끝 조금 안쪽
        private static readonly string[] SegNames = { "PlayerBody", "SuitHelmet", "SuitArmL", "SuitArmR", "SuitLegL", "SuitLegR" };
        private static readonly Vector3[] SegPivot =
        {
            Vector3.zero, new Vector3(0f, 1.42f, 0f),
            new Vector3(-0.28f, 1.3f, 0.01f), new Vector3(0.28f, 1.3f, 0.01f),
            new Vector3(-0.14f, 0.88f, 0.01f), new Vector3(0.14f, 0.88f, 0.01f),
        };

        private static int SegOf(Vector3 c)
        {
            float ax = Mathf.Abs(c.x);
            if (c.y > 1.5f) return 1;                                                  // 헬멧·바이저
            if (ax > 0.3f && c.y > 0.6f && c.y < 1.2f) return c.x < 0f ? 2 : 3;        // 팔 (소매·팔꿈치·손목 띠·장갑)
            if (c.y < 0.85f && ax > 0.04f && ax < 0.3f) return c.x < 0f ? 4 : 5;       // 다리 (허벅지 띠·무릎·부츠)
            return 0;
        }

        // 부위별 메시 6개 (부위가 없으면 null). 정점은 그 부위 관절 자리 기준으로 옮김
        private static Mesh[] SplitBody(ObjJ o)
        {
            var res = new Mesh[SegNames.Length];
            bool cached = true;
            for (int s = 0; s < res.Length; s++)
            {
                // 없는 부위는 null로 기억해 둠 · 지워진 메시(장면 정리)면 다시 만듦
                if (!meshes.TryGetValue(o.name + "#" + s, out Mesh mm) || (!ReferenceEquals(mm, null) && mm == null)) cached = false;
                res[s] = mm;
            }
            if (cached) return res;

            int n = o.v.Length / 3;
            var pos = new Vector3[n];
            for (int i = 0; i < n; i++) pos[i] = new Vector3(o.v[i * 3], o.v[i * 3 + 1], o.v[i * 3 + 2]);
            // 덩어리 찾기: 같은 삼각형 + 같은 자리 정점을 한 덩어리로
            var par = new int[n];
            for (int i = 0; i < n; i++) par[i] = i;
            int Find(int a) { while (par[a] != a) { par[a] = par[par[a]]; a = par[a]; } return a; }
            void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) par[a] = b; }
            foreach (SubJ sj in o.subs)
                for (int t = 0; t + 2 < sj.tri.Length; t += 3) { Union(sj.tri[t], sj.tri[t + 1]); Union(sj.tri[t + 1], sj.tri[t + 2]); }
            var weld = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < n; i++)
            {
                var q = new Vector3Int(Mathf.RoundToInt(pos[i].x * 10000f), Mathf.RoundToInt(pos[i].y * 10000f), Mathf.RoundToInt(pos[i].z * 10000f));
                if (weld.TryGetValue(q, out int j)) Union(i, j);
                else weld[q] = i;
            }
            var sum = new Dictionary<int, Vector3>();
            var cnt = new Dictionary<int, int>();
            for (int i = 0; i < n; i++)
            {
                int r = Find(i);
                sum.TryGetValue(r, out Vector3 sv); sum[r] = sv + pos[i];
                cnt.TryGetValue(r, out int cv); cnt[r] = cv + 1;
            }
            var seg = new int[n];
            for (int i = 0; i < n; i++) { int r = Find(i); seg[i] = SegOf(sum[r] / cnt[r]); }

            var map = new int[n];
            for (int s = 0; s < res.Length; s++)
            {
                for (int i = 0; i < n; i++) map[i] = -1;
                var v = new List<Vector3>(); var nm = new List<Vector3>(); var uv = new List<Vector2>();
                var subs = new List<int>[o.subs.Length];
                for (int m = 0; m < o.subs.Length; m++)
                {
                    subs[m] = new List<int>();
                    int[] tri = o.subs[m].tri;
                    for (int t = 0; t + 2 < tri.Length; t += 3)
                    {
                        if (seg[tri[t]] != s) continue;
                        for (int k = 0; k < 3; k++)
                        {
                            int vi = tri[t + k];
                            if (map[vi] < 0)
                            {
                                map[vi] = v.Count;
                                v.Add(pos[vi] - SegPivot[s]);
                                nm.Add(new Vector3(o.n[vi * 3], o.n[vi * 3 + 1], o.n[vi * 3 + 2]));
                                uv.Add(o.uv != null && o.uv.Length >= (vi + 1) * 2 ? new Vector2(o.uv[vi * 2], o.uv[vi * 2 + 1]) : Vector2.zero);
                            }
                            subs[m].Add(map[vi]);
                        }
                    }
                }
                Mesh mesh = null;
                if (v.Count > 0)
                {
                    mesh = new Mesh { name = "Suit_" + SegNames[s] };
                    if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    mesh.SetVertices(v); mesh.SetNormals(nm); mesh.SetUVs(0, uv);
                    mesh.subMeshCount = o.subs.Length;
                    for (int m = 0; m < o.subs.Length; m++) mesh.SetTriangles(subs[m], m);
                    mesh.RecalculateBounds();
                }
                res[s] = mesh;
                meshes[o.name + "#" + s] = mesh;
            }
            return res;
        }

        private static MeshRenderer AddMesh(GameObject go, Mesh mesh, ObjJ o)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var ms = new Material[o.subs.Length];
            for (int s = 0; s < ms.Length; s++) ms[s] = Mat(o.subs[s].mat);
            mr.sharedMaterials = ms;
            return mr;
        }

        // parent 아래에 모델을 붙임 (offset = 모델 원점(발밑)이 놓일 자리). 콜라이더 없음
        //  v041: parent → PlayerPose(몸 가운데 = parent 원점) → PlayerModel(offset) → PlayerBody(몸통) → 헬멧·팔·다리
        public static Rig Build(Transform parent, Vector3 offset, bool setLast = true)   // v058 setLast = false: 아이콘용 복제 (Last를 안 바꿈)
        {
            ModelJ mj = Load();
            if (mj == null || mj.objects == null) return null;
            var rig = new Rig();
            var pose = new GameObject("PlayerPose").transform;
            pose.SetParent(parent, false);
            rig.Pose = pose;
            var root = new GameObject("PlayerModel").transform;
            root.SetParent(pose, false);
            root.localPosition = offset;
            rig.Root = root;
            var made = new Dictionary<string, Transform>();
            bool presplit = Array.Exists(mj.objects, x => x.name == SegNames[1]);   // v053 내보낼 때 이미 부위별
            foreach (ObjJ o in mj.objects)
            {
                var go = new GameObject(o.name);
                Transform par = !string.IsNullOrEmpty(o.parent) && made.TryGetValue(o.parent, out Transform pt) ? pt : root;
                go.transform.SetParent(par, false);
                go.transform.localPosition = new Vector3(o.pos[0], o.pos[1], o.pos[2]);
                made[o.name] = go.transform;
                if (Limb(o.name, out Vector3 jt, out Vector3 ax, out string ln))   // v167 팔꿈치·무릎
                {
                    SplitLimb(o, "", jt, ax, out Mesh um, out Mesh lm);
                    AddMesh(go, um, o);
                    var lg = new GameObject(ln);
                    lg.transform.SetParent(go.transform, false);
                    lg.transform.localPosition = jt;
                    AddMesh(lg, lm, o);
                    made[ln] = lg.transform;
                    continue;
                }
                if (o.name != "PlayerBody" || presplit) { AddMesh(go, MeshOf(o), o); continue; }
                Mesh[] parts = SplitBody(o);
                AddMesh(go, parts[0] ?? MeshOf(o), o);
                if (parts[0] == null) continue;
                var segT = new Transform[parts.Length];
                for (int s = 1; s < parts.Length; s++)
                {
                    if (parts[s] == null) continue;
                    var part = new GameObject(SegNames[s]);
                    part.transform.SetParent(go.transform, false);
                    part.transform.localPosition = SegPivot[s];
                    AddMesh(part, parts[s], o);
                    segT[s] = part.transform;
                }
                rig.Helmet = segT[1]; rig.ArmL = segT[2]; rig.ArmR = segT[3]; rig.LegL = segT[4]; rig.LegR = segT[5];
            }
            if (presplit)
            {
                made.TryGetValue(SegNames[1], out rig.Helmet);
                made.TryGetValue(SegNames[2], out rig.ArmL);
                made.TryGetValue(SegNames[3], out rig.ArmR);
                made.TryGetValue(SegNames[4], out rig.LegL);
                made.TryGetValue(SegNames[5], out rig.LegR);
            }
            made.TryGetValue("SuitForeL", out rig.ForeL); made.TryGetValue("SuitForeR", out rig.ForeR);   // v167
            made.TryGetValue("SuitShinL", out rig.ShinL); made.TryGetValue("SuitShinR", out rig.ShinR);
            made.TryGetValue("PlayerBody", out rig.Body);
            made.TryGetValue("OrionBase", out rig.OrionBase);
            made.TryGetValue("OrionArm1", out rig.Arm1);
            made.TryGetValue("OrionArm2", out rig.Arm2);
            made.TryGetValue("OrionHead", out rig.Head);
            made.TryGetValue("OrionLens", out rig.Lens);
            if (rig.Lens != null) rig.LensRenderer = rig.Lens.GetComponent<Renderer>();
            if (setLast) Last = rig;
            return rig;
        }

        public static Rig Last { get; private set; }

        // v053 모델 기준 자리 (발밑 원점): 생명선 받침(배낭 아래 통풍 틀 뒤) · 등 LED(배낭 가운데 세로 띠)
        public static readonly Vector3 Port = new Vector3(0f, 0.85f, -0.37f);
        public static Vector3 Led(int i) => new Vector3(0f, 0.95f + i * 0.055f, -0.364f);
    }
}
