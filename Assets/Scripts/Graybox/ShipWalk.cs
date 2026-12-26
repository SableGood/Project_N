using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // v149 모함 안을 1인칭으로 걸어 다니기 (사용자 12-25: "모함을 돌아다닐 수 있다면 컨텐츠가 더 생기겠지")
    //  - 메뉴는 시간이 멈춰 있어(timeScale 0) 물리·충돌체를 못 씀 → 미리 구운 걷기 지도(Ships/MS01_walk.bytes · 칸 0.1 m)에서 설 수 있는 높이만 읽어 걸음
    //    지도 = ArtSource/Blend/tools/walkmap.py (MS01.json에서 몸 반지름 0.3 m · 키 1.7 m가 비어 있는 칸 · 계단은 비탈로) · 모델을 바꾸면 다시 구워야 함
    //  - 갈 수 있는 곳: 정비창 ↔ (계단) ↔ 회랑 ↔ (계단) ↔ 조병창 · 함교 아래층 ↔ (계단) ↔ 위층 · 캐터펄트 갑판 · 사이는 승강기 문 넷
    //  - F: 시설 앞 = 그 시설 창 (Esc로 걷던 자리에 돌아옴) · 승강기 = 1~4로 갈 층 · 그 밖 = 살펴보기 한 줄
    //  - 자리는 모두 배 기준 m (앞 = +z) · 카메라는 MenuCamera가 Eye·Look을 읽어 놓음 · 화면 표시는 GrayboxHUD.Walk
    public class ShipWalk : MonoBehaviour
    {
        public static ShipWalk Inst { get; private set; }
        public static bool Active { get; private set; }   // 걷는 중 (메뉴 창 대신)
        public static bool Away { get; private set; }     // 걷다가 시설 창을 엶 (Esc = 걷던 자리로)
        public static bool Ready => Inst != null && Inst.grids.Count > 0;

        public const float WalkSpeed = 3.7f, RunSpeed = 7f, EyeH = 1.68f, StepUp = 0.5f;
        public const float Reach = 2.6f;

        // 살펴볼 곳 · 시설 · 승강기
        public class Spot
        {
            public string Name, Act;
            public Vector3 P;                    // 바라볼 곳
            public float R = Reach, Cos = 0.8f;  // 거리 · 보는 각
            public int Tab = -1, Stop = -1;      // 시설 탭 번호 · 승강기 층 번호
            public System.Func<string> Say;      // 살펴보기 글
        }
        public struct Place { public string Name; public Vector3 P; public float Yaw, Pitch; public Place(string n, float x, float y, float z, float yaw, float pitch = 0f) { Name = n; P = new Vector3(x, y, z); Yaw = yaw; Pitch = pitch; } }

        // 시설 탭마다 서는 자리 (GrayboxHUD.ShipTabs 순서: 미션 · 모듈 · 화기 · 우주복 · 우주선 · 정보 · 모함)
        private static readonly Place[] TabPlace =
        {
            new Place("홀로 탁자", -2.6f, 12.8f, -61.6f, 29f, 0f), new Place("설계 콘솔", 8.7f, -22.9f, -53.8f, 270f, 8f), new Place("진열 탁자", 14.6f, -8.9f, -48.4f, 122f, 10f),
            new Place("우주복 행거", -1.3f, -22.9f, -43.3f, 162f, 4f), new Place("함재기", 7.3f, -19.09f, 55.6f, 212f, -5f), new Place("분석 콘솔", -7.7f, 12.8f, -57.3f, 270f, 8f), new Place("회의 탁자", -1.8f, 7.83f, -60.4f, 48f, 8f),
        };
        // 승강기 층 (위부터)
        public static readonly Place[] Stops =
        {
            new Place("함교", 0f, 7.83f, -65.7f, 0f), new Place("조병창", 0f, -8.9f, -42.6f, 180f), new Place("정비창", 9f, -22.9f, -42.6f, 180f), new Place("캐터펄트 갑판", 7f, -19.09f, 32.4f, 0f),
        };
        public static readonly Spot[] Spots =
        {
            new Spot { Name = "홀로 탁자", Tab = 0, P = new Vector3(0f, 14.6f, -56.93f), R = 5.6f },
            new Spot { Name = "설계 콘솔", Tab = 1, P = new Vector3(5.6f, -21.6f, -53.8f), R = 3.6f },
            new Spot { Name = "진열 탁자", Tab = 2, P = Mothership.WeaponSpot, R = 3.8f },
            new Spot { Name = "우주복 행거", Tab = 3, P = Mothership.SuitHang + Vector3.up * 1.1f, R = 4.4f },
            new Spot { Name = "함재기", Tab = 4, P = Mothership.RailStart + Vector3.up * 1.8f, R = 14.5f, Cos = 0.72f },
            new Spot { Name = "분석 콘솔", Tab = 5, P = new Vector3(-10.9f, 13.9f, -57.3f), R = 3.8f },
            new Spot { Name = "회의 탁자", Tab = 6, P = new Vector3(2.6f, 8.8f, -56.4f), R = 6f },
            new Spot { Name = "승강기", Stop = 0, P = new Vector3(0f, 9.2f, -67.6f), R = 3.4f, Cos = 0.7f },
            new Spot { Name = "승강기", Stop = 1, P = new Vector3(0f, -7.5f, -40.6f), R = 3.4f, Cos = 0.7f },
            new Spot { Name = "승강기", Stop = 2, P = new Vector3(9f, -21.5f, -40.6f), R = 3.4f, Cos = 0.7f },
            new Spot { Name = "승강기", Stop = 3, P = new Vector3(7f, -17.7f, 30.6f), R = 3.4f, Cos = 0.7f },
            // 살펴보기
            new Spot { Name = "함장석", P = new Vector3(1.1f, 13.9f, -61.2f), R = 2.4f, Say = () => "작전은 앞의 홀로 탁자에서 고름." },
            new Spot { Name = "작전 기록", P = new Vector3(10.9f, 13.9f, -57.3f), R = 3.8f, Say = () => $"출격 {Save.GetInt("Slot.Runs", 0)}회 · 성공 {Save.GetInt("Slot.Wins", 0)}회 · 모함 He-3 {GameFlow.Bank:N0}" },
            new Spot { Name = "앞창", P = new Vector3(0f, 15.2f, -49.4f), R = 5f, Say = () => "모함은 해왕성 궤도에서 다음 출격을 기다리는 중." },
            new Spot { Name = "무기 거치대", P = new Vector3(-24.4f, -7.2f, -52f), R = 4.2f, Say = Guns },
            new Spot { Name = "조립 작업대", P = new Vector3(-1.6f, -8f, -56.6f), R = 4f, Say = () => "화기를 분해해 손보는 자리. 챙길 화기는 앞쪽 진열 탁자에서 바꿈." },
            new Spot { Name = "화물문", P = new Vector3(0f, -21f, -40.8f), R = 5f, Say = () => "정거장이 있는 우물로 나가는 문. 정거장을 싣고 있는 동안 잠겨 있음." },
            new Spot { Name = "수리 로봇팔", P = new Vector3(10.9f, -21f, -52.4f), R = 3.2f, Say = () => "부서진 모듈을 들어 옮기는 팔." },
            new Spot { Name = "함수 해치", P = new Vector3(4f, -14.6f, 125f), R = 9f, Cos = 0.7f, Say = () => "출격하면 앞으로 눕혀져 경사로가 됨." },
        };

        private static string Guns()
        {
            string a = WeaponDefs.All[Loadout.Pick(0)].Name, b = WeaponDefs.All[Loadout.Pick(1)].Name;
            return $"지금 챙긴 화기: {a} · {b}";
        }

        // ── 걷기 지도 ──
        private class Grid { public float X0, Z0; public int Nx, Nz, K; public ushort[] H; public bool[] Block; }
        private readonly List<Grid> grids = new List<Grid>();
        private const float Cell = 10f;   // 1 m = 10칸

        // ── 상태 (배 기준) ──
        private static Vector3 pos;       // 발 자리 (다시 들어와도 남음)
        private static float yaw, pitch;
        private static int placeTab = -1; // 마지막으로 연 시설 (다른 탭으로 갔다가 Esc면 그 탭 앞에서)
        private Vector3 vel;
        private float eyeY, bob, bobK, stepAt;
        private Mothership ms;
        public Spot Target { get; private set; }
        public Spot Said { get; private set; }
        public string SaidText { get; private set; }
        private float saidUntil;
        public bool LiftOpen { get; private set; }
        public int LiftAt { get; private set; }
        private float ride = -1f;
        private int rideTo;
        private bool moved;               // 이번에 이미 옮겼는지
        private const float RideDark = 0.35f, RideStay = 1.05f, RideLight = 0.45f;
        public float Dim { get; private set; }
        public float Since { get; private set; }   // 걷기 시작하고 지난 초 (단축키 안내)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Inst = null; Active = Away = false; placeTab = -1; }

        public static ShipWalk Create(Mothership m)
        {
            Active = Away = false;
            var w = m.gameObject.AddComponent<ShipWalk>();
            w.ms = m;
            w.Load();
            Inst = w;
            return w;
        }

        void OnDestroy() { if (Inst == this) { Inst = null; Active = Away = false; } }

        private void Load()
        {
            TextAsset ta = Resources.Load<TextAsset>("Ships/MS01_walk");
            if (ta != null) Read(ta.bytes);
        }

        private void Read(byte[] data)
        {
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(data)))
            {
                if (r.ReadInt32() != 0x4B4C4157) return;   // "WALK"
                int n = r.ReadInt32();
                for (int g = 0; g < n; g++)
                {
                    var gr = new Grid { X0 = r.ReadSingle(), Z0 = r.ReadSingle(), Nx = r.ReadInt32(), Nz = r.ReadInt32(), K = r.ReadInt32() };
                    gr.H = new ushort[gr.Nx * gr.Nz * gr.K];
                    int runs = r.ReadInt32(), at = 0;
                    for (int i = 0; i < runs; i++)
                    {
                        ushort v = r.ReadUInt16(), c = r.ReadUInt16();
                        for (int q = 0; q < c && at < gr.H.Length; q++) gr.H[at++] = v;
                    }
                    grids.Add(gr);
                }
            }
        }

        // 그 자리에 설 수 있는 높이 (지금 발 높이 y에서 한 걸음 안)
        private bool Stand(float x, float z, float y, float reach, out float h)
        {
            h = y;
            foreach (Grid g in grids)
            {
                int ix = Mathf.FloorToInt((x - g.X0) * Cell), iz = Mathf.FloorToInt((z - g.Z0) * Cell);
                if (ix < 0 || iz < 0 || ix >= g.Nx || iz >= g.Nz) continue;
                float best = reach;
                bool ok = false;
                for (int k = 0; k < g.K; k++)
                {
                    ushort v = g.H[(k * g.Nx + ix) * g.Nz + iz];
                    if (v == 0) break;
                    float q = v * 0.005f - 100f, d = Mathf.Abs(q - y);
                    if (d <= best) { best = d; h = q; ok = true; }
                }
                if (ok && (g.Block == null || !g.Block[ix * g.Nz + iz])) return true;
            }
            return false;
        }

        // 설 수 없으면 가장 가까운 설 수 있는 곳
        private Vector3 Nearest(Vector3 p)
        {
            for (float r = 0f; r <= 6f; r += 0.2f)
                for (int i = 0; i < (r < 0.1f ? 1 : 24); i++)
                {
                    float a = i * Mathf.PI / 12f, x = p.x + Mathf.Sin(a) * r, z = p.z + Mathf.Cos(a) * r;
                    if (Stand(x, z, p.y, 0.8f, out float h)) return new Vector3(x, h, z);
                }
            return p;
        }

        // ── 들어가기 · 나가기 ──
        public static void Enter(int tab)
        {
            if (!Ready) return;
            ShipWalk w = Inst;
            if (!Away || placeTab != tab || placeTab < 0) w.PutAt(TabPlace[Mathf.Clamp(tab, 0, TabPlace.Length - 1)]);
            else w.Settle();
            Active = true;
            Away = false;
            w.Since = 0f;
            w.Shut();
            OrbitCamera.SetLock(true);
            Sfx.Play("ui.open");
        }

        // 메뉴로 (시설 창을 열면 station = 그 탭 · 그냥 나가면 -1)
        public static void Leave(int station)
        {
            Active = false;
            Away = station >= 0;
            placeTab = station;
            if (Inst != null) Inst.Shut();
            OrbitCamera.SetLock(false);
        }

        public static void Stop() { if (Active) OrbitCamera.SetLock(false); Active = Away = false; }

        public void CloseLift() => LiftOpen = false;
        private void Shut() { LiftOpen = false; Target = null; Said = null; ride = -1f; Dim = 0f; vel = Vector3.zero; }
        private void Settle() { pos = Nearest(pos); eyeY = pos.y; }
        private void PutAt(Place p)
        {
            pos = Nearest(p.P);
            yaw = p.Yaw; pitch = p.Pitch;
            eyeY = pos.y;
            vel = Vector3.zero;
        }

        // ── 매 프레임 (GrayboxHUD.MenuUpdate · 실제 시간) → 열 시설 탭 (없으면 -1) ──
        public int Tick(float dt, bool live)
        {
            dt = Mathf.Min(dt, 0.05f);
            if (!live) { vel = Vector3.zero; return -1; }
            Since += dt;
            if (!GB.Locked && GB.LMBDown) OrbitCamera.SetLock(true);
            if (ride >= 0f) { Ride(dt); return -1; }
            // 둘러보기
            float sens = OrbitCamera.Main != null ? OrbitCamera.Main.sensitivity : 0.1f;
            if (GB.Locked)
            {
                Vector2 d = GB.MouseDelta * sens;
                yaw = Mathf.Repeat(yaw + d.x, 360f);
                pitch = Mathf.Clamp(pitch - d.y, -80f, 80f);
            }
            // 걷기
            float ix = (GB.Held(Key.D) ? 1f : 0f) - (GB.Held(Key.A) ? 1f : 0f), iz = (GB.Held(Key.W) ? 1f : 0f) - (GB.Held(Key.S) ? 1f : 0f);
            bool run = GB.Held(Key.LeftShift) && iz > 0f;
            float a = yaw * Mathf.Deg2Rad;
            Vector3 f = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), rt = new Vector3(f.z, 0f, -f.x);
            Vector3 want = (f * iz + rt * ix).normalized * (run ? RunSpeed : WalkSpeed);
            vel = Vector3.Lerp(vel, want, 1f - Mathf.Exp(-(want.sqrMagnitude > 0.01f ? 11f : 15f) * dt));
            Vector3 was = pos;
            float left = vel.magnitude * dt;
            Vector3 dir = vel.sqrMagnitude > 1e-4f ? vel.normalized : Vector3.zero;
            while (left > 1e-4f)
            {
                float s = Mathf.Min(left, 0.08f);
                left -= s;
                if (!Slide(dir, s)) break;
            }
            float gone = new Vector2(pos.x - was.x, pos.z - was.z).magnitude, speed = gone / Mathf.Max(dt, 1e-4f);
            if (speed < vel.magnitude * 0.3f) vel *= Mathf.Exp(-12f * dt);   // 벽에 막힘
            eyeY = Mathf.Lerp(eyeY, pos.y, 1f - Mathf.Exp(-13f * dt));
            Steps(gone, speed, dt);
            // 살펴보기 글은 6초 또는 멀어지면 닫힘
            if (Said != null && (Time.unscaledTime > saidUntil || Flat(Said.P) > Said.R + 2f)) Said = null;
            if (LiftOpen && Flat(Stops[LiftAt].P) > 4f) LiftOpen = false;
            Target = Look();
            if (LiftOpen)
            {
                for (int i = 0; i < Stops.Length; i++)
                    if (GB.Pressed(Key.Digit1 + i) || GB.Pressed(Key.Numpad1 + i))
                    {
                        if (i == LiftAt) { Sfx.Play("ui.deny"); continue; }
                        LiftOpen = false; ride = 0f; rideTo = i; moved = false; vel = Vector3.zero;
                        Sfx.Play("ship.lift");
                        return -1;
                    }
                if (GB.Pressed(Key.F)) { LiftOpen = false; Sfx.Play("ui.click"); return -1; }
                return -1;
            }
            if (Target != null && GB.Pressed(Key.F))
            {
                if (Target.Tab >= 0) { Sfx.Play("ui.select"); return Target.Tab; }
                if (Target.Stop >= 0) { LiftOpen = true; LiftAt = Target.Stop; Said = null; Sfx.Play("ui.open"); return -1; }
                if (Said == Target) { Said = null; return -1; }
                Said = Target; SaidText = Target.Say(); saidUntil = Time.unscaledTime + 6f;
                Sfx.Play("ui.click");
            }
            return -1;
        }

        // 승강기: 어두워짐 → 옮김 → 밝아짐
        private void Ride(float dt)
        {
            ride += dt;
            if (!moved && ride >= RideDark) { moved = true; PutAt(Stops[rideTo]); }
            Dim = ride < RideDark ? ride / RideDark : ride < RideDark + RideStay ? 1f : Mathf.Clamp01(1f - (ride - RideDark - RideStay) / RideLight);
            if (ride >= RideDark + RideStay + RideLight) { ride = -1f; Dim = 0f; }
        }

        // 한 걸음: 막히면 옆으로 15°씩 비스듬히 (벽을 따라 미끄러짐)
        private bool Slide(Vector3 dir, float s)
        {
            for (int i = 0; i <= 10; i++)
            {
                float deg = (i + 1) / 2 * 15f * (i % 2 == 0 ? 1f : -1f), c = Mathf.Cos(deg * Mathf.Deg2Rad), sn = Mathf.Sin(deg * Mathf.Deg2Rad);
                float x = pos.x + (dir.x * c + dir.z * sn) * s * c, z = pos.z + (dir.z * c - dir.x * sn) * s * c;
                if (!Stand(x, z, pos.y, StepUp, out float h)) continue;
                pos = new Vector3(x, h, z);
                return true;
            }
            return false;
        }

        // 발소리 · 눈높이 흔들림
        private void Steps(float gone, float speed, float dt)
        {
            float k = Mathf.Clamp01(speed / RunSpeed);
            bobK = Mathf.Lerp(bobK, speed > 0.4f ? 0.35f + 0.65f * k : 0f, 1f - Mathf.Exp(-9f * dt));
            float stride = Mathf.Lerp(0.72f, 1.25f, k);
            bob += gone / stride;
            if (bob < stepAt) return;
            stepAt = Mathf.Floor(bob) + 1f;
            if (speed > 0.4f) Sfx.Play(OnGrate ? "ship.step.grate" : "ship.step", 0.65f + 0.35f * k);
        }

        private static bool OnGrate => pos.z < 0f ? pos.y > -22.6f && pos.y < -9.05f || pos.y > 8.1f && pos.y < 12.6f : pos.y > -18.95f && pos.y < -18.2f;

        private static float Flat(Vector3 p) => new Vector2(p.x - pos.x, p.z - pos.z).magnitude;

        // 보고 있는 것 가운데 가장 가까이 겨눈 곳
        private Spot Look()
        {
            Vector3 e = EyeLocal, f = LookLocal * Vector3.forward;
            Spot best = null;
            float bs = -9f;
            foreach (Spot s in Spots)
            {
                if (Mathf.Abs(s.P.y - e.y) > 4f || Flat(s.P) > s.R) continue;
                float d = Vector3.Dot(f, (s.P - e).normalized);
                if (d < s.Cos) continue;
                float sc = d - Flat(s.P) * 0.02f;
                if (sc > bs) { bs = sc; best = s; }
            }
            return best;
        }

        // ── 카메라 · 표시 ──
        private Quaternion LookLocal => Quaternion.Euler(pitch, yaw, 0f);
        private Vector3 EyeLocal => new Vector3(pos.x, eyeY + EyeH + Mathf.Abs(Mathf.Sin(bob * Mathf.PI)) * 0.028f * bobK, pos.z);
        public Vector3 Eye => ms.W(EyeLocal);
        public Quaternion Rot => ms.transform.rotation * LookLocal;
        public static Vector3 Pos => pos;
        public static Mothership.Room Room => pos.z > 0f ? Mothership.Room.Bay : pos.y > 4f ? Mothership.Room.Bridge : pos.y > -10.6f ? Mothership.Room.Armory : Mothership.Room.Repair;
        public static string RoomName => pos.z > 0f ? "캐터펄트 갑판" : pos.y > 10.5f ? "함교" : pos.y > 4f ? "함교 아래층" : pos.y > -10.6f ? "조병창" : pos.y > -17f ? "정비창 회랑" : "정비창";

        // 캐터펄트 위 함재기: 몸에 닿는 칸을 막음 (함재기가 바뀔 때 한 번)
        public void BlockShip(Transform ship)
        {
            Grid g = null;
            foreach (Grid q in grids) if (q.Z0 > 0f) g = q;
            if (g == null) return;
            g.Block = null;
            if (ship == null) return;
            const float Y0 = -19.5f, Bit = 5f;   // 0.2 m 층 32개
            var col = new uint[g.Nx * g.Nz];
            foreach (MeshFilter mf in ship.GetComponentsInChildren<MeshFilter>())
            {
                Mesh m = mf.sharedMesh;
                if (m == null || !m.isReadable) continue;
                Matrix4x4 to = ms.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Vector3[] v = m.vertices;
                int[] t = m.triangles;
                for (int i = 0; i < v.Length; i++) v[i] = to.MultiplyPoint3x4(v[i]);
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]] - a, c = v[t[i + 2]] - a;
                    if (Mathf.Min(a.y, Mathf.Min(a.y + b.y, a.y + c.y)) > -16f) continue;
                    int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(b.magnitude, Mathf.Max(c.magnitude, (b - c).magnitude)) / 0.14f), 1, 220);
                    for (int p = 0; p <= n; p++)
                        for (int q = 0; q <= n - p; q++)
                        {
                            Vector3 w = a + b * (p / (float)n) + c * (q / (float)n);
                            int ix = Mathf.FloorToInt((w.x - g.X0) * Cell), iz = Mathf.FloorToInt((w.z - g.Z0) * Cell), iy = Mathf.FloorToInt((w.y - Y0) * Bit);
                            if (ix >= 0 && iz >= 0 && ix < g.Nx && iz < g.Nz && iy >= 0 && iy < 32) col[ix * g.Nz + iz] |= 1u << iy;
                        }
                }
            }
            g.Block = new bool[g.Nx * g.Nz];
            for (int ix = 0; ix < g.Nx; ix++)
                for (int iz = 0; iz < g.Nz; iz++)
                {
                    ushort hv = g.H[ix * g.Nz + iz];
                    if (hv == 0) continue;
                    float h = hv * 0.005f - 100f;
                    uint mask = 0u;
                    for (int y = Mathf.CeilToInt((h + 0.45f - Y0) * Bit); y < Mathf.FloorToInt((h + EyeH + 0.15f - Y0) * Bit) && y < 32; y++) if (y >= 0) mask |= 1u << y;
                    bool hit = false;
                    for (int dx = -3; dx <= 3 && !hit; dx++)
                        for (int dz = -3; dz <= 3 && !hit; dz++)
                        {
                            int X = ix + dx, Z = iz + dz;
                            if (X >= 0 && Z >= 0 && X < g.Nx && Z < g.Nz && (col[X * g.Nz + Z] & mask) != 0u) hit = true;
                        }
                    g.Block[ix * g.Nz + iz] = hit;
                }
            if (Active && Room == Mothership.Room.Bay) Settle();
        }
    }
}
