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
        public Vector3 Sight;          // v144 조준선: 총 윗면(가늠쇠·조준경 위)의 가장 높은 곳 — 우클릭 조준 때 이 점이 조준점 바로 아래 (JSON "sight"가 있으면 그 값)
        // v145 조준기 (사용자 12-25): 창·통 가운데 = Sight. 모델에 조준기 유리가 있으면 그 창, 조준경이면 JSON의 sight·eye·scope, 없으면 공용 조준기(SIGHT_holo · SIGHT_dot)를 얹음
        public bool HasSight;
        public float SightHalf = 0.008f;   // 창 반 높이 (m)
        public float EyeDist;              // 눈 ↔ 조준기 (0 = 창 크기에 맞춰 OrbitCamera가 정함)
        public float ScopeTan;             // 조준경: 보이는 원의 반지름 (tan) · 0 = 창
        public Renderer Glass;             // 옅은 유리 (조준하면 사라짐)
        private MaterialPropertyBlock gmpb;
        public void GlassAlpha(float a)
        {
            if (Glass == null) return;
            Glass.enabled = a > 0.01f;
            if (gmpb == null) gmpb = new MaterialPropertyBlock();
            gmpb.SetColor("_BaseColor", new Color(ViewModels.GlassTint.r, ViewModels.GlassTint.g, ViewModels.GlassTint.b, a));
            Glass.SetPropertyBlock(gmpb);
        }
        public bool MagRock;           // AK식: 앞을 걸고 뒤로 젖혀 끼움 (재장전 끝에 장전 손잡이 당김)
        // v039
        public VmStyle Style;
        public bool HasHandL;          // 왼손 자리를 모델이 정함 (앞 손잡이)
        public Vector3 HandL, HoldOff;
        public Transform Pop;          // v212 접었다 펴는 조준기 (parts 역할 pop · 축 = JSON pop) — 1인칭에서 조준할 때 일어섬 (OrbitCamera)
        public Transform Bolt, Spin;   // 쏠 때 뒤로 갔다 오는 노리쇠·슬라이드 / 계속 도는 척
        public Transform Knob;         // v234 장전손잡이 (랜서) — 노리쇠와 같이 앞뒤로만
        public GunRig Spec;           // v229 재장전 · 살펴보기 동작이 쓰는 자리들 (GunMoves)
        public float SightFill = 0.26f, EyeMin = 0.092f;   // v228 조준할 때 창 반 높이가 화면 반 높이에서 차지하는 몫 · 눈과의 가장 가까운 거리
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
            // v216 처음 여섯 정 — 사용자 3면도대로 다시 (ArtSource/Weapons/tools/v216). 예전 블렌더 모델(WP01_k44 · WP02_rs8 · WP03_rail · WP04_tool · WP05_marker · WP06_akm_v2)은 폴더에 그대로 → 이름만 되돌리면 옛 모델
            { "WP01", new Entry("WP01_carbine", "WP01_carbine_4x", false, "w01_k44") },
            { "WP02", new Entry(null, null, false, "w02_rs8") },       // 드럼
            { "WP03", new Entry(null, null, false, "w03_rail") },      // 에너지 셀
            { "WP04", new Entry(null, null, false, "w04_tool") },      // 회전 척 + 구리 전극
            { "WP05", new Entry(null, null, false, "w05_marker") },
            { "WP06", new Entry("WP06_akm", "WP06_akm", true, "w06_akm") },
            // v143 기획안 10종 (ArtSource/Weapons/tools/guns_v143.py가 만든 로우폴리 모델 · 블렌더 모델이 오면 파일만 바꾸면 됨)
            { "WP07", new Entry(null, null, false, "WP07") },
            { "WP08", new Entry(null, null, false, "WP08") },
            { "WP09", new Entry(null, null, true, "WP09") },
            { "WP10", new Entry(null, null, false, "WP10") },
            { "WP11", new Entry(null, null, false, "WP11") },
            { "WP12", new Entry(null, null, true, "WP12") },
            { "WP13", new Entry(null, null, false, "WP13") },
            { "WP14", new Entry(null, null, true, "WP14") },
            { "WP15", new Entry(null, null, false, "WP15") },
            { "WP16", new Entry(null, null, false, "WP16") },
            // v213 새 총 아홉 — 사용자 도면(4면도)을 따라 만든 모델 (v212 · ArtSource/Weapons/tools/v212). 조준기는 만든 곳마다 다름: 민수 = 오픈 도트 · 군용 = 홀로그래픽 · 경쟁 기업 = 팝업
            { "WP17", new Entry(null, null, false, "n04_torch") },
            { "WP18", new Entry(null, null, false, "n15_rivet") },
            { "WP19", new Entry(null, null, false, "n06_brute") },
            { "WP20", new Entry(null, null, false, "n07_duckbill") },
            { "WP21", new Entry(null, null, true, "n12_barrage") },
            { "WP22", new Entry(null, null, false, "n16_deadeye") },
            { "WP23", new Entry(null, null, false, "n10_burner") },
            { "WP24", new Entry(null, null, false, "n11_salvo") },
            { "WP25", new Entry(null, null, false, "n13_relay") },
            // v223 도면 셋 (ArtSource/Weapons/tools/v223) — 큰 고리 안의 작은 방아쇠울 없음
            { "WP26", new Entry(null, null, false, "n08_breaker") },
            { "WP27", new Entry(null, null, false, "n09_lancer") },
            { "WP28", new Entry(null, null, false, "n14_hornet") },
        };

        [System.Serializable]
        private class ModelJ
        {
            public float scale; public float[] v, n, uv, muzzle, mp, md, grip, ej; public int[] t, tm;
            public ArtModel.MatJ[] mats; public ArtModel.MeshJ body, mag;   // v037 블렌더 모델
            public string style; public float[] hl, hold, spp, pop, sight, scope; public float eye; public ArtModel.MeshJ[] parts;   // v039
            public bool IsArt => mats != null && mats.Length > 0 && body != null && body.v != null && body.v.Length >= 9;
        }

        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { meshes.Clear(); pane = null; paneMat = null; }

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
            info.Sight = V3(j.sight, SightOf(j, info.Grip));
            if (j.sight != null && j.sight.Length >= 3)   // v145 조준경 (속이 빈 통)
            {
                info.HasSight = true;
                info.EyeDist = j.eye > 0f ? j.eye : 0.1f;
                if (j.scope != null && j.scope.Length >= 2) info.ScopeTan = j.scope[0] / (info.EyeDist + j.scope[1]);
            }
            info.Fore = ForeOf(j.IsArt ? j.body.v : j.v, info.MagRest, info.Muzzle);
            info.Spec = new GunRig   // v229
            {
                Act = GunMoves.ActOf(code), Grip = info.Grip, Mag = info.MagRest, Down = info.MagDown, Eject = info.Eject, Muzzle = info.Muzzle,
                Hand = info.HasHandL ? info.HandL : info.Style == VmStyle.Pistol || info.Style == VmStyle.None ? info.Grip + new Vector3(-0.024f, -0.07f, 0.004f) : info.Fore + new Vector3(-0.008f, -0.02f, 0f),
                Mid = (info.Grip + info.Muzzle) * 0.5f, Len = info.Muzzle.z,
                HasMag = j.IsArt ? j.mag != null && j.mag.v != null && j.mag.v.Length >= 9 : j.tm != null && j.tm.Length >= 3,
                HasBolt = Has(j, "bolt"), HasPop = Has(j, "pop"), LongMag = info.Muzzle.z > 0.95f,
            };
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

        private static bool Has(ModelJ j, string role) { if (j.parts != null) foreach (ArtModel.MeshJ p in j.parts) if (p != null && p.role == role) return true; return false; }

        // v144 가운데 줄(±2cm)에서 가장 높은 점 (몸통 + 움직이는 부품) — 모델을 바꿔도 저절로 맞음
        private static Vector3 SightOf(ModelJ j, Vector3 grip)
        {
            float y = float.MinValue;
            void Scan(float[] v)
            {
                if (v == null) return;
                for (int i = 0; i + 2 < v.Length; i += 3) if (Mathf.Abs(v[i]) < 0.02f && v[i + 1] > y) y = v[i + 1];
            }
            Scan(j.IsArt ? j.body.v : j.v);
            if (j.parts != null) foreach (ArtModel.MeshJ p in j.parts) if (p != null) Scan(p.v);
            return new Vector3(0f, y > -10f ? y : grip.y + 0.08f, 0f);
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
            Bounds lens = default;
            bool win = !info.HasSight && TakeLens(j, info.Grip.y + 0.035f, out lens);   // v145 조준기 유리(불투명)를 떼어 들여다보이게
            Mesh body = ArtModel.Build("FP/" + file, j.body, j.mats, Vector3.zero, out Material[] bm);
            Part(go.transform, "Body", body, null, Vector3.zero).GetComponent<MeshRenderer>().sharedMaterials = bm;
            if (j.mag != null && j.mag.v != null && j.mag.v.Length >= 9)
            {
                Mesh mag = ArtModel.Build("FP/" + file + "#mag", j.mag, j.mats, info.MagRest, out Material[] mm);
                GameObject mg = Part(go.transform, "Mag", mag, null, info.MagRest);
                mg.GetComponent<MeshRenderer>().sharedMaterials = mm;
                info.Mag = mg.transform;
                if (code == "WP11")   // v233 스웜 포드: 탄두만 떠다니지 않게 묶음 받침 (끼워져 있을 때는 몸통 속)
                {
                    GameObject tray = GB.Prim(PrimitiveType.Cube, "Tray", mg.transform, new Vector3(0f, 0.001f, -0.05f), new Vector3(0.1f, 0.066f, 0.09f), bm.Length > 1 ? bm[1] : bm[0], default, false);
                    MeshRenderer tm = tray.GetComponent<MeshRenderer>();
                    tm.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    tm.receiveShadows = false;
                }
            }
            if (j.parts != null)
            {
                Vector3 spp = V3(j.spp, Vector3.zero), popAt = V3(j.pop, Vector3.zero);
                foreach (ArtModel.MeshJ pj in j.parts)
                {
                    if (pj == null || pj.v == null || pj.v.Length < 9 || Empty(pj)) continue;
                    string role = pj.role ?? "";
                    Vector3 org = role == "spin" ? spp : role == "pop" ? popAt : Vector3.zero;
                    Mesh pm = ArtModel.Build("FP/" + file + "#" + pj.name, pj, j.mats, org, out Material[] ms);
                    GameObject pg = Part(go.transform, role + "_" + pj.name, pm, null, org);
                    var mr = pg.GetComponent<MeshRenderer>();
                    mr.sharedMaterials = ms;
                    if (role == "bolt") info.Bolt = pg.transform;
                    else if (role == "spin") info.Spin = pg.transform;
                    else if (role == "pop") info.Pop = pg.transform;
                    else if (role == "knob") info.Knob = pg.transform;
                    for (int s = 0; s < ms.Length && pj.subs != null && s < pj.subs.Length; s++)
                    {
                        string kind = j.mats != null && pj.subs[s].m >= 0 && pj.subs[s].m < j.mats.Length ? j.mats[pj.subs[s].m].kind : "";
                        if (kind == "heat") info.Heat.Add(new Emitter { R = mr, Index = s, Base = ArtModel.HeatColor });
                        else if (role == "glow" && ms[s] != null && ms[s].IsKeywordEnabled("_EMISSION"))
                            info.Glow.Add(new Emitter { R = mr, Index = s, Base = ms[s].GetColor("_EmissionColor") });
                    }
                }
            }
            if (win)
            {
                mounts.TryGetValue(code, out Mount own);
                info.HasSight = true;
                info.Sight = lens.center + Vector3.up * (own != null ? own.Lift : 0f);
                info.SightHalf = lens.extents.y;
                if (own != null && own.Fill > 0f) { info.SightFill = own.Fill; info.EyeMin = own.EyeMin; }
                info.Glass = info.Pop != null ? GlassPane(info.Pop, lens.center - V3(j.pop, Vector3.zero), lens.size) : GlassPane(go.transform, lens.center, lens.size);   // v212 팝업 = 틀과 같이 움직임
            }
            else if (!info.HasSight) AttachSight(code, info, j, go.transform);
            info.Root = go;
            // v229 동작이 쓰는 크기: 모델 상자
            Bounds bb = body.bounds;
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && mf.sharedMesh != body) { Bounds q = mf.sharedMesh.bounds; bb.Encapsulate(new Bounds(go.transform.InverseTransformPoint(mf.transform.TransformPoint(q.center)), Vector3.Scale(q.size, mf.transform.localScale))); }
            info.Spec.Mid = bb.center;
            info.Spec.Len = bb.size.z;
            // v227 경쟁 기업 총: 몸통의 빛나는 띠도 쏠 때·장전할 때 밝아짐 (그림 한 장짜리 재질이라 통째로 발광 맵 밝기를 올림)
            WeaponDef wd = System.Array.Find(WeaponDefs.All, x => x.Code == code);
            if (wd != null && wd.Family == GunFamily.Corp && info.Glow.Count == 0)
            {
                MeshRenderer br = go.GetComponentInChildren<MeshRenderer>();
                for (int s = 0; br != null && s < bm.Length; s++)
                    if (bm[s] != null && bm[s].IsKeywordEnabled("_EMISSION")) info.Glow.Add(new Emitter { R = br, Index = s, Base = bm[s].GetColor("_EmissionColor") });
            }
            return info;
        }

        // ── v145 조준기 ──
        public static readonly Color GlassTint = new Color(0.72f, 0.88f, 1f);
        private const float GlassA = 0.16f;
        private class Mount
        {
            public float Fill, EyeMin;   // v228 창을 크게 (0 = 보통)
            public string Kind; public float Z, Scale = 1f, Lift; public bool Dark;   // Lift = 창 가운데보다 조금 위를 봄 (앞이 가릴 때)
        }
        private static readonly Dictionary<string, Mount> mounts = new Dictionary<string, Mount>
        {
            { "WP01", new Mount { Fill = 0.36f, EyeMin = 0.08f } },   // v228 카빈: 창을 키우고 가까이 봄 (사용자: 답답함) · v231 1.65배는 너무 커서 1.2배
            { "WP05", new Mount { Lift = 0.0028f } },   // 자기 조준기가 있는 총 (v216 처음 여섯 정은 모두 자기 것 · 앞 가늠쇠가 가운데를 가리는 플레어만 조금 위를 봄)
            { "WP07", new Mount { Kind = "holo", Z = 0.265f } },
            { "WP10", new Mount { Kind = "holo", Z = 0.2f, Scale = 1.05f } },
            { "WP11", new Mount { Kind = "holo", Z = 0.26f, Scale = 1.25f } },
            { "WP12", new Mount { Kind = "holo", Z = 0.3f, Scale = 1.05f, Dark = true } },
            { "WP13", new Mount { Kind = "holo", Z = 0.195f } },
            { "WP14", new Mount { Kind = "dot", Z = 0.275f, Scale = 1.3f, Dark = true } },
            { "WP15", new Mount { Kind = "dot", Z = 0.075f, Scale = 1.15f } },
            { "WP16", new Mount { Kind = "dot", Z = 0.075f, Scale = 1.15f, Dark = true } },
        };

        private static bool Empty(ArtModel.MeshJ m)
        {
            if (m.subs == null) return true;
            foreach (ArtModel.SubJ s in m.subs) if (s != null && s.t != null && s.t.Length > 0) return false;
            return true;
        }

        // 조준기 유리: 가운데 줄의 얇은 판 (lens 재질, 또는 이름에 Glass가 든 발광 부품) → 삼각형을 빼고 자리만 돌려줌
        private static bool TakeLens(ModelJ j, float minY, out Bounds b)
        {
            if (TakeLens(j.body, j.mats, minY, out b)) return true;
            if (j.parts != null) foreach (ArtModel.MeshJ p in j.parts) if (TakeLens(p, j.mats, minY, out b)) return true;
            return false;
        }
        private const float LensMax = 0.07f;   // v231 창 크기 한도 (m) — 4cm였을 때 v228에서 키운 카빈 창이 조준기로 안 잡혀 공용 조준기가 하나 더 얹혔음
        private static bool TakeLens(ArtModel.MeshJ m, ArtModel.MatJ[] mats, float minY, out Bounds b)
        {
            b = default;
            if (m == null || m.v == null || m.subs == null || mats == null) return false;
            foreach (ArtModel.SubJ s in m.subs)
            {
                if (s == null || s.t == null || s.t.Length < 3 || s.m < 0 || s.m >= mats.Length) continue;
                string kind = mats[s.m].kind;
                if (kind != "lens" && !(kind == "glow" && m.name != null && m.name.Contains("Glass"))) continue;
                Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
                foreach (int i in s.t)
                {
                    var p = new Vector3(m.v[i * 3], m.v[i * 3 + 1], m.v[i * 3 + 2]);
                    lo = Vector3.Min(lo, p);
                    hi = Vector3.Max(hi, p);
                }
                Vector3 e = hi - lo, c = (lo + hi) * 0.5f;
                if (Mathf.Abs(c.x) > 0.003f || e.z > 0.004f || e.x < 0.006f || e.x > LensMax || e.y < 0.006f || e.y > LensMax || c.y < minY) continue;
                s.t = new int[0];
                b = new Bounds(c, e);
                return true;
            }
            return false;
        }

        private static Mesh pane;
        private static Material paneMat;
        private static Renderer GlassPane(Transform parent, Vector3 at, Vector3 size)
        {
            if (pane == null)
            {
                pane = new Mesh { name = "VM_Glass" };
                pane.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
                pane.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
                pane.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
                pane.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                pane.RecalculateBounds();
            }
            if (paneMat == null) paneMat = GB.AlphaUnlit(Texture2D.whiteTexture, new Color(GlassTint.r, GlassTint.g, GlassTint.b, GlassA));
            GameObject g = Part(parent, "Glass", pane, paneMat, at);
            g.transform.localScale = new Vector3(size.x, size.y, 1f);
            return g.GetComponent<Renderer>();
        }

        // 공용 조준기를 총 윗면에 얹음 (사용자 K-44의 홀로그래픽 · C-2 마커의 도트 모양) — 새 모델에 조준기가 없으면 저절로 달림
        private static void AttachSight(string code, VmInfo info, ModelJ j, Transform root)
        {
            if (!mounts.TryGetValue(code, out Mount m) || m.Kind == null) m = new Mount { Kind = info.Style == VmStyle.Pistol ? "dot" : "holo", Z = info.Grip.z + 0.07f };
            TextAsset ta = Resources.Load<TextAsset>("Weapons/SIGHT_" + m.Kind);
            ModelJ s = ta != null ? JsonUtility.FromJson<ModelJ>(ta.text) : null;
            if (s == null || !s.IsArt) { Debug.LogWarning("[ViewModels] 조준기 없음: Resources/Weapons/SIGHT_" + m.Kind + ".json"); return; }
            if (m.Dark) foreach (ArtModel.MatJ q in s.mats) if (q.name != null && q.name.EndsWith("_frame")) q.col = new[] { 0.294f, 0.322f, 0.361f };
            if (!TakeLens(s, 0f, out Bounds lens)) return;
            float y = float.MinValue;
            for (int i = -1; i <= 1; i++) y = Mathf.Max(y, TopAt(j.body, m.Z + i * 0.02f * m.Scale));
            if (y < -1f) y = info.Grip.y + 0.07f;
            Mesh mesh = ArtModel.Build("FP/SIGHT_" + m.Kind + (m.Dark ? "#d" : ""), s.body, s.mats, Vector3.zero, out Material[] ms);
            GameObject g = Part(root, "Sight", mesh, null, new Vector3(0f, y - 0.0005f, m.Z));
            g.GetComponent<MeshRenderer>().sharedMaterials = ms;
            g.transform.localScale = Vector3.one * m.Scale;
            info.Glass = GlassPane(g.transform, lens.center, lens.size);
            info.HasSight = true;
            info.Sight = g.transform.localPosition + lens.center * m.Scale;
            info.SightHalf = lens.extents.y * m.Scale;
        }

        // 가운데 줄(x = 0)의 z 자리에서 가장 높은 면
        private static float TopAt(ArtModel.MeshJ m, float z)
        {
            float best = float.MinValue;
            if (m == null || m.v == null || m.subs == null) return best;
            float[] v = m.v;
            foreach (ArtModel.SubJ s in m.subs)
            {
                if (s == null || s.t == null) continue;
                for (int i = 0; i + 2 < s.t.Length; i += 3)
                {
                    int a = s.t[i] * 3, b = s.t[i + 1] * 3, c = s.t[i + 2] * 3;
                    float d = (v[b] - v[a]) * (v[c + 2] - v[a + 2]) - (v[c] - v[a]) * (v[b + 2] - v[a + 2]);
                    if (Mathf.Abs(d) < 1e-9f) continue;
                    float w1 = (-v[a] * (v[c + 2] - v[a + 2]) - (v[c] - v[a]) * (z - v[a + 2])) / d, w2 = ((v[b] - v[a]) * (z - v[a + 2]) + v[a] * (v[b + 2] - v[a + 2])) / d;
                    if (w1 < 0f || w2 < 0f || w1 + w2 > 1f) continue;
                    best = Mathf.Max(best, v[a + 1] + w1 * (v[b + 1] - v[a + 1]) + w2 * (v[c + 1] - v[a + 1]));
                }
            }
            return best;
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
