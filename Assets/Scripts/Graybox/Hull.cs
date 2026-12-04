using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 각기둥 모양 (단면 정N각형, 로컬 Y가 축)
    public struct PrismSpec
    {
        public int Sides;
        public float Apothem;      // 가운데에서 면까지
        public float Length;
        public bool AxisU;         // 긴 텍스처(128×32): 텍스처 가로를 언제나 축 방향으로
        public bool AxisV;         // 세로로 긴 텍스처(32×128): 텍스처 세로를 언제나 축 방향으로
        public bool NoCaps;        // 뚜껑 없음 (트러스)
        public float AlongTiles;   // 축 방향으로 텍스처를 몇 번 반복
        public float AcrossMin, AcrossMax;   // 면을 가로지르는 쪽에 쓸 텍스처 범위 (0~1)
        public float CapFill;      // 뚜껑 텍스처에서 도형이 차지하는 비율

        public float Radius => Apothem / Mathf.Cos(Mathf.PI / Sides);
        public float SideLength => 2f * Apothem * Mathf.Tan(Mathf.PI / Sides);

        public static PrismSpec Make(int sides, float apothem, float length, float alongTiles = 1f, bool axisU = false, float capFill = 1f)
            => new PrismSpec { Sides = sides, Apothem = apothem, Length = length, AxisU = axisU, AlongTiles = alongTiles, AcrossMin = 0f, AcrossMax = 1f, CapFill = capFill };

        // 같은 단면을 조금 키운 얇은 띠 (업그레이드 고리, 빈 자리 틀)
        public PrismSpec Ring(float grow, float length) => Make(Sides, Apothem + grow, length);

        public string Key => $"{Sides}_{Apothem:F3}_{Length:F2}_{(AxisU ? 1 : 0)}{(AxisV ? 1 : 0)}{(NoCaps ? 1 : 0)}_{AlongTiles:F1}_{AcrossMin:F3}_{AcrossMax:F3}_{CapFill:F3}";
    }

    // 정거장 껍데기 (텍스처: Resources/Hull). 1텍셀 = 5cm
    //  - 핵심(코어·테더): 팔각 156px(7.8m) × 길이 128px(6.4m), 옆면은 64px 타일 2장
    //  - 기능 모듈: 팔각 한 변 32px(1.6m) × 128px(6.4m), 옆면마다 128×32 벽 텍스처를 무작위로
    //  - 궤도 추진기: 육각 한 변 64px(3.2m) × 128px, 옆면 64×128
    //  - 연결관: 사각 32px(1.6m) 정육면체, 바깥 4면에 32×32 패널
    //  - 텍스처 위쪽이 세상의 위를 향하게 UV를 잡음 (긴 벽 텍스처는 가로를 늘 축 방향으로)
    public static class Hull
    {
        public const float Px = 0.05f;
        public const float BigApothem = 78f * Px;        // 3.9m
        public const float ModuleLength = 128f * Px;     // 6.4m
        public const float JointSize = 32f * Px;         // 1.6m

        public static readonly PrismSpec Big = PrismSpec.Make(8, BigApothem, ModuleLength, 2f);
        public static readonly PrismSpec Small = PrismSpec.Make(8, 32f * Px * 0.5f / Mathf.Tan(Mathf.PI / 8f), ModuleLength, 1f, true);
        public static readonly PrismSpec Hex = PrismSpec.Make(6, 64f * Px * Mathf.Cos(Mathf.PI / 6f), ModuleLength, 1f, false, 121f / 128f);
        public static readonly PrismSpec Joint = PrismSpec.Make(4, JointSize * 0.5f, JointSize);

        // 빈 자리 트러스: 사각 32px(1.6m) × 128px(6.4m), 뚜껑 없음, 32×128 텍스처 세로가 축 방향
        public static PrismSpec Truss()
        {
            PrismSpec s = PrismSpec.Make(4, JointSize * 0.5f, ModuleLength);
            s.AxisV = true;
            s.NoCaps = true;
            return s;
        }

        // 채집관(육각): 64px 텍스처의 주황 기둥 부분(가로 14~50px)을 면마다 → 한 변 0.9m, 텍스처 한 장 = 6.4m (세로로 2배 늘림)
        public static PrismSpec Pipe(float length)
        {
            PrismSpec s = PrismSpec.Make(6, 9f * Px * Mathf.Sqrt(3f), length, length / (128f * Px));
            s.AcrossMin = 2f / 40f;    // v017: 단계별 테더 텍스처(40×64)의 주황 기둥 부분 (예전 64×64의 14~50px와 같은 자리)
            s.AcrossMax = 38f / 40f;
            return s;
        }

        public enum Skin
        {
            Radial, Cargo, Hazard, Bolted, Locker, Manifold,                       // 핵심 모듈
            IntCorridor, IntBulkhead, IntUtility, IntCargobay,                     // 기능 모듈 벽
            ExtArmor, ExtRadiator, ExtTruss, ExtThrusters,
            PanelXbrace, PanelLouver, PanelJunction, PanelHatch,                   // 연결관
            Tether, HexNozzle, HexMount, HexSide,                                  // 채집관·추진기
            NozzleGlowOrange, NozzleGlowYellow, NozzleGlowBlue, NozzleGlowMask,    // 추진기 노즐 발광 (Lv1 주황 · Lv2 노랑 · Lv3 파랑 · 흑백 강도 마스크)
            FlameOrange, FlameYellow, FlameBlue, FlameMask,                        // 추진기 화염 (128×32 = 32×32 4칸 애니메이션, 온도: 주황 < 노랑 < 하늘색)
            FlameMint, FlameMintMask,                                              // v030 추진기 화염 (384×64 = 64×64 6칸, 민트·하늘색 고정)
            ReactorSide, ReactorCap,                                               // 융합로 코어
            TrussXbrace, TrussWarren,                                              // 빈 자리 트러스
            CmdCap,                                                                // v057 사령부 윗·아랫면 (256px 고해상도 팔각 뚜껑, 단계 색)
            Accent,                                                                // v057 단계 포인트 발광 (주황 → 노랑 → 파랑, 텍스처 없음)
        }

        public static readonly Skin[] Walls = { Skin.IntCorridor, Skin.IntBulkhead, Skin.IntUtility, Skin.IntCargobay, Skin.ExtArmor, Skin.ExtRadiator, Skin.ExtTruss, Skin.ExtThrusters };
        public static readonly Skin[] Panels = { Skin.PanelXbrace, Skin.PanelLouver, Skin.PanelJunction, Skin.PanelHatch };

        private static readonly Dictionary<Skin, string> files = new Dictionary<Skin, string>
        {
            { Skin.Radial, "hull_cap_01_radial" }, { Skin.Cargo, "hull_cap_02_cargo" },
            { Skin.Hazard, "hull_trim_01_hazard" }, { Skin.Bolted, "hull_trim_02_bolted" }, { Skin.Locker, "hull_trim_03_locker" }, { Skin.Manifold, "hull_trim_04_manifold" },
            { Skin.IntCorridor, "int_wall_01_corridor" }, { Skin.IntBulkhead, "int_wall_02_bulkhead" }, { Skin.IntUtility, "int_wall_03_utility" }, { Skin.IntCargobay, "int_wall_04_cargobay" },
            { Skin.ExtArmor, "ext_wall_01_armor" }, { Skin.ExtRadiator, "ext_wall_02_radiator" }, { Skin.ExtTruss, "ext_wall_03_truss_pipes" }, { Skin.ExtThrusters, "ext_wall_04_thrusters" },
            { Skin.PanelXbrace, "panel_01_xbrace" }, { Skin.PanelLouver, "panel_02_louver" }, { Skin.PanelJunction, "panel_03_junction" }, { Skin.PanelHatch, "panel_04_hatch" },
            { Skin.Tether, "orbital_tether_orange" }, { Skin.HexNozzle, "thruster_hex_nozzle" }, { Skin.HexMount, "thruster_hex_mount" }, { Skin.HexSide, "thruster_side_1bay" },
            { Skin.NozzleGlowOrange, "thruster_hex_nozzle_emissive_orange" }, { Skin.NozzleGlowYellow, "thruster_hex_nozzle_emissive_yellow" }, { Skin.NozzleGlowBlue, "thruster_hex_nozzle_emissive_blue" }, { Skin.NozzleGlowMask, "thruster_hex_nozzle_emissive_mask" },
            { Skin.FlameOrange, "thruster_flame_orange" }, { Skin.FlameYellow, "thruster_flame_yellow" }, { Skin.FlameBlue, "thruster_flame_skyblue" }, { Skin.FlameMask, "thruster_flame_mask" },
            { Skin.FlameMint, "thruster_flame_mint" }, { Skin.FlameMintMask, "thruster_flame_mint_mask" },
            { Skin.ReactorSide, "fusion_reactor_side" }, { Skin.ReactorCap, "fusion_reactor_cap_oct" },
            { Skin.TrussXbrace, "truss_01_xbrace" }, { Skin.TrussWarren, "truss_02_warren" },
            { Skin.CmdCap, "command_cap_t1" }, { Skin.Accent, "" },
        };

        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<Skin, Material> mats = new Dictionary<Skin, Material>();
        private static readonly Dictionary<Skin, Texture2D> texs = new Dictionary<Skin, Texture2D>();
        private static readonly Dictionary<Skin, Material> cutouts = new Dictionary<Skin, Material>();
        private static readonly Dictionary<(Skin, int), Material> tierMats = new Dictionary<(Skin, int), Material>();
        private static readonly Dictionary<(Skin, int), Texture2D> tierTexs = new Dictionary<(Skin, int), Texture2D>();
        private static readonly Dictionary<Material, Skin> skinOf = new Dictionary<Material, Skin>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { meshes.Clear(); mats.Clear(); texs.Clear(); cutouts.Clear(); tierMats.Clear(); tierTexs.Clear(); skinOf.Clear(); }

        // ── 업그레이드 단계 텍스처 (v017): 1 주황 · 2 노랑 · 3 파랑. 파일은 기본 이름 + _t1·_t2·_t3 ──
        //  벽 8종 · 뚜껑 2종 · 연결관 패널 4종 · 테더 채집관 · 추진기(옆·받침·노즐) · 융합로(1단계는 기본 그대로)
        private static readonly HashSet<Skin> tiered = new HashSet<Skin>
        {
            Skin.IntCorridor, Skin.IntBulkhead, Skin.IntUtility, Skin.IntCargobay, Skin.ExtArmor, Skin.ExtRadiator, Skin.ExtTruss, Skin.ExtThrusters,
            Skin.Radial, Skin.Cargo, Skin.PanelXbrace, Skin.PanelLouver, Skin.PanelJunction, Skin.PanelHatch,
            Skin.Tether, Skin.HexNozzle, Skin.HexMount, Skin.HexSide, Skin.ReactorSide, Skin.ReactorCap,
            Skin.CmdCap, Skin.Accent,
        };

        // 업그레이드 진행(0~1) → 텍스처 단계. 레벨 5단계면 Lv1~2 주황 · Lv3~4 노랑 · Lv5 파랑 (추진기 화염 온도와 같음)
        public static int TierOf(float t01) => t01 < 0.3f ? 1 : t01 < 0.8f ? 2 : 3;

        private static string TierFile(Skin s, int tier)
        {
            if (s == Skin.Tether) return "orbital_tether_t" + tier;
            if (s == Skin.CmdCap) return "command_cap_t" + tier;   // v057
            if ((s == Skin.ReactorSide || s == Skin.ReactorCap) && tier == 1) return files[s];
            return files[s] + "_t" + tier;
        }

        public static Texture2D Tex(Skin s, int tier)
        {
            if (tier <= 0 || !tiered.Contains(s)) return Tex(s);
            if (tierTexs.TryGetValue((s, tier), out Texture2D t) && t != null) return t;
            t = Resources.Load<Texture2D>("Hull/" + TierFile(s, tier));
            if (t == null) { Debug.LogWarning("[Hull] 단계 텍스처 없음: Resources/Hull/" + TierFile(s, tier)); t = Tex(s); }
            tierTexs[(s, tier)] = t;
            return t;
        }

        // v057 단계 포인트 발광 재질 (Retier로 단계 색이 바뀜)
        private static Material AccentMat(int tier)
        {
            tier = Mathf.Clamp(tier, 1, 3);
            if (tierMats.TryGetValue((Skin.Accent, tier), out Material m) && m != null) return m;
            Color c = tier == 1 ? new Color(1f, 0.55f, 0.15f) : tier == 2 ? new Color(1f, 0.84f, 0.2f) : new Color(0.3f, 0.62f, 1f);
            m = GB.Glow(c, 1.7f);
            tierMats[(Skin.Accent, tier)] = m;
            skinOf[m] = Skin.Accent;
            return m;
        }

        public static Material Mat(Skin s, int tier)
        {
            if (s == Skin.Accent) return AccentMat(tier);
            if (tier <= 0 || !tiered.Contains(s)) return Mat(s);
            if (tierMats.TryGetValue((s, tier), out Material m) && m != null) return m;
            m = GB.Lit(Color.white, 0.1f);
            Texture2D tex = Tex(s, tier);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            if (s == Skin.ReactorSide || s == Skin.ReactorCap)
            {
                // v018 융합로 발광: 코일 고리(뚜껑)·상태등(옆)만 빛남 (단계 색). 밝기는 CoreGlow가 내구도에 맞춰 바꿈
                Texture2D glow = Resources.Load<Texture2D>("Hull/" + (s == Skin.ReactorSide ? "fusion_reactor_side_glow_t" : "fusion_reactor_cap_oct_glow_t") + tier);
                if (glow != null)
                {
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    m.SetTexture("_EmissionMap", glow);
                    m.SetColor("_EmissionColor", Color.white * 1.3f);
                }
            }
            tierMats[(s, tier)] = m;
            skinOf[m] = s;
            return m;
        }

        // root 아래 모든 몸체의 Hull 재질을 그 단계 재질로 (무작위로 고른 벽 종류는 그대로). 표시물(NoTint)·포탑 모델 재질은 그대로
        public static void Retier(Transform root, int tier)
        {
            if (root == null) return;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponentInParent<NoTint>() != null) continue;
                Material[] ms = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null || !skinOf.TryGetValue(ms[i], out Skin s) || !tiered.Contains(s)) continue;
                    Material nm = Mat(s, tier);
                    if (nm != ms[i]) { ms[i] = nm; changed = true; }
                }
                if (changed) r.sharedMaterials = ms;
            }
        }

        // 구멍 뚫린 텍스처용 (알파 잘라내기 + 양면)
        public static Material CutoutMat(Skin s)
        {
            if (cutouts.TryGetValue(s, out Material m) && m != null) return m;
            Texture2D tex = Tex(s);
            m = tex != null ? GB.Cutout(tex) : GB.Lit(new Color(0.3f, 0.36f, 0.45f));
            cutouts[s] = m;
            return m;
        }

        public static Texture2D Tex(Skin s)
        {
            if (texs.TryGetValue(s, out Texture2D t) && t != null) return t;
            t = Resources.Load<Texture2D>("Hull/" + files[s]);
            if (t == null) Debug.LogWarning("[Hull] 텍스처 없음: Resources/Hull/" + files[s]);
            texs[s] = t;
            return t;
        }

        public static Material Mat(Skin s)
        {
            if (s == Skin.Accent) return AccentMat(1);
            if (mats.TryGetValue(s, out Material m) && m != null) return m;
            Texture2D tex = Tex(s);
            m = GB.Lit(Color.white, 0.1f);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            else m.SetColor("_BaseColor", new Color(0.6f, 0.62f, 0.66f));
            mats[s] = m;
            skinOf[m] = s;
            return m;
        }

        public static Material RandomWall() => Mat(Walls[Random.Range(0, Walls.Length)]);
        public static Material RandomPanel() => Mat(Panels[Random.Range(0, Panels.Length)]);

        // 수평 방향 축이면 윗면이 세상 위를 보게 (면이 위·아래·옆으로 나란히), 수직이면 그대로
        public static Quaternion AxisRot(Vector3 dir)
        {
            if (Mathf.Abs(dir.y) > 0.99f) return dir.y > 0f ? Quaternion.identity : Quaternion.Euler(180f, 0f, 0f);
            return Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
        }

        // 각기둥 하나. mats: 옆면 0~N-1(법선 k*360/N°, 0이 로컬 +X) + N 아래 뚜껑(-Y) + N+1 위 뚜껑(+Y)
        public static GameObject Body(string name, Transform parent, Vector3 localPos, Quaternion localRot, PrismSpec spec, Material[] faceMats, bool collider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            Vector3 upLocal = Quaternion.Inverse(go.transform.rotation) * Vector3.up;   // 정거장 루트는 회전하지 않음
            Mesh mesh = Get(spec, upLocal);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = faceMats;
            if (collider)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.convex = true;
                mc.sharedMesh = mesh;
            }
            return go;
        }

        // 위쪽 절반을 잘라 낸 각기둥 (v015 요격·방어 모듈): 세상 위 방향에 수직인, 축을 지나는 면으로 자름
        //  mats: 옆면 0~N-1 + N 아래 뚜껑 + N+1 위 뚜껑 + N+2 잘린 면(갑판). 콜라이더도 잘린 모양
        public static GameObject HalfBody(string name, Transform parent, Vector3 localPos, Quaternion localRot, PrismSpec spec, Material[] faceMats, bool collider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            Vector3 upLocal = Quaternion.Inverse(go.transform.rotation) * Vector3.up;
            Vector3 cut = new Vector3(upLocal.x, 0f, upLocal.z);
            cut = cut.sqrMagnitude > 1e-4f ? cut.normalized : Vector3.right;
            Mesh mesh = Get(spec, upLocal, cut);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = faceMats;
            if (collider)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.convex = true;
                mc.sharedMesh = mesh;
            }
            return go;
        }

        // 뿔대 (v018 추진기 노즐 벨): 아래 외접 반지름 rb · 위 rt. 재질 0 옆면(면마다 텍스처 한 장) · 1 아래 뚜껑 · 2 위 뚜껑
        //  뚜껑 텍스처는 각기둥 뚜껑과 같은 방식 (로컬 +X 면 쪽이 텍스처 위, capFill 비율)
        public static GameObject Frustum(string name, Transform parent, Vector3 localPos, Quaternion localRot, int sides, float rb, float rt, float length, Material side, Material bottom, Material top, float capFill, bool collider)
        {
            string key = $"Frustum_{sides}_{rb:F2}_{rt:F2}_{length:F2}_{capFill:F3}";
            if (!meshes.TryGetValue(key, out Mesh mesh) || mesh == null) { mesh = BuildFrustum(sides, rb, rt, length, capFill); meshes[key] = mesh; }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { side, bottom, top };
            if (collider)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.convex = true;
                mc.sharedMesh = mesh;
            }
            return go;
        }

        private static Mesh BuildFrustum(int N, float rb, float rt, float len, float capFill)
        {
            float step = 360f / N, h = len * 0.5f;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var subs = new[] { new List<int>(), new List<int>(), new List<int>() };
            for (int k = 0; k < N; k++)
            {
                Vector3 b0 = Corner(k * step - step * 0.5f, rb), b1 = Corner(k * step + step * 0.5f, rb);
                Vector3 t0 = Corner(k * step - step * 0.5f, rt), t1 = Corner(k * step + step * 0.5f, rt);
                b0.y = b1.y = -h;
                t0.y = t1.y = h;
                Vector3 nk = Vector3.Cross(t0 - b0, b1 - b0).normalized;
                if (Vector3.Dot(nk, FaceNormal(k, N)) < 0f) nk = -nk;
                int i0 = v.Count;
                v.Add(b0); v.Add(b1); v.Add(t1); v.Add(t0);
                for (int j = 0; j < 4; j++) n.Add(nk);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(1f, 0f)); uv.Add(new Vector2(1f, 1f)); uv.Add(new Vector2(0f, 1f));
                Tri(subs[0], v, i0, i0 + 1, i0 + 2, nk);
                Tri(subs[0], v, i0, i0 + 2, i0 + 3, nk);
            }
            for (int s = 0; s < 2; s++)
            {
                float y = s == 0 ? -h : h, r = s == 0 ? rb : rt;
                Vector3 nc = s == 0 ? Vector3.down : Vector3.up;
                Vector3 tc = FaceNormal(0, N), rc = Vector3.Cross(nc, tc);
                float ext = 0f;
                for (int j = 0; j < N; j++) ext = Mathf.Max(ext, Mathf.Abs(Vector3.Dot(Corner(j * step + step * 0.5f, r), rc)));
                float scale = capFill / (2f * Mathf.Max(0.01f, ext));
                int center = v.Count;
                v.Add(new Vector3(0f, y, 0f)); n.Add(nc); uv.Add(new Vector2(0.5f, 0.5f));
                for (int j = 0; j < N; j++)
                {
                    Vector3 p = Corner(j * step + step * 0.5f, r);
                    p.y = y;
                    v.Add(p); n.Add(nc);
                    uv.Add(new Vector2(0.5f + Vector3.Dot(p, rc) * scale, 0.5f + Vector3.Dot(p, tc) * scale));
                }
                for (int j = 0; j < N; j++) Tri(subs[1 + s], v, center, center + 1 + j, center + 1 + (j + 1) % N, nc);
            }
            var mesh = new Mesh { name = $"Frustum_{N}_{rb:F2}_{rt:F2}" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 3;
            for (int i = 0; i < 3; i++) mesh.SetTriangles(subs[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }

        // 한 가지 재질로 칠한 각기둥 (띠·틀·받침)
        public static GameObject Band(string name, Transform parent, Vector3 localPos, Quaternion localRot, PrismSpec spec, Material m, bool collider)
        {
            var arr = new Material[spec.Sides + 2];
            for (int i = 0; i < arr.Length; i++) arr[i] = m;
            return Body(name, parent, localPos, localRot, spec, arr, collider);
        }

        public static Vector3 FaceNormal(int k, int sides)
        {
            float a = k * 2f * Mathf.PI / sides;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }

        // cut: 자를 면의 법선(로컬, 축에 수직). zero면 안 자름. 법선 쪽 절반을 버림
        private static Mesh Get(PrismSpec sp, Vector3 upLocal, Vector3 cut = default)
        {
            bool clip = cut.sqrMagnitude > 1e-6f;
            string key = $"{sp.Key}_{upLocal.x:F1}_{upLocal.y:F1}_{upLocal.z:F1}" + (clip ? $"_cut{cut.x:F2}_{cut.z:F2}" : "");
            if (meshes.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            int N = sp.Sides;
            float step = 360f / N, a = sp.Apothem, R = sp.Radius, h = sp.Length * 0.5f, side = sp.SideLength;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var subs = new List<int>[N + (clip ? 3 : 2)];
            for (int i = 0; i < subs.Length; i++) subs[i] = new List<int>();

            // 옆면
            for (int k = 0; k < N; k++)
            {
                Vector3 nk = FaceNormal(k, N);
                Vector3 pa = Corner(k * step - step * 0.5f, R), pb = Corner(k * step + step * 0.5f, R);
                Vector3 t0 = (pb - pa).normalized;     // 면을 가로지르는 방향
                Vector3 c = nk * a;                     // 면 가운데
                Vector3 up = upLocal - nk * Vector3.Dot(upLocal, nk);
                float upAxis = up.y, upAcross = Vector3.Dot(up, t0);

                Vector3 imgUp, imgRight;
                bool upIsAxis;
                if (sp.AxisV)
                {
                    // 세로(v)를 축 방향으로 고정 (세운 모듈이면 세상 위 쪽이 위)
                    imgUp = Vector3.Dot(Vector3.up, upLocal) < -0.1f ? Vector3.down : Vector3.up;
                    imgRight = Vector3.Cross(nk, imgUp);
                    upIsAxis = true;
                }
                else if (sp.AxisU)
                {
                    // 가로(u)를 축 방향으로 고정, 위쪽은 가능하면 세상 위로
                    Vector3 r = Vector3.up;
                    Vector3 u = Vector3.Cross(r, nk);
                    if (Vector3.Dot(u, upLocal) < -0.1f) { r = -r; u = -u; }
                    imgRight = r; imgUp = u; upIsAxis = false;
                }
                else
                {
                    if (Mathf.Abs(upAxis) >= Mathf.Abs(upAcross) && Mathf.Abs(upAxis) > 0.1f) { imgUp = new Vector3(0f, Mathf.Sign(upAxis), 0f); upIsAxis = true; }
                    else if (Mathf.Abs(upAcross) > 0.1f) { imgUp = t0 * Mathf.Sign(upAcross); upIsAxis = false; }
                    else { imgUp = t0; upIsAxis = false; }    // 윗면·아랫면
                    imgRight = Vector3.Cross(nk, imgUp);
                }

                Vector3[] q = { pa + Vector3.down * h, pa + Vector3.up * h, pb + Vector3.up * h, pb + Vector3.down * h };
                Vector2 SideUv(Vector3 p)
                {
                    Vector3 d = p - c;
                    float ru = Vector3.Dot(d, imgRight), rv = Vector3.Dot(d, imgUp);
                    // 축 방향: 0~AlongTiles, 가로지르는 방향: AcrossMin~AcrossMax
                    float along = (upIsAxis ? rv : ru) / sp.Length + 0.5f;
                    float across = (upIsAxis ? ru : rv) / side + 0.5f;
                    along *= sp.AlongTiles;
                    across = Mathf.Lerp(sp.AcrossMin, sp.AcrossMax, across);
                    return upIsAxis ? new Vector2(across, along) : new Vector2(along, across);
                }
                if (clip) { AddPoly(subs[k], v, n, uv, ClipPoly(q, cut), nk, SideUv); continue; }
                int b0 = v.Count;
                foreach (Vector3 p in q)
                {
                    v.Add(p);
                    n.Add(nk);
                    uv.Add(SideUv(p));
                }
                Tri(subs[k], v, b0, b0 + 1, b0 + 2, nk);
                Tri(subs[k], v, b0, b0 + 2, b0 + 3, nk);
            }

            // 뚜껑 2개 (가운데에서 부채꼴). 텍스처 위쪽 = 세상 위에 가장 가까운 면 방향 (도형의 평평한 변과 텍스처가 맞게)
            for (int s = 0; s < 2 && !sp.NoCaps; s++)
            {
                float y = s == 0 ? -h : h;
                Vector3 nc = s == 0 ? Vector3.down : Vector3.up;
                Vector3 proj = upLocal - nc * Vector3.Dot(upLocal, nc);
                Vector3 tc = FaceNormal(0, N);
                if (proj.sqrMagnitude > 0.01f)
                {
                    float best = -2f;
                    for (int k = 0; k < N; k++)
                    {
                        float dd = Vector3.Dot(FaceNormal(k, N), proj.normalized);
                        if (dd > best) { best = dd; tc = FaceNormal(k, N); }
                    }
                }
                Vector3 rc = Vector3.Cross(nc, tc);
                float ext = 0f;
                for (int j = 0; j < N; j++) ext = Mathf.Max(ext, Mathf.Abs(Vector3.Dot(Corner(j * step + step * 0.5f, R), rc)));
                float scale = sp.CapFill / (2f * ext);
                if (clip)
                {
                    var cp = new Vector3[N];
                    for (int j = 0; j < N; j++) { cp[j] = Corner(j * step + step * 0.5f, R); cp[j].y = y; }
                    AddPoly(subs[N + s], v, n, uv, ClipPoly(cp, cut), nc, p => new Vector2(0.5f + Vector3.Dot(p, rc) * scale, 0.5f + Vector3.Dot(p, tc) * scale));
                    continue;
                }
                int center = v.Count;
                v.Add(new Vector3(0f, y, 0f)); n.Add(nc); uv.Add(new Vector2(0.5f, 0.5f));
                for (int j = 0; j < N; j++)
                {
                    Vector3 p = Corner(j * step + step * 0.5f, R);
                    p.y = y;
                    v.Add(p); n.Add(nc);
                    uv.Add(new Vector2(0.5f + Vector3.Dot(p, rc) * scale, 0.5f + Vector3.Dot(p, tc) * scale));
                }
                for (int j = 0; j < N; j++) Tri(subs[N + s], v, center, center + 1 + j, center + 1 + (j + 1) % N, nc);
            }

            // 잘린 면(갑판): 축 방향 × 단면을 가로지르는 선분, 32px(1.6m) 패널 반복
            if (clip)
            {
                Vector3 across = Vector3.Cross(cut, Vector3.up).normalized;
                float best = 0f;
                for (int k = 0; k < N; k++) best = Mathf.Max(best, Vector3.Dot(across, FaceNormal(k, N)));
                float w = a / Mathf.Max(0.01f, best);
                const float tile = 32f * Px;
                var deck = new List<Vector3> { across * -w + Vector3.down * h, across * w + Vector3.down * h, across * w + Vector3.up * h, across * -w + Vector3.up * h };
                AddPoly(subs[N + 2], v, n, uv, deck, cut, p => new Vector2((p.y + h) / tile, (Vector3.Dot(p, across) + w) / tile));
            }

            var mesh = new Mesh { name = "Prism_" + key };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++) mesh.SetTriangles(subs[i], i);
            mesh.RecalculateBounds();
            meshes[key] = mesh;
            return mesh;
        }

        // 볼록 다각형을 면(법선 cut, 원점 지남)으로 잘라 cut 반대쪽만 남김
        private static List<Vector3> ClipPoly(IList<Vector3> poly, Vector3 cut)
        {
            var o = new List<Vector3>();
            for (int i = 0; i < poly.Count; i++)
            {
                Vector3 p = poly[i], q = poly[(i + 1) % poly.Count];
                float dp = Vector3.Dot(p, cut), dq = Vector3.Dot(q, cut);
                if (dp <= 1e-5f) o.Add(p);
                if ((dp < -1e-5f && dq > 1e-5f) || (dp > 1e-5f && dq < -1e-5f)) o.Add(Vector3.Lerp(p, q, dp / (dp - dq)));
            }
            return o;
        }

        // 볼록 다각형 하나 (부채꼴 삼각형). uv는 위치로 계산
        private static void AddPoly(List<int> tris, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Vector3> poly, Vector3 normal, System.Func<Vector3, Vector2> uvOf)
        {
            if (poly.Count < 3) return;
            int b0 = v.Count;
            foreach (Vector3 p in poly) { v.Add(p); n.Add(normal); uv.Add(uvOf(p)); }
            for (int i = 1; i < poly.Count - 1; i++) Tri(tris, v, b0, b0 + i, b0 + i + 1, normal);
        }

        private static Vector3 Corner(float deg, float r)
        {
            float a = deg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
        }

        // 앞면(법선 쪽에서 볼 때)이 보이게 감는 순서를 맞춤
        private static void Tri(List<int> list, List<Vector3> v, int i0, int i1, int i2, Vector3 normal)
        {
            Vector3 c = Vector3.Cross(v[i1] - v[i0], v[i2] - v[i0]);
            if (Vector3.Dot(c, normal) < 0f) { int t = i1; i1 = i2; i2 = t; }
            list.Add(i0); list.Add(i1); list.Add(i2);
        }
    }
}
