using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectN
{
    // v078 게임 흐름: 메인 메뉴 → (싱글플레이) 모함 → 행성 고르기 → 출격(작전) → 모함으로 귀환
    //  v079 모함 He-3 (이 PC에 저장): 작전에서 얻은 He-3(Station.Mined)를 회수 성공이면 전부, 실패·포기면 FailKeep만 모함으로 가져옴
    //  씬은 하나: 메뉴·모함 동안은 정거장을 지어 둔 채 시간을 멈추고(배경) 카메라만 천천히 돎 (MenuCamera)
    //  출격·귀환은 씬을 다시 불러 새로 시작 (판 상태가 섞이지 않게) · 메뉴 화면은 GrayboxHUD.Menu.cs
    //  v081 메뉴 배경 = 모함 EXODUS 안 (정거장을 우물에 품은 채 · MenuCamera) · 출격하면 새 판 첫머리에 출격 연출 (DeployCinematic)
    //  v200 켬 → 첫 화면(게임 시작 · 옵션 · 게임 종료) → 저장소 = 유저 고르기 → 메인 메뉴 → 싱글플레이 = 모함 · 멀티플레이 (사용자 12-26) · Esc = 한 칸 앞으로 · 화면은 앞 화면이 녹아 사라지며 바뀜 (ScreenCover.Swap)
    public enum FlowScreen { Title, Mothership, Playing, Slots, Multi, Start }   // Start = 메인메뉴 (게임 시작 · 옵션 · 게임 종료) · Title = 게임 모드 선택 화면 (저장소 다음 · v209)

    public static class GameFlow
    {
        public static FlowScreen Screen { get; private set; } = FlowScreen.Start;
        public static bool InMenu => Screen != FlowScreen.Playing;
        public static string Planet { get; private set; } = "triton";   // 고른 작전 지역 (노드 id · 지금은 해왕성 트리톤 저궤도만)

        // ── v079 모함 He-3 ──
        public static float FailKeep => 0.5f + ShipUps.Val("RECOVER");   // v146 모함 강화
        private const string BankKey = "ShipHe3";
        public static int Bank => Save.GetInt(BankKey, 0);
        // v088 모함 He-3 쓰기 (우주복 강화) · 모자라면 false
        public static bool Spend(int n)
        {
            if (n < 0 || Bank < n) return false;
            Save.SetInt(BankKey, Bank - n);
            Save.Flush();
            return true;
        }
        public struct Haul { public bool Has, Success; public int Mined, Gain; public string Node; }
        public static Haul LastHaul { get; private set; }
        public static void ClearHaul() { LastHaul = default; }   // v146 저장소를 바꿈
        private static bool introPending;   // v081 출격으로 연 판 = 첫머리에 출격 연출

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Screen = FlowScreen.Start; Planet = "triton"; LastHaul = default; introPending = false; Cover = 0f; PendingDeploy = null; TestCraft = null; Leaving = false; }
        // v102 우주선 탭 '테스트 비행': 이 기체로 바로 격납고 출격 (적 물결 없음 · 표적 드론만 · 출격 연출 없음) · 끝 = 일시정지 → 모함
        public static string TestCraft { get; private set; }
        public static void StartTest(string code) { ThreatLevel.Set(0); DeployAs(Planet, code); }

        // ── v087 화면 전환: 검은 덮개 (ScreenCover가 맨 위에 그림 · 씬을 다시 읽어도 남음) ──
        //  출격 = 검정으로 덮은 뒤 씬을 다시 읽음 (예전엔 메뉴 창이 사라진 모함 안 화면이 한 프레임 보였음) → 출격 연출이 시작되면 연출의 검정이 이어받음
        //  v146 메뉴끼리(메인 메뉴 · 저장소 · 모함)는 앞 화면이 0.5초 동안 녹아 사라짐 (예전 정거장으로 다가가는 줌은 어색 · 사용자 12-25)
        public static float Cover;
        public static string PendingDeploy { get; private set; }
        public static bool Busy => PendingDeploy != null || ScreenCover.Swapping;

        // v081 출격 연출을 틀어야 하면 true (한 번만)
        public static bool TakeIntro() { bool b = introPending; introPending = false; return b; }

        // 작전 하나 끝: 얻은 He-3 → 모함 (성공 전부 · 실패 FailKeep) · 판마다 한 번만 부름
        //  most = 그 시간에 캘 수 있는 가장 많은 양 (v192 방장이 터무니없는 값을 보내거나 숫자를 고쳤을 때)
        public static int Deposit(float mined, bool success, float most = 1e6f)
        {
            int m = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(mined, most)));
            int gain = Mathf.FloorToInt(m * (success ? ThreatLevel.Gain(ThreatLevel.Now) : FailKeep));   // v193 위협 단계 보상
            Save.SetInt(BankKey, Bank + gain);
            Save.Flush();
            LastHaul = new Haul { Has = true, Success = success, Mined = m, Gain = gain, Node = Planet };
            Save.Record(Planet, success);   // v146
            return gain;
        }

        // ── v084 모듈 해금 기록 (이 PC에 저장): 처음 정거장에 있는 모듈 = 기본 · 나머지는 작전에서 한 번 지으면 해금 ──
        //  (모함 He-3로 미리 해금하는 기능은 준비 중 · 지금은 작전에서 지을 수 있는지와 상관없는 도감 기록)
        public static readonly ModuleType[] StartModules = { ModuleType.Command, ModuleType.Core, ModuleType.Tether, ModuleType.Thruster, ModuleType.Interceptor, ModuleType.Defense, ModuleType.RobotArm };
        public static bool IsStart(ModuleType t) => System.Array.IndexOf(StartModules, t) >= 0;
        public static bool Unlocked(ModuleType t) => IsStart(t) || Save.GetInt("ModUnlock_" + t, 0) == 1;
        public static void MarkBuilt(ModuleType t)
        {
            if (InMenu || ModuleShowroom.Building || IsStart(t) || Save.GetInt("ModUnlock_" + t, 0) == 1) return;   // v087 그림용 진열은 빼고
            Save.SetInt("ModUnlock_" + t, 1);
            Save.Flush();
        }

        // 메뉴 안에서 화면만 바꿈 (메인 메뉴 ↔ 저장소 ↔ 모함) · v146 녹아 바뀜
        public static void Show(FlowScreen s) { if (s != FlowScreen.Playing && !Busy && s != Screen) ScreenCover.Swap(() => Screen = s); }
        // v191 유저(저장소)가 아직 없으면 고르는 화면부터
        public static void NeedUser() { if (Screen == FlowScreen.Title && !Save.Ready) Screen = FlowScreen.Slots; }

        // 출격: 검정으로 덮은 뒤 새 판으로 (v087 MenuCamera가 덮개를 다 덮으면 CommitDeploy)
        public static void Give(int n) { if (n > 0) { Save.SetInt(BankKey, Bank + n); Save.Flush(); } }   // v194 업적 보상
        public static void Deploy(string planet)
        {
            if (Busy) return;
            Save.Notice = null;   // 메인 메뉴에서 이미 봄
            NetSession s = NetSession.Now;
            ThreatLevel.Set(s != null && s.Playing ? s.Level : ThreatLevel.Want(planet));   // v193 멀티 = 방장이 고른 단계
            DeployAs(planet, null);
        }
        private static void DeployAs(string planet, string test)
        {
            if (Busy) return;
            TestCraft = test;   // v102 보통 출격이면 테스트 비행 표시를 지움
            PendingDeploy = planet;
            if (MenuCamera.Inst == null) CommitDeploy();
        }
        public static void CommitDeploy()
        {
            Planet = PendingDeploy ?? Planet;
            PendingDeploy = null;
            Screen = FlowScreen.Playing;
            introPending = TestCraft == null;   // v102 테스트 비행은 출격 연출 없이
            Cover = 1f;
            Reload();
        }

        // 작전 중 → 모함 (작전 포기 · 결과 창 뒤)
        public static void ReturnToShip()
        {
            NetSession.Now?.Returned();   // v171
            Screen = NetSession.Now != null ? FlowScreen.Multi : FlowScreen.Mothership;   // v170 함께한 작전 뒤 = 대기실
            introPending = false;
            TestCraft = null;
            Reload();
        }

        // v153 작전에서 나감: 화면이 어두워진 뒤 (again = 같은 작전을 다시 · 아니면 모함으로) → 새 화면에서 걷힘
        public static bool Leaving { get; private set; }
        private static bool leaveAgain;
        public static void Leave(bool again) { if (Leaving) return; Leaving = true; leaveAgain = again && !Net.Online; }   // v185 멀티에서는 늘 대기실로 (혼자 다시 시작하지 않음)
        public static void LeaveTick(float dt)   // ScreenCover가 매 프레임
        {
            if (!Leaving) return;
            Cover = Mathf.MoveTowards(Cover, 1f, dt / 0.45f);
            if (Cover < 1f) return;
            Leaving = false;
            if (leaveAgain) Reload(); else ReturnToShip();
        }

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static void Reload()
        {
            GameClock.Set(1f);
            TritonApproach.Hold = false;   // v084 메뉴가 트리톤을 붙잡아 둔 것 풀기 (다음 판은 원래 자리부터)
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    // v079 메뉴 뒤 배경이 보여 줄 것 (모함 시설을 고를 때마다 바뀜)
    public enum MenuFocus { Title, Missions, Modules, Weapons, Suits, Ships, Intel, Hull, Slots, Walk, Gate }   // v209 Gate = 게임 모드 선택 (발진 통로 끝 열린 해치 너머 해왕성) · v146 Hull = 모함 탭 · Slots = 저장소 (둘 다 모함 밖) · v149 Walk = 모함 안 걷기

    // 메뉴·모함 화면 뒤 배경: 멈춘 세상을 보는 카메라 (OrbitCamera 다음 · PixelRender 앞)
    //  v081 모함 EXODUS 안 (정거장을 우물에 품은 채 · 앞 = 트리톤 쪽에서 40° 돌려 햇빛이 옆면을 비추게)
    //   메인 메뉴 = 밖에서 본 모함 (해왕성 위) · 미션 출격 = 함교 앞창 (창틀 너머 함수·우주) · 모듈 = 우물 회랑에서 본 정거장
    //   v083 사용자 새 모델: 미션 출격 = 함교 L2 함장석 뒤 · 화기 = 조병창 · 우주복 = 정비창(앞 에어록 앞) · 우주선 = 캐터펄트 위 HERO01
    //   방마다 조명을 따로 켬 (Mothership.Lights)
    //   자리를 옮길 땐 잠깐 어두워졌다 밝아짐 (선실 사이를 옮겨 가는 느낌 · 벽을 뚫고 지나가지 않게) · 같은 자리 안에서는 천천히 숨 쉬듯 움직임
    //  모함 모델(MS01)이 없으면 v079처럼 정거장 둘레
    [DefaultExecutionOrder(-40)]
    public class MenuCamera : MonoBehaviour
    {
        public static MenuFocus Focus = MenuFocus.Title;
        public static MenuCamera Inst { get; private set; }
        public const float DeployFade = 0.4f, CoverIn = 0.5f;   // v087 출격 덮개 · 걷힘
        private bool snapNext;
        public void Snap() { snapNext = true; }   // v146 다음 프레임에 새 자리로 바로 (앞 화면이 덮고 있음)
        private MenuAmbience ambience;
        private bool titleWorld;   // 지금 메인 메뉴 배경 (모함 숨김 · 채집관 펼침 · 배경 이벤트)
        public const float ShipYaw = -40f;               // 모함 앞 = 트리톤 수평 방향에서 이만큼 (도)
        public const float FadeOut = 0.16f, FadeIn = 0.35f;
        private Camera cam;
        private Transform center;
        private float a0;
        private bool placed;
        private Vector3 pos;
        private Quaternion rot;
        private float fov = 50f;
        private Transform suit, ship;
        private string fighterCode;   // v095 왕복대 위 함재기
        private PlayerModel.Rig suitRig;   // v088 정비창 우주복 = 우주복 관리에서 고른 슈트 (OR-10N은 숨김)
        private int suitWorn = -1, gearWorn = -1;
        private float suitYaw;
        public static bool SuitBack;            // v187 부품 쪽에서 배낭을 봄 → 우주복을 돌려 세움
        public static int PaintPeek = -1;   // v195 도장 쪽에서 마우스를 올린 색
        private MenuHolo holo;       // v085 함교 홀로그램 · 정비창 용접 · 조병창 진열 무기
        private MenuWeld weld;
        private MenuWeapon weapon;
        public static string WeaponCode;   // 화기 관리에서 고른 무기 (GrayboxHUD가 매 프레임 알려 줌)
        public static int SuitPreview = -1;   // v092 우주복 탭에서 미리 보는 잠긴 슈트 (-1 = 입은 슈트 · GrayboxHUD가 매 프레임)
        public static string FighterShow;     // v095 우주선 탭에서 보는 함재기 (null = 출격 기체 · GrayboxHUD가 매 프레임)
        private float shipSize = 20f;
        private Mothership ms;
        private MenuFocus shown = MenuFocus.Title, lightsFor = MenuFocus.Title;
        public bool Walking => shown == MenuFocus.Walk && ShipWalk.Active;   // v149 어두운 사이에 옮긴 뒤부터 걸을 수 있음
        private bool walkBlocked;
        private float fade;
        public static float Dim { get; private set; }   // v081 자리 옮김 어둡게 (GrayboxHUD가 화면 위·메뉴 창 아래에 그림)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Focus = MenuFocus.Title; Dim = 0f; WeaponCode = null; SuitPreview = -1; SuitBack = false; FighterShow = null; Inst = null; }

        void Awake() { Inst = this; }

        public void Init(Camera c, Transform station)
        {
            cam = c; center = station; a0 = Random.Range(0f, Mathf.PI * 2f);
            shown = Focus;
            // v081 모함: 정거장을 우물에 품고 · 격납고 캐터펄트 위 HERO01 · 갑판 위 우주복
            Vector3 td = TritonApproach.Inst != null ? TritonApproach.Inst.transform.position - station.position : new Vector3(-0.8f, 0f, 0.6f);
            titleTd = Vector3.ProjectOnPlane(td, Vector3.up);
            titleTd = titleTd.sqrMagnitude > 1e-4f ? titleTd.normalized : Vector3.forward;
            ms = Mothership.AroundStation(station.position, Quaternion.AngleAxis(ShipYaw, Vector3.up) * Vector3.ProjectOnPlane(td, Vector3.up));
            PlaceTriton(ms != null && Focus == MenuFocus.Title);
            if (ms == null) return;
            DeployCinematic.StowPipe(station);   // 우물에 실린 정거장: 채집관(480m)은 접어 둠
            ms.Lights(RoomOf(Focus));
            lightsFor = Focus;
            ShowFighter(Fighters.Selected.Code);   // v095 캐터펄트 왕복대 위 = 고른 함재기 (예전 HERO01 · HERO01은 컷씬용으로 남음)
            // v085 우주복 = 정비창 로봇팔 행거에 걸림 (발이 바닥에서 0.35m 뜸 · 모델 뿌리는 발 0.9m 위) · 에어록(카메라) 쪽을 봄
            var go = new GameObject("MenuSuit");
            go.transform.SetParent(ms.transform, false);
            go.transform.localPosition = Mothership.SuitHang + Vector3.up * 0.9f;
            suitRig = PlayerModel.Build(go.transform, new Vector3(0f, -0.9f, 0f), false);
            if (suitRig == null) Destroy(go);
            else { suit = go.transform; DressSuit((int)Upgrades.Suit); }
            holo = MenuHolo.Create(ms.transform, Mothership.Holo);
            weld = MenuWeld.Create(ms.transform, Mothership.ToolTipL, Mothership.ToolTipR);
            weapon = MenuWeapon.Create(ms.transform, Mothership.WeaponSpot);
            ShipWalk.Create(ms);   // v149
        }

        // ── v084 메인 메뉴 구도: 해왕성을 크게 (화면 아래 2/3) · 모함과 우물 속 정거장은 오른쪽 가운데 · 트리톤은 그 오른쪽 위 ──
        //  정거장에서 트리톤 반대쪽으로 800m 물러나 320m 위 → 정거장 쪽에서 왼쪽으로 14°(배가 오른쪽에) · 10° 더 내려다봄 (해왕성 테두리가 화면 가운데쯤)
        //  v087 모함 대신 정거장만 (모함은 가끔 멀리 지나감) → 정거장 가까이: 125m 물러나 92m 위 (정거장이 해왕성을 배경으로 · 채집관이 해왕성 쪽으로 드리움)
        //  v088 두 배쯤 멀리 (250m 물러나 160m 위 · 6° 덜 내려다봄) → 트리톤이 해왕성 테두리 위 하늘에 또렷이 (오른쪽 24° · 위 14° · 2.4km)
        public const float TitleAz = -40f, TitleDist = 250f, TitleUp = 160f, TitleYaw = -16f, TitlePitch = 2f, TitleFov = 50f;
        private const float TritonX = 24f, TritonY = 14f, TritonDist = 2400f;   // 모함 안 창밖 트리톤: (메뉴 구도 기준) 화면 가운데에서 오른쪽 · 위
        // v138 메인 메뉴 (시안 B): 해왕성이 오른쪽에 둥글게 — 배경 카메라만 해왕성 중심에서 9200m로 물러남 (오른쪽 17° · 아래 16°) · 왼쪽은 빈 우주 (메뉴) · 트리톤은 해왕성 왼쪽 위
        private const float NepDist = 9200f, NepX = 17f, NepY = 16f, TritonX2 = -4f, TritonY2 = 16f;
        private Vector3 titleTd = Vector3.forward;   // 정거장에서 본 트리톤 수평 방향 (처음 자리)

        private void TitleView(float tt, bool sway, out Vector3 tp, out Vector3 look)
        {
            float a = (TitleAz + (sway ? 2.5f * Mathf.Sin(tt * 0.021f) : 0f)) * Mathf.Deg2Rad;
            Vector3 perp = Vector3.Cross(Vector3.up, titleTd);
            Vector3 hd = -titleTd * Mathf.Cos(a) + perp * Mathf.Sin(a);
            Vector3 o = center.position;
            tp = o + hd * TitleDist + Vector3.up * (TitleUp + (sway ? 2.5f * Mathf.Sin(tt * 0.017f) : 0f));
            Vector3 d = Quaternion.AngleAxis(TitleYaw, Vector3.up) * (o - tp).normalized;
            Vector3 h = Vector3.ProjectOnPlane(d, Vector3.up).normalized;
            float p = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) - TitlePitch * Mathf.Deg2Rad;
            look = h * Mathf.Cos(p) + Vector3.up * Mathf.Sin(p);
        }

        // 메뉴 동안 트리톤을 메인 메뉴 구도의 오른쪽 위 하늘에 붙잡아 둠 (TritonApproach.Hold · 출격/복귀하면 GameFlow.Reload가 풂)
        private void PlaceTriton(bool title)
        {
            TritonApproach tri = TritonApproach.Inst;
            if (tri == null || center == null) return;
            TitleView(0f, false, out Vector3 tp, out Vector3 look);
            Quaternion q = Quaternion.LookRotation(look, Vector3.up);
            Vector3 At(float x, float y) => (look + q * Vector3.right * Mathf.Tan(x * Mathf.Deg2Rad) + q * Vector3.up * Mathf.Tan(y * Mathf.Deg2Rad)).normalized;
            PixelRender px = cam != null ? cam.GetComponent<PixelRender>() : null;
            title &= px != null && px.Hybrid;   // 배경을 따로 그릴 때만 (픽셀화를 끄면 예전 구도)
            PixelRender.BackOffset = title ? NeptuneBody.Center - At(NepX, -NepY) * NepDist - tp : Vector3.zero;
            Vector3 at = tp + PixelRender.BackOffset + At(title ? TritonX2 : TritonX, title ? TritonY2 : TritonY) * TritonDist;
            TritonApproach.Hold = true;
            tri.transform.position = at;
            tri.transform.rotation = Quaternion.LookRotation((center.position + PixelRender.BackOffset - at).normalized, tri.Up);   // 밝은 앞면(+z)이 보는 쪽
        }

        // ── v209 게임 모드 선택 화면: 캐터펄트 통로 안쪽에서 열린 함수 해치를 봄 → 레일 끝에 해왕성이 문틀 안에 통째로 (메인메뉴 = 우주 · 저장소 = 모함 밖 · 여기 = 모함 안) ──
        //  해왕성은 배경 카메라만 옮겨 (BackOffset) 해치 가운데 방향 GateNepDist에 둠 · 멀어서 그만큼 배경 카메라의 먼 끝(BackFar)도 늘림 · 트리톤은 등 뒤로
        //  v215 통로 설비(Mothership.SetGateSet)와 갑판 승무원 셋을 붙이고, 눈을 뒤로 물려 왕복대 위 함재기가 아래쪽에 다 보이게 (사용자 12-26: 디테일이 너무 떨어짐)
        public static readonly Vector3 GateCam = new Vector3(-2.6f, -9.4f, 29.7f), GateAim = new Vector3(0f, -11.4f, 125f);   // 눈 (왕복대 위 함재기 꼬리 뒤 위) · 해치 가운데
        public const float GateFov = 50f, GateYaw = -12.5f, GatePitch = 3f, GateNepDist = 44000f;   // 화면 돌림: 통로 끝이 화면 오른쪽 위 3분의 2 자리 (왼쪽 = 목록)
        private bool gate;
        private void SetGate(bool on)
        {
            if (ms == null) return;
            if (on) { ms.SetRail(0.55f + 0.2f * Mathf.Sin(Time.unscaledTime * 1.7f)); PoseCrew(); }   // 레일 불이 천천히 숨 쉼
            if (gate == on) return;
            gate = on;
            ms.SetHatch(on ? 1f : 0f);
            ms.SetGuide(on ? 0.7f : 1f);   // 천장 유도등은 은은하게 (제목 뒤를 지나감)
            ms.SetGateSet(on);
            ShowCrew(on);
            if (!on) { ms.SetRail(0f); PixelRender.BackFar = 0f; PlaceTriton(titleWorld); return; }
            PixelRender px = cam != null ? cam.GetComponent<PixelRender>() : null;
            if (px == null || !px.Hybrid) return;   // 배경을 따로 그리지 않으면 별만 보임
            Vector3 eye = ms.W(GateCam), d = (ms.W(GateAim) - eye).normalized;
            PixelRender.BackOffset = NeptuneBody.Center - (d - ms.transform.up * 0.012f).normalized * GateNepDist - eye;
            PixelRender.BackFar = GateNepDist + 12000f;
            if (TritonApproach.Inst != null) { TritonApproach.Hold = true; TritonApproach.Inst.transform.position = eye + PixelRender.BackOffset - d * 6000f; }
        }

        // v215 갑판 승무원 셋: 왼쪽 걸음판 · 오른쪽 걸음판 · 레일 옆 (모두 통로 끝을 봄 · 고개만 천천히)
        private static readonly Vector4[] CrewAt = { new Vector4(-9.2f, -17.6f, 51.5f, 14f), new Vector4(9.1f, -17.6f, 63f, -20f), new Vector4(6.6f, -19.16f, 58.5f, 205f) };
        private GameObject crewRoot;
        private readonly System.Collections.Generic.List<PlayerModel.Rig> crew = new System.Collections.Generic.List<PlayerModel.Rig>();
        private void ShowCrew(bool on)
        {
            if (on && crewRoot == null)
            {
                crewRoot = new GameObject("GateCrew");
                crewRoot.transform.SetParent(ms.transform, false);
                foreach (Vector4 a in CrewAt)
                {
                    var go = new GameObject("Crew");
                    go.transform.SetParent(crewRoot.transform, false);
                    go.transform.localPosition = new Vector3(a.x, a.y, a.z);
                    go.transform.localRotation = Quaternion.Euler(0f, a.w, 0f);
                    PlayerModel.Rig r = PlayerModel.Build(go.transform, Vector3.zero, false);
                    if (r == null) { Destroy(go); continue; }
                    if (r.OrionBase != null) r.OrionBase.gameObject.SetActive(false);
                    if (r.Arm1 != null) r.Arm1.gameObject.SetActive(false);
                    if (r.ArmL != null) r.ArmL.localRotation = Quaternion.Euler(0f, 0f, 15f);   // 팔을 몸 옆으로 내림
                    if (r.ArmR != null) r.ArmR.localRotation = Quaternion.Euler(0f, 0f, -15f);
                    crew.Add(r);
                }
            }
            if (crewRoot != null) crewRoot.SetActive(on);
        }
        private void PoseCrew()
        {
            float t = Time.unscaledTime;
            for (int i = 0; i < crew.Count; i++)
            {
                PlayerModel.Rig r = crew[i];
                if (r.Helmet != null) r.Helmet.localRotation = Quaternion.Euler(3f * Mathf.Sin(t * 0.31f + i * 2f), 22f * Mathf.Sin(t * 0.23f + i * 1.7f), 0f);
                if (r.Pose != null) r.Pose.localRotation = Quaternion.Euler(0f, 5f * Mathf.Sin(t * 0.17f + i), 0f);
            }
        }

        // v095 캐터펄트 왕복대 위 함재기 (모함 자식 · 바닥이 왕복대에 닿게 · 기수 = 모함 앞)
        private void ShowFighter(string code)
        {
            fighterCode = code;
            walkBlocked = false;   // v149 걷기 지도에서 막을 칸을 다시 잼
            if (ship != null) Destroy(ship.gameObject);
            ship = null;
            FighterDef d = Fighters.Of(code);
            if (ms == null || d == null || !d.Ready) return;
            if (code == Fighters.Hero)
            {
                // v096 HERO01 = 예전처럼 결합 상태로 (HeroShip · 모함 자식은 아님 → 자리는 LateUpdate가 맞춤)
                HeroShip h = HeroShip.Spawn(ms.W(Mothership.HeroSeat), ms.transform.rotation, true);
                if (h != null) ship = h.transform;
                return;
            }
            // v102 게임과 같은 FighterShip (무장창 문 닫힘 · 분사구 빛) · 자리는 PoseFighter
            FighterShip f = FighterShip.Spawn(d, ms.W(Mothership.RailStart + Vector3.up * (ShipModel.Size(d.Model).y * 0.5f + 0.12f)), ms.transform.rotation);
            if (f == null) return;
            f.transform.SetParent(ms.transform, true);
            ship = f.transform;
        }

        // v096 왕복대 위 자세: 우주선 탭에서 마우스로 돌린 만큼 (MenuTurn) · 기울이면 바닥에 박히지 않게 가운데를 올림
        private void PoseFighter()
        {
            Transform mt = ms.transform;
            bool turn = shown == MenuFocus.Ships;
            Vector3 sz = ShipModel.Size(fighterCode == Fighters.Hero ? "HERO01" : Fighters.Of(fighterCode)?.Model ?? fighterCode);
            float lift = fighterCode == Fighters.Hero ? Mothership.HeroLift : sz.y * 0.5f + 0.12f;
            ship.position = ms.W(Mothership.RailStart + Vector3.up * lift);
            ship.rotation = (turn ? MenuTurn.Rot(mt.up) : Quaternion.identity) * mt.rotation;   // v099 세로축으로만
        }

        // v085 화면 돌림 (메뉴 창을 피해 대상을 옮김: + yaw = 대상이 왼쪽으로 · + pitch = 대상이 위로)
        public const float HoloPitch = 17f, HoloYaw = 15f, WeaponYaw = 9f, SuitYaw = 8f;   // v088 성도가 위로 넓어져 홀로그램을 조금 더 위로 (12 → 17)

        // v083 시설 → 모함 안 방 (조명)
        private static Mothership.Room RoomOf(MenuFocus f) =>
            f == MenuFocus.Missions || f == MenuFocus.Intel ? Mothership.Room.Bridge : f == MenuFocus.Modules ? Mothership.Room.Well : f == MenuFocus.Weapons ? Mothership.Room.Armory :
            f == MenuFocus.Suits ? Mothership.Room.Repair : f == MenuFocus.Ships || f == MenuFocus.Gate ? Mothership.Room.Bay : Mothership.Room.Outside;

        private Vector3 Lit => RenderSettings.sun != null ? -RenderSettings.sun.transform.forward : new Vector3(0.7f, 0.45f, -0.5f).normalized;

        // 해 쪽 수평 방향에서 sway도만큼 좌우로 돌린 방향 (+ 높이)
        private Vector3 SunSide(float sway, float up)
        {
            Vector3 h = Vector3.ProjectOnPlane(Lit, Vector3.up);
            if (h.sqrMagnitude < 1e-4f) h = Vector3.forward;
            h = Quaternion.AngleAxis(sway, Vector3.up) * h.normalized;
            return (h + Vector3.up * up).normalized;
        }

        // v079 (모함 모델이 없을 때) 정거장 옆에 띄운 우주복·HERO01
        private void Ensure(MenuFocus f)
        {
            Vector3 c = center.position;
            if (f == MenuFocus.Suits && suit == null)
            {
                var go = new GameObject("MenuSuit");
                go.transform.position = c + SunSide(70f, 0f) * 46f + Vector3.up * 4f;
                go.transform.rotation = Quaternion.LookRotation(-SunSide(70f, 0f), Vector3.up) * Quaternion.Euler(0f, -35f, 0f);
                if (PlayerModel.Build(go.transform, new Vector3(0f, -0.9f, 0f), false) == null) Destroy(go);
                else suit = go.transform;
            }
            if (f == MenuFocus.Ships && ship == null)
            {
                Vector3 at = c + SunSide(-70f, 0f) * 90f + Vector3.up * 8f;
                HeroShip h = HeroShip.Spawn(at, Quaternion.LookRotation(Vector3.Cross(Vector3.up, SunSide(-70f, 0f)), Vector3.up), false);
                if (h != null)
                {
                    ship = h.transform;
                    var b = new Bounds(at, Vector3.zero);
                    foreach (Renderer r in h.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                    shipSize = Mathf.Max(6f, b.size.magnitude);
                }
            }
        }

        // v081 모함 안 자리 (배 기준 m → 세상) · 바라볼 방향 · 화각 · 화면 돌림(메뉴 창을 피해 대상을 옮김)
        private void InShip(MenuFocus f, float tt, out Vector3 tp, out Vector3 look, out float tf, out Quaternion shift)
        {
            shift = Quaternion.identity;
            switch (f)
            {
                case MenuFocus.Missions:
                {
                    // v085 함교 L2 함장석 옆: 홀로 탁자 위 행성 홀로그램 너머 앞창 · 홀로그램은 화면 왼쪽 위 (아래 = 성도 · 오른쪽 = 작전 창)
                    tp = ms.W(Mothership.HoloCam + new Vector3(0.35f * Mathf.Sin(tt * 0.07f), 0.1f * Mathf.Sin(tt * 0.05f), 0f));
                    look = (ms.W(Mothership.HoloLook) - tp).normalized;
                    tf = 56f;
                    shift = Quaternion.Euler(HoloPitch, HoloYaw, 0f);
                    break;
                }
                case MenuFocus.Intel:
                {
                    // v083 함교 L2 함장석 뒤: 조타석·홀로 탁자 너머 앞창 (창 너머 함수·우주) · 고개를 아주 조금 돌림
                    tp = ms.W(Mothership.BridgeCam + new Vector3(0.6f * Mathf.Sin(tt * 0.07f), 0f, 0f));
                    look = (ms.W(Mothership.BridgeLook + new Vector3(3f * Mathf.Sin(tt * 0.11f), 0.6f * Mathf.Sin(tt * 0.08f), 0f)) - tp).normalized;
                    tf = 62f;
                    break;
                }
                case MenuFocus.Modules:
                {
                    // 우물 앞 회랑 위쪽에서 정거장을 내려다봄 (우물 갈빗대·클램프가 테두리)
                    Vector3 eye = new Vector3(-8.25f + 1.2f * Mathf.Sin(tt * 0.09f), 2.8f, 20f);
                    tp = ms.W(eye);
                    look = (ms.W(Mothership.Seat + new Vector3(0f, -2f, 0f)) - tp).normalized;
                    tf = 55f;
                    shift = Quaternion.Euler(2f, 2f, 0f);   // v084 정거장을 가운데쯤 (왼쪽 = 모듈 목록 · 오른쪽 = 정보 창)
                    break;
                }
                case MenuFocus.Weapons:
                {
                    // v085 조병창 진열 탁자: 회전판 위에 눕힌 무기 · 뒤 = 벽 무기 거치대 (오른쪽 = 화기 창)
                    tp = ms.W(Mothership.WeaponCam + new Vector3(0f, 0.08f * Mathf.Sin(tt * 0.07f), 0.3f * Mathf.Sin(tt * 0.05f)));
                    // v087 세운 무기 가운데를 봄 · 무기 크기에 맞춰 화각 (권총·절단기는 당겨 봄)
                    float ext = MenuWeapon.Inst != null ? MenuWeapon.Inst.Extent : 1.2f;
                    Vector3 aim = ms.W(Mothership.WeaponSpot + Vector3.up * (MenuWeapon.Hover + ext * 0.2f));
                    look = (Vector3.Lerp(ms.W(Mothership.WeaponLook), aim, 0.8f) - tp).normalized;
                    tf = Mathf.Clamp(44f * ext / 1.2f, 16f, 44f);
                    shift = Quaternion.Euler(0f, WeaponYaw * tf / 44f, 0f);
                    break;
                }
                case MenuFocus.Suits:
                {
                    // v085 정비창 앞 에어록 쪽에서 로봇팔 행거에 걸린 우주복 (양옆 공구 팔이 용접) · 뒤 = 정비창
                    tp = ms.W(Mothership.SuitCam + new Vector3(0.5f * Mathf.Sin(tt * 0.09f), 0.1f * Mathf.Sin(tt * 0.06f), 0f));
                    look = (ms.W(Mothership.SuitLook) - tp).normalized;
                    tf = 46f;
                    shift = Quaternion.Euler(0f, SuitYaw, 0f);
                    break;
                }
                case MenuFocus.Ships:
                {
                    // v098 함재기가 HERO01(폭 15m)보다 크면 그만큼 물러남 (2배 키운 함재기 = 길이 18~28m)
                    Vector3 fsz = ShipModel.Size(fighterCode == Fighters.Hero ? "HERO01" : Fighters.Of(fighterCode)?.Model ?? "HERO01");
                    float fk = Mathf.Clamp(Mathf.Max(fsz.x, fsz.z) / 15f, 1f, 2f);
                    Vector3 sp = ms.W(Mothership.HeroSeat + new Vector3(1.5f, 0f, 0f));
                    tp = ms.W(Mothership.HeroSeat + new Vector3((-6f + 1.5f * Mathf.Sin(tt * 0.09f)) * Mathf.Min(fk, 1.3f), 1.4f * fk, 14f * fk));
                    look = (sp - tp).normalized;
                    tf = 52f;
                    shift = Quaternion.Euler(0f, 10f, 0f);
                    break;
                }
                case MenuFocus.Gate:   // v209 게임 모드 선택
                {
                    tp = ms.W(GateCam + new Vector3(0.3f * Mathf.Sin(tt * 0.06f), 0.15f * Mathf.Sin(tt * 0.045f), 0f));
                    look = ms.Dir(Vector3.forward);
                    tf = GateFov;
                    shift = Quaternion.Euler(GatePitch, GateYaw + 0.4f * Mathf.Sin(tt * 0.05f), 0f);
                    break;
                }
                case MenuFocus.Walk when ShipWalk.Inst != null:   // v149 걷는 사람 눈
                {
                    tp = ShipWalk.Inst.Eye;
                    look = ShipWalk.Inst.Rot * Vector3.forward;
                    tf = GameSettings.FpFov;
                    placed = false;   // 부드럽게 따라가지 않고 바로
                    break;
                }
                case MenuFocus.Hull:
                case MenuFocus.Slots:
                {
                    // v146 모함 겉모습 (저장소 화면 · 모함 탭): 햇빛 받는 쪽 앞 비스듬히 위에서 · 천천히 좌우로 · 모함 탭은 마우스로 돌려 봄
                    bool tab = f == MenuFocus.Hull;
                    float side = Vector3.Dot(Lit, ms.transform.right) >= 0f ? 1f : -1f, el = (8f + 1.5f * Mathf.Sin(tt * 0.043f)) * Mathf.Deg2Rad;
                    float az = side * (34f + 6f * Mathf.Sin(tt * 0.05f)) + (tab ? MenuTurn.Yaw : 0f);
                    Vector3 d = Quaternion.Euler(0f, az, 0f) * Vector3.forward * Mathf.Cos(el) + Vector3.up * Mathf.Sin(el);
                    tp = ms.W(d * (tab ? 330f : 320f));
                    look = (ms.W(new Vector3(0f, -2f, 0f)) - tp).normalized;
                    tf = 42f;
                    shift = Quaternion.Euler(0f, tab ? 5f : -11f, 0f);   // 저장소 = 배를 오른쪽에 (왼쪽 = 목록) · 모함 탭 = 가운데 (오른쪽 = 창)
                    break;
                }
                default:
                {
                    // v084 메인 메뉴: 해왕성을 크게 · 정거장은 오른쪽 가운데 · 트리톤은 그 오른쪽 위 (왼쪽은 메뉴) · v087 모함 대신 정거장만
                    TitleView(tt, true, out tp, out look);
                    tf = TitleFov;
                    break;
                }
            }
        }

        void LateUpdate()
        {
            if (!GameFlow.InMenu) { Dim = 0f; Destroy(this); return; }
            if (cam == null || center == null) return;
            float tt = Time.unscaledTime;
            float dtu = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            // v087 출격: 검정으로 덮은 뒤 새 판
            if (GameFlow.PendingDeploy != null)
            {
                GameFlow.Cover = Mathf.MoveTowards(GameFlow.Cover, 1f, dtu / DeployFade);
                if (GameFlow.Cover >= 1f) { GameFlow.CommitDeploy(); return; }
            }
            else if (GameFlow.Cover > 0f) GameFlow.Cover = Mathf.MoveTowards(GameFlow.Cover, 0f, dtu / CoverIn);
            if (snapNext) { snapNext = false; fade = 0f; if (Focus != shown) { shown = Focus; placed = false; } }   // 앞 화면 그림 아래에서 바로 옮김
            // v081 모함 안에선 자리를 옮길 때 어두워졌다 밝아짐 (어두운 사이에 옮김)
            if (Focus != shown)
            {
                if (ms == null || !placed) shown = Focus;
                else
                {
                    fade = Mathf.MoveTowards(fade, 1f, dtu / FadeOut);
                    if (fade >= 1f) { shown = Focus; placed = false; }
                }
            }
            else fade = Mathf.MoveTowards(fade, 0f, dtu / FadeIn);
            bool walk = shown == MenuFocus.Walk && ShipWalk.Inst != null;
            Dim = walk ? Mathf.Max(fade, ShipWalk.Inst.Dim) : fade;
            if (ms != null)
            {
                bool g = shown == MenuFocus.Gate;
                if (!g) SetGate(false);   // 배경 자리를 돌려놓은 뒤에 메인메뉴 배경을 켬
                SetTitleWorld(shown == MenuFocus.Title);
                if (g) SetGate(true);
            }
            if (ms != null && lightsFor != shown) { lightsFor = shown; ms.Lights(walk ? ShipWalk.Room : RoomOf(shown)); }   // v083 어두운 사이에 방 조명을 바꿈
            if (walk) ms.LightsTo(ShipWalk.Room, dtu);   // v149 지금 있는 방 불만
            MenuTurn.Tick();   // v099 화기·우주선 탭 마우스 끌기
            string fwant = shown == MenuFocus.Ships && !string.IsNullOrEmpty(FighterShow) ? FighterShow : Fighters.Selected.Code;
            if (ms != null && fwant != fighterCode) ShowFighter(fwant);   // v095 우주선 탭에서 고르면 바로 바뀜
            if (ms != null && ship != null) PoseFighter();
            if (walk && !walkBlocked && ship != null) { walkBlocked = true; ShipWalk.Inst.BlockShip(ship); }
            // v085 보는 방의 연출만 켬
            if (holo != null) holo.gameObject.SetActive(shown == MenuFocus.Missions || walk && ShipWalk.Room == Mothership.Room.Bridge);
            if (weld != null) weld.gameObject.SetActive(shown == MenuFocus.Suits || walk && ShipWalk.Room == Mothership.Room.Repair);
            int suitWant = shown == MenuFocus.Suits && SuitPreview >= 0 ? SuitPreview : (int)Upgrades.Suit;
            if (suit != null)   // v187 마우스로 돌림 · 배낭을 고를 땐 등이 보이게
            {
                suitYaw = Mathf.LerpAngle(suitYaw, shown == MenuFocus.Suits ? (SuitBack ? 150f : 0f) + MenuTurn.Yaw : 0f, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 6f));
                suit.localRotation = Quaternion.Euler(0f, suitYaw, 0f);
            }
            int paintWant = shown == MenuFocus.Suits && PaintPeek >= 0 ? PaintPeek : Paints.Worn;   // v195 도장
            if (suitRig != null && suitRig.Paint != paintWant) PlayerModel.ApplyPaint(suitRig, paintWant);
            if (suitRig != null && gearWorn != SuitParts.Gear) { gearWorn = SuitParts.Gear; PlayerModel.ApplyGear(suitRig, gearWorn); }
            if (suitRig != null && suitWorn != suitWant) DressSuit(suitWant);   // v088 우주복에서 바꿔 입음 · v092 잠긴 슈트 미리 보기
            if (weapon != null)
            {
                bool gun = shown == MenuFocus.Weapons || walk && ShipWalk.Room == Mothership.Room.Armory;
                weapon.gameObject.SetActive(gun);
                if (gun) weapon.Show(string.IsNullOrEmpty(WeaponCode) ? WeaponDefs.All[Loadout.Pick(0)].Code : WeaponCode);
            }
            Vector3 c = center.position;
            Vector3 tp, look;
            float tf = 50f;
            Quaternion shift = Quaternion.identity;
            if (ms != null) InShip(shown, tt, out tp, out look, out tf, out shift);
            else
            {
                Ensure(shown);
                switch (shown)
                {
                    case MenuFocus.Missions:
                    {
                        // 정거장 어깨 너머로 트리톤 · 아래에 해왕성
                        Vector3 td = TritonApproach.Inst != null ? (TritonApproach.Inst.transform.position - c).normalized : new Vector3(0.6f, -0.25f, 0.75f).normalized;
                        Vector3 sideV = Vector3.Cross(Vector3.up, td).normalized;
                        tp = c - td * 75f + Vector3.up * 22f + sideV * (18f + 6f * Mathf.Sin(tt * 0.1f));
                        look = (c + td * 600f - tp).normalized;
                        tf = 42f;
                        shift = Quaternion.Euler(0f, -8f, 0f);
                        break;
                    }
                    case MenuFocus.Modules:
                        tp = c + SunSide(35f * Mathf.Sin(tt * 0.08f), 0.35f) * 48f;
                        look = (c - tp).normalized;
                        shift = Quaternion.Euler(3f, 12f, 0f);   // 정거장을 왼쪽 가운데로 (오른쪽은 창)
                        break;
                    case MenuFocus.Weapons:
                        tp = c + SunSide(-30f + 25f * Mathf.Sin(tt * 0.07f), 0.6f) * 95f;
                        look = (c - tp).normalized;
                        tf = 45f;
                        shift = Quaternion.Euler(2f, 16f, 0f);
                        break;
                    case MenuFocus.Suits when suit != null:
                    {
                        Vector3 sp = suit.position + Vector3.up * 0.2f;
                        tp = sp + SunSide(70f + 25f * Mathf.Sin(tt * 0.12f), 0.15f) * 3.6f;
                        look = (sp - tp).normalized;
                        tf = 40f;
                        shift = Quaternion.Euler(0f, 9f, 0f);
                        break;
                    }
                    case MenuFocus.Ships when ship != null:
                    {
                        Vector3 sp = ship.position;
                        tp = sp + SunSide(-70f + 30f * Mathf.Sin(tt * 0.09f), 0.3f) * shipSize * 1.25f;
                        look = (sp - tp).normalized;
                        tf = 45f;
                        shift = Quaternion.Euler(0f, 10f, 0f);
                        break;
                    }
                    default:
                    {
                        float a = a0 + tt * 0.03f;
                        tp = c + new Vector3(Mathf.Sin(a), 0.38f, Mathf.Cos(a)).normalized * 62f;
                        look = (c - tp).normalized;
                        // 정거장이 화면 오른쪽에 오게 (왼쪽은 메뉴) · 해왕성이 아래에 걸리게 조금 내려다봄
                        shift = Quaternion.Euler(4f, -14f, 0f);
                        break;
                    }
                }
            }
            Vector3 upV = ms != null ? ms.transform.up : Vector3.up;
            Quaternion tr = Quaternion.LookRotation(look, upV) * shift;
            if (!placed) { pos = tp; rot = tr; fov = tf; placed = true; }
            float kf = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 2.5f);   // 바뀔 때 부드럽게 (약 1초)
            pos = Vector3.Lerp(pos, tp, kf);
            rot = Quaternion.Slerp(rot, tr, kf);
            fov = Mathf.Lerp(fov, tf, kf);
            cam.transform.SetPositionAndRotation(pos, rot);
            cam.fieldOfView = fov;
        }

        void OnDestroy() { Dim = 0f; PixelRender.BackOffset = Vector3.zero; PixelRender.BackFar = 0f; TritonApproach.Hold = false; if (Inst == this) Inst = null; }

        // v088 정비창 우주복 = 고른 슈트 · OR-10N(스캐너 팔)은 숨김
        private void DressSuit(int kind)
        {
            suitWorn = kind;
            PlayerModel.ApplySuit(suitRig, Upgrades.ModelOf((SuitKind)kind));   // v092 기본형 = 처음 모델
            if (suitRig.OrionBase != null) suitRig.OrionBase.gameObject.SetActive(false);
            if (suitRig.Arm1 != null) suitRig.Arm1.gameObject.SetActive(false);
        }

        // v087 메인 메뉴 배경 = 정거장만 (모함은 숨김 · 채집관 펼침 · 가끔 모함·적·별똥별·우주복이 지나감) · 모함 화면 = 우물에 실린 정거장
        private void SetTitleWorld(bool on)
        {
            if (titleWorld == on && ambience != null) return;
            titleWorld = on;
            PlaceTriton(on);   // v138
            if (ms != null) ms.gameObject.SetActive(!on);
            if (ship != null) ship.gameObject.SetActive(!on);
            DeployCinematic.SetPipe(center, on ? 1f : 0f);
            if (ambience == null) { ambience = gameObject.AddComponent<MenuAmbience>(); ambience.Init(cam); }
            ambience.enabled = on;
        }
    }

    // v087 화면 전환 덮개: GameFlow.Cover만큼 검정을 맨 위에 (다른 OnGUI보다 위 · 클릭은 막지 않음)
    // v146 Swap: 지금 화면을 찍어 맨 위에 덮고, 아래에서 화면을 바꾼 뒤 0.5초 동안 녹아 사라지게 (메뉴끼리)
    public class ScreenCover : MonoBehaviour
    {
        public const float SwapTime = 0.5f;
        private static ScreenCover inst;
        private Texture2D shot;
        private float a;
        private bool swapping;
        public static bool Swapping => inst != null && inst.swapping;

        void Awake() { inst = this; }
        void OnDestroy() { if (inst == this) inst = null; if (shot != null) Destroy(shot); }

        public static void Swap(System.Action act)
        {
            if (inst == null || !inst.isActiveAndEnabled) { act(); MenuCamera.Inst?.Snap(); return; }
            if (!inst.swapping) inst.StartCoroutine(inst.Run(act));
        }

        private System.Collections.IEnumerator Run(System.Action act)
        {
            swapping = true;
            yield return new WaitForEndOfFrame();
            int w = Screen.width, h = Screen.height;
            if (shot == null || shot.width != w || shot.height != h)
            {
                if (shot != null) Destroy(shot);
                shot = new Texture2D(w, h, TextureFormat.RGB24, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            }
            shot.ReadPixels(new Rect(0f, 0f, w, h), 0, 0, false);
            shot.Apply(false);
            a = 1f;
            swapping = false;
            act();
            if (MenuCamera.Inst != null) MenuCamera.Inst.Snap();
        }

        void Update()
        {
            if (a > 0f) a = Mathf.MoveTowards(a, 0f, Mathf.Min(Time.unscaledDeltaTime, 0.04f) / SwapTime);
            GameFlow.LeaveTick(Mathf.Min(Time.unscaledDeltaTime, 0.05f));   // v153
            Save.Pump();   // v190 모아 둔 저장을 파일로
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            var full = new Rect(0f, 0f, Screen.width, Screen.height);
            Color oc = GUI.color;
            if (a > 0.001f && shot != null)
            {
                GUI.depth = -1000;
                GUI.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, a));
                GUI.DrawTexture(full, shot, ScaleMode.StretchToFill, true);
            }
            if (GameFlow.Cover > 0.001f)
            {
                GUI.depth = -1000;
                GUI.color = new Color(0f, 0f, 0f, GameFlow.Cover);
                GUI.DrawTexture(full, Texture2D.whiteTexture);
            }
            GUI.color = oc;
        }
    }
}
