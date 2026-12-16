using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v081 플레이어 모함 EXODUS (사용자 Vessel.blend → Resources/Ships/MS01.json, ArtSource/Blend/tools/export_vessel.py)
    //  - 길이 약 256m (블렌더 ×7.5): 함수 캐터펄트 통로(폭 21m · 높이 17m · HERO01 15m가 들어감) · 가운데 정거장 우물(폭 38m · 위아래 열림) · 뒤 함교 · 이온 추진기 4
    //  - 재질: 사용자 아틀라스(임시 폴더 PNG라 파일 없음) 대신 아틀라스 칸마다 정거장과 같은 도트 판재(Hull.Skin)·색으로 (export_vessel.py THEME)
    //  - 부품: Hull(고정) · Hatch/HatchGlow(함수 해치 · 경첩 축으로 엶, 0 닫힘 ~ 1 경사로) · Clamp_FL/FR/BL/BR(우물 도킹 클램프)
    //          RailGlow(캐터펄트 전자기 레일) · GuideLight(통로 천장 주황 유도등) · EngineGlow(이온 추진기 고리) · v083 BridgeGlass(함교 창 유리)
    //  - v083 사용자 새 모델: 뒤 선체 안 2층 = 정비창(RepairBay, 아래 · 우주복) · 조병창(Armory, 위 · 화기) · 함교 2층(L2 조타석 = 미션 출격)
    //    방마다 점광원 (그림자에 가려 어두움) · 한 번에 한 방만 켬 (큰 선체 메시 하나가 받는 점광원 수 제한 때문)
    //  - 충돌체 없음 (배경·연출용). 메뉴(모함 안 배경)와 출격 연출(DeployCinematic)에서 씀 · 시간은 실제 시간(메뉴·연출 동안 timeScale 0)
    public class Mothership : MonoBehaviour
    {
        public const string Code = "MS01", ShipName = "EXODUS";
        // ── 기준점 (배 기준 m · export_vessel.py가 찍은 값 · 앞 = +z) ──
        public static readonly Vector3 Hinge = new Vector3(0f, -19.61f, 125.02f);       // 함수 해치 경첩
        public static readonly Vector3 RailStart = new Vector3(0f, -18.11f, 44.02f);    // 캐터펄트 왕복대 위 (기체 바닥 높이)
        public static readonly Vector3 Mouth = new Vector3(0f, -18.11f, 125.02f);       // 통로 입구
        public static readonly Vector3 RampTip = new Vector3(0f, -18.11f, 142.12f);     // 펼친 경사로 끝
        public static readonly Vector3 TunnelMid = new Vector3(0f, -11.36f, 77.02f);    // 통로 가운데 (높이 가운데)
        public static readonly Vector3 Seat = new Vector3(0f, -6.79f, -7.35f);          // 우물 속 정거장 자리 (사령부 = 원점)
        public static readonly Vector3 WellBottom = new Vector3(0f, -32.81f, -7.35f);   // 우물 아래 (열린 바닥)
        public static readonly Vector3[] Nozzles =                                      // 이온 추진기 고리 (뒤로 뿜음)
        {
            new Vector3(-33.38f, 1.54f, -118.73f), new Vector3(-33.38f, -17.66f, -118.73f),
            new Vector3(33.38f, 1.54f, -118.73f), new Vector3(33.38f, -17.66f, -118.73f),
        };
        public static readonly Vector3 BridgeEye = new Vector3(0f, 17.29f, -51.23f);    // 함교 앞창 안 눈높이
        public static readonly Vector3 Beacon = new Vector3(22.65f, 15.34f, 20.40f);    // 우물 경고등 기둥 끝
        public static readonly Vector3[] RcsBow =                                       // 함수 위·아래 모서리 (앞으로 뿜음 = 감속)
        {
            new Vector3(-12.75f, 5.44f, 124.27f), new Vector3(12.75f, 5.44f, 124.27f),
            new Vector3(-17.25f, -30.56f, 107.02f), new Vector3(17.25f, -30.56f, 107.02f),
        };
        public static readonly Vector3[] RcsBelly =                                     // 우물 아래 네 귀 (아래로 뿜음 = 떠오름)
        {
            new Vector3(-24.75f, -32.44f, 21.52f), new Vector3(24.75f, -32.44f, 21.52f),
            new Vector3(-24.75f, -32.44f, -36.98f), new Vector3(24.75f, -32.44f, -36.98f),
        };
        // ── 게임에서 정한 자리 · 값 ──
        public const float HeroLift = 1.7f;                                             // 왕복대 위 HERO01 가운데 높이 (기체 높이 3.08의 절반 + 틈)
        public static Vector3 HeroSeat => RailStart + Vector3.up * HeroLift;
        // v083 메뉴 카메라 자리 (배 기준 m): 함교 L2 함장석 뒤 → 앞창 (v085 정보 분석)
        public static readonly Vector3 BridgeCam = new Vector3(3.75f, 15.04f, -66.6f), BridgeLook = new Vector3(0f, 16.31f, -48.98f);
        // v085 방 안 디테일 기준점 (export_vessel.py · vessel_detail.py가 찍어 줌)
        public static readonly Vector3 SuitHang = new Vector3(0f, -22.56f, -47.10f);                                        // 정비창 로봇팔 행거: 우주복 발밑 (바닥에서 0.35m 뜸)
        public static readonly Vector3 ToolTipL = new Vector3(-0.73f, -21.65f, -46.94f), ToolTipR = new Vector3(0.73f, -21.65f, -46.94f);   // 공구 팔 끝 (하늘색 용접 · 주황 절단)
        public static readonly Vector3 SuitCam = new Vector3(-2.30f, -20.96f, -42.70f), SuitLook = new Vector3(0f, -21.36f, -47.50f);
        public static readonly Vector3 WeaponSpot = new Vector3(17.62f, -7.84f, -50.25f);                                   // 조병창 진열 탁자 회전판 위
        public static readonly Vector3 WeaponCam = new Vector3(14.88f, -6.94f, -48.15f), WeaponLook = new Vector3(18.02f, -7.79f, -50.55f);
        public static readonly Vector3 Holo = new Vector3(0f, 16.39f, -56.93f);                                             // 함교 L2 홀로 탁자 위 홀로그램 가운데
        public static readonly Vector3 HoloCam = new Vector3(-2.70f, 15.94f, -63.98f), HoloLook = new Vector3(0f, 16.69f, -51.98f);
        public enum Room { Outside, Well, Bay, Bridge, Armory, Repair }
        public const float HatchDeg = 90f, ClampOut = 6f;
        public const float PlumeLen0 = 22f, PlumeLen1 = 170f, PlumeRadius = 6f;          // 이온 분사 (대기 · 최대 길이 · 반지름)
        public static readonly Color IonBlue = new Color(0.36f, 0.76f, 1f), Amber = new Color(1f, 0.62f, 0.2f);

        public float HatchK { get; private set; }
        private Transform hatchPivot;
        private readonly List<Transform> clamps = new List<Transform>();
        private readonly List<Vector3> clamp0 = new List<Vector3>();
        private struct Glow { public Renderer R; public Color Base, Emi; }
        private readonly List<Glow> railGlow = new List<Glow>(), guideGlow = new List<Glow>(), engineGlow = new List<Glow>(), hatchGlow = new List<Glow>();
        private MaterialPropertyBlock mpb;
        private readonly List<ShipFlame> plumes = new List<ShipFlame>();
        private Light beacon, warn, engineLight;
        private Transform beaconDot;
        private readonly List<Light> bay = new List<Light>(), well = new List<Light>(), bridge = new List<Light>(), armory = new List<Light>(), repair = new List<Light>();
        private bool warnOn, beaconOn = true;

        public static Mothership Spawn(Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("EXODUS 모함");
            go.transform.SetPositionAndRotation(pos, rot);
            var m = go.AddComponent<Mothership>();
            if (!m.Build()) { Destroy(go); return null; }
            return m;
        }

        // 정거장(사령부 = 원점)을 우물에 품은 자세 (앞 = forward의 수평 방향)
        public static Mothership AroundStation(Vector3 stationPos, Vector3 forward)
        {
            Quaternion r = Level(forward);
            return Spawn(stationPos - r * Seat, r);
        }

        public static Quaternion Level(Vector3 forward)
        {
            forward = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            return Quaternion.LookRotation(forward.normalized, Vector3.up);
        }

        public Vector3 W(Vector3 local) => transform.TransformPoint(local);
        public Vector3 Dir(Vector3 local) => transform.TransformDirection(local);

        private bool Build()
        {
            List<GameObject> ps;
            ArtModel.NoToon = true;   // v089b 모함은 Lit 그대로 (실내 = 방 조명)
            try { ps = ShipModel.Build(Code, transform); }
            finally { ArtModel.NoToon = false; }
            if (ps == null) return false;
            mpb = new MaterialPropertyBlock();
            hatchPivot = new GameObject("HatchPivot").transform;
            hatchPivot.SetParent(transform, false);
            hatchPivot.localPosition = Hinge;
            foreach (GameObject p in ps)
            {
                string n = p.name;
                var r = p.GetComponent<Renderer>();
                if (n == "Hatch" || n == "HatchGlow") p.transform.SetParent(hatchPivot, true);
                if (n == "BridgeGlass" && r != null) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
                if (n.StartsWith("Clamp_")) { clamps.Add(p.transform); clamp0.Add(p.transform.localPosition); }
                List<Glow> g = n == "RailGlow" ? railGlow : n == "GuideLight" ? guideGlow : n == "EngineGlow" ? engineGlow : n == "HatchGlow" ? hatchGlow : null;
                if (g != null && r != null && r.sharedMaterial != null)
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    g.Add(new Glow { R = r, Base = r.sharedMaterial.GetColor("_BaseColor"), Emi = r.sharedMaterial.GetColor("_EmissionColor") });
                }
            }
            // 이온 분사 4 (뒤로) · 뒤 푸른 빛
            foreach (Vector3 nz in Nozzles) plumes.Add(ShipFlame.Create(transform, nz, Vector3.back, PlumeRadius, PlumeLen0, PlumeLen1, IonBlue));
            engineLight = MakeLight("EngineLight", new Vector3(0f, -8f, -150f), IonBlue, 160f);
            // 우물 경고등 (주황 · 깜빡임)
            beacon = MakeLight("Beacon", Beacon + Vector3.up * 0.6f, Amber, 30f);
            beaconDot = GB.Prim(PrimitiveType.Sphere, "BeaconDot", transform, Beacon + Vector3.up * 0.6f, Vector3.one * 1.4f, ShipFlame.Mat(Amber), default, false).transform;
            beaconDot.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // 격납고(캐터펄트 통로) 천장 작업등 3 · 해치 안쪽 경고등 · 우물 투광등 2 (그림자에 가려 어두운 안쪽을 밝힘)
            for (int i = 0; i < 3; i++) bay.Add(MakeLight("BayLight" + i, new Vector3(0f, -5.5f, 52f + i * 28f), new Color(0.86f, 0.9f, 1f), 30f));
            warn = MakeLight("HatchWarn", new Vector3(0f, -5f, 116f), Amber, 34f);
            well.Add(MakeLight("WellFlood0", Seat + new Vector3(-14f, 14f, 22f), new Color(1f, 0.96f, 0.88f), 55f));
            well.Add(MakeLight("WellFlood1", Seat + new Vector3(14f, 10f, -24f), new Color(0.88f, 0.94f, 1f), 55f));
            // v083 방 안 조명: 함교(차가운 흰빛) · 조병창(따뜻한 작업등) · 정비창
            bridge.Add(MakeLight("BridgeLight0", new Vector3(0f, 17.6f, -55.7f), new Color(0.78f, 0.86f, 1f), 18f));
            bridge.Add(MakeLight("BridgeLight1", new Vector3(0f, 17.6f, -64f), new Color(0.78f, 0.86f, 1f), 18f));
            armory.Add(MakeLight("ArmoryLight0", new Vector3(0f, 1.85f, -47.5f), new Color(1f, 0.88f, 0.72f), 30f));
            armory.Add(MakeLight("ArmoryLight1", new Vector3(12f, 1.2f, -60f), new Color(1f, 0.88f, 0.72f), 30f));
            armory.Add(MakeLight("ArmoryLight2", new Vector3(-12f, 1.2f, -60f), new Color(1f, 0.88f, 0.72f), 30f));
            repair.Add(MakeLight("RepairLight0", new Vector3(0f, -11.06f, -49.7f), new Color(0.92f, 0.94f, 1f), 28f));
            repair.Add(MakeLight("RepairLight1", new Vector3(0f, -11.06f, -65.5f), new Color(0.92f, 0.94f, 1f), 28f));
            // v085 진열 탁자 매단 등 · 행거 받침 조명대
            armory.Add(MakeLight("ArmoryTableLamp", WeaponSpot + new Vector3(0f, 2.4f, 0f), new Color(1f, 0.9f, 0.76f), 8f));
            repair.Add(MakeLight("RepairPadLamp", SuitHang + new Vector3(0f, 3f, 1.2f), new Color(0.95f, 0.97f, 1f), 9f));
            SetHatch(0f); SetClamps(0f); SetRail(0f); SetGuide(1f); SetThrust(0f); SetBay(false); SetWell(false);
            return true;
        }

        private Light MakeLight(string name, Vector3 local, Color c, float range)
        {
            var lg = new GameObject(name).AddComponent<Light>();
            lg.transform.SetParent(transform, false);
            lg.transform.localPosition = local;
            lg.type = LightType.Point;
            lg.color = c;
            lg.range = range;
            lg.intensity = 0f;
            lg.shadows = LightShadows.None;
            lg.enabled = false;
            return lg;
        }

        private static void Power(Light l, float intensity)
        {
            if (l == null) return;
            l.intensity = intensity;
            l.enabled = intensity > 0.01f;
        }

        private void SetGlow(List<Glow> gs, float k)
        {
            foreach (Glow g in gs)
            {
                if (g.R == null) continue;
                g.R.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", g.Base * (0.25f + 0.75f * k));
                mpb.SetColor("_EmissionColor", g.Emi * k);
                g.R.SetPropertyBlock(mpb);
            }
        }

        // 함수 해치: 0 닫힘 ~ 1 펼친 경사로 (경첩 축으로 앞으로 눕힘)
        public void SetHatch(float k)
        {
            HatchK = Mathf.Clamp01(k);
            if (hatchPivot != null) hatchPivot.localRotation = Quaternion.Euler(HatchDeg * HatchK, 0f, 0f);
            SetGlow(hatchGlow, HatchK > 0.98f ? 1f : 0.15f);
        }

        // 우물 도킹 클램프: 0 물림 ~ 1 바깥으로 물러남
        public void SetClamps(float k)
        {
            for (int i = 0; i < clamps.Count; i++)
                if (clamps[i] != null) clamps[i].localPosition = clamp0[i] + Vector3.right * Mathf.Sign(clamp0[i].x) * ClampOut * Mathf.Clamp01(k);
        }

        public void SetRail(float k) { SetGlow(railGlow, Mathf.Clamp01(k)); SetGlow(hatchGlow, HatchK > 0.98f ? Mathf.Max(0.15f, k) : 0.15f); }
        public void SetGuide(float k) => SetGlow(guideGlow, Mathf.Clamp01(k));

        // 이온 추진기: 0 = 대기(고리만 은은히) · 1 = 최대 추력
        public void SetThrust(float k)
        {
            k = Mathf.Clamp01(k);
            SetGlow(engineGlow, 0.35f + 0.65f * k);
            foreach (ShipFlame f in plumes) f.Set(k);
            Power(engineLight, k * 6f);
        }

        public void SetBay(bool on) { foreach (Light l in bay) Power(l, on ? 1.8f : 0f); }

        // v083 메뉴: 보이는 방 조명만 켬 (밖·우물 = 우물 투광등 + 경고등)
        public void Lights(Room r)
        {
            SetBay(r == Room.Bay);
            SetWell(r == Room.Well || r == Room.Outside);
            foreach (Light l in bridge) Power(l, r == Room.Bridge ? 1.5f : 0f);
            foreach (Light l in armory) Power(l, r == Room.Armory ? 1.6f : 0f);
            foreach (Light l in repair) Power(l, r == Room.Repair ? 1.6f : 0f);
            beaconOn = r == Room.Outside || r == Room.Well;
        }
        public void SetWell(bool on) { foreach (Light l in well) Power(l, on ? 1.6f : 0f); }
        public void Warn(bool on) { warnOn = on; if (!on) Power(warn, 0f); }

        // v084 초광속 도약 (출격 연출 ③): k 0 = 그대로 ~ 1 = 사라짐 · 앞뒤로 길게 늘어나고 가로세로는 가늘어지며 앞으로 튀어나감
        private Vector3 warpFrom;
        private bool warping;
        public void Warp(float k)
        {
            k = Mathf.Clamp01(k);
            if (!warping) { warping = true; warpFrom = transform.position; }
            float thin = 1f - 0.85f * k;
            transform.localScale = new Vector3(thin, thin, 1f + 9f * k * k);
            transform.position = warpFrom + transform.forward * (k * k * k * 2500f);
            SetThrust(1f);
            if (k >= 1f) gameObject.SetActive(false);
        }

        // v087 초광속 도착 (정거장 투하 ①): k 1 = 뒤로 멀리 앞뒤로 늘어난 채 · 0 = at에 제 모양 (Warp의 거꾸로)
        public void ArriveWarp(Vector3 at, float k)
        {
            k = Mathf.Clamp01(k);
            float thin = 1f - 0.85f * k;
            transform.localScale = new Vector3(thin, thin, 1f + 9f * k * k);
            transform.position = at - transform.forward * (k * k * k * 2500f);
            if (k > 0f) SetThrust(1f - k);
        }

        // 자세 제어 분사 (배 기준 자리 · 뿜는 방향)
        public void Rcs(Vector3 local, Vector3 localDir, float size = 5f) => ShipFlame.Puff(W(local), Dir(localDir), size);

        void Update()
        {
            float t = Time.unscaledTime;
            // 경고등: 1.2초마다 한 번 짧게
            bool on = beaconOn && Mathf.Repeat(t, 1.2f) < 0.16f;
            Power(beacon, on ? 3f : 0f);
            if (beaconDot != null) beaconDot.gameObject.SetActive(on);
            if (warnOn) Power(warn, Mathf.Repeat(t, 0.5f) < 0.25f ? 4f : 0.4f);
        }
    }

    // v081 분사 불꽃 (원뿔 · 더하기 섞기 · 밑동이 밝고 끝으로 갈수록 옅어짐): 모함 이온 추진기 · HERO01 출격 · 자세 제어 분사
    public class ShipFlame
    {
        private Transform outer, core;
        private float radius, len0, len1;
        private Light light;
        private static Mesh cone;
        private static Texture2D falloff;
        private static Material flatMat;
        private static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { mats.Clear(); }

        public static Material Mat(Color c)
        {
            if (mats.TryGetValue(c, out Material m) && m != null) return m;
            m = GB.Additive(Falloff(), c);
            m.SetFloat("_Cull", 0f);
            mats[c] = m;
            return m;
        }

        private static Texture2D Falloff()
        {
            if (falloff != null) return falloff;
            falloff = new Texture2D(4, 64, TextureFormat.RGBA32, false) { name = "FlameFalloff", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[4 * 64];
            for (int y = 0; y < 64; y++)
            {
                float v = y / 63f;
                byte b = (byte)Mathf.RoundToInt(255f * Mathf.Pow(1f - v, 1.6f));
                for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color32(b, b, b, 255);
            }
            falloff.SetPixels32(px);
            falloff.Apply(false, true);
            return falloff;
        }

        // 밑동 고리(반지름 1, z 0, v 0) → 끝(z 1, v 1)
        private static Mesh Cone()
        {
            if (cone != null) return cone;
            const int seg = 12;
            var v = new Vector3[seg * 2];
            var uv = new Vector2[seg * 2];
            var tr = new int[seg * 3];
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                v[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                uv[i] = new Vector2(i / (float)seg, 0f);
                v[seg + i] = new Vector3(0f, 0f, 1f);   // 끝 (삼각형마다 따로 · 늘 v 1)
                uv[seg + i] = new Vector2(i / (float)seg, 1f);
                tr[i * 3] = i; tr[i * 3 + 1] = seg + i; tr[i * 3 + 2] = (i + 1) % seg;
            }
            cone = new Mesh { name = "FlameCone", vertices = v, uv = uv, triangles = tr };
            cone.RecalculateNormals();
            cone.bounds = new Bounds(new Vector3(0f, 0f, 0.5f), new Vector3(2f, 2f, 1f));
            return cone;
        }

        private static Transform Piece(string name, Transform parent, Color c)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Cone();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mat(c);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        public static ShipFlame Create(Transform parent, Vector3 local, Vector3 localDir, float radius, float len0, float len1, Color c, float lightRange = 0f)
        {
            var root = new GameObject("Flame").transform;
            root.SetParent(parent, false);
            root.localPosition = local;
            root.localRotation = Quaternion.LookRotation(localDir.normalized, Mathf.Abs(localDir.normalized.y) > 0.9f ? Vector3.forward : Vector3.up);
            var f = new ShipFlame { radius = radius, len0 = len0, len1 = len1 };
            f.outer = Piece("Outer", root, c * 0.55f);
            f.core = Piece("Core", root, Color.Lerp(c, Color.white, 0.6f) * 0.8f);
            if (lightRange > 0f)
            {
                f.light = new GameObject("FlameLight").AddComponent<Light>();
                f.light.transform.SetParent(root, false);
                f.light.transform.localPosition = Vector3.forward * radius;
                f.light.type = LightType.Point;
                f.light.color = c;
                f.light.range = lightRange;
                f.light.shadows = LightShadows.None;
            }
            f.Set(0f);
            return f;
        }

        public void Set(float k)
        {
            if (outer == null) return;
            bool on = k > 0.005f;
            outer.gameObject.SetActive(on);
            core.gameObject.SetActive(on);
            if (light != null) { light.enabled = on; light.intensity = k * 4f; }
            if (!on) return;
            float len = Mathf.Lerp(len0, len1, k), r = radius * (0.75f + 0.25f * k);
            outer.localScale = new Vector3(r, r, len);
            core.localScale = new Vector3(r * 0.45f, r * 0.45f, len * 0.4f);
        }

        // v084 번쩍임 (도약 섬광): 더하기 섞기 구가 커지며 사라짐 (실제 시간)
        public static void Flash(Vector3 pos, float size, Color c, float life)
        {
            if (flatMat == null) { flatMat = GB.Additive(Texture2D.whiteTexture, Color.white); flatMat.SetFloat("_Cull", 0f); }
            GameObject g = GB.Prim(PrimitiveType.Sphere, "Flash", null, pos, Vector3.one * size * 0.3f, flatMat, default, false);
            var r = g.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            g.AddComponent<RcsPuffFx>().InitFlash(r, size, c, life);
        }

        // v084 빛줄기 (도약 자국 · 속도감 먼지): 가는 원뿔 (끝으로 옅어짐) · 실제 시간 동안 옅어짐
        public static void Streak(Vector3 from, Vector3 dir, float len, float width, Color c, float life)
        {
            var root = new GameObject("Streak").transform;
            root.SetPositionAndRotation(from, Quaternion.LookRotation(dir.normalized, Mathf.Abs(dir.normalized.y) > 0.9f ? Vector3.forward : Vector3.up));
            Transform p = Piece("Streak", root, Color.white);
            p.localScale = new Vector3(width, width, len);
            root.gameObject.AddComponent<RcsPuffFx>().InitStreak(p.GetComponent<Renderer>(), c, life);
        }

        // 자세 제어 분사 한 번: 짧은 하얀 원뿔이 커지며 사라짐 (실제 시간)
        public static void Puff(Vector3 pos, Vector3 dir, float size)
        {
            var root = new GameObject("RcsPuff").transform;
            root.SetPositionAndRotation(pos, Quaternion.LookRotation(dir.normalized, Mathf.Abs(dir.normalized.y) > 0.9f ? Vector3.forward : Vector3.up));
            Transform p = Piece("Puff", root, new Color(0.75f, 0.85f, 1f));
            root.gameObject.AddComponent<RcsPuffFx>().Init(p.GetComponent<Renderer>(), size);
        }
    }

    public class RcsPuffFx : MonoBehaviour
    {
        private Renderer r;
        private float size, t, life = Life;
        private int mode;   // 0 분사 · 1 섬광 · 2 빛줄기
        private Color col = new Color(0.75f, 0.85f, 1f);
        private MaterialPropertyBlock mpb;
        public const float Life = 0.7f;

        public void Init(Renderer rr, float s) { r = rr; size = s; mpb = new MaterialPropertyBlock(); Tick(); }
        public void InitFlash(Renderer rr, float s, Color c, float l) { r = rr; size = s; col = c; life = l; mode = 1; mpb = new MaterialPropertyBlock(); Tick(); }
        public void InitStreak(Renderer rr, Color c, float l) { r = rr; col = c; life = l; mode = 2; mpb = new MaterialPropertyBlock(); Tick(); }

        void Update()
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (t >= life) { Destroy(gameObject); return; }
            Tick();
        }

        private void Tick()
        {
            float u = t / life;
            if (mode != 0)
            {
                if (mode == 1) r.transform.localScale = Vector3.one * size * (0.3f + 0.7f * Mathf.Sqrt(u));
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", col * (mode == 1 ? 2f : 1.4f) * (1f - u) * (1f - u));
                r.SetPropertyBlock(mpb);
                return;
            }
            float w = size * (0.25f + 0.35f * u), len = size * (0.6f + 1.6f * u);
            r.transform.localScale = new Vector3(w, w, len);
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", new Color(0.75f, 0.85f, 1f) * (1f - u) * (1f - u));
            r.SetPropertyBlock(mpb);
        }
    }
}
