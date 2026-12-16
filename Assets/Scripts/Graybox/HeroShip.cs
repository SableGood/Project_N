using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v043 주인공 기체 HERO01: 본체(전투기) + 부스터 링 (사용자 GeneralVessel.blend ×2 → Resources/Ships/HERO01.json, build_ships.py)
    //  - 쓰임(예정): 캠페인 초반 · 싱글/멀티 인트로 컷씬 · 특수 모듈로 직접 조종. 이번 판은 모델 + 결합/분리 연출 + 시험 창 버튼
    //  - 설정: 링 = 추가 추진기·기동력. 해왕성(외행성계)까지 이걸 달고 날아옴 → 링 뒤 추진기 2 + 본체 중앙 추진기 1
    //  - 재질: v047 사용자 아틀라스(블렌더 Mat_Hero_RingShip_Atlas: 512px 한 장 + 발광 맵, 블렌더 UV 그대로, ArtModel kind atlas)
    //    (v046 정거장 도트 판재는 거칠어 보여 바꿈) · 분사구 = 발광 맵 + 주황 점광원 (v047 도트 불꽃은 엉성해 없앰)
    //  - 묶음: Body(본체·꼬리 날개·포탑) · RingL/RingR(링 반쪽 + 지지대·RCS·뒤 추진기·걸쇠, 앞쪽 끝 = 경첩)
    //    꼬리 날개 FinL/FinR: 경첩(TailFin_HingeKnuckle 가운데)에서 앞뒤 축으로 돎. 결합 = 세움(수직) · 분리 비행 = 바깥으로 45° 비스듬히 (v047, 예전 수평)
    //  - v061 위 포탑 (직접 조종 기관포): 받침 고리는 고정 · TurretYaw(몸통·센서) · TurretPitch(포신 둘, 끝 = 총구). 좌클릭 = 조준점 쪽으로 돌며 번갈아 사격
    //    조종석 눈 = Eye (1인칭) · SetHidden = 이 화면에서만 숨김 · Thrust = 분사구 밝기(부스트)
    //  - v061 링 대각 자세 제어 분사구 4개 (Ring_RCSNozzle_FL·FR·RL·RR): 선외 활동 배낭 분사처럼 원뿔 불꽃 두 겹(하늘빛 · 흰 심)
    //    미는 쪽 반대로 뿜을 수 있는 분사구만 (출발·멈춤·옆 이동 세게, 같은 속도면 약하게) · 돌 땐 대각 짝(오른쪽 = 앞왼·뒤오른)
    //  - 분리 Undock (4.8초): 걸쇠 열림(0~0.5) → 날개 45° 펼침(0.2~1.4) → 링 반쪽이 앞 경첩에서 26° 벌어짐(0.8~2.2)
    //    → 본체가 뒤로 17m 빠짐(2.0~4.0, 링 추진기 꺼짐) → 링 닫힘(3.8~4.8). 결합 Dock은 거꾸로 (본체가 뒤에서 들어와 날개를 세움)
    //    (벌어짐 26°: 날개 끝·지지대가 링에 걸리지 않는 최소 20° + 여유, ArtSource/Blend/tools/hero_clearance.py로 확인)
    public class HeroShip : Craft   // v100 조종 기체 공통 바탕 (FighterShip과 같은 자리에 씀)
    {
        public enum Dock { Docked, Undocking, Undocked, Docking }
        public const string Code = "HERO01";
        public const float OpenDeg = 26f, BackOut = 17f, ClaspOut = 0.35f, Duration = 4.8f, FinDeg = 45f;   // v047 날개 45° (hero_clearance.py FOLD=45: 26°에서 안 걸림)
        private static readonly Color CoreLight = new Color(1f, 0.55f, 0.18f);

        public Dock State { get; private set; } = Dock.Docked;
        public Transform Body { get; private set; }
        public Transform RingL { get; private set; }
        public Transform RingR { get; private set; }
        // v060 무장 자리 GunL·GunR·RailL·RailR (기체 기준) = Craft

        public static HeroShip Test { get; private set; }   // 시험 창이 만든 것
        // v061 위 포탑 (TurretYaw · TurretPitch = Craft)
        private readonly Transform[] muzzles = new Transform[2];
        public override Transform Muzzle(int i) => muzzles[i & 1] != null ? muzzles[i & 1] : transform;
        public override Vector3 Eye => transform.TransformPoint(EyeLocal);   // 1인칭 조종석 (기체 기준)
        public override string Title => "HERO01";
        public override Vector4[] Nozzles => HeroNozzles;
        public override Vector3[] RcsPoints => HeroRcs;
        public override float SeatLift => 1.7f;
        private static readonly Vector4[] HeroNozzles = { new Vector4(0f, -0.54f, -7.4f, 0.5f), new Vector4(-2.44f, -0.68f, -7.6f, 0.75f), new Vector4(2.44f, -0.68f, -7.6f, 0.75f) };
        private static readonly Vector3[] HeroRcs = { new Vector3(-5.1f, -0.68f, 5.8f), new Vector3(5.1f, -0.68f, 5.8f), new Vector3(-5.1f, -0.68f, -5.5f), new Vector3(5.1f, -0.68f, -5.5f) };
        private static readonly Vector3 EyeLocal = new Vector3(0f, 1.05f, 3.9f);
        private float turYaw, turEl;
        private bool hidden;
        private float thrust = -1f;
        // v061 자세 제어 분사구 (앞왼 · 앞오른 · 뒤왼 · 뒤오른): 바깥 대각으로 뿜음
        private static readonly string[] RcsNames = { "Ring_RCSNozzle_FL", "Ring_RCSNozzle_FR", "Ring_RCSNozzle_RL", "Ring_RCSNozzle_RR" };
        private static readonly Vector3[] RcsDir = { new Vector3(-1f, 0f, 1f).normalized, new Vector3(1f, 0f, 1f).normalized, new Vector3(-1f, 0f, -1f).normalized, new Vector3(1f, 0f, -1f).normalized };
        private static readonly float[] RcsYaw = { 1f, -1f, -1f, 1f };   // 오른쪽으로 돌 때 = 앞왼·뒤오른
        private readonly Transform[] rcsFlame = new Transform[4], rcsCore = new Transform[4];
        private readonly float[] rcsK = new float[4];
        private static Mesh coneMesh;
        private static Material flameMat, coreMat;

        private Transform finL, finR;
        private readonly List<Transform> claspL = new List<Transform>(), claspR = new List<Transform>();
        private readonly List<Vector3> claspL0 = new List<Vector3>(), claspR0 = new List<Vector3>();
        private readonly List<Renderer> ringCores = new List<Renderer>(), bodyCores = new List<Renderer>();
        private float t;          // 0 = 결합 · Duration = 분리 끝
        private MaterialPropertyBlock mpb;
        private readonly Dictionary<Renderer, Light> coreLights = new Dictionary<Renderer, Light>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Test = null; }

        public static HeroShip Spawn(Vector3 pos, Quaternion rot, bool docked = true)
        {
            var go = new GameObject("HERO01 주인공 기체");
            go.transform.SetPositionAndRotation(pos, rot);
            var h = go.AddComponent<HeroShip>();
            if (!h.Build()) { Destroy(go); return null; }
            h.Def = Fighters.Of(Fighters.Hero);   // v100 스탯 (우주선 탭과 같은 값)
            h.SetPose(docked ? 0f : Duration);
            h.State = docked ? Dock.Docked : Dock.Undocked;
            return h;
        }

        // 시험 창: 있으면 지우고, 없으면 자리에 만듦 (옆모습이 보이게)
        public static string ToggleTest(Vector3 at, Vector3 viewDir)
        {
            if (Test != null) { Destroy(Test.gameObject); Test = null; return "주인공 기체 지움"; }
            Vector3 side = Vector3.Cross(Vector3.up, viewDir);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            Test = Spawn(at, Quaternion.LookRotation(side.normalized, Vector3.up));
            return Test != null ? "주인공 기체 (결합 상태)" : "HERO01 모델 없음";
        }

        public void Undock() { if (State == Dock.Docked || State == Dock.Docking) State = Dock.Undocking; }
        public void DockNow() { if (State == Dock.Undocked || State == Dock.Undocking) State = Dock.Docking; }
        public string ToggleDock()
        {
            if (State == Dock.Docked || State == Dock.Docking) { Undock(); return "분리 시작"; }
            DockNow();
            return "결합 시작";
        }

        private bool Build()
        {
            List<GameObject> ps = ShipModel.Build(Code, transform);
            if (ps == null) return false;
            mpb = new MaterialPropertyBlock();
            Body = Group("Body", Vector3.zero);
            // 링 경첩: 링 본체 반쪽들의 앞쪽 끝 · 높이 가운데
            Bounds rb = PartBounds(ps, p => p.name.StartsWith("Ring_MainBody_"));
            RingL = Group("RingL", new Vector3(0f, rb.center.y, rb.max.z));
            RingR = Group("RingR", new Vector3(0f, rb.center.y, rb.max.z));
            // v060 앞쪽 기관포 두 문 (링 반쪽 앞끝 · 바깥 4할) · 미사일 레일 (링 옆 가운데)
            Vector3 lp = rb.center, le = rb.extents;   // 기체 기준
            GunL = new Vector3(lp.x - le.x * 0.6f, lp.y, lp.z + le.z * 0.95f);
            GunR = new Vector3(lp.x + le.x * 0.6f, lp.y, lp.z + le.z * 0.95f);
            RailL = new Vector3(lp.x - le.x * 0.95f, lp.y, lp.z);
            RailR = new Vector3(lp.x + le.x * 0.95f, lp.y, lp.z);
            // 꼬리 날개 경첩
            finL = Fin(ps, "L");
            finR = Fin(ps, "R");
            BuildTurret(ps);
            BuildRcs(ps);
            foreach (GameObject p in ps)
            {
                string n = p.name;
                if (n.StartsWith("TailFin_")) continue;   // Fin()이 이미 옮김
                if (TurretYaw != null && n.StartsWith("Turret_") && n != "Turret_BaseRing") continue;   // v061 BuildTurret이 이미 옮김
                if (n.StartsWith("Ring_"))
                {
                    bool left = n.EndsWith("_L") || n.Contains("_L_") || n.EndsWith("FL") || n.EndsWith("RL");
                    p.transform.SetParent(left ? RingL : RingR, true);
                    if (n.StartsWith("Ring_ClaspLip_")) { (left ? claspL : claspR).Add(p.transform); (left ? claspL0 : claspR0).Add(p.transform.localPosition); }
                    if (n.EndsWith("AmberCore")) ringCores.Add(p.GetComponent<Renderer>());
                }
                else
                {
                    p.transform.SetParent(Body, true);
                    if (n.EndsWith("AmberCore")) bodyCores.Add(p.GetComponent<Renderer>());
                }
            }
            // v047 분사구 점광원: 분사구 바로 뒤에서 주변(선체·링)을 주황으로 비춤
            foreach (Renderer r in ringCores) AddCoreLight(r);
            foreach (Renderer r in bodyCores) AddCoreLight(r);
            return true;
        }

        // v061 위 포탑 묶음: 받침 고리 가운데 = 선회축 · 포신 뒤끝 높이 = 부앙축 · 포신 앞끝 = 총구
        private void BuildTurret(List<GameObject> ps)
        {
            GameObject ring = ps.Find(p => p.name == "Turret_BaseRing");
            GameObject bl = ps.Find(p => p.name == "Turret_Barrel_L"), br = ps.Find(p => p.name == "Turret_Barrel_R");
            if (ring == null || bl == null || br == null) return;
            Vector3 yp = ring.transform.localPosition + ring.GetComponent<MeshFilter>().sharedMesh.bounds.center;
            Bounds bb = bl.GetComponent<MeshFilter>().sharedMesh.bounds;
            Vector3 lc = bl.transform.localPosition + bb.center;
            TurretYaw = new GameObject("TurretYaw").transform;
            TurretYaw.SetParent(Body, false);   // Body는 아직 원점 (부품 자리 = 기체 기준 그대로)
            TurretYaw.localPosition = yp;
            TurretPitch = new GameObject("TurretPitch").transform;
            TurretPitch.SetParent(TurretYaw, false);
            TurretPitch.localPosition = new Vector3(0f, lc.y - yp.y, lc.z - bb.extents.z - yp.z + 0.1f);
            foreach (GameObject p in ps)
            {
                if (p == bl || p == br) p.transform.SetParent(TurretPitch, true);
                else if (p.name.StartsWith("Turret_") && p != ring) p.transform.SetParent(TurretYaw, true);
            }
            for (int i = 0; i < 2; i++)
            {
                GameObject b = i == 0 ? bl : br;
                Bounds mb = b.GetComponent<MeshFilter>().sharedMesh.bounds;
                var m = new GameObject(i == 0 ? "MuzzleL" : "MuzzleR").transform;
                m.SetParent(b.transform, false);
                m.localPosition = mb.center + Vector3.forward * mb.extents.z;
                muzzles[i] = m;
            }
        }

        // v061 자세 제어 분사구 불꽃 (분사구 부품의 자식 → 링이 벌어져도 붙어 있음)
        private void BuildRcs(List<GameObject> ps)
        {
            if (coneMesh == null) coneMesh = Cone(10);
            if (flameMat == null)
            {
                flameMat = GB.Additive(Texture2D.whiteTexture, new Color(0.35f, 0.6f, 1f, 1f));
                flameMat.SetFloat("_Cull", 0f);
                coreMat = GB.Additive(Texture2D.whiteTexture, new Color(0.9f, 0.95f, 1f, 1f));
                coreMat.SetFloat("_Cull", 0f);
            }
            for (int i = 0; i < 4; i++)
            {
                GameObject nz = ps.Find(p => p.name == RcsNames[i]);
                if (nz == null) continue;
                Bounds b = nz.GetComponent<MeshFilter>().sharedMesh.bounds;
                Vector3 at = b.center + Vector3.Scale(RcsDir[i], b.extents) * 0.9f;
                rcsFlame[i] = FlamePart(nz.transform, "RcsFlame" + i, flameMat, at);
                rcsCore[i] = FlamePart(nz.transform, "RcsCore" + i, coreMat, at);
            }
        }

        private static Transform FlamePart(Transform parent, string name, Material m, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = coneMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.AddComponent<NoTint>();
            go.transform.localScale = Vector3.zero;
            return go.transform;
        }

        // 밑면 반지름 1 (z = 0) → 꼭짓점 (z = 1) 원뿔
        private static Mesh Cone(int seg)
        {
            var v = new Vector3[seg + 1];
            var tr = new int[seg * 3];
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                v[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            }
            v[seg] = Vector3.forward;
            for (int i = 0; i < seg; i++) { tr[i * 3] = i; tr[i * 3 + 1] = seg; tr[i * 3 + 2] = (i + 1) % seg; }
            var m = new Mesh { name = "RcsCone", vertices = v, triangles = tr };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // v061 자세 제어 분사: push = 기체 기준 '밀어야 하는 쪽' (가속 + 속도 조금) · yaw = 도는 빠르기 (+ 오른쪽, 1 ≈ 초당 90°)
        //  선외 활동 배낭 분사와 같은 규칙: 미는 쪽 반대로 뿜을 수 있는 분사구만, 그쪽으로 조금 꺾여
        public override void Rcs(Vector3 push, float yaw, float dt)
        {
            float pw = push.magnitude;
            Vector3 jl = pw > 0.08f ? -push / pw : Vector3.zero;
            float t = Time.time;
            for (int i = 0; i < 4; i++)
            {
                if (rcsFlame[i] == null) continue;
                Vector3 nd = RcsDir[i];
                float s = pw > 0.08f ? Mathf.Clamp01((Vector3.Dot(nd, jl) - 0.05f) / 0.6f) : 0f;
                float want = s * Mathf.Clamp01((pw - 0.08f) / 0.8f + 0.25f);
                want = Mathf.Max(want, Mathf.Clamp01(RcsYaw[i] * yaw - 0.1f) * 0.9f);
                rcsK[i] = Mathf.MoveTowards(rcsK[i], want, dt * (want > rcsK[i] ? 14f : 6f));
                float k = rcsK[i];
                if (k <= 0.01f) { rcsFlame[i].localScale = rcsCore[i].localScale = Vector3.zero; continue; }
                Vector3 dir = Vector3.Slerp(nd, jl.sqrMagnitude > 0.5f ? jl : nd, 0.35f);
                Quaternion q = Quaternion.LookRotation(dir, Vector3.up);
                float fl = 0.85f + 0.3f * Mathf.PerlinNoise(t * 23f, i * 3.1f);
                float len = Mathf.Lerp(0.8f, 3.4f, k) * fl, rad = Mathf.Lerp(0.2f, 0.34f, k);
                rcsFlame[i].localRotation = rcsCore[i].localRotation = q;
                rcsFlame[i].localScale = new Vector3(rad, rad, len);
                rcsCore[i].localScale = new Vector3(rad * 0.45f, rad * 0.45f, len * 0.55f);
            }
        }

        // v061 포탑을 world 쪽으로 (선회 무제한 · 부앙 -8° ~ 75°). 없으면 false
        public override bool AimTurret(Vector3 world, float dt)
        {
            if (TurretYaw == null) return false;
            Transform par = TurretYaw.parent;
            Vector3 lt = par.InverseTransformDirection(world - TurretPitch.position);
            float wantYaw = Mathf.Atan2(lt.x, lt.z) * Mathf.Rad2Deg;
            float wantEl = Mathf.Clamp(Mathf.Atan2(lt.y, new Vector2(lt.x, lt.z).magnitude) * Mathf.Rad2Deg, -8f, 75f);
            turYaw = Mathf.MoveTowardsAngle(turYaw, wantYaw, 420f * dt);
            turEl = Mathf.MoveTowards(turEl, wantEl, 300f * dt);
            TurretYaw.localRotation = Quaternion.Euler(0f, turYaw, 0f);
            TurretPitch.localRotation = Quaternion.Euler(-turEl, 0f, 0f);
            return true;
        }
        public override void StowTurret(float dt) { if (TurretYaw != null) AimTurret(TurretPitch.position + TurretYaw.parent.forward * 100f, dt); }
        // 포탑이 지금 겨눈 방향 (총구)
        public override Vector3 TurretForward => TurretPitch != null ? TurretPitch.forward : transform.forward;

        // v061 이 화면에서만 숨김 (1인칭 조종석)
        public override void SetHidden(bool on)
        {
            if (on == hidden) return;
            hidden = on;
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = on;
        }

        // v061 분사구 밝기: 0 = 대기 · 1 = 순항 · 2 = 부스트
        public override void Thrust(float k)
        {
            if (Mathf.Abs(k - thrust) < 0.02f) return;
            thrust = k;
            foreach (KeyValuePair<Renderer, Light> kv in coreLights)
            {
                if (kv.Value == null) continue;
                kv.Value.intensity = 2f + k * 3f;
                kv.Value.range = 6f + k * 4f;
            }
        }

        private void AddCoreLight(Renderer r)
        {
            if (r == null) return;
            var lg = new GameObject("CoreLight").AddComponent<Light>();
            lg.transform.SetParent(r.transform, false);
            lg.transform.position = r.bounds.center - transform.forward * 0.6f;
            lg.type = LightType.Point;
            lg.color = CoreLight;
            lg.range = 7f;
            lg.intensity = 3f;
            lg.shadows = LightShadows.None;
            coreLights[r] = lg;
        }

        private Transform Group(string name, Vector3 local)
        {
            var g = new GameObject(name).transform;
            g.SetParent(transform, false);
            g.localPosition = local;
            return g;
        }

        private Transform Fin(List<GameObject> ps, string side)
        {
            GameObject knuckle = ps.Find(p => p.name == "TailFin_HingeKnuckle_" + side);
            Vector3 hinge = knuckle != null ? knuckle.transform.localPosition + knuckle.GetComponent<MeshFilter>().sharedMesh.bounds.center : Vector3.zero;
            var f = new GameObject("Fin" + side).transform;
            f.SetParent(Body, false);
            f.localPosition = hinge;
            foreach (GameObject p in ps)
                if (p.name == "TailFin_Blade_" + side || p.name == "TailFin_HingeKnuckle_" + side) p.transform.SetParent(f, true);
            return f;
        }

        private static Bounds PartBounds(List<GameObject> ps, System.Predicate<GameObject> pick)
        {
            bool any = false;
            var bb = new Bounds();
            foreach (GameObject p in ps)
            {
                if (!pick(p)) continue;
                Bounds b = p.GetComponent<MeshFilter>().sharedMesh.bounds;
                b.center += p.transform.localPosition;
                if (!any) { bb = b; any = true; } else bb.Encapsulate(b);
            }
            return bb;
        }

        private static float Seg(float t, float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - a) / (b - a)));

        // 분리 진행도 t(초)에 맞춘 자세
        private void SetPose(float time)
        {
            t = Mathf.Clamp(time, 0f, Duration);
            float clasp = Mathf.Max(Seg(t, 0f, 0.5f) - Seg(t, 4.1f, 4.8f), 0f);
            float fold = Seg(t, 0.2f, 1.4f);
            float open = Seg(t, 0.8f, 2.2f) - Seg(t, 3.8f, 4.8f);
            float back = Seg(t, 2.0f, 4.0f);
            for (int i = 0; i < claspL.Count; i++) if (claspL[i] != null) claspL[i].localPosition = claspL0[i] + Vector3.left * ClaspOut * clasp;
            for (int i = 0; i < claspR.Count; i++) if (claspR[i] != null) claspR[i].localPosition = claspR0[i] + Vector3.right * ClaspOut * clasp;
            if (finL != null) finL.localRotation = Quaternion.Euler(0f, 0f, FinDeg * fold);    // 왼쪽(-x)으로 45°
            if (finR != null) finR.localRotation = Quaternion.Euler(0f, 0f, -FinDeg * fold);
            RingL.localRotation = Quaternion.Euler(0f, OpenDeg * open, 0f);                 // 뒤끝이 바깥(-x)으로
            RingR.localRotation = Quaternion.Euler(0f, -OpenDeg * open, 0f);
            Body.localPosition = Vector3.back * BackOut * back;
            bool ringOn = back < 0.05f;   // 본체가 떠나면 링 추진기 꺼짐
            SetGlow(ringCores, ringOn);
            SetGlow(bodyCores, true);
        }

        private void SetGlow(List<Renderer> rs, bool on)
        {
            foreach (Renderer r in rs)
            {
                if (r == null) continue;
                if (coreLights.TryGetValue(r, out Light lg) && lg != null) lg.enabled = on;
                mpb.Clear();
                if (!on) { mpb.SetColor("_EmissionColor", Color.black); mpb.SetColor("_BaseColor", new Color(0.18f, 0.15f, 0.13f)); }
                r.SetPropertyBlock(mpb);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (State == Dock.Undocking)
            {
                SetPose(t + dt);
                if (t >= Duration) State = Dock.Undocked;
            }
            else if (State == Dock.Docking)
            {
                SetPose(t - dt);
                if (t <= 0f) State = Dock.Docked;
            }
        }
    }
}
