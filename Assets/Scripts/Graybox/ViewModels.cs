using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 1인칭 무장 모델 (v020). 무기 코드 → Resources/Weapons/{메시}.json (그레이박스 메시: 꼭짓점·법선·UV·삼각형, 미터 단위)
    //                                     + Resources/Weapons/{텍스처}.png (외부에서 칠한 그림. UV가 비율이라 1배·4배 다 맞음)
    //  - v022: 메시와 텍스처를 따로 지정 → 한 모델에 다른 텍스처를 입혀 비교할 수 있음
    //  - v024: 탄창은 따로 떼어 자식 오브젝트로 (재장전 때 빠지고 끼워짐). JSON: tm = 탄창 삼각형, mp = 탄창 축(끼우는 자리),
    //          md = 탄창이 빠지는 방향, grip = 손잡이 위(쥐는 자리, 1인칭 자세의 기준), ej = 탄피 나가는 자리
    //  - 원본·OBJ·UV 가이드는 프로젝트 바깥 ArtSource/Weapons (Unity가 안 읽음)
    //  - 모델 좌표: x 오른쪽 · y 위 · z 총구, 원점 = 개머리 끝 아래 총열 축. muzzle = 총구 끝 (총구 화염·탄 시작)
    //  - 모델이 없는 무기는 OrbitCamera의 예전 상자를 씀
    //  - v037: 사용자 블렌더 모델(ArtSource/Blend → blend_export.py) 우선. JSON에 mats(재질 목록) + body/mag(재질별 하위 메시)가 있음
    //          → 그림 텍스처 대신 재질마다 질감 텍스처 + 블렌더 색 (ArtModel). 없으면 예전 그레이박스 모델 + 그림 텍스처
    //  - v039: 나머지 무기도 블렌더 모델 (ArtSource/Blend/export_guns.py가 .blend를 직접 읽어 내보냄).
    //          style = 재장전 방식, parts = 움직이는 부품 (bolt 노리쇠·슬라이드 / spin 회전 척 / glow 밝기 조절),
    //          hl = 왼손 자리(앞 손잡이), hold = 1인칭 자세 옮김(권총·공구), spp = 회전 척 축 자리
    public enum VmStyle { Mag, Rock, Drum, Cell, Pistol, None }

    public class VmInfo
    {
        public GameObject Root;
        public Transform Mag;          // 없으면 null (탄창 모션 없이 총만 기울임). 회전식(Drum)은 드럼, 레일건(Cell)은 에너지 셀
        public Vector3 Muzzle, Grip, Eject, MagRest, MagDown;
        public Vector3 Fore;           // v038 왼손 받치는 자리 (총열 덮개 밑면, 탄창과 총구 사이)
        public bool MagRock;           // AK식: 앞을 걸고 뒤로 젖혀 끼움 (재장전 끝에 장전 손잡이 당김)
        // v039
        public VmStyle Style;
        public bool HasHandL;          // 왼손 자리를 모델이 정함 (앞 손잡이)
        public Vector3 HandL, HoldOff;
        public Transform Bolt, Spin;   // 쏠 때 뒤로 갔다 오는 노리쇠·슬라이드 / 계속 도는 척
        public readonly List<Emitter> Glow = new List<Emitter>();   // 밝기 조절 (레일건 차지·마커 LED)
        public readonly List<Emitter> Heat = new List<Emitter>();   // 달궈지는 금속 (절단기 구리 전극)
    }

    // 재질 하나의 발광을 따로 조절 (MaterialPropertyBlock, 재질은 공유)
    public class Emitter
    {
        public Renderer R;
        public int Index;
        public Color Base;
        private static MaterialPropertyBlock mpb;
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        public void Set(Color c)
        {
            if (R == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            R.GetPropertyBlock(mpb, Index);
            mpb.SetColor(EmissionId, c);
            R.SetPropertyBlock(mpb, Index);
        }
    }

    public static class ViewModels
    {
        private struct Entry
        {
            public readonly string Mesh, Tex, Art;
            public readonly bool Rock;
            public Entry(string mesh, string tex, bool rock = false, string art = null) { Mesh = mesh; Tex = tex; Rock = rock; Art = art; }
        }

        private static readonly Dictionary<string, Entry> files = new Dictionary<string, Entry>
        {
            { "WP01", new Entry("WP01_carbine", "WP01_carbine_4x", false, "WP01_k44") },   // v037 K-44 블렌더 모델. 예전: 4배 텍스처 (1024×512)
            { "WP06", new Entry("WP06_akm", "WP06_akm", true, "WP06_akm_v2") },            // v037 AKM 블렌더 모델. 예전: v023 AKM-22V + v024 사용자 그림
            { "WP02", new Entry(null, null, false, "WP02_rs8") },      // v039 회전 산탄총 (드럼)
            { "WP03", new Entry(null, null, false, "WP03_rail") },     // v039 코일 레일건 (에너지 셀)
            { "WP04", new Entry(null, null, false, "WP04_tool") },     // v039 수리·절단 공구 (회전 척 + 구리 전극)
            { "WP05", new Entry(null, null, false, "WP05_marker") },   // v039 마커 플레어 권총
        };

        [System.Serializable]
        private class ModelJ
        {
            public float scale; public float[] v, n, uv, muzzle, mp, md, grip, ej; public int[] t, tm;
            public ArtModel.MatJ[] mats; public ArtModel.MeshJ body, mag;   // v037 블렌더 모델
            public string style; public float[] hl, hold, spp; public ArtModel.MeshJ[] parts;   // v039
            public bool IsArt => mats != null && mats.Length > 0 && body != null && body.v != null && body.v.Length >= 9;
        }

        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { meshes.Clear(); }

        public static bool Has(string code) => code != null && files.ContainsKey(code);

        private static Vector3 V3(float[] a, Vector3 fallback) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : fallback;

        // parent 아래 모델을 만듦 (보이는 위치는 부르는 쪽이 정함)
        public static VmInfo Build(string code, Transform parent)
        {
            if (code == null || !files.TryGetValue(code, out Entry e)) return null;
            ModelJ j = null;
            string file = e.Art;
            TextAsset ta = file != null ? Resources.Load<TextAsset>("Weapons/" + file) : null;
            if (ta != null) j = JsonUtility.FromJson<ModelJ>(ta.text);
            if (j == null || !j.IsArt)
            {
                file = e.Mesh;
                if (file == null) { Debug.LogWarning("[ViewModels] 모델 없음: Resources/Weapons/" + e.Art + ".json"); return null; }
                ta = Resources.Load<TextAsset>("Weapons/" + file);
                if (ta == null) { Debug.LogWarning("[ViewModels] 모델 없음: Resources/Weapons/" + file + ".json"); return null; }
                j = JsonUtility.FromJson<ModelJ>(ta.text);
                if (j == null || j.v == null || j.t == null) return null;
            }
            var info = new VmInfo
            {
                Muzzle = V3(j.muzzle, Vector3.forward * 0.6f),
                Grip = V3(j.grip, new Vector3(0f, -0.04f, 0.22f)),
                MagRest = V3(j.mp, Vector3.zero),
                MagDown = V3(j.md, Vector3.down).normalized,
                MagRock = e.Rock,
                Style = e.Rock ? VmStyle.Rock : VmStyle.Mag,
            };
            if (!string.IsNullOrEmpty(j.style))
                switch (j.style)
                {
                    case "rock": info.Style = VmStyle.Rock; info.MagRock = true; break;
                    case "drum": info.Style = VmStyle.Drum; break;
                    case "cell": info.Style = VmStyle.Cell; break;
                    case "pistol": info.Style = VmStyle.Pistol; break;
                    case "none": info.Style = VmStyle.None; break;
                    default: info.Style = VmStyle.Mag; break;
                }
            info.HasHandL = j.hl != null && j.hl.Length >= 3;
            info.HandL = V3(j.hl, Vector3.zero);
            info.HoldOff = V3(j.hold, Vector3.zero);
            info.Eject = V3(j.ej, info.Grip + new Vector3(0.02f, 0.04f, 0.1f));
            info.Fore = ForeOf(j.IsArt ? j.body.v : j.v, info.MagRest, info.Muzzle);
            if (j.IsArt) return BuildArt(code, file, j, info, parent);
            bool hasMag = j.tm != null && j.tm.Length >= 3;

            Mesh body = GetMesh(file, j, j.t, Vector3.zero);
            Mesh mag = hasMag ? GetMesh(file + "#mag", j, j.tm, info.MagRest) : null;

            Material m = GB.Lit(Color.white, 0.25f);
            Texture2D tex = Resources.Load<Texture2D>("Weapons/" + e.Tex);
            if (tex != null)
            {
                tex.filterMode = FilterMode.Point;
                m.SetTexture("_BaseMap", tex);
            }
            else m.SetColor("_BaseColor", new Color(0.35f, 0.37f, 0.4f));

            var go = new GameObject("FP_" + code);
            go.transform.SetParent(parent, false);
            Part(go.transform, "Body", body, m, Vector3.zero);
            if (mag != null) info.Mag = Part(go.transform, "Mag", mag, m, info.MagRest).transform;
            info.Root = go;
            return info;
        }

        // v038 왼손 자리: 탄창~총구 42% 지점에서 가운데 줄의 가장 아래 면
        private static Vector3 ForeOf(float[] v, Vector3 mp, Vector3 muzzle)
        {
            float z = Mathf.Lerp(mp.z, muzzle.z, 0.42f), y = 0f;
            bool any = false;
            if (v != null)
                for (int i = 0; i + 2 < v.Length; i += 3)
                {
                    if (Mathf.Abs(v[i + 2] - z) > 0.02f || Mathf.Abs(v[i]) > 0.04f) continue;
                    if (!any || v[i + 1] < y) { y = v[i + 1]; any = true; }
                }
            return new Vector3(0f, any ? y : -0.03f, z);
        }

        // v037 블렌더 모델: 몸통·탄창 따로, 재질마다 하위 메시
        private static VmInfo BuildArt(string code, string file, ModelJ j, VmInfo info, Transform parent)
        {
            var go = new GameObject("FP_" + code);
            go.transform.SetParent(parent, false);
            Mesh body = ArtModel.Build("FP/" + file, j.body, j.mats, Vector3.zero, out Material[] bm);
            Part(go.transform, "Body", body, null, Vector3.zero).GetComponent<MeshRenderer>().sharedMaterials = bm;
            if (j.mag != null && j.mag.v != null && j.mag.v.Length >= 9)
            {
                Mesh mag = ArtModel.Build("FP/" + file + "#mag", j.mag, j.mats, info.MagRest, out Material[] mm);
                GameObject mg = Part(go.transform, "Mag", mag, null, info.MagRest);
                mg.GetComponent<MeshRenderer>().sharedMaterials = mm;
                info.Mag = mg.transform;
            }
            if (j.parts != null)
            {
                Vector3 spp = V3(j.spp, Vector3.zero);
                foreach (ArtModel.MeshJ pj in j.parts)
                {
                    if (pj == null || pj.v == null || pj.v.Length < 9) continue;
                    string role = pj.role ?? "";
                    Vector3 org = role == "spin" ? spp : Vector3.zero;
                    Mesh pm = ArtModel.Build("FP/" + file + "#" + pj.name, pj, j.mats, org, out Material[] ms);
                    GameObject pg = Part(go.transform, role + "_" + pj.name, pm, null, org);
                    var mr = pg.GetComponent<MeshRenderer>();
                    mr.sharedMaterials = ms;
                    if (role == "bolt") info.Bolt = pg.transform;
                    else if (role == "spin") info.Spin = pg.transform;
                    for (int s = 0; s < ms.Length && pj.subs != null && s < pj.subs.Length; s++)
                    {
                        string kind = j.mats != null && pj.subs[s].m >= 0 && pj.subs[s].m < j.mats.Length ? j.mats[pj.subs[s].m].kind : "";
                        if (kind == "heat") info.Heat.Add(new Emitter { R = mr, Index = s, Base = ArtModel.HeatColor });
                        else if (role == "glow" && ms[s] != null && ms[s].IsKeywordEnabled("_EMISSION"))
                            info.Glow.Add(new Emitter { R = mr, Index = s, Base = ms[s].GetColor("_EmissionColor") });
                    }
                }
            }
            info.Root = go;
            return info;
        }

        private static GameObject Part(Transform parent, string name, Mesh mesh, Material m, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (m != null) mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        // 꼭짓점은 통째로 쓰고 삼각형만 나눔 (탄창은 축 자리를 원점으로 옮겨서)
        private static Mesh GetMesh(string key, ModelJ j, int[] tris, Vector3 origin)
        {
            if (meshes.TryGetValue(key, out Mesh mesh) && mesh != null) return mesh;
            int nv = j.v.Length / 3;
            var verts = new Vector3[nv];
            var norms = new Vector3[nv];
            var uvs = new Vector2[nv];
            for (int i = 0; i < nv; i++)
            {
                verts[i] = new Vector3(j.v[i * 3], j.v[i * 3 + 1], j.v[i * 3 + 2]) - origin;
                if (j.n != null && j.n.Length >= nv * 3) norms[i] = new Vector3(j.n[i * 3], j.n[i * 3 + 1], j.n[i * 3 + 2]);
                if (j.uv != null && j.uv.Length >= nv * 2) uvs[i] = new Vector2(j.uv[i * 2], j.uv[i * 2 + 1]);
            }
            mesh = new Mesh { name = "VM_" + key };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            meshes[key] = mesh;
            return mesh;
        }
    }
}
