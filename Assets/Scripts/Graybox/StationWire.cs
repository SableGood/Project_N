using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 전술 뷰 오른쪽 위: 정거장 구조도 (스타크래프트 유닛 상태 창처럼, v016)
    //  v041 다시 만듦 — 예전엔 모듈의 모든 메시(포탑·탱크·장식) 모서리를 반투명 한 색으로 겹쳐 그려, 뒤쪽 선이 비쳐 뭐가 뭔지 구분이 안 됐음
    //  - 모듈마다 몸체 각기둥 하나(자리 모양 그대로: 코어·테더 큰 팔각 · 기능 모듈 작은 팔각 · 추진기 육각) + 연결관 상자
    //  - 불투명한 어두운 면 + 밝은 모서리 선: 앞 모듈이 뒤 모듈을 가림 (깊이). 면을 2% 줄여 앞면 모서리는 보이고 뒷면 모서리는 가려짐
    //  - 색 = 모듈 종류 (코어 흰색 · 테더 청록 · 추진기 파랑 · 요격 빨강 · 방어 노랑 · 로봇팔 보라), 밝기 = 내구도
    //    잔해는 빨갛게 깜빡임 · 꺼짐(동력 부족·꺼 둠)은 잿빛 · 고른 모듈은 흰 선 · 마우스를 올린 모듈은 밝게. 빈 자리는 회색 선만
    //  - 모듈 위에 종류 글자 한 자 (HUD가 Labels를 그림, 가까운 것 먼저·겹치면 뒤엣것은 뺌)
    //  - 전용 레이어(GB.WireLayer)에 두고 전용 카메라가 작은 RenderTexture로 그림. 복제가 아니라 자리 모양으로 만들어서 매 프레임 부품을 따라가지 않음
    //  - 끌면 돌아감(Rotate), 누르면 그 모듈·빈 자리(Pick)
    public class StationWire : MonoBehaviour
    {
        public static int Res = 140;   // v138 화면 글과 같은 도트 격자 (GrayboxHUD.WireU · v141 화면 크기에 따라)

        public RenderTexture Texture => rt;
        public ModuleSlot Highlight { get; set; }
        public ModuleSlot Selected { get; set; }

        public struct WireLabel { public Vector2 Uv; public string Text; public Color Color; }
        public readonly List<WireLabel> Labels = new List<WireLabel>();

        private class Proxy
        {
            public StationSection sec;
            public ModuleSlot slot;
            public Transform root, body;
            public Material line, fill;
            public float halfLen, radius;
            public string sig;
        }

        private Station station;
        private Camera cam;
        private RenderTexture rt;
        private Transform root;
        private readonly Dictionary<Object, Proxy> proxies = new Dictionary<Object, Proxy>();
        private readonly List<Object> drop = new List<Object>();
        private readonly List<Proxy> order = new List<Proxy>();
        private float yaw = 35f, pitch = 30f, nextScan;
        private Vector3 center;
        private float radius = 15f;
        private bool shown = true;

        private static readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();
        private static Material jointFill, jointLine;
        private static Shader unlit;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Dictionary<ModuleType, int> maxTier = new Dictionary<ModuleType, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { meshCache.Clear(); jointFill = jointLine = null; unlit = null; maxTier.Clear(); }

        private static readonly Color Orange = new Color(1f, 0.55f, 0.15f), Yellow = new Color(1f, 0.88f, 0.25f), Sky = new Color(0.45f, 0.85f, 1f);
        private static readonly Color Empty = new Color(0.55f, 0.6f, 0.7f), Wreck = new Color(1f, 0.3f, 0.25f);

        // 종류 색 · 글자 (HUD 안내 줄도 이걸 씀)
        public static readonly ModuleType[] LegendTypes = { ModuleType.Command, ModuleType.Core, ModuleType.Tether, ModuleType.Thruster, ModuleType.Interceptor, ModuleType.Defense, ModuleType.RobotArm };
        public static Color TypeColor(ModuleType t)
        {
            switch (t)
            {
                case ModuleType.Core: return new Color(0.92f, 0.92f, 0.88f);
                case ModuleType.AuxPower: return new Color(0.4f, 0.95f, 1f);   // v066
                case ModuleType.Tether: return new Color(0.35f, 0.95f, 0.75f);
                case ModuleType.Thruster: return new Color(0.45f, 0.7f, 1f);
                case ModuleType.Interceptor: return new Color(1f, 0.42f, 0.35f);
                case ModuleType.Defense: return new Color(1f, 0.8f, 0.3f);
                case ModuleType.RobotArm: return new Color(0.78f, 0.55f, 1f);
                case ModuleType.Command: return new Color(0.55f, 0.92f, 1f);     // v054
                case ModuleType.Hangar: return new Color(0.95f, 0.65f, 0.4f);
                case ModuleType.Armory: return ModuleFactory.ArmoryCol;      // v064
                case ModuleType.DomeShield: return ModuleFactory.DomeCol;
                case ModuleType.DroneBay: return ModuleFactory.DroneCol;
                case ModuleType.MannedMissile:
                case ModuleType.MannedGatling:
                case ModuleType.MannedRail: return new Color(1f, 0.55f, 0.7f);
            }
            return Empty;
        }
        public static string TypeGlyph(ModuleType t)
        {
            switch (t)
            {
                case ModuleType.Core: return "건";   // v066 건설 모듈
                case ModuleType.AuxPower: return "발";
                case ModuleType.Tether: return "테";
                case ModuleType.Thruster: return "추";
                case ModuleType.Interceptor: return "요";
                case ModuleType.Defense: return "방";
                case ModuleType.RobotArm: return "팔";
                case ModuleType.Command: return "사";
                case ModuleType.Hangar: return "격";
                case ModuleType.Armory: return "무";   // v064
                case ModuleType.DomeShield: return "벽";
                case ModuleType.DroneBay: return "드";
                case ModuleType.MannedMissile:
                case ModuleType.MannedGatling:
                case ModuleType.MannedRail: return "포";
            }
            return "?";
        }
        public static string TypeShort(ModuleType t)
        {
            switch (t)
            {
                case ModuleType.Core: return "건설";   // v066
                case ModuleType.AuxPower: return "보조 발전";
                case ModuleType.Tether: return "테더";
                case ModuleType.Thruster: return "추진";
                case ModuleType.Interceptor: return "요격";
                case ModuleType.Defense: return "방어";
                case ModuleType.RobotArm: return "로봇팔";
                case ModuleType.Command: return "사령부";
                case ModuleType.Hangar: return "격납고";
                case ModuleType.Armory: return "무기고";   // v064
                case ModuleType.DomeShield: return "위상 방벽";
                case ModuleType.DroneBay: return "드론 베이";
                case ModuleType.MannedMissile:
                case ModuleType.MannedGatling:
                case ModuleType.MannedRail: return "대형 포탑";
            }
            return "";
        }

        private void MakeRt()
        {
            if (rt != null) { if (cam != null) cam.targetTexture = null; rt.Release(); Destroy(rt); }
            rt = new RenderTexture(Res, Res, 16, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point, name = "StationWireRT" };
            rt.Create();
            if (cam != null) cam.targetTexture = rt;
        }

        public void Init(Station st)
        {
            station = st;
            MakeRt();
            root = new GameObject("StationWireProxies").transform;
            cam = new GameObject("StationWireCam").AddComponent<Camera>();
            cam.targetTexture = rt;
            cam.cullingMask = 1 << GB.WireLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 1000f;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.depth = -50f;
        }

        void OnDestroy()
        {
            if (rt != null) rt.Release();
            foreach (Proxy p in proxies.Values) Kill(p);
            if (root != null) Destroy(root.gameObject);
            if (cam != null) Destroy(cam.gameObject);
        }

        // 전술 뷰에서만 그림
        public void Show(bool on)
        {
            if (on == shown || cam == null) return;
            shown = on;
            cam.enabled = on;
            root.gameObject.SetActive(on);
            if (!on) Labels.Clear();
        }

        public void Rotate(Vector2 d)
        {
            yaw += d.x * 0.6f;
            pitch = Mathf.Clamp(pitch + d.y * 0.6f, -85f, 85f);
        }

        // 업그레이드 단계 0~1: 테크 트리 모듈은 단계, 레벨 모듈은 Lv
        public static float Tier01(StationSection m)
        {
            if (m == null) return 0f;
            if (m.Node != null)
            {
                if (!maxTier.TryGetValue(m.Type, out int mx))
                {
                    mx = 1;
                    foreach (TechNode n in TechTree.All) if (n.Type == m.Type) mx = Mathf.Max(mx, n.Tier);
                    maxTier[m.Type] = mx;
                }
                return mx > 1 ? Mathf.Clamp01((m.Node.Tier - 1f) / (mx - 1f)) : 1f;
            }
            return m.MaxLevel > 1 ? Mathf.Clamp01((m.Level - 1f) / (m.MaxLevel - 1f)) : 1f;
        }

        // v069 상태창 내구도 색
        // v070 채도를 낮춤 (눈이 덜 피곤하게)
        public static readonly Color HpGreen = new Color(0.9f, 0.89f, 0.84f), HpYellow = new Color(1f, 0.78f, 0.42f), HpRed = new Color(1f, 0.4f, 0.34f), Gray = new Color(0.46f, 0.48f, 0.51f);
        public static Color HpColor(StationSection m)
        {
            if (m == null || m.State != SectionState.Intact) return Gray;
            if (m.Building) return new Color(1f, 0.62f, 0.36f);
            float h = m.Hp01;
            return h > 0.66f ? HpGreen : h > 0.33f ? HpYellow : HpRed;
        }

        public static Color TierColor(float t) => t < 0.5f ? Color.Lerp(Orange, Yellow, t * 2f) : Color.Lerp(Yellow, Sky, (t - 0.5f) * 2f);

        void LateUpdate()
        {
            if (station == null || !shown) return;
            if (rt == null || rt.width != Res) MakeRt();   // v141 창 크기·글씨 크기를 바꾸면
            if (Time.unscaledTime >= nextScan) { nextScan = Time.unscaledTime + 0.4f; Scan(); }
            root.SetPositionAndRotation(station.transform.position, station.transform.rotation);   // 정거장 기준 자리로 만들었으니 루트만 따라감
            bool blink = Mathf.Repeat(Time.unscaledTime, 0.6f) < 0.35f;
            foreach (Proxy p in proxies.Values)
            {
                Color line, fill;
                bool sel = p.slot != null && p.slot == Selected, hov = !sel && p.slot != null && p.slot == Highlight;
                if (p.sec != null)
                {
                    // v069 스타크래프트처럼 내구도 색: 초록 → 노랑 → 빨강 · 잔해 = 회색 (빨갛게 깜빡) · 공사 중 = 청록 · 꺼짐 = 어둡게
                    StationSection m = p.sec;
                    Color c = HpColor(m);
                    line = c * 0.9f;   // v070 덜 진하게
                    fill = new Color(0.07f, 0.09f, 0.16f) + c * 0.05f;   // v138 짙은 남색 면 + 상아 선
                    if (m.State == SectionState.Wrecked) { line = blink ? Color.Lerp(Gray, Wreck, 0.5f) : Gray; fill = Gray * 0.12f; }
                    else if (!m.Building && !m.Operational) { line = c * 0.45f; fill = c * 0.1f; }
                    if (sel) { line = new Color(1f, 0.48f, 0.18f); fill = new Color(0.36f, 0.17f, 0.08f); }
                    else if (hov) { line = Color.Lerp(line, Color.white, 0.5f); fill = c * 0.32f; }
                }
                else
                {
                    line = sel ? new Color(1f, 0.48f, 0.18f) : hov ? Color.white : Empty * 0.5f;
                    fill = Color.black;
                }
                line.a = fill.a = 1f;
                p.line.SetColor(BaseColor, line);
                if (p.fill != null) p.fill.SetColor(BaseColor, fill);
            }
            // 카메라: 정거장 둘레를 돎 (끌어서 돌린 각도), 전체가 들어오게
            Quaternion q = Quaternion.Euler(pitch, yaw, 0f);
            float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
            cam.transform.SetPositionAndRotation(center - q * Vector3.forward * dist, q);
            BuildLabels();
        }

        // 모듈 위 종류 글자: 카메라에 가까운 것부터, 이미 놓은 글자와 겹치면 뺌
        private void BuildLabels()
        {
            Labels.Clear();
            order.Clear();
            foreach (Proxy p in proxies.Values) if (p.sec != null && p.body != null) order.Add(p);
            Vector3 cp = cam.transform.position;
            order.Sort((a, b) => (a.body.position - cp).sqrMagnitude.CompareTo((b.body.position - cp).sqrMagnitude));
            foreach (Proxy p in order)
            {
                Vector3 v = cam.WorldToViewportPoint(p.body.position);
                if (v.z <= 0f || v.x < 0.03f || v.x > 0.97f || v.y < 0.03f || v.y > 0.97f) continue;
                var uv = new Vector2(v.x, v.y);
                bool clash = false;
                foreach (WireLabel l in Labels) if ((l.Uv - uv).sqrMagnitude < 0.065f * 0.065f) { clash = true; break; }
                if (clash) continue;
                Color c = HpColor(p.sec);
                Labels.Add(new WireLabel { Uv = uv, Text = TypeGlyph(p.sec.Type), Color = c });
            }
        }

        // 모듈·빈 자리가 바뀌었으면 다시 만듦, 정거장 범위도 다시 잼
        private void Scan()
        {
            var want = new HashSet<Object>();
            foreach (StationSection m in station.Sections)
            {
                if (m == null || m.State == SectionState.Lost || m.Slot == null) continue;
                want.Add(m);
                string sig = $"{m.Type}_{m.Slot.GetInstanceID()}";
                if (proxies.TryGetValue(m, out Proxy p) && p.sig == sig) continue;
                if (p != null) Kill(p);
                p = Build(m.Slot, m);
                p.sig = sig;
                proxies[m] = p;
            }
            // v069 빈 자리(확장 가능한 곳)는 상태창에 안 그림
            drop.Clear();
            foreach (Object key in proxies.Keys) if (key == null || !want.Contains(key)) drop.Add(key);
            foreach (Object key in drop) { Kill(proxies[key]); proxies.Remove(key); }

            // 범위 (정거장 기준 자리 → 세상)
            bool any = false;
            Bounds b = new Bounds(station.transform.position, Vector3.one);
            foreach (Proxy p in proxies.Values)
            {
                if (p.body == null || p.slot == null) continue;
                var pb = new Bounds(p.body.position, Vector3.one * (Mathf.Max(p.halfLen, p.radius) * 2f));   // v054 몸체 자리 (격납고는 자리 가운데와 다름)
                if (!any) { b = pb; any = true; }
                else b.Encapsulate(pb);
            }
            center = b.center;
            radius = Mathf.Max(8f, b.extents.magnitude * 0.85f);
        }

        private static Material NewMat()
        {
            if (unlit == null) unlit = Shader.Find("Universal Render Pipeline/Unlit");
            return new Material(unlit);
        }

        // 자리 하나: 몸체 각기둥(지은 모듈은 면+선, 빈 자리는 선만) + 연결관
        private Proxy Build(ModuleSlot s, StationSection m)
        {
            var p = new Proxy { sec = m, slot = s, line = NewMat(), fill = m != null ? NewMat() : null };
            p.root = new GameObject("W_" + s.name).transform;
            p.root.SetParent(root, false);
            p.root.gameObject.layer = GB.WireLayer;
            PrismSpec sh = s.Shape;
            p.halfLen = sh.Length * 0.5f;
            p.radius = sh.Radius;
            if (m != null && ModuleDefs.IsLarge(m.Type))
            {
                // v054 격납고: 얇은 팔각 기둥 + 긴 칸 (자리 모양보다 훨씬 큼) · v064 대형 모듈 모두
                // v069 세운 모양: 기둥은 자리 축으로 5m · 몸체는 세로 22m (단면 반지름 ≈ 깊이 10m의 반)
                Quaternion ar = Hull.AxisRot(s.Axis);
                float pl = ModuleFactory.UprightPillarLen;
                Piece(p.root, "p", s.InnerEnd + s.Axis * (pl * 0.5f), ar, 8, 1.4f, pl, p.fill, p.line);
                p.body = Piece(p.root, "b", s.InnerEnd + s.Axis * (pl + ModuleFactory.HangarH * 0.5f) - Vector3.up * ModuleFactory.UprightDrop, Quaternion.identity, 8, ModuleFactory.HangarH * 0.55f, ModuleFactory.HangarLen, p.fill, p.line);   // v121 몸체가 붐 아래로 매달림
                p.halfLen = ModuleFactory.HangarLen * 0.5f;
                p.radius = ModuleFactory.LargeOut;
            }
            else if (s.Special)
            {
                // v059 빈 특수 자리: 붐 자리만 (자리 모양은 격납고 부피라 너무 큼)
                p.body = Piece(p.root, "b", s.Axis * (ModuleSlot.CmdApothem + ModuleSlot.SpecialBoom * 0.5f), s.Rot, 4, 1.5f, ModuleSlot.SpecialBoom, p.fill, p.line);
                p.halfLen = ModuleSlot.SpecialBoom * 0.5f;
                p.radius = 2f;
            }
            else p.body = Piece(p.root, "b", s.Center, s.Rot, sh.Sides, sh.Apothem, sh.Length, p.fill, p.line);
            if (s.Geom.HasJoint)
            {
                if (jointFill == null)
                {
                    jointFill = NewMat(); jointFill.SetColor(BaseColor, new Color(0.07f, 0.075f, 0.09f, 1f));
                    jointLine = NewMat(); jointLine.SetColor(BaseColor, new Color(0.38f, 0.4f, 0.46f, 1f));
                }
                PrismSpec j = Hull.Joint;
                float jl = s.Geom.JointLen > 0f ? s.Geom.JointLen : j.Length;   // v054 추진기 버팀대
                Piece(p.root, "j", s.Geom.JointCenter, s.Geom.JointRot, j.Sides, j.Apothem, jl, m != null ? jointFill : null, jointLine);
            }
            return p;
        }

        private static Transform Piece(Transform parent, string name, Vector3 localPos, Quaternion localRot, int sides, float apothem, float length, Material fill, Material line)
        {
            var go = new GameObject(name);
            go.layer = GB.WireLayer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            if (fill != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = Prism(sides, apothem, length, false);
                Off(go.AddComponent<MeshRenderer>(), fill);
            }
            var e = new GameObject("e");
            e.layer = GB.WireLayer;
            e.transform.SetParent(go.transform, false);
            e.AddComponent<MeshFilter>().sharedMesh = Prism(sides, apothem, length, true);
            Off(e.AddComponent<MeshRenderer>(), line);
            return go.transform;
        }

        private static void Off(MeshRenderer r, Material m)
        {
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        private void Kill(Proxy p)
        {
            if (p == null) return;
            if (p.root != null) Destroy(p.root.gameObject);
            if (p.line != null) Destroy(p.line);
            if (p.fill != null) Destroy(p.fill);
        }

        // 각기둥 (가운데 원점, 축 = 로컬 Y, 모서리 자리는 Hull과 같음). edges면 모서리 선, 아니면 2% 줄인 면
        private static Mesh Prism(int sides, float apothem, float length, bool edges)
        {
            string key = $"{sides}_{apothem:F3}_{length:F3}_{(edges ? "e" : "f")}";
            if (meshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            float k = edges ? 1f : 0.98f;
            float R = apothem / Mathf.Cos(Mathf.PI / sides) * k, h = length * 0.5f * k, step = 360f / sides;
            var top = new Vector3[sides];
            var bot = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (i * step - step * 0.5f) * Mathf.Deg2Rad;
                top[i] = new Vector3(Mathf.Cos(a) * R, h, Mathf.Sin(a) * R);
                bot[i] = new Vector3(Mathf.Cos(a) * R, -h, Mathf.Sin(a) * R);
            }
            var v = new List<Vector3>();
            var idx = new List<int>();
            var mesh = new Mesh { name = "WirePrism_" + key };
            if (edges)
            {
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    v.Add(top[i]); v.Add(top[j]);
                    v.Add(bot[i]); v.Add(bot[j]);
                    v.Add(top[i]); v.Add(bot[i]);
                }
                for (int i = 0; i < v.Count; i++) idx.Add(i);
                mesh.SetVertices(v);
                mesh.SetIndices(idx, MeshTopology.Lines, 0);
            }
            else
            {
                // 옆면: 앞뒤 두 방향 삼각형을 다 넣음 (감김 방향·뒷면 제거와 상관없이 구멍 없음)
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    int b0 = v.Count;
                    v.Add(bot[i]); v.Add(top[i]); v.Add(top[j]); v.Add(bot[j]);
                    idx.Add(b0); idx.Add(b0 + 1); idx.Add(b0 + 2); idx.Add(b0); idx.Add(b0 + 2); idx.Add(b0 + 3);
                    idx.Add(b0); idx.Add(b0 + 2); idx.Add(b0 + 1); idx.Add(b0); idx.Add(b0 + 3); idx.Add(b0 + 2);
                }
                // 뚜껑 두 개 (부채꼴, 양면)
                for (int c = 0; c < 2; c++)
                {
                    Vector3[] ring = c == 0 ? top : bot;
                    int mid = v.Count;
                    v.Add(new Vector3(0f, c == 0 ? h : -h, 0f));
                    int b0 = v.Count;
                    v.AddRange(ring);
                    for (int i = 0; i < sides; i++)
                    {
                        int a = b0 + i, b = b0 + (i + 1) % sides;
                        idx.Add(mid); idx.Add(a); idx.Add(b);
                        idx.Add(mid); idx.Add(b); idx.Add(a);
                    }
                }
                mesh.SetVertices(v);
                mesh.SetTriangles(idx, 0);
            }
            mesh.RecalculateBounds();
            meshCache[key] = mesh;
            return mesh;
        }

        // 화면 비율 좌표(0~1, 아래가 0)의 모듈·빈 자리: 몸체 각기둥(돌린 상자)에 처음 닿는 것. 겹치면 지은 모듈 먼저
        public ModuleSlot Pick(Vector2 uv)
        {
            if (cam == null) return null;
            Ray ray = cam.ViewportPointToRay(new Vector3(uv.x, uv.y, 0f));
            ModuleSlot best = null;
            float bd = float.MaxValue;
            foreach (Proxy p in proxies.Values)
            {
                if (p.slot == null || p.body == null) continue;
                Vector3 o = p.body.InverseTransformPoint(ray.origin), d = p.body.InverseTransformDirection(ray.direction);
                var ext = new Vector3(p.radius, p.halfLen, p.radius);
                if (!RayBox(o, d, ext, out float t)) continue;
                if (p.sec == null) t += 2f;
                if (t < bd) { bd = t; best = p.slot; }
            }
            return best;
        }

        private static bool RayBox(Vector3 o, Vector3 d, Vector3 ext, out float tHit)
        {
            float t0 = 0f, t1 = float.MaxValue;
            tHit = 0f;
            for (int i = 0; i < 3; i++)
            {
                float oi = o[i], di = d[i], e = ext[i];
                if (Mathf.Abs(di) < 1e-6f) { if (oi < -e || oi > e) return false; continue; }
                float a = (-e - oi) / di, b = (e - oi) / di;
                if (a > b) { float tmp = a; a = b; b = tmp; }
                t0 = Mathf.Max(t0, a);
                t1 = Mathf.Min(t1, b);
                if (t0 > t1) return false;
            }
            tHit = t0;
            return true;
        }
    }
}
