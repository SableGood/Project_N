using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v043 주인공 기체 HERO01: 본체(전투기) + 부스터 링 (사용자 GeneralVessel.blend ×2 → Resources/Ships/HERO01.json, build_ships.py)
    //  - 쓰임(예정): 캠페인 초반 · 싱글/멀티 인트로 컷씬 · 특수 모듈로 직접 조종. 이번 판은 모델 + 결합/분리 연출 + 시험 창 버튼
    //  - 설정: 링 = 추가 추진기·기동력. 해왕성(외행성계)까지 이걸 달고 날아옴 → 링 뒤 추진기 2 + 본체 중앙 추진기 1
    //  - 재질: v046 정거장과 같은 도트 판재(Hull 질감 ExtArmor·Bolted·Manifold, 색은 그대로) · 캐노피 유리 · 주황 발광 (v043 toon은 너무 밋밋해 바꿈)
    //  - 묶음: Body(본체·꼬리 날개·포탑) · RingL/RingR(링 반쪽 + 지지대·RCS·뒤 추진기·걸쇠, 앞쪽 끝 = 경첩)
    //    꼬리 날개 FinL/FinR: 경첩(TailFin_HingeKnuckle 가운데)에서 앞뒤 축으로 돎. 결합 = 세움(수직) · 분리 비행 = 바깥으로 눕힘(수평)
    //  - 분리 Undock (4.8초): 걸쇠 열림(0~0.5) → 날개 눕힘(0.2~1.4) → 링 반쪽이 앞 경첩에서 26° 벌어짐(0.8~2.2)
    //    → 본체가 뒤로 17m 빠짐(2.0~4.0, 링 추진기 꺼짐) → 링 닫힘(3.8~4.8). 결합 Dock은 거꾸로 (본체가 뒤에서 들어와 날개를 세움)
    //    (벌어짐 26°: 날개 끝·지지대가 링에 걸리지 않는 최소 20° + 여유, ArtSource/Blend/tools/hero_clearance.py로 확인)
    public class HeroShip : MonoBehaviour
    {
        public enum Dock { Docked, Undocking, Undocked, Docking }
        public const string Code = "HERO01";
        public const float OpenDeg = 26f, BackOut = 17f, ClaspOut = 0.35f, Duration = 4.8f;

        public Dock State { get; private set; } = Dock.Docked;
        public Transform Body { get; private set; }
        public Transform RingL { get; private set; }
        public Transform RingR { get; private set; }
        public bool Thrust = true;   // 켜진 추진기 뒤로 불꽃

        public static HeroShip Test { get; private set; }   // 시험 창이 만든 것

        private Transform finL, finR;
        private readonly List<Transform> claspL = new List<Transform>(), claspR = new List<Transform>();
        private readonly List<Vector3> claspL0 = new List<Vector3>(), claspR0 = new List<Vector3>();
        private readonly List<Renderer> ringCores = new List<Renderer>(), bodyCores = new List<Renderer>();
        private float t;          // 0 = 결합 · Duration = 분리 끝
        private float nextFlame;
        private MaterialPropertyBlock mpb;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Test = null; }

        public static HeroShip Spawn(Vector3 pos, Quaternion rot, bool docked = true)
        {
            var go = new GameObject("HERO01 주인공 기체");
            go.transform.SetPositionAndRotation(pos, rot);
            var h = go.AddComponent<HeroShip>();
            if (!h.Build()) { Destroy(go); return null; }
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
            // 꼬리 날개 경첩
            finL = Fin(ps, "L");
            finR = Fin(ps, "R");
            foreach (GameObject p in ps)
            {
                string n = p.name;
                if (n.StartsWith("TailFin_")) continue;   // Fin()이 이미 옮김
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
            return true;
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
            if (finL != null) finL.localRotation = Quaternion.Euler(0f, 0f, 90f * fold);    // 왼쪽(-x)으로 눕힘
            if (finR != null) finR.localRotation = Quaternion.Euler(0f, 0f, -90f * fold);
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
            if (Thrust && Time.time >= nextFlame)
            {
                nextFlame = Time.time + 0.05f;
                bool ringOn = Body.localPosition.z > -BackOut * 0.05f;
                Flames(bodyCores);
                if (ringOn) Flames(ringCores);
            }
        }

        // 추진기 불꽃: 켜진 분사구 뒤로 도트 불꽃 (그림이 위로 그려져 있어 drawnAngle 90)
        private void Flames(List<Renderer> rs)
        {
            foreach (Renderer r in rs)
            {
                if (r == null) continue;
                Vector3 back = -transform.forward;
                Vector3 p = r.bounds.center + back * 0.1f;
                PixelFx.Play(PixelFx.Flame, p, back, Random.Range(0.7f, 1f) / 26f, null, Random.Range(1f, 1.3f), 0.9f, new Color(1f, 0.82f, 0.55f), back * 2f, 0f, 90f);
            }
        }
    }
}
