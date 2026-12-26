using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ProjectN
{
    // 그레이박스 HUD (IMGUI)
    //  1인칭 = 전투: 무기별 조준점(연두, 표적이 사거리 안이면 주황, 퍼짐만큼 벌어짐)·명중 표시, 위협 괄호, 왼쪽 아래 코어·궤도만,
    //         정거장이 맞으면 화면 테두리가 붉게
    //  두 시점 공통 (v024): 왼쪽 위 레이더 · 오른쪽 위 정거장 실루엣 · 왼쪽 아래 상태창 위에 버틴 시간·접근 수·픽셀화
    //  전술 뷰 = 운영: 실루엣을 끌어 돌리고 눌러 선택, 오른쪽 선택 창(실루엣 아래, 건설·업그레이드 갈래·전원·해체),
    //         왼쪽 아래 코어·동력·궤도·He-3, 플레이어·선택 괄호, 수리 안내
    //  Esc = 일시정지 메뉴 (Project_D 색 #3A3A3A · #C6E7A7 · #EDEDE6): 도움말 · 요격 모듈 트리 · 방어 모듈 트리 · 계속 · 다시 시작
    //  v055 다시 나눔: 탑승(운용) = 아래 콘솔 (GrayboxHUD.Console.cs) · 선외 활동 1·3인칭 = 헬멧 HUD·락온 (GrayboxHUD.Eva.cs, 바이저 Visor.cs) · 사수 HUD
    //       위 설명의 '전술 뷰'는 지금의 탑승, 오른쪽 선택 창·오른쪽 위 실루엣은 콘솔로 옮김
    //  모듈 이름·체력 바는 월드에 띄우지 않음 → 다친 정도는 모듈 색과 연출로 (StationSection)
    public partial class GrayboxHUD : MonoBehaviour   // v043 1인칭 바이저는 GrayboxHUD.Visor.cs
    {
        public static bool PointerOverUi { get; private set; }   // 창·도식 위 → 월드 클릭 막음
        private static bool paused;
        public static bool Modal { get; private set; }   // v153 고르기·결과 화면 (입력은 화면 몫)
        public static bool Paused { get => paused || Modal || Cine.Active || GameFlow.InMenu; private set => paused = value; }   // Esc 메뉴 (시간 멈춤) · v070 시네마틱 동안도 (입력 막음) · v078 메인 메뉴·모함 동안도
        public static bool Frozen => Paused && !Net.Shared;   // v169 세계도 멈춤 (멀티에선 메뉴를 열어도 세계는 계속 → 입력을 막을 땐 Paused, 세계를 멈출 땐 Frozen)
        public static bool TestOpen { get; private set; }        // v025 시험 창 (F1): 열려 있으면 1인칭에서도 커서가 풀림
        private bool testNear = true;
        private Rect testRect;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { PointerOverUi = false; Paused = false; Modal = false; }

        private Camera cam;
        private PixelRender pixel;
        private OrbitCamera orbit;
        private TetherPlayer player;
        private Station station;
        private DebrisSpawner spawner;
        private Companion companion;

        private float startTime, deadTime = -1f;
        private bool hauled;   // v079 이번 판 He-3를 모함으로 보냈는지 (한 번만)
        private int haulGain;
        private bool choiceUnlocked;   // v066
        private int menuTab;              // v057 0 조작키 · 1 게임 방법 · 2 정보 분석 · 3 설정
        private ModuleSlot hoverSlot;      // 모듈 목록에서 마우스를 올린 자리 (화면에서 짚어 줌)
        private ModuleSlot worldHover;     // v056 탑승 화면에서 마우스를 올린 자리
        private float seenKill, seenPart;  // v052 격추·부위 파괴 알림을 대기열에 넣은 시각
        private GUIStyle label, small, tiny, title, big, center, wrap, fine, fineWrap;
        private static Texture2D disc;
        private float uL, uS, uT, uB, uC;   // 배치 단위 (예전 글씨 크기)
        private int uF;                     // 모든 글씨 크기 (v016 통일)
        private StationWire wire;           // 오른쪽 위 정거장 실루엣 (v024 두 시점 모두)
        private bool wireDrag;
        private float wireMoved;

        private static readonly Color Threat = new Color(1f, 0.36f, 0.3f);
        // v138 색 규칙 (사용자: 메뉴부터 인게임까지 촌스러움 → 시안 B): 상아 = 글·선·고른 표시 · 주황(Act) = 누를 수 있는 것·고른 모듈 · 빨강 = 적과 위험 · 회청 = 이름표
        //  · 세상 표시만: 적 탄 = 노랑 X · 데브리 = 옅은 회청 · 트리톤 덩어리 = 호박색 (늘 많은 것은 가라앉힘 · v127)
        private static readonly Color ChunkCol = new Color(1f, 0.74f, 0.3f);
        private static readonly Color DebrisCol = new Color(0.7f, 0.78f, 0.84f, 0.6f);
        private static readonly Color EnemyCol = new Color(1f, 0.36f, 0.3f);
        private static readonly Color ShotCol = new Color(1f, 0.86f, 0.25f);
        private static readonly Color WeakCol = new Color(1f, 0.9f, 0.3f);      // 약점 명중
        private static readonly Color Good = new Color(0.945f, 0.933f, 0.886f);
        private static readonly Color SelectCol = new Color(0.945f, 0.933f, 0.886f);
        private static readonly Color SelectBoxCol = new Color32(0xFF, 0x7A, 0x2F, 0xFF);   // v138 고른 것 = 주황 (3D 선택 테두리 SelectOutline과 같은 색)
        private static readonly Color OffCol = new Color(0.40f, 0.47f, 0.60f);
        private static readonly Color Dim = new Color(1f, 1f, 1f, 0.6f);
        private static readonly Color UpCol = new Color(1f, 0.62f, 0.36f);
        // 메뉴 색 (v138 연두 → 상아 · 회색 바탕 → 짙은 남색)
        private static readonly Color MenuBg = new Color32(0x0C, 0x12, 0x22, 0xF2);
        private static readonly Color Accent = new Color32(0xF1, 0xEE, 0xE2, 0xFF);
        private static readonly Color MenuText = new Color32(0xE4, 0xE2, 0xD8, 0xFF);
        private static readonly Color BtnBg = new Color(0.07f, 0.095f, 0.16f, 0.94f);
        private static readonly Color OnBg = new Color(0.22f, 0.13f, 0.09f, 0.96f);   // 고른 버튼 바탕 (주황 기운)

        // v040: GUILayout·GUI.Window를 안 쓰므로 레이아웃 단계를 건너뜀 → OnGUI가 프레임마다 한 번 덜 돎 (그리기·문자열 만들기 절반 가까이)
        void Awake() { useGUILayout = false; }

        public void Init(Camera c, PixelRender p, OrbitCamera o, TetherPlayer pl, Station st, DebrisSpawner sp, Companion comp)
        {
            cam = c; pixel = p; orbit = o; player = pl; station = st; spawner = sp; companion = comp;
            startTime = Time.time;
            Modal = false;
            Alerts.Clear();
            seenKill = seenPart = Time.time;
            wire = new GameObject("StationWire").AddComponent<StationWire>();
            wire.Init(st);
            preview = new GameObject("ModulePreview").AddComponent<ModulePreview>();   // v055 콘솔 모듈 미리보기
            portrait = new GameObject("CommsPortrait").AddComponent<CommsPortrait>();  // v057 OR-10N 교신 초상화
            Comms.Clear();
            Advisor.Clear();
            TechIcons.Ensure();   // v019: 테크 트리 상자에 실제 장치 모습
            gameObject.AddComponent<ScreenCover>();   // v087 화면 전환 검은 덮개
            // v078 메인 메뉴·모함: 시간을 멈춘 채 정거장을 배경으로 (출격하면 씬을 새로 불러 시작)
            if (GameFlow.InMenu)
            {
                GameClock.Set(0f);
                OrbitCamera.SetLock(false);
                if (st != null) gameObject.AddComponent<MenuCamera>().Init(c, st.transform);
            }
            // v081 출격으로 연 판: 첫머리에 출격 연출 (모함에서 고른 방식 · 생략이면 바로 게임)
            else if (GameFlow.TakeIntro() && st != null) DeployCinematic.Play(st, DeployCinematic.Chosen, null);
        }

        private float Survived => (deadTime >= 0f ? deadTime : Time.time) - startTime;

        void Update()
        {
            if (GameFlow.InMenu) { MenuUpdate(); return; }   // v078 메인 메뉴·모함 (GrayboxHUD.Menu.cs)
            if (GameFlow.Cover > 0f && !DeployCinematic.Active && !GameFlow.Leaving) GameFlow.Cover = Mathf.MoveTowards(GameFlow.Cover, 0f, Time.unscaledDeltaTime / 0.5f);   // v087 출격 덮개 (연출 생략이면 여기서 걷힘)
            TeamSend();   // v174
            if (Cine.Active) return;   // v070 시네마틱 동안 Esc·시험 키 막음 (Esc·스페이스 = 건너뛰기는 RocheCinematic) · v081 출격 연출도
            // v153 끝(연출 → 결과) · 스테이지 클리어(연출 → 고르기) — GrayboxHUD.Result.cs
            if (station != null && station.Dead) { Comms.Tick(); EndUpdate(); return; }
            ChoiceDone();   // v185
            if (spawner != null && spawner.AwaitChoice && !paused) { Comms.Tick(); ChoiceUpdate(); return; }
            FleetTick();
            if (!Paused) Save.Tick(Time.unscaledDeltaTime);   // v146 저장소 플레이 시간
            if (!Paused) Advisor.Tick(station, spawner);   // v134 지금 할 일
            OrionDuty.Tick(station, player);   // v163
            TeamTick();   // v170
            SingleAssist.Tick(orbit, station, Paused);   // v109 전술 감속 (전술 뷰 동안 · 싱글만 · v132 75%)
            bool boarded = orbit != null && orbit.Boarded;
            if (wire != null) wire.Show(!Paused && station != null && orbit != null);   // v142 선외 활동·사수석·조종에서도 (왼쪽 아래 실루엣)
            if (preview != null && (!boarded || Paused)) preview.Show(null);
            // 시험용: F2 = He-3 +500
            if (!Paused && station != null && !station.Dead && GB.Pressed(Key.F2))
            {
                station.AddHe3(500f);
                Toast("시험: He-3 +500");
            }
            // 시험 창: F1 (유닛·데브리 골라 소환)
            if (!Paused && GB.Pressed(Key.F1))
            {
                TestOpen = !TestOpen;
                if (TestOpen) OrbitCamera.SetLock(false);
                else if (orbit != null && !orbit.Boarded) OrbitCamera.SetLock(true);
            }
            // 시험용: F3 = 다음 이벤트를 5초 뒤로, F4 = 적 하나씩 차례로 (EN01×3 → EN02 → … → EN05)
            if (!Paused && station != null && !station.Dead && spawner != null)
            {
                if (GB.Pressed(Key.F3)) { spawner.TestNextEvent(); Toast("시험: 5초 뒤 " + spawner.EventLabel); }
                if (GB.Pressed(Key.F4)) Toast("시험: " + spawner.TestSpawn() + " 출현");
                if (GB.Pressed(Key.F8)) Toast(spawner.TestInfinite() ? "시험: 무한 모드 시작 (로슈 한계 연출)" : "이미 무한 모드");   // v068
                if (GB.Pressed(Key.F9))
                {
                    // v081 출격 연출 다시 보기 (모함에서 고른 방식 · Shift = 다른 방식)
                    DeployCinematic.Kind dk = DeployCinematic.Chosen == DeployCinematic.Kind.Release ? DeployCinematic.Kind.Release : DeployCinematic.Kind.Launch;
                    if (GB.Held(Key.LeftShift) || GB.Held(Key.RightShift)) dk = dk == DeployCinematic.Kind.Launch ? DeployCinematic.Kind.Release : DeployCinematic.Kind.Launch;
                    DeployCinematic.Play(station, dk, null);
                }
            }
            if (GB.Pressed(Key.Escape))
            {
                if (Paused) SetPaused(false);
                else if (Support.Open) Support.Close();   // v147 모함 지원 목록
                else if (TetherPlayer.PanelOpen) TetherPlayer.ClosePanels();   // v069 무기고·원격 건설 창 먼저 닫음
                else if (orbit != null && orbit.Gunner) player.ExitTurret();   // v055 사수석에서 나감 · v057 포탑 옆 선외 활동으로
                else if (orbit != null && orbit.Boarded && CmdPageOpen) CmdPageBack();   // v057 강화 창 → 사령부 명령
                else if (orbit != null && orbit.Boarded && player != null && player.Selected != null) player.Selected = null;
                else if (orbit != null && orbit.Boarded && player != null && player.SelectedTarget != null) player.SelectedTarget = null;   // v057
                else SetPaused(true);
            }
            Comms.Tick();   // v057 OR-10N 교신 차례
            // v052 격추·부위 파괴·1인칭 잠금 → 알림 대기열
            if (Enemy.LastKillTime > seenKill) { seenKill = Enemy.LastKillTime; Alerts.Push(Enemy.LastKillText, Color.white, 1.8f); }
            if (Enemy.LastPartTime > seenPart) { seenPart = Enemy.LastPartTime; Alerts.Push(Enemy.LastPartText, WeakCol, 2.5f); }
            if (orbit != null && orbit.EvaLocked && orbit.Boarded) Alerts.Push("슈트 정비 중 · 잠시 선외 활동 불가", Threat, 0.3f);
            // v056 탑승: 월드에서 마우스를 올린 자리 (틀이 없는 사령부 윗면도 괄호로 보임)
            worldHover = null;
            if (boarded && !Paused && !PointerOverUi && cam != null && UnityEngine.InputSystem.Mouse.current != null)
            {
                Vector2 mp = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
                Ray ray = cam.ViewportPointToRay(new Vector3(mp.x / Screen.width, mp.y / Screen.height, 0f));
                if (Physics.Raycast(ray, out RaycastHit hh, 600f, GB.StationMask, QueryTriggerInteraction.Collide)) worldHover = hh.collider.GetComponentInParent<ModuleSlot>();
            }
            if (orbit != null && player != null && station != null)
            {
                UpdateLock();   // v055 선외 활동 락온
                if (!Paused && !TestOpen && boarded && !station.Dead && !orbit.Switching) ConsoleHotkeys();   // v055 명령판 단축키
            }
        }

        private void Toast(string s) => Alerts.Push(s, UpCol, 1.6f);   // v052 알림 대기열로

        void OnDestroy()
        {
            Save.WriteTime();   // v146
            TeamEnd();
            TypeOff();
            SingleAssist.Release();   // v109 전술 감속 풀기 (물리 간격 되돌림)
            if (!Paused) return;
            Paused = false;
            Modal = false;
            GameClock.Set(1f);
        }

        private void SetPaused(bool on)
        {
            if (on && !Paused) Sfx.Play("ui.open");   // v052
            Paused = on;
            GameClock.Set(on ? 0f : 1f);
            if (on) OrbitCamera.SetLock(false);
            else if (orbit != null && !orbit.Boarded) OrbitCamera.SetLock(true);
        }

        void OnGUI()
        {
            if (Event.current.type == EventType.Repaint && pixel != null && pixel.Output != null)
            {
                // 배경 먼저, 그 위에 정거장 화면(투명 바탕)을 겹침 · v089 PS1 색감(채널 32단계 + 디더)까지 한 번에
                Rect full = new Rect(0f, 0f, Screen.width, Screen.height);
                // v127 판 중엔 배경을 누름 (설정 '전투 중 배경 밝기') · 메뉴·시네마틱은 그대로
                bool play = !GameFlow.InMenu && !Cine.Active && station != null && !station.Dead;
                PixelRender.BackDim = play && GameSettings.BackDim > 0 ? new Vector2(GameSettings.BackDimMul, 0.7f) : Vector2.one;
                pixel.Draw(full);
                // v081 모함 안 자리를 옮길 때 잠깐 어둡게 (메뉴 창 아래)
                if (GameFlow.InMenu && MenuCamera.Dim > 0.001f)
                {
                    Color oc = GUI.color;
                    GUI.color = new Color(0f, 0f, 0f, MenuCamera.Dim);
                    GUI.DrawTexture(full, Texture2D.whiteTexture);
                    GUI.color = oc;
                }
            }
            if (cam == null || player == null || station == null) { PointerOverUi = false; return; }
            if (Cine.Active) { PointerOverUi = false; return; }   // v070 시네마틱: 게임 화면만 (띠·페이드는 RocheCinematic · v081 DeployCinematic)
            EnsureStyles();
            HoverSound();
            float k = Screen.height / 1080f;
            // v016: 글씨 크기 통일 — 모든 글씨를 한 크기(uF, 도트 글꼴이라 12의 배수)로. 칸·줄 배치는 예전 크기 단위(uL·uS·uB…)를 그대로 써서 유지
            uL = UIFont.Px(20 * k); uS = UIFont.Px(14 * k); uT = UIFont.Px(10 * k); uB = UIFont.Px(34 * k); uC = UIFont.Px(22 * k);
            uF = UIFont.Px(14 * k);
            label.fontSize = small.fontSize = wrap.fontSize = tiny.fontSize = title.fontSize = big.fontSize = center.fontSize = uF;
            foreach (GUIStyle st in new[] { label, small, wrap, tiny, center }) UIFont.Fit(st, 15f * k);   // v133 작은 글씨 12 → 15
            if (fine == null) { fine = new GUIStyle(label); fineWrap = new GUIStyle(label) { wordWrap = true }; }
            fine.font = fineWrap.font = UIFont.Regular;   // 자리가 모자랄 때만 쓰는 12
            fine.fontSize = fineWrap.fontSize = uF;
            if (small.fontSize <= uF)   // v142 1440p·720p: 12의 배수가 본문(20·10)보다 커서 '자리가 모자랄 때' 글이 오히려 커졌음 → Galmuri7
            {
                fine.font = fineWrap.font = UIFont.G7;
                fine.fontSize = fineWrap.fontSize = 8 * Mathf.Max(1, Mathf.RoundToInt(1.5f * k));
            }
            if (huge == null) huge = new GUIStyle(title);
            huge.fontSize = uF * 2;   // v055 He-3·탄수
            StageStyles(k);   // v133
            PxStyles();       // v138
            FieldFonts();     // v142
            uiRects.Clear();

            if (GameFlow.InMenu) { PointerOverUi = true; DrawFlowMenu(k); return; }   // v078 메인 메뉴·모함: 멈춘 정거장을 배경으로 메뉴만
            if (station.Dead) { PointerOverUi = true; if (endStarted) DrawResult(); return; }   // v153
            if (choiceAt >= 0f) { PointerOverUi = true; DrawStageClear(); return; }
            DrawReentry(k);   // v030 대기권 진입: 민트 화면 · 경고 (0% = 추락 연출 EndCinematic.Fall)
            DrawSwitchVignette();   // v044 부드러운 시점 전환 비네팅
            if (Paused) { PointerOverUi = true; DrawPause(k); return; }   // 메뉴만 (밑의 버튼이 클릭을 먼저 가져가지 않게)

            if (orbit.FirstPerson) DrawVisor(k);   // v043 헬멧 바이저 테두리 (다른 HUD 아래)
            DrawThreats(k);
            DrawSupportMark();   // v147 궤도 포격 지점
            DrawSalvage();   // v189 난파선 · 화물
            DrawFoeMarks();   // v177 표식 · 모함 함포 표적
            if (orbit.Eva) DrawLock(k);   // v055 락온
            FlushLabels();   // v142 이름표 (겹치면 앞 순서만)
            DrawElite(k);
            if (orbit.Boarded)
            {
                // v055 탑승: 레이더 왼쪽 위 · 자원 오른쪽 위 · 아래 콘솔 (실루엣·미리보기·정보·명령판) · 코어·궤도는 실루엣 위
                ScrimTop(0.62f);
                DrawRadar(k);
                DrawOverviewMarks(k);
                DrawAdviceMark(k);   // v134
                DrawOrionBoard(k);   // v065 OR-10N 링크: 전술 표지 · 적 진로
                DrawConsole(k);
                DrawResources(k);
                DrawLinkBanner(k);   // v109 지휘 링크
                if (cmdPage == 2 && !station.Dead) DrawOrionPage(k);   // v134
            }
            else if (orbit.Gunner)
            {
                // v057 사수석도 선외 활동처럼: 레이더 · 정보 · 정거장 칸 · 무장 칸 · 자원
                ScrimTop(0.5f); ScrimBottom(74f, 0.8f);   // v142
                DrawRadar(k);
                DrawStationHit(k);
                DrawGunner(k);
                DrawFieldStation();
                DrawResources(k);
            }
            else if (orbit.Piloting)
            {
                // v061 주인공 기체 조종: 청록 비행 HUD · 왼쪽 아래 기체 상태 · 오른쪽 아래 무장
                ScrimTop(0.5f); ScrimBottom(74f, 0.8f);   // v142
                DrawRadar(k);
                DrawStationHit(k);
                DrawHero(k);
                DrawResources(k);
            }
            else
            {
                // v055 선외 활동 (1인칭·3인칭): 헬멧 HUD
                ScrimTop(0.5f); ScrimBottom(74f, 0.8f);   // v142
                DrawRadar(k);
                DrawStationHit(k);
                DrawSuitHit(k);
                DrawFieldVisor(k);   // v043 바이저에 비친 정보 (나침반 · 슈트·탄 호)
                DrawCrosshair(k);
                DrawOrionEva(k);   // v065 OR-10N 광학: 조준 보정 표적
                DrawFieldStation();
                DrawFieldWeapon();   // v142 두 칸
                DrawResources(k);
                if (!TetherPlayer.PanelOpen) DrawInteract(k);   // v057 F 탑승 (유인 포탑)
            }
            bool panel = orbit.Eva && TetherPlayer.PanelOpen;   // v142 무기고·원격 건설 창이 열려 있으면 교신은 가림
            DrawMates(k);   // v170 동료 이름표 · 신호
            FlushLabels();
            if (!panel && cmdPage != 2 && TeamRows > 0f) DrawTeam(10f + 10f * VisorInset, 6f + 8f * VisorInset + RingN + 21f);
            if (!panel && cmdPage != 2) DrawDuty(10f + 10f * VisorInset, 6f + 8f * VisorInset + RingN + 5f);   // v163 [O] OR-10N 담당
            if (!panel) DrawComms(k);   // v057 OR-10N 교신 (예전 아래 자막)
            DrawAlerts(k);
            if (panel) DrawInteract(k);
            testRect = TestOpen ? DrawTest(k) : Rect.zero;
            Vector2 mg = MouseGui();
            bool over = testRect.Contains(mg);
            if (orbit.Boarded) foreach (Rect ur in uiRects) if (ur.Contains(mg)) { over = true; break; }
            PointerOverUi = over;

            DrawExtraction();   // v079
            DrawSwitchCover(k);   // v044 즉시 시점 전환 가림막 (맨 위)
        }

        // ── v126 위기 우선순위 (높을수록 먼저) ──
        private struct Crisis { public float Pri; public string Text, Num, Sub; public Color Col; }   // v138 Num = 크게 보일 숫자 (남은 초 등)
        private const float LowPri = 4f;   // v139 이 순위는 작게 한 줄 (늘 떠 있는 할 일)
        private readonly List<Crisis> crisis = new List<Crisis>();
        private void AddCrisis(float pri, string text, string num, string sub, Color c) { crisis.Add(new Crisis { Pri = pri, Text = text, Num = num, Sub = sub, Col = c }); }

        private void Crises()
        {
            crisis.Clear();
            if (NetWorld.Holding) AddCrisis(200f, NetWorld.HoldText, null, "모두 도착하면 작전을 시작합니다", Ivory);   // v182
            if (station == null || station.Dead || (spawner != null && spawner.StageCleared && !spawner.Infinite)) return;
            // 1 사령부 (35% 아래)
            StationSection core = station.Core;
            if (core != null && core.Hp01 < 0.35f)
                AddCrisis(100f - core.Hp01 * 20f, "사령부 위험", $"{core.Hp01 * 100f:0}%", "붙은 적부터 처리하고 수리하세요", Threat);
            // 2 궤도: v132 한도 때문에 추진기가 부서지거나 얼었을 때 · 무한 모드에서만 떨어짐
            float eta = station.CrashEta;
            if (eta >= 0f)
                AddCrisis(station.Orbit < Station.ReentryFrom ? 97f : eta < 90f ? 95f : 72f, "추락까지", Clock(eta), ThrusterHurt() ? "추진기를 수리하세요" : "추진기를 강화하세요", Threat);
            // 적 예고 (v125 · v137 다시 여기로) · OR-10N 위협 예측이 있으면 90초 전부터 작게
            float left = spawner != null ? spawner.StormAt - Time.time : -1f;
            if (spawner != null && (spawner.StormWarning || Upgrades.Forecast && !Stages.Now.No(Ban.Radar) && left > 0f && left < 90f))
            {
                List<int> wd = spawner.WarnDirs;
                string dn = wd != null && wd.Count >= 4 ? "사방" : DebrisSpawner.DirText(wd);   // v139 여러 방향
                float pri = spawner.StormWarning ? 80f : 10f;
                string at = spawner.StormWarning ? $"{Mathf.Max(0f, left):0}초" : Clock(left);
                Color ec = spawner.EventIsEnemy ? EnemyCol : ChunkCol;
                string who = System.Text.RegularExpressions.Regex.Replace(spawner.EventName, " ×([0-9]+)", " $1기").Replace(" + ", ", ");   // v138 "남쪽에서 교란 드론 5기"
                if (!spawner.Infinite && spawner.NextEvent == DebrisSpawner.Ev.Move) AddCrisis(pri, $"적 모함이 {dn}쪽으로 이동", at, "새 방향을 막으세요", ec);
                else if (!spawner.Infinite && spawner.NextEvent == DebrisSpawner.Ev.Battlecruiser) AddCrisis(pri + 5f, "적 모함 교전 개시", at, "모든 화력을 모함으로", ec);
                else AddCrisis(pri, wd != null && wd.Count >= 4 ? $"사방에서 {who.Replace("사방 · ", "")}" : $"{dn}쪽에서 {who}", at, null, ec);
            }
            // v139 작전 지역 규칙: 얼음 조각 충돌 · 방사선 폭풍 · 낮은 줄(할 일 + 남은 시간)
            if (spawner != null && !spawner.Infinite)
            {
                float ice = spawner.IceEta;
                if (ice >= 0f) AddCrisis(ice < 25f ? 96f : 82f, "얼음 위성 조각 충돌까지", Clock(ice), "모든 화력을 모으세요", Threat);
                float rad = spawner.RadIn;
                if (spawner.RadNow) AddCrisis(58f, "방사선 폭풍 · 동력 -25%", null, "곧 지나갑니다", Threat);
                else if (rad >= 0f && rad < DebrisSpawner.RadWarn) AddCrisis(62f, "방사선 폭풍", $"{Mathf.CeilToInt(rad)}초", "동력이 25% 줄어듭니다", Threat);
                EscortShip esc = EscortShip.Now;   // v148
                if (esc != null && esc.Arrived && esc.Alive && esc.Slowed) AddCrisis(esc.Hp01 < 0.25f ? 98f : 78f, "모함 위험", $"{esc.Hp01 * 100f:0}%", "모함에 붙은 적을 떼어 내세요", Threat);
                if (spawner.NodeStatus(out string ntx, out string nnm)) AddCrisis(LowPri, ntx, nnm, null, Ivory);
                if (spawner.Infinite && !station.Extracting && spawner.InfiniteTime > 3.6f) AddCrisis(LowPri - 1f, "채굴한 He-3 · 회수는 Esc 메뉴", station.Mined.ToString("N0"), null, Ivory);   // v153
            }
            if (Salvage.Now != null && Salvage.Now.FuseLeft >= 0f && orbit.Eva && Vector3.Distance(MePos, Salvage.Now.Center) < 45f)   // v189
                AddCrisis(102f, "난파선 폭발까지", $"{Mathf.CeilToInt(Salvage.Now.FuseLeft)}초", $"{Salvage.BlastR:0}m 밖으로 물러나세요", Threat);
            // 3 동력 부족 (드론 · 발전 모듈 파손 · 사령부 손상)
            if (station.Overloaded)
            {
                int off = 0;
                foreach (StationSection m in station.Sections) if (m != null && m.State == SectionState.Intact && !m.IsCore && m.Type != ModuleType.AuxPower && !m.ManualOff && !m.Powered) off++;
                AddCrisis(60f, off > 0 ? $"동력 부족 · 모듈 {off}개 꺼짐" : "동력 부족", null, station.Latched > 0 ? $"붙은 드론 {station.Latched}기 떼어 내기" : "발전 모듈 수리 · 사령부 강화", Threat);
            }
            else if (station.Latched > 0) AddCrisis(50f + station.Latched, $"드론 {station.Latched}기 부착", null, "떼어 내기 · EMP", EnemyCol);
            crisis.Sort((a, b) => b.Pri.CompareTo(a.Pri));
        }

        private bool ThrusterHurt()
        {
            foreach (StationSection m in station.Sections)
                if (m != null && m.Type == ModuleType.Thruster && (m.State != SectionState.Intact || m.Chilled)) return true;
            int n = 0;
            foreach (StationSection m in station.Sections) if (m != null && m.Type == ModuleType.Thruster) n++;
            return n < Stages.Now.Thrusters;
        }

        // v030 궤도 30% 밑: 화면이 옅은 민트로 물들고 0%에 가까울수록 진해짐 + 깜빡이는 경고 (0% = v153 추락 연출)
        private void DrawReentry(float k)
        {
            Rect full = new Rect(0f, 0f, Screen.width, Screen.height);
            float r = station.Reentry;
            if (r <= 0f || station.Dead) return;
            Fill(full, new Color(0.55f, 1f, 0.85f, Mathf.Lerp(0.06f, 0.5f, r)));
            if (Paused) return;
            Color wc = Mathf.Repeat(Time.time, 0.8f) < 0.5f ? Threat : Color.white;
            Text(new Rect(0f, Screen.height * 0.2f, Screen.width, uL * 1.5f), $"경고 · 궤도 붕괴 — {Stages.Now.Planet} 대기 진입 (궤도 {station.Orbit:0}%) · 추진기를 복구하세요", label, wc, TextAnchor.MiddleCenter);
        }

        private static Vector2 MouseGui()
        {
            if (Mouse.current == null) return new Vector2(-1f, -1f);
            Vector2 mp = Mouse.current.position.ReadValue();
            return new Vector2(mp.x, Screen.height - mp.y);
        }

        // ── 위협 표시 (화면 안: 꼭짓점 괄호, 화면 밖: 가장자리 표시 + 거리) ──
        // v057 전술 뷰: 마우스를 올린 적·데브리 네모 (누르면 TetherPlayer가 고름)
        public static Debris HoverThreat { get; private set; }

        private void DrawThreats(float k)
        {
            Vector3 stPos = station.transform.position;
            float t = Mathf.Max(1f, 2f * k);
            bool fp = orbit.Eva || orbit.Piloting;   // v055 선외 활동 (1·3인칭) = 예전 1인칭 표시 · v061 기체 조종도 (화면 밖은 방향별 묶음)
            bool pilot = orbit.Piloting;
            Debris aimD = pilot ? (HangarModule.Piloted != null ? HangarModule.Piloted.AimDebris : null) : player.AimDebris;
            Vector3 me = MePos;
            bool pick = orbit.Boarded && !PointerOverUi;
            Vector2 mouse = MouseGui();
            Debris hov = null;
            Rect hovR = default, selR = default;
            Vector2 focusAt = default;
            bool focusOn = false;
            bool selShown = false;
            float hovBest = float.MaxValue;
            Debris sel = player.SelectedTarget;
            // v144 큰 체력 막대: 지난 프레임에 정한 적 (겨눈 것 · 락온 · 조준점 가까이에서 맞은 것)
            HpSweep();
            Debris pLock = pilot ? (HangarModule.Piloted != null && HangarModule.Piloted.LockTarget != null ? HangarModule.Piloted.LockTarget : heroLock) : orbit.Eva ? lockT : null, nearHit = null;
            float nearHitD = NearAimPx * k * 0.75f;
            Debris focus = hpFocus;
            for (int i = 0; i < EdgeBins; i++) { binN[i] = 0; binEnemy[i] = false; binChunk[i] = false; binDist[i] = float.MaxValue; binDir[i] = Vector2.zero; }
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Threat && !(d.Alive && (d == aimD || d == hpFocus))) continue;   // 멀어지는 데브리는 표시 안 함 (v145 겨눈 것은 늘)
                if (d is EnemyShot shot && !shot.Rocket) continue;   // 소총탄(PR01)은 너무 빠르고 많음
                Vector3 p = At(d);
                bool enemy = d.Kind == TargetKind.Enemy, proj = d.Kind == TargetKind.Projectile;
                // v052 색 규칙: 분홍 = 적·적 미사일 / 주황 = 데브리(덩어리는 진하게) — v127 적 탄 노랑 · 데브리 회청. 모양도 다르게 (색약이어도 구분): 적 꼭짓점 괄호 · 데브리 마름모 끝 4점 · 미사일 X
                Color c = enemy ? EnemyCol : proj ? ShotCol : d.IsChunk ? ChunkCol : DebrisCol;   // v127 적 탄 = 노랑
                float big2 = enemy ? 1.3f + d.Size * 0.1f : d.IsChunk ? 1.5f : 1f;
                float dist = Vector3.Distance(p, me);
                Vector3 vp = cam.WorldToViewportPoint(p);
                bool behind = vp.z < 0f;
                if (!behind && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f)
                {
                    float s = Mathf.Clamp(500f / Mathf.Max(1f, dist), 10f, 40f) * k * big2;
                    Vector2 sp = new Vector2(vp.x * Screen.width, (1f - vp.y) * Screen.height);
                    Rect sq = new Rect(sp.x - s * 0.5f, sp.y - s * 0.5f, s, s);
                    if (pick)
                    {
                        Rect hit = new Rect(sq.x - 8f * k, sq.y - 8f * k, sq.width + 16f * k, sq.height + 16f * k);
                        float md = (sp - mouse).sqrMagnitude;
                        if (hit.Contains(mouse) && md < hovBest) { hovBest = md; hov = d; hovR = sq; }
                    }
                    if (d == sel) { selR = sq; selShown = true; }
                    if (d is EnemySwarm) { if (Event.current.type == EventType.Repaint) Fill(new Rect(Mathf.Round(sp.x) - P, Mathf.Round(sp.y - s * 0.4f) - P, P * 2f, P * 2f), c); }   // v160 군집은 머리 위 점 하나 (수십 기라 네모가 화면을 덮음)
                    else if (enemy) Corners(sq, c, t, Mathf.Max(3f, s * 0.3f));
                    else if (proj) XMark(sp, s * 0.45f, c, t);
                    else Ticks(sp, s * 0.55f, c, t, Mathf.Max(3f, s * 0.22f));
                    // v052 이름표 (Q15): 전술 뷰는 적 코드만
                    // v056 선외 활동: 테두리는 늘 · 이름·거리·상태는 조준점 둘레(NearAimPx) 안에 들어온 것만 (적·데브리 모두)
                    string tag = null;   // v142 어디서나 '이름 48m' (예전 = 상황마다 이름 · 거리 · 하는 짓)
                    bool near = fp && lockT != d && (!(d is EnemySwarm) || aimD == d) && !(pilot && d == heroLock || pilot && HangarModule.Piloted != null && HangarModule.Piloted.LockTarget == d) && (aimD == d || NearAim(sp, k));
                    if (enemy && d is Enemy e)
                    {
                        if (fp ? near : !e.Def.Light) tag = Tag(d, dist);   // v133 전술 뷰의 작은 적은 네모만
                    }
                    else if (near) tag = Tag(d, dist);
                    if (Barred(d) && Event.current.type == EventType.Repaint)   // v144 남은 체력
                    {
                        HpSeen hs = SeeHp(d);
                        float ad = AimPri(sp);
                        if (!orbit.Boarded && Time.time - hs.HitAt < 0.8f && ad < nearHitD) { nearHitD = ad; nearHit = d; }
                        float half = d == pLock && !pilot ? Mathf.Max(s * 0.5f, Mathf.Clamp(1100f / Mathf.Max(1f, dist) * (0.6f + d.Size * 0.12f), 26f, 120f) * k * 0.5f) : s * 0.5f;
                        if (d == focus) { focusAt = new Vector2(sp.x / P, Mathf.Max(30f, (sp.y - half) / P - 3f)); focusOn = true; }
                        else if (hs.Hp < 0.999f || hs.Lag > hs.Hp) HpBar(sp.x / P, (sp.y - half) / P - 2f, enemy || d.IsChunk ? Mathf.Clamp(Mathf.Round(s / P), 18f, 30f) : Mathf.Clamp(Mathf.Round(s / P), 12f, 20f), 2f, hs, HpColOf(d), false, FlashOf(d));
                    }
                    if (tag != null) AddLabel(new Vector2(sp.x, sp.y + s * 0.5f + 2f * P), tag, c, aimD == d ? 0f : fp ? AimPri(sp) : dist);
                }
                else if (Stages.Now.No(Ban.Radar) && dist > 45f) { }   // v178 암흑: 화면 밖은 코앞의 것만
                else if (fp && !pilot)
                {
                    if (dist <= FpEdgeRange) EdgeMark(vp, behind, c, enemy ? Tag(d, dist) : $"{dist:0}m", k, enemy ? 14f : d.IsChunk ? 16f : 11f);   // v052 1인칭은 80m 안 위협만
                }
                else
                {
                    // v052 전술 뷰: 화면 밖은 방향별로 묶어 개수 (데브리마다 네모가 붙어 가장자리가 지저분하던 문제)
                    Vector2 v = EdgeDir(vp, behind);
                    int bi = Mathf.Clamp(Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(v.y, v.x) / (Mathf.PI * 2f), 1f) * EdgeBins), 0, EdgeBins - 1);
                    binN[bi]++;
                    binDir[bi] += v;
                    binDist[bi] = Mathf.Min(binDist[bi], dist);
                    if (enemy || proj) binEnemy[bi] = true;
                    if (d.IsChunk) binChunk[bi] = true;
                }
            }
            if (Event.current.type == EventType.Repaint)   // v144 큰 막대는 맨 위에 · 다음 프레임에 달 적 고르기
            {
                if (focusOn && focus != null && focus.Alive) { bool small = focus.Kind == TargetKind.Debris && !focus.IsChunk; HpBar(focusAt.x, focusAt.y, small ? 40f : 64f, small ? 3f : 4f, SeeHp(focus), HpColOf(focus), true, FlashOf(focus)); }
                HpTarget(orbit.Boarded ? (hov != null ? hov : sel) : aimD, pLock, nearHit);
            }
            // v057 마우스를 올린 것 · 고른 것: 굵은 네모 + 이름
            HoverThreat = hov;
            if (selShown && sel != null)
            {
                Rect r2 = new Rect(selR.x - 5f * k, selR.y - 5f * k, selR.width + 10f * k, selR.height + 10f * k);
                Corners(r2, SelectBoxCol, Mathf.Max(2f, Mathf.Round(4f * k)), Mathf.Max(6f, r2.width * 0.3f));
            }
            if (hov != null && hov != sel)
            {
                Rect r2 = new Rect(hovR.x - 4f * k, hovR.y - 4f * k, hovR.width + 8f * k, hovR.height + 8f * k);
                Fill(r2, new Color(1f, 1f, 1f, 0.08f));
                Corners(r2, Color.white, Mathf.Max(2f, Mathf.Round(3f * k)), Mathf.Max(6f, r2.width * 0.3f));
                AddLabel(new Vector2(r2.center.x, r2.yMax + 2f * P), Tag(hov, Vector3.Distance(At(hov), me)), Color.white, -2f);
            }
            if (!fp || pilot)
                for (int i = 0; i < EdgeBins; i++)
                {
                    if (binN[i] == 0) continue;
                    Color bc = binEnemy[i] ? EnemyCol : binChunk[i] ? ChunkCol : DebrisCol;
                    Vector2 v = binDir[i].normalized;
                    string txt = binN[i] > 1 ? $"×{binN[i]} {binDist[i]:0}m" : $"{binDist[i]:0}m";
                    EdgeMarkDir(v, bc, txt, k, Mathf.Min(22f, 11f + binN[i] * 1.5f));
                }

            if (spawner != null && spawner.StormWarning)
            {
                Color ec = spawner.EventIsEnemy ? EnemyCol : ChunkCol;
                foreach (int wd in spawner.WarnDirs)   // v066 동서남북 (여러 방향이면 모두)
                {
                    Vector3 dv = wd >= 0 ? DebrisSpawner.DirVec(wd) : TritonApproach.WorldDir;
                    Vector3 vp = cam.WorldToViewportPoint(stPos + dv * spawner.spawnRadius);
                    EdgeMark(vp, vp.z < 0f, ec, wd >= 0 ? DebrisSpawner.DirNames[wd] : "트리톤", k, 22f);   // v056 글씨는 위 가운데 팝업 (DrawAlerts)
                }
            }
            DrawCarrier(k);
        }

        // v125 적 모함 (정박 · 무적): 늘 표시 — 화면 안이면 이름 + 상태 줄(다음 발진 · 예고 · 이동), 화면 밖이면 가장자리 큰 표시
        private void DrawCarrier(float k)
        {
            if (spawner == null || !spawner.CarrierShown) return;
            EnemyBattlecruiser cv = spawner.Carrier;
            bool warn = spawner.StormWarning;
            // v128 차분하게 (사용자: 그 방향을 계속 봐야 하는데 형광 분홍·빨강이라 눈이 아픔) — 평소 흐린 회갈색 · 예고 중엔 부드럽게 밝아지는 주황빛 (깜빡임 없음)
            float pulse = warn ? 0.5f + 0.5f * Mathf.Sin(Time.time * 5f) : 0f;
            Color c = warn ? Color.Lerp(new Color(0.9f, 0.72f, 0.55f, 0.75f), new Color(1f, 0.8f, 0.55f, 1f), pulse) : new Color(0.78f, 0.72f, 0.7f, 0.55f);
            string tag = $"적 모함 {Vector3.Distance(cv.transform.position, MePos):0}m";   // v142 이름 + 거리만 (다음 발진·예고는 위 가운데 글)
            Vector3 vp = cam.WorldToViewportPoint(cv.transform.position);
            bool behind = vp.z < 0f;
            if (!behind && vp.x > 0.04f && vp.x < 0.96f && vp.y > 0.06f && vp.y < 0.94f)
            {
                // 화면 크기 = 함체 길이(약 114m)를 투영 (괄호)
                float dist = Mathf.Max(1f, vp.z);
                float px = Mathf.Clamp(85f / (dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) * Screen.height * 0.5f, 24f * k, Screen.height * 0.45f);   // v128 함체 1.5배
                Vector2 sp = new Vector2(vp.x * Screen.width, (1f - vp.y) * Screen.height);
                Rect r = new Rect(sp.x - px, sp.y - px * 0.45f, px * 2f, px * 0.9f);
                Corners(r, c, Mathf.Max(1f, Mathf.Round(2f * k)), Mathf.Max(8f, r.width * 0.08f));
                AddLabel(new Vector2(r.center.x, r.y - 11f * P), tag, c, 5000f);
            }
            else EdgeMark(vp, behind, c, tag, k, warn ? 26f : 20f);
        }

        private const int EdgeBins = 24;
        private const float NearAimPx = 170f;   // v056 조준점 둘레 이 안에 들어온 표적만 이름·정보 (1080p 기준)
        private static bool NearAim(Vector2 sp, float k)
        {
            float r = NearAimPx * k;
            return (sp - new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)).sqrMagnitude <= r * r;
        }
        private const float FpEdgeRange = 80f;
        private readonly int[] binN = new int[EdgeBins];
        private readonly bool[] binEnemy = new bool[EdgeBins], binChunk = new bool[EdgeBins];
        private readonly float[] binDist = new float[EdgeBins];
        private readonly Vector2[] binDir = new Vector2[EdgeBins];

        private static Vector2 EdgeDir(Vector3 vp, bool behind)
        {
            Vector2 v = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
            if (behind) v = -v;
            if (v.sqrMagnitude < 1e-6f) v = Vector2.down;
            return v.normalized;
        }

        // 마름모 끝 4점 (데브리)
        private static void Ticks(Vector2 c, float r, Color col, float t, float len)
        {
            Fill(new Rect(c.x - t * 0.5f, c.y - r, t, len), col);
            Fill(new Rect(c.x - t * 0.5f, c.y + r - len, t, len), col);
            Fill(new Rect(c.x - r, c.y - t * 0.5f, len, t), col);
            Fill(new Rect(c.x + r - len, c.y - t * 0.5f, len, t), col);
        }

        // X (적 미사일)
        private static void XMark(Vector2 c, float r, Color col, float t)
        {
            DotLine(new Vector2(c.x - r, c.y - r), new Vector2(c.x + r, c.y + r), col, t, t);
            DotLine(new Vector2(c.x - r, c.y + r), new Vector2(c.x + r, c.y - r), col, t, t);
        }

        private void EdgeMark(Vector3 vp, bool behind, Color c, string text, float k, float size) => EdgeMarkDir(EdgeDir(vp, behind), c, text, k, size);

        private void EdgeMarkDir(Vector2 v, Color c, string text, float k, float size)
        {
            // v055 탑승: 아래 콘솔·위 자원 칸을 피한 사각형 가장자리 (알파 검토 Q04)
            bool board = orbit != null && orbit.Boarded;
            float top = board ? 24f * k : 0f, bot = Screen.height - (board ? ConsoleH(k) + uL * 4f : 0f);
            float cxs = Screen.width * 0.5f, cys = (top + bot) * 0.5f, hw = Screen.width * 0.46f, hh = (bot - top) * 0.46f;
            float vx = v.x * Screen.width, vy = v.y * Screen.height;
            float m = Mathf.Min(Mathf.Abs(vx) > 1e-4f ? hw / Mathf.Abs(vx) : float.MaxValue, Mathf.Abs(vy) > 1e-4f ? hh / Mathf.Abs(vy) : float.MaxValue);
            Vector2 sp = new Vector2(cxs + vx * m, cys - vy * m);
            if (board)
            {
                // v056 솟은 정거장 상태창·명령판 위로 비켜 감
                float mg = uS * 2.2f;
                if (sp.x < cStatus.xMax + mg && sp.y > cStatus.y - mg) sp.y = cStatus.y - mg;
                if (sp.x > cCard.x - mg && sp.y > cCard.y - mg) sp.y = cCard.y - mg;
                if (sp.y < resRect.yMax + mg && sp.x > resRect.x - mg) sp.y = resRect.yMax + mg;
            }
            float s = size * k;
            Fill(new Rect(sp.x - s * 0.5f, sp.y - s * 0.5f, s, s), c);
            Text(new Rect(sp.x - 60 * k, sp.y + s * 0.5f, 120 * k, uS * 1.4f), text, p7, c, TextAnchor.UpperCenter);
        }

        // ── 1인칭: 조준점 + 명중 표시 (부수면 빨강, 아군 모듈이면 주황, 약점 노랑) ──
        // ── 1인칭 조준점 (v024): 무기마다 모양, 연두(UI 색) · 조준선에 걸린 표적이 사거리 안이면 주황.
        //    벌어짐 = 지금 탄 퍼짐(원뿔 반각)을 화면 크기로 (실제 탄과 같은 값) ──
        private static readonly Color AimOrange = ChunkCol;

        private float SpreadPx(float deg) => Mathf.Tan(deg * Mathf.Deg2Rad) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * Screen.height * 0.5f;

        // 점선 (두께 t 네모를 간격 gap으로)
        private static void DotLine(Vector2 a, Vector2 b, Color c, float t, float gap)
        {
            float len = Vector2.Distance(a, b);
            int n = Mathf.Max(1, Mathf.CeilToInt(len / Mathf.Max(1f, gap)));
            for (int i = 0; i <= n; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, i / (float)n);
                Fill(new Rect(Mathf.Round(p.x - t * 0.5f), Mathf.Round(p.y - t * 0.5f), t, t), c);
            }
        }

        private static void Poly(float cx, float cy, float r, int sides, float phase, Color c, float t, float gap)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = phase + i * Mathf.PI * 2f / sides, a1 = phase + (i + 1) * Mathf.PI * 2f / sides;
                DotLine(new Vector2(cx + Mathf.Cos(a0) * r, cy + Mathf.Sin(a0) * r), new Vector2(cx + Mathf.Cos(a1) * r, cy + Mathf.Sin(a1) * r), c, t, gap);
            }
        }

        private void DrawCrosshair(float k)
        {
            if (player.InspectT > 0.06f) return;   // v230 살펴보는 동안은 총을 가리지 않게 숨김
            WeaponDef w = player.Weapon;
            float cx = Mathf.Round(Screen.width * 0.5f), cy = Mathf.Round(Screen.height * 0.5f);
            bool inRange = player.AimDebris != null && player.AimDist <= w.Range;
            Color c = inRange ? AimOrange : new Color(Accent.r, Accent.g, Accent.b, 0.95f);
            float t = Mathf.Max(1f, Mathf.Round(2f * k));
            float sp = SpreadPx(player.SpreadNow);
            float o = 10 * k;   // 맞힘 표시 자리
            float ads = orbit.Aim01, sm = Mathf.Lerp(1f, 0.5f, ads), scope = orbit.ScopeTan;   // v145 우클릭 조준: 조준점이 작은 점 + 고리로 줄어듦
            float dot = Mathf.Max(2f, Mathf.Round(3f * k));
            if (scope > 0f)   // 조준경: 원 안을 가로지르는 가는 십자 + 눈금
            {
                float R = scope / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * Screen.height * 0.5f, g0 = Mathf.Round(10f * k);
                Color sc = new Color(Accent.r, Accent.g, Accent.b, 0.85f);
                Fill(new Rect(cx - R, cy - t * 0.5f, R - g0, t), sc);
                Fill(new Rect(cx + g0, cy - t * 0.5f, R - g0, t), sc);
                Fill(new Rect(cx - t * 0.5f, cy - R, t, R - g0), sc);
                Fill(new Rect(cx - t * 0.5f, cy + g0, t, R - g0), sc);
                for (int i = 1; i <= 3; i++)
                {
                    float q0 = Mathf.Round(R * i * 0.22f), e0 = Mathf.Round((i == 2 ? 6f : 4f) * k);
                    Fill(new Rect(cx - q0 - t * 0.5f, cy - e0, t, e0 * 2f), sc);
                    Fill(new Rect(cx + q0 - t * 0.5f, cy - e0, t, e0 * 2f), sc);
                    Fill(new Rect(cx - e0, cy + q0 - t * 0.5f, e0 * 2f, t), sc);
                }
            }
            if (w.Family != GunFamily.None) o = FamilyReticle(w, cx, cy, k, t, sp, ads, inRange);   // v214 만든 곳마다 다른 조준점
            else switch (w.Reticle)
            {
                case Reticle.Cross:   // 십자 4선: 퍼짐만큼 벌어짐
                {
                    if (ads > 0.5f)   // 점 + 퍼짐만큼의 작은 고리
                    {
                        float r0 = Mathf.Max(7f * k, sp + 2f * k);
                        Poly(cx, cy, r0, 20, 0f, c, t, 0f);
                        Fill(new Rect(cx - dot * 0.5f, cy - dot * 0.5f, dot, dot), Act);
                        o = r0;
                        break;
                    }
                    float g = Mathf.Round(8f * k * (1f - ads) + sp), l = Mathf.Round(10f * k * sm);
                    Fill(new Rect(cx - g - l, cy - t * 0.5f, l, t), c);
                    Fill(new Rect(cx + g, cy - t * 0.5f, l, t), c);
                    Fill(new Rect(cx - t * 0.5f, cy - g - l, t, l), c);
                    Fill(new Rect(cx - t * 0.5f, cy + g, t, l), c);
                    Fill(new Rect(cx - t * 0.5f, cy - t * 0.5f, t, t), c);   // v044 벌어져도 움직이지 않는 가운데 점 (시각 기준점)
                    o = g + l * 0.5f;
                    break;
                }
                case Reticle.Circle:   // 산탄이 퍼지는 실제 범위 (원) + 가운데 점
                {
                    float r = Mathf.Max(7f * k, sp);
                    Poly(cx, cy, r, 40, 0f, c, t, t * 2.5f);
                    Fill(new Rect(cx - t, cy - t, t * 2f, t * 2f), c);
                    o = r * 0.72f;
                    break;
                }
                case Reticle.Bracket:   // 차지할수록 바깥 괄호가 가운데 점으로 모임
                {
                    float ch = player.Charge01;
                    float d = Mathf.Round(Mathf.Lerp(Mathf.Lerp(40f, 20f, ads) * k, 6f * k, ch)), len = Mathf.Round(7f * k * Mathf.Lerp(1f, 0.7f, ads));
                    Color bc = ch > 0f ? c : new Color(c.r, c.g, c.b, c.a * 0.55f);
                    Corners(new Rect(cx - d, cy - d, d * 2f, d * 2f), bc, t, len);
                    Fill(new Rect(cx - t, cy - t, t * 2f, t * 2f), c);
                    o = d;
                    break;
                }
                case Reticle.Hex:   // 고정 육각 + 점. 사거리 안 아군 모듈을 겨누면 수리 표시가 켜짐
                {
                    float r = Mathf.Round(13f * k * sm);
                    Poly(cx, cy, r, 6, Mathf.PI / 6f, c, t, t * 1.5f);
                    Fill(new Rect(cx - t * 0.5f, cy - t * 0.5f, t, t), c);
                    StationSection sec = player.AimSection;
                    if (sec != null && player.AimDist <= w.MaxRange && sec.State != SectionState.Lost)
                    {
                        bool need = sec.Damaged;
                        Color rc = need ? Good : new Color(Good.r, Good.g, Good.b, 0.45f);
                        float s = Mathf.Round(12f * k), bx = cx + r + 8f * k, by = cy - s * 0.5f;
                        Frame(new Rect(bx, by, s, s), rc, t);
                        Fill(new Rect(bx + s * 0.5f - t * 0.5f, by + 3f * k, t, s - 6f * k), rc);
                        Fill(new Rect(bx + 3f * k, by + s * 0.5f - t * 0.5f, s - 6f * k, t), rc);
                        Text(new Rect(bx + s + 4f * k, by - 2f * k, 200f * k, s + 4f * k), need ? $"수리 {sec.Hp01 * 100f:0}%" : "수리 필요 없음", small, rc, TextAnchor.MiddleLeft);
                    }
                    o = r;
                    break;
                }
                case Reticle.Line:   // v143 F-8: 산탄이 퍼지는 줄 (우클릭 = 가로 ↔ 세로)
                {
                    float L = Mathf.Max(24f * k, SpreadPx(w.LineHalf)), e = Mathf.Round(6f * k);
                    bool ver = TetherPlayer.LineVertical;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector2 a = ver ? new Vector2(cx, cy + side * 10f * k) : new Vector2(cx + side * 10f * k, cy), z = ver ? new Vector2(cx, cy + side * L) : new Vector2(cx + side * L, cy);
                        DotLine(a, z, c, t, t * 3f);
                        Fill(ver ? new Rect(z.x - e, z.y - t * 0.5f, e * 2f, t) : new Rect(z.x - t * 0.5f, z.y - e, t, e * 2f), c);
                    }
                    Fill(new Rect(cx - t, cy - t, t * 2f, t * 2f), c);
                    o = 14f * k;
                    break;
                }
                case Reticle.Lock:   // v143 M-6: 잠금 원 · 잠근 적 = 마름모 · 몇 / 여섯
                {
                    float r = SpreadPx(w.LockCone);
                    int n = player.SwarmLocks.Count;
                    Poly(cx, cy, r, 40, 0f, n > 0 ? c : new Color(c.r, c.g, c.b, 0.55f), t, t * 4f);
                    Fill(new Rect(cx - t, cy - t, t * 2f, t * 2f), c);
                    foreach (Debris q0 in player.SwarmLocks)
                        if (q0 != null && ScreenOf(At(q0), out Vector2 lp)) Poly(lp.x, lp.y, 13f * k, 4, 0f, Act, t, 0f);
                    if (n > 0)
                    {
                        T(cx / P, (cy + r) / P + 6f, $"{n} / {w.LockMax}  떼면 발사", p9, Act, 1);
                        BoxU(cx / P - 20f, (cy + r) / P + 19f, 40f * player.SwarmNext01, 1f, Act);
                    }
                    else if (player.Ammo(player.WeaponIndex) > 0 && !player.Reloading) T(cx / P, (cy + r) / P + 6f, "누르고 잠금", p7, Soft, 1);
                    o = 14f * k;
                    break;
                }
                case Reticle.Arc:   // v143 E-5: 세 갈래 · 아군 모듈을 겨누면 '비상 급전'
                {
                    float r = Mathf.Round(14f * k * sm);
                    for (int i = 0; i < 3; i++)
                    {
                        float a = (90f + i * 120f) * Mathf.Deg2Rad;
                        Vector2 dv = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), nv = new Vector2(-dv.y, dv.x), m0 = new Vector2(cx, cy);
                        DotLine(m0 + dv * r * 0.45f, m0 + dv * r * 0.8f + nv * 3f * k, c, t, t);
                        DotLine(m0 + dv * r * 0.8f + nv * 3f * k, m0 + dv * r * 1.4f, c, t, t);
                    }
                    Fill(new Rect(cx - t * 0.5f, cy - t * 0.5f, t, t), c);
                    StationSection fs = player.AimSection;
                    if (fs != null && player.AimDist <= w.MaxRange && fs.State != SectionState.Lost) T(cx / P + 16f, cy / P - 4f, fs.Fed ? "급전 중" : "비상 급전", p7, fs.Fed ? Act : Ivory);
                    o = r;
                    break;
                }
                default:   // 점: 표식을 붙일 수 있는 대상(사거리 안)을 괄호로 강조
                {
                    float d = dot;
                    if (scope <= 0f) Poly(cx, cy, Mathf.Lerp(12f, 7f, ads) * k, 20, 0f, c, t, ads > 0.5f ? 0f : t * 3f);
                    Fill(new Rect(cx - d * 0.5f, cy - d * 0.5f, d, d), ads > 0.5f ? Act : c);
                    Debris tg = player.AimDebris;
                    if (inRange && tg != null)
                    {
                        Vector3 vp = cam.WorldToViewportPoint(tg.transform.position);
                        if (vp.z > 0f)
                        {
                            float rr = Mathf.Clamp(SpreadPx(Mathf.Atan2(Mathf.Max(0.5f, tg.Size) * 0.7f, vp.z) * Mathf.Rad2Deg), 10f * k, 160f * k);
                            Vector2 sp2 = new Vector2(vp.x * Screen.width, (1f - vp.y) * Screen.height);
                            Corners(new Rect(sp2.x - rr, sp2.y - rr, rr * 2f, rr * 2f), AimOrange, t, Mathf.Round(8f * k));
                            Text(new Rect(sp2.x - 150 * k, sp2.y + rr + 2 * k, 300 * k, uS * 1.4f), w.MarkBonus > 0f ? $"표식 +{w.MarkBonus * 100f:0}%" : "", small, AimOrange, TextAnchor.UpperCenter);
                        }
                    }
                    o = 8f * k;
                    break;
                }
            }

            // v145 유효 사거리 밖: 닿지만 피해 절반 (막혀 보이지 않게 조준점 아래에 한마디)
            bool far = player.AimDebris != null && player.AimDist > w.Range;
            float fy = cy / P + (o > 40f * k ? 12f : o / P + 9f);
            if (far && player.AimDist <= w.MaxRange) T(cx / P, fy, "피해 절반", p7, Soft, 1);
            else if (far) T(cx / P, fy, "닿지 않음", p7, Threat, 1);
            if (Time.time - player.LastHitTime > 0.15f) return;
            bool friendly = Time.time - player.LastFriendlyHitTime < 0.15f;
            bool weak = !friendly && Time.time - player.LastWeakHitTime < 0.15f;
            Color hc = friendly ? ChunkCol : Time.time - player.LastKillTime < 0.15f ? Threat : weak ? WeakCol : Color.white;
            float q = Mathf.Max(2f, 3f * k);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    Fill(new Rect(cx + sx * o - q * 0.5f, cy + sy * o - q * 0.5f, q, q), hc);
                    Fill(new Rect(cx + sx * (o + q) - q * 0.5f, cy + sy * (o + q) - q * 0.5f, q, q), hc);
                }
            float ly = cy + o + q * 2f + 6 * k;
            if (friendly) Text(new Rect(cx - 150 * k, ly, 300 * k, uS * 1.5f), "아군 모듈 피격", small, ChunkCol, TextAnchor.UpperCenter);
            else if (weak) Text(new Rect(cx - 150 * k, ly, 300 * k, uS * 1.5f), "약점", small, WeakCol, TextAnchor.UpperCenter);
        }

        // ── 1인칭: 정거장이 맞으면 화면 테두리가 잠깐 붉게 ──
        private void DrawStationHit(float k)
        {
            float last = -99f;
            foreach (StationSection m in station.Sections) if (m != null) last = Mathf.Max(last, m.LastHitTime);
            float a = 1f - (Time.time - last) / 0.35f;
            if (a <= 0f) return;
            Frame(new Rect(0f, 0f, Screen.width, Screen.height), new Color(1f, 0.25f, 0.2f, 0.45f * a), Mathf.Max(3f, 8f * k));
        }

        // ── 레이더 (위에서 봄, 위쪽 = 보는 방향, 가운데 = 나, 120m) — v024 왼쪽 위, 전술 뷰에서도 ──
        //  빨강 데브리 · 주황 트리톤 덩어리 (범위 밖은 가장자리에 작게) · 네모 = 모듈 (초록 정상 · 노랑~빨강 다침 · 깜빡 잔해 · 회청 꺼짐)
        private void DrawRadar(float k)
        {
            float R = (orbit.Eva ? Upgrades.EvaRadar : orbit.Piloting ? 300f : 200f) * Stages.Now.RadarMul;   // v139 미란다 60%
              // v055 탑승: 정거장 중심 200m (v057 사수석도) · 선외 = OR-10N 센서 확장 · v061 기체 300m
            float size = RingN * P, rad = size * 0.5f, t = P;   // v138 도트 격자
            Rect r = RU(6f + 10f * VisorInset, 6f + 8f * VisorInset, RingN, RingN);   // v043 1인칭은 바이저 안쪽으로
            float cx = r.center.x, cy = r.center.y;
            PatTex();
            Tex(r, ringFill, new Color(Navy.r, Navy.g, Navy.b, 0.6f));
            if (Stages.Now.No(Ban.Radar))   // v178 암흑: 잡음만
            {
                Tex(r, ringTex, new Color(Ivory.r, Ivory.g, Ivory.b, 0.35f));
                int seed = Mathf.FloorToInt(Time.unscaledTime * 8f);
                for (int i = 0; i < 40; i++)
                {
                    float a = Mathf.Repeat(i * 2.399f + seed * 1.7f, 6.2832f), d = (RingN * 0.5f - 6f) * Mathf.Sqrt(Mathf.Repeat(i * 0.7549f + seed * 0.371f, 1f));
                    BoxU(Mathf.Round(r.center.x / P + Mathf.Cos(a) * d), Mathf.Round(r.center.y / P + Mathf.Sin(a) * d), 1f + i % 3, 1f, new Color(Ivory.r, Ivory.g, Ivory.b, 0.12f + 0.1f * (i % 4)));
                }
                T(r.center.x / P, r.center.y / P - 5f, "신호 없음", p7, Mathf.Repeat(Time.unscaledTime, 2f) < 1.3f ? Threat : new Color(Threat.r, Threat.g, Threat.b, 0.5f), 1);
                return;
            }
            RadarWedge(r);   // v133 습격 방향
            Tex(r, ringTex, new Color(Ivory.r, Ivory.g, Ivory.b, 0.6f));

            Vector3 pp = MePos;
            Vector3 f = cam.transform.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) { f = cam.transform.up; f.y = 0f; }
            f.Normalize();
            Vector3 rt = new Vector3(f.z, 0f, -f.x);
            float inner = rad - t * 3f;

            foreach (StationSection m in station.Sections)
            {
                if (m == null || m.State == SectionState.Lost) continue;
                RadarPos(m.Center - pp, f, rt, R, inner, cx, cy, out Vector2 p);
                Color mc = ModuleColor(m);
                Blip(p, m.IsCore ? 3f : 2f, mc == Good ? Soft : mc);
            }
            Vector3 stPos = station.transform.position;
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Threat) continue;
                if (d is EnemyShot shot && !shot.Rocket) continue;
                bool enemy = d.Kind == TargetKind.Enemy;
                bool inside = RadarPos(d.transform.position - pp, f, rt, R, inner, cx, cy, out Vector2 p);
                Blip(p, (enemy ? d is EnemySwarm ? 2f : 3f : d.IsChunk ? 2f : 1f) - (inside || !enemy ? 0f : 1f), enemy ? EnemyCol : d.Kind == TargetKind.Projectile ? ShotCol : d.IsChunk ? ChunkCol : DebrisCol);   // v052 색 규칙 · v127 적 탄 노랑
            }
            foreach (RemoteAvatar ra in RemoteAvatar.All)   // v170 동료
                if (ra.State.Mode != AvatarMode.Hub) { RadarPos(ra.transform.position - pp, f, rt, R, inner, cx, cy, out Vector2 rp2); Blip(rp2, 3f, ra.Tint); }
            if (Salvage.Now != null && Salvage.Now.Here && Salvage.Now.Remain > 0) { RadarPos(Salvage.Now.Center - pp, f, rt, R, inner, cx, cy, out Vector2 sp2); Blip(sp2, 4f, Act); }   // v189
            // v148 곁에 멈춘 우리 모함: 긴 막대 (뱃머리 방향)
            EscortShip es = EscortShip.Now;
            if (es != null && es.Alive)
                for (int i = -4; i <= 4; i++)
                    if (RadarPos(es.Center + es.transform.forward * (i * 28f) - pp, f, rt, R, inner, cx, cy, out Vector2 ep)) Blip(ep, i == 4 || i == -4 ? 2f : 4f, es.Slowed && Mathf.Repeat(Time.time, 0.6f) < 0.3f ? Threat : Ivory);
            // v125 적 모함: 범위 밖이면 가장자리에 크게 (예고 중이면 가운데에서 그쪽으로 점선)
            if (spawner != null && spawner.CarrierShown)
            {
                RadarPos(spawner.Carrier.transform.position - pp, f, rt, R, inner, cx, cy, out Vector2 cp);
                Color cc = spawner.StormWarning ? new Color(1f, 0.78f, 0.55f) : new Color(0.78f, 0.72f, 0.7f, 0.8f);   // v128 차분하게
                Blip(cp, 4f, cc);
            }
            if (!orbit.Boarded) for (int i = 0; i < 4; i++) Fill(new Rect(cx - (i + 0.5f) * P, cy + (i - 2.5f) * P, (i * 2 + 1) * P, P), Ivory);   // 나 = 보는 방향 세모
        }

        // 도트 격자에 맞춘 점
        private void Blip(Vector2 p, float n, Color c) => Fill(new Rect(Mathf.Round(p.x / P - n * 0.5f) * P, Mathf.Round(p.y / P - n * 0.5f) * P, n * P, n * P), c);

        // v061 지금 '나'의 자리 (기체 조종 중이면 기체)
        private Vector3 MePos => orbit != null && orbit.Piloting && HangarModule.Piloted != null && HangarModule.Piloted.Ship != null
            ? HangarModule.Piloted.Ship.transform.position : player.transform.position;

        private static bool RadarPos(Vector3 v, Vector3 f, Vector3 rt, float range, float rad, float cx, float cy, out Vector2 p)
        {
            float x = Vector3.Dot(v, rt) / range, z = Vector3.Dot(v, f) / range;
            float m = Mathf.Sqrt(x * x + z * z);
            bool inside = m <= 1f;
            if (!inside) { x /= m; z /= m; }
            p = new Vector2(cx + x * rad, cy - z * rad);
            return inside;
        }

        private Color ModuleColor(StationSection m)
        {
            if (Time.time - m.LastHitTime < 0.15f) return Color.white;
            if (m.State == SectionState.Wrecked) return Mathf.Repeat(Time.time, 0.5f) < 0.3f ? Threat : new Color(0.35f, 0.08f, 0.06f);
            if (!m.Operational) return OffCol;
            return m.Hp01 > 0.95f ? Good : StationSection.DamageColor(m.Hp01);
        }

        // ── 전술 뷰: 모듈 목록 (왼쪽 위). 줄마다 상태 색 · 자리 · 이름 · 내구도 막대 · 상태. 줄을 누르면 그 자리 선택,
        //    마우스를 올리면 그 모듈을 화면에서 괄호로 짚어 줌. 추진기 4개는 한 줄에 작은 칸 4개 ──
        private static readonly string[] MapOrder = { "Core", "Tether", "Thruster", "Top", "North", "East", "South", "West" };

        // v055 자리 이름 (오브젝트 이름 Slot_East>E>L → "동쪽 팔 3칸 곁가지")
        private static string SlotLabel(ModuleSlot s)
        {
            string n = s.name.StartsWith("Slot_") ? s.name.Substring(5) : s.name;
            switch (n)
            {
                case "Command": return "정거장 중심";
                case "Core": return "사령부 아래";
                case "Tether": return "맨 아래";
                case "Top": return "사령부 윗면";
            }
            if (n.StartsWith("Thruster")) return $"건설 모듈 {DirName(n.Substring(8))} 대각";
            if (n.StartsWith("Gun")) return $"사령부 {DirName(n.Substring(3))} 버팀대";   // v206
            if (n.StartsWith("Special")) return $"사령부 {DirName(n.Substring(7))} 대각";
            string[] parts = n.Split('>');
            int depth = 1, pods = 0;
            for (int i = 1; i < parts.Length; i++) { if (parts[i] == "L" || parts[i] == "R") pods++; else depth++; }
            string arm = $"{DirName(parts[0])}쪽 팔";
            return parts.Length == 1 ? arm : $"{arm} {depth}칸" + (pods > 0 ? " 곁가지" : "");
        }

        private static string DirName(string d)
        {
            switch (d)
            {
                case "North": case "N": return "북";
                case "East": case "E": return "동";
                case "South": case "S": return "남";
                case "West": case "W": return "서";
                case "NE": return "북동";
                case "NW": return "북서";
                case "SE": return "남동";
                case "SW": return "남서";
            }
            return d;
        }

        private Rect DrawStationMap(float k)
        {
            float u = uL, su = uS;
            float rh = u * 1.35f, pad = u * 0.4f, dot = Mathf.Max(6f, u * 0.5f);
            float dirW = u * 2.6f, nameW = u * 9.5f, barW = u * 4f, valW = u * 5.5f;
            float w = pad * 2f + dot + u * 0.4f + dirW + nameW + barW + u * 0.4f + valW;
            var rows = new List<ModuleSlot>();
            var thrusters = new List<ModuleSlot>();
            foreach (string key in MapOrder)
                foreach (ModuleSlot s in station.Slots)
                {
                    if (key == "Thruster") { if (s.name.StartsWith("Thruster") && !thrusters.Contains(s)) thrusters.Add(s); continue; }
                    if (s.name == key) rows.Add(s);
                    if (key == "Tether" && s.name == key) rows.Add(null);   // 테더 다음 줄 = 추진기
                }
            float titleH = su * 1.7f;
            Rect box = new Rect(16 * k, 14 * k, w, pad * 2f + titleH + rows.Count * rh);
            Fill(box, new Color(0f, 0f, 0f, 0.45f));
            Text(new Rect(box.x + pad, box.y + pad * 0.5f, w, titleH), "모듈 (누르면 선택)", small, Dim, TextAnchor.MiddleLeft);
            Vector2 mg = Event.current.mousePosition;
            float y = box.y + pad * 0.5f + titleH;
            hoverSlot = null;
            foreach (ModuleSlot s in rows)
            {
                Rect r = new Rect(box.x + 2f, y, w - 4f, rh);
                float x = box.x + pad;
                if (s == null)
                {
                    // 추진기 4개: 칸마다 상태 색, 칸을 누르면 그 추진기
                    Text(new Rect(x + dot + u * 0.4f, y, dirW, rh), "아래", label, Dim, TextAnchor.MiddleLeft);
                    Text(new Rect(x + dot + u * 0.4f + dirW, y, nameW, rh), "궤도 추진기 ×" + thrusters.Count, label, MenuText, TextAnchor.MiddleLeft);
                    float cx = x + dot + u * 0.4f + dirW + nameW, cw = (barW + valW) / Mathf.Max(1, thrusters.Count) - u * 0.25f;
                    foreach (ModuleSlot t in thrusters)
                    {
                        Rect c = new Rect(cx, y + rh * 0.22f, cw, rh * 0.56f);
                        if (t.Module == null) Frame(c, OffCol, Mathf.Max(1f, 2f * k)); else Fill(c, ModuleColor(t.Module));
                        if (player.Selected == t) Frame(new Rect(c.x - 2, c.y - 2, c.width + 4, c.height + 4), SelectCol, Mathf.Max(1f, 2f * k));
                        if (c.Contains(mg)) hoverSlot = t;
                        if (GUI.Button(c, GUIContent.none, GUIStyle.none)) player.Selected = t;
                        cx += cw + u * 0.25f;
                    }
                    y += rh;
                    continue;
                }
                bool hov = r.Contains(mg);
                if (hov) hoverSlot = s;
                if (player.Selected == s) Fill(r, new Color(SelectCol.r, SelectCol.g, SelectCol.b, 0.18f));
                else if (hov) Fill(r, new Color(1f, 1f, 1f, 0.08f));
                StationSection m = s.Module;
                Rect d = new Rect(x, y + (rh - dot) * 0.5f, dot, dot);
                if (m == null) Frame(d, OffCol, Mathf.Max(1f, k)); else Fill(d, ModuleColor(m));
                x += dot + u * 0.4f;
                Text(new Rect(x, y, dirW, rh), SlotLabel(s), label, Dim, TextAnchor.MiddleLeft);
                x += dirW;
                Text(new Rect(x, y, nameW, rh), m != null ? ShortName(m) : "확장 가능", label, m != null ? MenuText : OffCol, TextAnchor.MiddleLeft);
                x += nameW;
                if (m != null)
                {
                    float bh = Mathf.Max(3f, Mathf.Round(u * 0.35f)), by = y + (rh - bh) * 0.5f;
                    Fill(new Rect(x, by, barW, bh), new Color(1f, 1f, 1f, 0.12f));
                    Fill(new Rect(x, by, barW * m.Hp01, bh), ModuleColor(m));
                    string st = m.State == SectionState.Wrecked ? "잔해" : !m.IsCore && m.ManualOff ? "꺼 둠" : !m.IsCore && !m.Powered ? "동력 부족" : $"{m.Hp01 * 100f:0}%";
                    Color sc = m.State == SectionState.Wrecked ? Threat : !m.Operational && !m.IsCore ? ChunkCol : MenuText;
                    Text(new Rect(x + barW + u * 0.4f, y, valW, rh), st, label, sc, TextAnchor.MiddleLeft);
                }
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) player.Selected = s;
                y += rh;
            }
            return box;
        }

        // 목록용 짧은 이름: 요격·방어는 단계 이름, 나머지는 모듈 이름
        private static string ShortName(StationSection m)
        {
            if (m.Node != null) return (m.Type == ModuleType.Interceptor ? "요격 · " : "방어 · ") + m.Node.Name;
            return m.DisplayName;
        }

        private static string ModuleName(StationSection m) => m.Node != null ? $"{m.Def.Name} · {m.Node.Name}" : m.DisplayName;

        // ── 전술 뷰: 플레이어·선택 표시 + 수리 안내 ──
        private void DrawOverviewMarks(float k)
        {
            float t = Mathf.Max(1f, 2f * k);   // v055 플레이어는 사령부 안 (표시 없음)

            ModuleSlot hs = hoverSlot != null ? hoverSlot : worldHover;   // v056 월드에서 마우스를 올린 자리도 (사령부 윗면처럼 틀이 없는 빈 자리)
            if (hs != null && hs != player.Selected && SlotRect(hs, out Rect hr))
                Corners(new Rect(hr.x - 4 * k, hr.y - 4 * k, hr.width + 8 * k, hr.height + 8 * k), new Color(1f, 1f, 1f, 0.75f), t, Mathf.Max(6f, Mathf.Min(hr.width, hr.height) * 0.2f));
            if (player.Selected != null && SlotRect(player.Selected, out Rect sr))
            {
                float pad = 6 * k;
                sr = new Rect(sr.x - pad, sr.y - pad, sr.width + pad * 2f, sr.height + pad * 2f);
                Corners(sr, SelectBoxCol, Mathf.Max(2f, Mathf.Round((orbit.FarZoom ? 3.5f : 5f) * k)), Mathf.Max(8f, Mathf.Min(sr.width, sr.height) * 0.2f));   // v028 더 굵게 · v057 더 굵게 (멀리 600 단계에선 예전 굵기)
            }

            Vector2 gp = MouseGui();
            StationSection rt = player.RepairTarget;
            Rect tr = new Rect(gp.x + 16 * k, gp.y + 8 * k, 360 * k, uL * 1.4f);
            if (player.Repairing && rt != null) Text(tr, $"원격 수리 중 {rt.Hp01 * 100f:0}%", label, Good, TextAnchor.UpperLeft);
        }

        private string StateText(StationSection m, out Color c)
        {
            float pct = m.Hp01 * 100f;
            Construction.Job job = station.Construction != null ? station.Construction.JobOf(m) : null;   // v066 공사
            if (job != null)
            {
                c = job.Kind == Construction.Kind.Build ? StationSection.HoloCol : UpCol;
                string halt = station.Construction.Halted ? " · 멈춤 (건설 모듈)" : Time.time < job.BoostUntil ? " · 절단기 가속" : "";
                return $"{(job.Kind == Construction.Kind.Build ? "건설" : job.Kind == Construction.Kind.Aux ? "장착" : "강화")} 중 {job.Frac * 100f:0}% · {station.Construction.Left(job):0}초{halt} · C 취소";
            }
            if (m.State == SectionState.Wrecked) { c = Threat; return $"잔해 · 기능 멈춤 · 수리 필요 {pct:0}%"; }
            if (!m.IsCore && m.ManualOff) { c = OffCol; return "꺼 둠"; }
            if (!m.IsCore && m.Type != ModuleType.AuxPower && !m.Powered) { c = ChunkCol; return "동력 부족으로 꺼짐"; }
            c = m.Hp01 > 0.95f ? Good : StationSection.DamageColor(m.Hp01);
            HangarModule hg = m.GetComponent<HangarModule>();
            if (hg != null) return $"{hg.StatusText} · 내구도 {pct:0}%";   // v054
            ArmoryModule am = m.GetComponent<ArmoryModule>();   // v064 대형 모듈
            if (am != null) return $"{am.StatusText} · 내구도 {pct:0}%";
            DomeShieldModule dm = m.GetComponent<DomeShieldModule>();
            if (dm != null) return $"{dm.StatusText} · 내구도 {pct:0}%";
            DroneBayModule db = m.GetComponent<DroneBayModule>();
            if (db != null) return $"{db.StatusText} · 내구도 {pct:0}%";
            if (ModuleDefs.IsManned(m.Type))   // v056 사람이 안 타면 수납 · v109 AI 사수 (피해 50%)
            {
                MannedTurret mt = m.GetComponent<MannedTurret>();
                bool on = mt != null && mt.Manned;
                return (on ? (mt.Deploy01 < 1f ? "전개 중" : "사수 탑승 · 사격") : mt != null && mt.Deploy01 < 1f ? "전개 중" : $"AI 사수 (피해 {Tuning.TurretAiMul * 100f:0}%) · 타면 100%") + $" · 내구도 {pct:0}%";
            }
            if (m.IsBuilder) { Construction cn = station.Construction; return $"작업 {cn.Active}/{cn.SlotsMax}칸 · 속도 ×{cn.Speed:0.0#} · 내구도 {pct:0}%{(cn.Active > 0 ? " · C 마지막 건설 취소" : "")}"; }   // v066 · v069
            return $"작동 중 · 내구도 {pct:0}%";
        }

        private static string StatText(ModuleType t, ModuleDef d, int lv)
        {
            int i = Mathf.Clamp(lv, 1, ModuleDefs.MaxLevel) - 1;
            switch (t)
            {
                case ModuleType.Core: return $"동시 작업 {d.Stat[i]:0}칸 · 속도 ×{d.Rate[i]:0.0#} · 확장 {(lv >= 5 ? "무제한" : $"{lv}칸")}{(lv >= 2 ? " · 특수 자리" : "")}{(lv >= 5 ? " · 환급 70%" : "")} · 동력 {d.Power[i]:0}";   // v066 건설 모듈
                case ModuleType.AuxPower: return $"동력 공급 +{d.Stat[i]:0} · 내구도 {d.Hp[i]:0}";   // v066
                case ModuleType.Tether: return $"He-3 +{d.Stat[i]:0}/초 · 동력 {d.Power[i]:0}";
                case ModuleType.Thruster: return $"궤도 유지 +{d.Stat[i]:0.00}%/초 · 동력 {d.Power[i]:0}";   // v042 0.35~1.05
                case ModuleType.RobotArm: return $"수리 {d.Stat[i]:0}/초 · 동력 {d.Power[i]:0}";
                case ModuleType.Command: return $"동력 공급 {d.Power[i]:0} · 내구도 {d.Hp[i]:0}";   // v054 · v066 코어 역할
                case ModuleType.Hangar: return $"기체 초당 피해 {d.Stat[i]:0} · 사거리 {d.Range[i]:0}m · 동력 {d.Power[i]:0}";
                case ModuleType.Armory: return $"20m 안 탄약·절단기 자동 보충 · 18m 안 포탑 연사 +{d.Rate[i] * 100f:0}%{(d.Stat[i] > 0f ? $" · 상점 -{d.Stat[i] * 100f:0}%" : "")}{(d.Range[i] > 0f ? $" · 생명선 +{d.Range[i]:0}m" : "")}{(i >= 2 ? " · 과부하 탄창" : "")} · 동력 {d.Power[i]:0}";   // v064 · v066
                case ModuleType.DomeShield: return $"실드 {d.Stat[i]:0} · 초당 회복 {d.Rate[i]:0} · 붕괴 뒤 {d.Range[i]:0}초 · 동력 {d.Power[i]:0}";
                case ModuleType.DroneBay: return $"드론 {DroneBayModule.DroneCount[i]}기 · 레이저 초당 {d.Stat[i]:0} · 수리 {d.Rate[i]:0}/초 · 반경 {d.Range[i]:0}m · 동력 {d.Power[i]:0}";
                case ModuleType.MannedMissile: return $"미사일 {MannedTurret.SalvoSize}발 × {d.Stat[i] * MannedTurret.MissileDmgMul:0} · 표적 {5 + i * 2}개까지 · 재장전 {d.Rate[i]:0.#}초 · 동력 {d.Power[i]:0}";   // v058
                case ModuleType.MannedGatling: return $"초당 {d.Rate[i]:0}발 × {d.Stat[i]:0.#} · 사거리 {d.Range[i]:0}m · 동력 {d.Power[i]:0}";
                case ModuleType.MannedRail: return $"관통 {d.Stat[i]:0} · {d.Rate[i]:0.#}초마다 · 사거리 {d.Range[i]:0}m · 동력 {d.Power[i]:0}";
            }
            return "";
        }

        // 테크 트리 노드 수치 한 줄
        private static string NodeStat(TechNode n)
        {
            switch (n.Gimmick)
            {
                case Gimmick.SlowField: return $"범위 {n.Range:0}m · 감속 {n.V1 * 100f:0}% · 동력 {n.Power:0}";
                case Gimmick.ShockField: return $"범위 {n.Range:0}m · 감속 {n.V1 * 100f:0}% · {(n.V3 > 0f ? n.V3 : 3f):0.#}초마다 {n.V2:0} · 동력 {n.Power:0}";
                case Gimmick.Shield: return $"범위 {n.Range:0}m · 받는 피해 -{n.V1 * 100f:0}% · 동력 {n.Power:0}";
                case Gimmick.Bubble: return $"범위 {n.Range:0}m · 받는 피해 -{n.V1 * 100f:0}% · {n.V2:0.#}초마다 1개 소거 · 동력 {n.Power:0}";
                case Gimmick.RateAura: return $"범위 {n.Range:0}m · 연사 +{n.V1 * 100f:0}% · 동력 {n.Power:0}";
            }
            return $"사거리 {n.Range:0}m · 초당 피해 {n.Dps:0} ({n.Rate:0.#}발 × {n.Damage:0.#}{(n.Gimmick == Gimmick.Pellets ? $" × {n.V1:0}" : "")}){(n.Targets > 1 ? $" · 표적 {n.Targets}개" : "")} · 동력 {n.Power:0}";
        }

        // ── 1인칭: 슈트 피격 (화면 테두리 분홍 + 맞은 쪽 표시) ──
        private void DrawSuitHit(float k)
        {
            float a = 1f - (Time.time - player.LastSuitHitTime) / 0.4f;
            if (a <= 0f) return;
            Frame(new Rect(0f, 0f, Screen.width, Screen.height), new Color(EnemyCol.r, EnemyCol.g, EnemyCol.b, 0.5f * a), Mathf.Max(4f, 12f * k));
            Vector3 vp = cam.WorldToViewportPoint(player.LastSuitHitFrom);
            Vector2 v = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
            if (vp.z < 0f) v = -v;
            if (v.sqrMagnitude < 1e-6f) return;
            v.Normalize();
            float s = 14f * k;
            Vector2 c = new Vector2(Screen.width * 0.5f + v.x * 90f * k, Screen.height * 0.5f - v.y * 90f * k);
            Fill(new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s), new Color(EnemyCol.r, EnemyCol.g, EnemyCol.b, a));
        }

        // ── 엘리트·보스: 위 가운데 체력 + 부위 줄, 경고 (v042 EN06 배틀크루저가 있으면 그쪽 먼저) ──
        private void DrawElite(float k)
        {
            Enemy g = null;
            foreach (Debris d in Debris.All) if (d is EnemyBattlecruiser bc && bc.Alive) { g = bc; break; }
            if (g == null) foreach (Debris d in Debris.All) if (d is Enemy eg && d is IBoss && eg.Alive) { g = eg; break; }   // v139 작전 지역 보스도
            eliteBottom = 0f;
            if (!(g is IBoss b)) return;
            float w = Mathf.Round(Screen.width * 0.36f), x = (Screen.width - w) * 0.5f, y = (54f + 58f * VisorInset) * k;   // v043 1인칭은 나침반 아래 · v133 스테이지 막대 아래
            float bh = Mathf.Max(6f, 12f * k);   // v144 8 → 12 · 방금 깎인 몫 하얗게
            var bcr = g as EnemyBattlecruiser;
            Text(new Rect(x, y - uL * 1.5f, w, uL * 1.4f), bcr != null ? $"{g.Def.Name}  {bcr.PhaseText}" : g.Def.Name, mid, EnemyCol, TextAnchor.MiddleCenter);   // v161 페이즈
            HpSeen gs0 = Event.current.type == EventType.Repaint ? SeeHp(g) : default;
            Fill(new Rect(x, y, w, bh), new Color(HpCol.r, HpCol.g, HpCol.b, 0.26f));   // v145 검은 바탕 없이
            Fill(new Rect(x, y, w * gs0.Lag, bh), Color.white);
            Fill(new Rect(x, y, w * g.Hp01, bh), HpCol);
            if (bcr != null) for (int i = 0; i < 2; i++) Fill(new Rect(Mathf.Round(x + w * (i == 0 ? EnemyBattlecruiser.Phase3At : EnemyBattlecruiser.Phase2At)) - P * 0.5f, y - 2f * P, P, bh + 4f * P), i + 1 < 4 - bcr.Phase ? Color.white : new Color(1f, 1f, 1f, 0.35f));   // 페이즈 경계
            // v043 부위 칸: 줄 나눔(PartRows, 배틀크루저 선체·엔진 3 / 무장 5 / 5). 칸이 좁으면 '파괴' 대신 이름만 흐리게
            int n = b.PartCount;
            int[] rows = b.PartRows;
            if (rows == null || rows.Length == 0) rows = new[] { n };
            float py = y + bh + 4f * k, ph = Mathf.Max(3f, 5f * k);
            int idx = 0;
            foreach (int cnt in rows)
            {
                int m = Mathf.Min(cnt, n - idx);
                if (m <= 0) break;
                float pw = (w - 4f * k * (m - 1)) / m;
                bool narrow = pw < uS * 6f;
                for (int j = 0; j < m; j++, idx++)
                {
                    float px = x + j * (pw + 4f * k), h01 = b.PartHp01(idx);
                    Fill(new Rect(px, py, pw, ph), new Color(WeakCol.r, WeakCol.g, WeakCol.b, 0.22f));
                    Fill(new Rect(px, py, pw * h01, ph), h01 > 0f ? WeakCol : OffCol);
                    string nm = h01 > 0f || narrow ? b.PartName(idx) : b.PartName(idx) + " 파괴";
                    Text(new Rect(px - 4f * k, py + ph, pw + 8f * k, uS * 1.4f), nm, small, h01 > 0f ? Dim : OffCol, TextAnchor.UpperCenter);
                }
                py += ph + uS * 1.6f;
            }
            py -= uS * 1.6f;
            string warn = b.Warning;
            if (g is EnemyGunship gs && gs.AimLeft >= 0f && gs.AimTarget != null) warn = $"레일건 조준 → {ModuleName(gs.AimTarget)} · {gs.AimLeft:0.0}초";
            if (!string.IsNullOrEmpty(warn) && Mathf.Repeat(Time.time, 0.4f) < 0.28f)
                Text(new Rect(0f, py + ph + uS * 1.6f, Screen.width, uL * 1.5f), warn, label, Threat, TextAnchor.MiddleCenter);
            eliteBottom = py + ph + uS * 1.6f + (string.IsNullOrEmpty(warn) ? 0f : uL * 1.5f);   // v056 알림 팝업은 그 아래
        }
        private float eliteBottom;

        private void Row(float x, float y, float lh, float labW, float barW, float barH, string name, float fill01, Color c, string value)
        {
            Text(new Rect(x, y, labW, lh), name, label, Dim, TextAnchor.MiddleLeft);
            float by = y + (lh - barH) * 0.5f;
            Fill(new Rect(x + labW, by, barW, barH), new Color(1f, 1f, 1f, 0.12f));
            Fill(new Rect(x + labW, by, barW * Mathf.Clamp01(fill01), barH), c);
            Text(new Rect(x + labW + barW + uL * 0.5f, y, uL * 7f, lh), value, label, c, TextAnchor.MiddleLeft);
        }

        // ── 왼쪽 아래 상태창 위 (v024): 1인칭은 접근·부숨만, 전술 뷰는 시간·모듈 처치·픽셀화까지 ──
        // ── v025 시험 창 (F1): 레이더 아래. 버튼으로 적·데브리 소환 (가까이 = 플레이어 앞 35m / 멀리 = 평소 출현 거리) ──
        private static readonly EnemyDef[] TestEnemies = { EnemyDefs.Drone, EnemyDefs.Drone, EnemyDefs.Boarder, EnemyDefs.Cryo, EnemyDefs.Carrier, EnemyDefs.Gunship, EnemyDefs.Battlecruiser, EnemyDefs.Fighter, EnemyDefs.Swarm };
        private static readonly string[] TestEnemyNames = { "EN01 드론", "EN01 ×3", "EN02 침투병", "EN03 제압정", "EN04 수송선", "EN05 포격함", "EN06 배틀크루저", "EN06-A ×3", "EN10 군집 ×14" };
        private static readonly string[] TestDebrisNames = { "작은 데브리", "큰 데브리", "트리톤 덩어리", "폭풍 ×8" };

        private Rect DrawTest(float k)
        {
            float u = uL, pad = u * 0.5f, bh = u * 1.5f, gap = 4 * k, lh = uS * 1.6f;
            float w = Mathf.Max(320 * k, u * 15f), cw = (w - pad * 2f - gap) * 0.5f;
            int rows = 5 + 2 + 6;   // v042 적 버튼 4줄 (EN06 · EN06-A) · v043 기타 3줄 (주인공 기체) · v108 + 밸런스 CSV 1줄
            float h = pad * 2f + lh * 4f + rows * (bh + gap);
            float top = (14f + 22f * VisorInset) * k + Mathf.Round(230 * k) + uS * 1.5f + 12 * k + uL * 1.3f * 3f;   // 레이더·버틴 시간 줄 아래
            Rect r = new Rect(16 * k, top, w, h);
            Fill(r, MenuBg);
            Frame(r, new Color(Accent.r, Accent.g, Accent.b, 0.6f), Mathf.Max(1f, 2f * k));
            float x = r.x + pad, y = r.y + pad;
            Text(new Rect(x, y, w, lh), "시험 창 (F1 닫기)", label, Accent, TextAnchor.MiddleLeft);
            Text(new Rect(x, y, w - pad * 2f, lh), pixel != null && pixel.On ? $"{pixel.Height}p · 배경 {pixel.BackdropName}" : "픽셀화 끔", small, Dim, TextAnchor.MiddleRight);   // v052 개발용 줄은 여기로
            y += lh;
            bool live = !Paused && station != null && !station.Dead && spawner != null;
            Vector3 at = NearSpot();

            Text(new Rect(x, y, w, lh), "적", small, Dim, TextAnchor.MiddleLeft);
            y += lh;
            for (int i = 0; i < TestEnemies.Length; i++)
            {
                Rect b = new Rect(x + (i % 2) * (cw + gap), y + (i / 2) * (bh + gap), cw, bh);
                if (Btn(b, TestEnemyNames[i], live, out _, TextAnchor.MiddleCenter))
                    Toast("시험: " + spawner.TestEnemy(TestEnemies[i], i == 1 || i == 7 ? 3 : 1, testNear, at) + (testNear ? " (가까이)" : ""));
            }
            y += 5 * (bh + gap);

            Text(new Rect(x, y, w, lh), "데브리", small, Dim, TextAnchor.MiddleLeft);
            y += lh;
            for (int i = 0; i < TestDebrisNames.Length; i++)
            {
                Rect b = new Rect(x + (i % 2) * (cw + gap), y + (i / 2) * (bh + gap), cw, bh);
                if (Btn(b, TestDebrisNames[i], live, out _, TextAnchor.MiddleCenter))
                    Toast("시험: " + spawner.TestDebris(i, testNear, at));
            }
            y += 2 * (bh + gap);

            Text(new Rect(x, y, w, lh), "기타", small, Dim, TextAnchor.MiddleLeft);
            y += lh;
            if (Btn(new Rect(x, y, cw, bh), testNear ? "출현: 가까이 35m" : "출현: 멀리", true, out _, TextAnchor.MiddleCenter, testNear)) testNear = !testNear;
            if (Btn(new Rect(x + cw + gap, y, cw, bh), "모두 지우기", live, out _, TextAnchor.MiddleCenter)) Toast($"시험: {spawner.TestClear()}개 지움");
            y += bh + gap;
            if (Btn(new Rect(x, y, cw, bh), "다음 이벤트 5초", live, out _, TextAnchor.MiddleCenter)) { spawner.TestNextEvent(); Toast("시험: 5초 뒤 " + spawner.EventLabel); }
            if (Btn(new Rect(x + cw + gap, y, cw, bh), "He-3 +500", live, out _, TextAnchor.MiddleCenter)) { station.AddHe3(500f); Toast("시험: He-3 +500"); }
            y += bh + gap;
            // v043 주인공 기체 HERO01: 만들기/지우기 · 결합 ↔ 분리
            bool hero = HeroShip.Test != null;
            if (Btn(new Rect(x, y, cw, bh), hero ? "주인공 기체 지우기" : "주인공 기체", !Paused, out _, TextAnchor.MiddleCenter, hero))
                Toast("시험: " + HeroShip.ToggleTest(at, !orbit.Boarded || player == null ? cam.transform.forward : at - station.transform.position));
            hero = HeroShip.Test != null;   // v047 방금 지웠으면 아래 줄에서 Test가 null (NRE)
            string dock = !hero ? "결합 ↔ 분리" : HeroShip.Test.State == HeroShip.Dock.Docked || HeroShip.Test.State == HeroShip.Dock.Docking ? "분리하기" : "결합하기";
            if (Btn(new Rect(x + cw + gap, y, cw, bh), dock, hero && !Paused, out _, TextAnchor.MiddleCenter)) Toast("시험: 주인공 기체 " + HeroShip.Test.ToggleDock());
            y += bh + gap;
            // v168 다른 사람 눈에 보이는 내 모습 (1.2초 전 · 옆에 섬)
            if (Btn(new Rect(x, y, cw * 2f + gap, bh), RemoteAvatar.EchoOn ? "동료 눈에 보이는 나 지우기" : "동료 눈에 보이는 나", live, out _, TextAnchor.MiddleCenter, RemoteAvatar.EchoOn)) { RemoteAvatar.ToggleEcho(station); Toast(RemoteAvatar.EchoOn ? "시험: 1.2초 전의 내가 옆에 보임" : "시험: 지움"); }
            y += bh + gap;
            // v198 멀티 인원에 맞춘 적의 양을 혼자 시험 (다음에 나오는 적부터)
            if (Btn(new Rect(x, y, cw * 2f + gap, bh), $"인원 흉내: {Crew.N}명 · 적 ×{Crew.Amount:0.#}", !Net.Online, out _, TextAnchor.MiddleCenter, Crew.Fake > 1)) { Crew.Fake = Crew.Fake % Net.MaxPlayers + 1; Toast($"시험: {Crew.N}명 몫의 적 (수 ×{Crew.More:0.0#} · 체력 ×{Crew.Hp:0.0#} · 보스 체력 ×{Crew.Boss:0.0#}) · 넓은 정거장은 작전을 다시 시작하면"); }
            y += bh + gap;
            // v108 밸런스 CSV (Resources/Data) 다시 읽기 · 새로 생기는 것부터 반영
            if (Btn(new Rect(x, y, cw * 2f + gap, bh), "밸런스 CSV 다시 읽기", true, out _, TextAnchor.MiddleCenter)) Toast("밸런스: " + BalanceData.Load());
            return r;
        }

        // 가까이 소환할 자리: 선외 활동·사수는 보는 방향 35m 앞, 탑승은 정거장 중심에서 카메라 쪽 (정거장 끝 + 35m)
        private Vector3 NearSpot()
        {
            if (player == null) return Vector3.zero;
            if (!orbit.Boarded) return cam.transform.position + cam.transform.forward * 35f;
            Vector3 c = station.transform.position, o = cam.transform.position - c;
            return c + (o.sqrMagnitude > 1e-4f ? o.normalized : Vector3.up) * (station.Extent + 35f);
        }

        // ── 보조 AI 자막 (한 글자씩) ──
        // ── Esc 일시정지 메뉴: 도움말 · 요격 모듈 트리 · 방어 모듈 트리 ──
        // v057 Esc 메뉴: 왼쪽 세로 목록 (계속하기 · 다시 시작 / 조작키 · 게임 방법 · 정보 분석 · 설정) + 오른쪽 내용
        //  정보 분석 = 가로 탭 (주요 모듈 · 요격 모듈 · 방어 모듈 · 적대 세력 도감)
        private int infoTab, codexSel;

        private void DrawPause(float k)
        {
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f));
            float w = Mathf.Min(Screen.width - 60 * k, 1500 * k), h = Mathf.Min(Screen.height - 40 * k, 900 * k);
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            Fill(r, MenuBg);
            float t = Mathf.Max(1f, 2f * k);
            Frame(r, new Color(Accent.r, Accent.g, Accent.b, 0.6f), t);
            float pad = 24 * k, u = uL;

            // 왼쪽 세로 목록
            float navW = Mathf.Round(Mathf.Max(u * 9f, 230f * k));
            Rect nav = new Rect(r.x, r.y, navW, r.height);
            Fill(nav, new Color(0f, 0f, 0f, 0.22f));
            Fill(new Rect(nav.xMax - t, nav.y, t, nav.height), new Color(Accent.r, Accent.g, Accent.b, 0.5f));
            float nx = nav.x + pad * 0.7f, nw = navW - pad * 1.4f, ny = nav.y + pad * 0.8f;
            Text(new Rect(nx, ny, nw, uB * 1.3f), "일시정지", head, Accent, TextAnchor.MiddleLeft);
            ny += uB * 1.3f;
            Text(new Rect(nx, ny, nw, uS * 1.4f), "Project_N " + BuildInfo.Version, small, Dim, TextAnchor.MiddleLeft);
            ny += uS * 1.4f + 18 * k;
            float bh = u * 2f, gap = 8 * k;
            if (Btn(new Rect(nx, ny, nw, bh), "계속하기 (Esc)", true, out _)) SetPaused(false);
            ny += bh + gap;
            if (Btn(new Rect(nx, ny, nw, bh), "다시 시작", !GameFlow.Leaving && !Net.Online, out _)) { DepositHaul(false); GameFlow.Leave(true); }   // v079 작전 포기 = 실패 몫만
            ny += bh + gap;
            // v079 무한 모드 중 회수 요청 (60초 버티면 채굴한 He-3 전부)
            bool canExtract = station != null && !station.Dead && spawner != null && spawner.Infinite && station.ExtractAt < 0f && !NetWorld.Guest;
            if (canExtract && Btn(new Rect(nx, ny, nw, bh), "회수 요청", true, out _)) { station.RequestExtraction(); SetPaused(false); }
            if (canExtract) ny += bh + gap;
            bool alive = station != null && !station.Dead;
            if (Btn(new Rect(nx, ny, nw, bh), alive && GameFlow.TestCraft == null ? NetWorld.Host ? "작전 끝내기 (모두 귀환)" : "모함으로 귀환 (포기)" : "모함으로 귀환", !GameFlow.Leaving, out _))   // v078 작전 포기 → v153 결과 화면을 보고 모함으로 (테스트 비행은 바로)
            {
                if (GameFlow.TestCraft != null || station == null) { DepositHaul(false); GameFlow.Leave(false); }
                else station.Abort();
            }
            ny += bh + gap + 10 * k;
            Fill(new Rect(nx, ny, nw, 1f), new Color(1f, 1f, 1f, 0.12f));
            ny += 12 * k;
            string[] tabs = { "조작키", "게임 방법", "정보 분석", "설정" };
            for (int i = 0; i < tabs.Length; i++)
            {
                if (Btn(new Rect(nx, ny, nw, bh), tabs[i], true, out _, TextAnchor.MiddleLeft, menuTab == i)) menuTab = i;
                ny += bh + gap;
            }

            // 오른쪽 내용
            Rect content = new Rect(nav.xMax + pad, r.y + pad, r.xMax - nav.xMax - pad * 2f, r.height - pad * 2f);
            Text(new Rect(content.x, content.y, content.width, uB * 1.2f), tabs[Mathf.Clamp(menuTab, 0, 3)], head, MenuText, TextAnchor.MiddleLeft);
            float cy = content.y + uB * 1.2f + 6f * k;
            Fill(new Rect(content.x, cy, content.width, t), Accent);
            cy += t + 14f * k;
            Rect body = new Rect(content.x, cy, content.width, content.yMax - cy);
            switch (menuTab)
            {
                case 0: DrawControlsPage(body, k); break;
                case 1: DrawHowToPage(body, k); break;
                case 2: DrawInfoPage(body, k); break;
                default: DrawSettings(body, k); break;   // v044
            }
        }

        // ── 조작키 (짧게) ──
        private void DrawControlsPage(Rect area, float k)
        {
            float colW = (area.width - 40 * k) * 0.5f;
            DrawHelpColumn(new Rect(area.x, area.y, colW, area.height), k, new[]
            {
                "#탑승 (사령부 운용)",
                "화살표 · 끌기|정거장 둘레로 카메라 · 휠 확대·축소",
                "좌클릭|모듈·확장 가능한 모듈·적 선택 (누르고 있으면 다친 모듈 원격 수리)",
                "G|OR-10N이 말한 곳으로 바로 가기 (모듈을 고르거나 강화 창을 엶)",
                "O|OR-10N에게 맡기기: 수리 ↔ 화력 (어느 화면에서나 · 수리 = 자동 수리 · 화력 = 요격 연사 +20%, 대형 포탑 AI 80%)",
                "Q W E A S D · Z X|오른쪽 아래 버튼 (건설·강화·전원·해체) · 사령부: E OR-10N 강화",
                "Tab|다음 모듈",
                "C|건설 중인 모듈(또는 건설 모듈)을 고르고 = 건설 취소 (He-3 전액)",
                "F|선외 활동 (에어록으로 나감)",
                "대형 포탑 고르고 W|사수석 탑승 · A · S = 보조 모듈 Q · E 자리 (Lv3) · Z 동력 · X 해체",
                "Esc|강화 창 닫기 → 선택 해제 → 메뉴",
                "#사수석 (대형 포탑)",
                "마우스 · 좌클릭|조준 · 사격 (개틀링은 과열 주의 · 아래로 30°, 개틀링 22°)",
                "미사일 포탑|원 안에 적을 넣으면 저절로 타겟팅 → 조준 완료 → 18발 (좌클릭 = 바로 발사)",
                "우클릭|개틀링 집중 사격 · 레일건 급속 3연사 (재사용 12초) · 미사일 무유도 로켓 연사",
                "휠|사수 카메라 거리 (끝까지 당기면 조종석 시점)",
                "보조 모듈 VLS·마이크로|키를 누르고 있으면 ( ) 안 적 타겟팅 → 떼면 발사",
                "Q · E|보조 모듈 (Lv3, 주무기와 동시에)",
                "F|내리기 (선외 활동에서 탔으면 포탑 옆 · 콘솔에서 탔으면 콘솔)",
            });
            DrawHelpColumn(new Rect(area.x + colW + 40 * k, area.y, colW, area.height), k, new[]
            {
                "#선외 활동 (전투)",
                "WASD · Space · Ctrl|이동 · 위 · 아래",
                "마우스 · 좌클릭|시점 · 사격",
                "1 · 2 · R|무기 두 정 바꿔 들기 · 재장전 (다른 무기 = 무기고 · 모함 화기)",
                "우클릭|조준 (산탄 줄 = 가로/세로 · 살보 = 잠금 · 브레이커 = 조준점 유도)",
                "I|들고 있는 무기 살펴보기 (1인칭 · 쏘거나 조준하면 바로 끊김)",
                "3 · 4 · 5|소모품: 나노 수리 키트 · 관통 탄창 · 비상 실드 셀 (무기고에서 삼)",
                "F (정비형 슈트)|겨눈 빈 자리·모듈 원격 건설·강화 (하늘색 테두리 · 숫자 키)",
                "Q|다음 락온 표적",
                "H → 1 · 2|모함 지원: 궤도 포격 · 보급 투하 (탑승·사수석·조종 중에도)",
                "F|탑승·상호작용: 겨눈 사령부·대형 포탑에 타기 · 무기고 = 상점 (Tab 탭)",
                "B|생명선 회수 (에어록으로 끌려가 탑승)",
                "V|1인칭 ↔ 3인칭",
                "#시험·화면",
                "F1|시험 창 (적·데브리 소환)",
                "F2 · F3 · F4|He-3 +500 · 다음 이벤트 5초 뒤 · 적 차례로 출현",
                "F7|은하수 진하기 (보통 · 은은하게 · 희미하게 · 끄기)",
                "F8|무한 모드 바로 시작 (로슈 한계 연출부터)",
                "F9|출격 연출 다시 보기 (Shift = 다른 방식)",
                "P · [ ] · N|픽셀화 · 해상도 · 배경 해상도",
            });
        }

        // ── 게임 방법 ──
        private void DrawHowToPage(Rect area, float k)
        {
            float colW = (area.width - 40 * k) * 0.5f;
            DrawHelpColumn(new Rect(area.x, area.y, colW, area.height), k, new[]
            {
                "#목표",
                "버티기|궤도 정거장을 지킴. 궤도 유지가 0%가 되거나 사령부가 부서지면 끝",
                "작전 지역|트리톤 = 전선 방어 · 이오 = 5분 안에 포대 파괴 · 토성 고리 = 파편 폭풍 · 미란다 = 사방 매복 · 카론 = 모함 지키기",
                "#운영",
                "He-3|궤도 테더가 채취. 건설·강화에 씀 (해체하면 절반 돌려받음)",
                "동력|사령부가 만듦 (+ 보조 발전 모듈). 한도를 넘는 건설·강화는 할 수 없음 · 드론이 붙어 모자라지면 우선순위 낮은 모듈부터 꺼짐",
                "건설|건설 모듈의 기계팔이 시간을 들여 짓고 강화함. 레벨 = 확장 범위·동시 작업·속도 · 짓는 모듈을 절단기로 쏘면 2배",
                "궤도 하중|모듈이 늘면 무거워짐. 한도 = 추진기 힘 · 한도를 넘는 건설은 할 수 없음 · 추진기가 다치면 한도가 줄어 추락함",
                "미리보기|명령에 마우스를 올리면 오른쪽 위 동력·궤도 막대에 바뀔 몫이 밝게 보이고, 아래 가운데에 지금 → 다음 수치",
                "위기 띠|화면 위 가운데 = 지금 가장 큰 위기 하나 + 할 일 (사령부 · 궤도 · 적 발진 · 동력 · 드론 순)",
                "확장|사령부 사방과 위·아래로 모듈을 붙임 · 윗면엔 대형 포탑 1기",
                "강화|요격·방어 모듈은 갈래를 골라 올림 (되돌릴 수 없음) · 그 밖은 레벨",
                "사령부|사령부 강화 = 슈트·OR-10N 강화 단계 해금 (사령부를 고르고 W · E)",
            });
            DrawHelpColumn(new Rect(area.x + colW + 40 * k, area.y, colW, area.height), k, new[]
            {
                "#전투",
                "선외 활동|에어록 밖에서 직접 싸움. 적의 약점·함선 부위는 직접 쏴야 부서짐",
                "유효 사거리|무장마다 다름. 넘어도 맞지만 피해가 절반 (조준점 아래 '피해 절반') · 절단기·방전기만 두 배 거리까지",
                "대형 포탑|안 타면 AI 사수가 피해 50%로 쏨. 선외 활동 중 겨누고 F(또는 콘솔)로 타면 100% · 보조 모듈 · 우클릭 기믹",
                "지휘 링크 (T)|선외 활동·사수석·조종 중 T = 전술 뷰. 몸은 그 자리, 포탑·기체는 AI. 다시 T = 돌아감",
                $"전술 감속|전술 뷰(탑승 콘솔·지휘 링크) 동안 시간 {Tuning.TacticalSlow * 100f:0}% (싱글)",
                "모함 지원 (H)|궤도 포격 = 고른·겨눈 적(없으면 가장 모인 곳)에 함포 5발 · 보급 투하 = He-3 · 모듈 수리 · 탄약 · 소모품 · 재사용은 따로 · 모함 탭에서 강화",
                "슈트|적 탄에 깎임. 0이면 생명선 강제 회수 → 잠깐 선외 활동 불가",
                "#OR-10N 교신",
                "왼쪽 창|지금 할 일 하나를 말함 (초록 제안 · 노랑 주의 · 빨강 위기) · G = 그곳으로 바로 · 정거장에서도 그 모듈에 표시",
                "적 모함|한쪽 하늘 500m에 정박 (무적) · 모든 적이 여기서 발진 · 주황 줄(예고·발진 때) = 들어오는 길 · 3분에 옆 방향으로 옮김",
                "다가오는 습격|15초 전: 위 가운데에 방향·남은 초 · 들어오는 길에 주황 줄 · 모함 유도등이 깜빡 (6초 전) · 데브리는 사방에서 (가끔 몇 개씩 몰려옴)",
                "스테이지|6분에 적 모함이 다가와 보스전 (그때 무적이 풀림) → 잡으면 클리어 → 무한 모드 계속 / 작전 종료",
                "#화면 보기",
                "색|모듈 상아→주황→빨강 = 다침 · 어두움 = 꺼짐 · 빨강 괄호 = 적 (몸 테두리도 붉게) · 노랑 X = 적 탄 · 회색 = 데브리 · 주황 = 트리톤 덩어리",
            });
        }

        // ── 정보 분석: 가로 탭 ──
        private void DrawInfoPage(Rect area, float k)
        {
            string[] tabs = { "주요 모듈", "요격 모듈", "방어 모듈", "적대 세력" };
            float tw = Mathf.Max(uL * 7f, 170 * k), th = uL * 1.8f;
            for (int i = 0; i < tabs.Length; i++)
                if (Btn(new Rect(area.x + i * (tw + 8 * k), area.y, tw, th), tabs[i], true, out _, TextAnchor.MiddleCenter, infoTab == i)) infoTab = i;
            Rect body = new Rect(area.x, area.y + th + 14f * k, area.width, area.height - th - 14f * k);
            switch (infoTab)
            {
                case 0: DrawMainModules(body, k); break;
                case 1: DrawTree(body, ModuleType.Interceptor, k); break;
                case 2: DrawTree(body, ModuleType.Defense, k); break;
                default: DrawEnemyCodex(body, k); break;
            }
        }

        private static readonly ModuleType[] MainTypes =
        {
            ModuleType.Command, ModuleType.Core, ModuleType.Tether, ModuleType.Thruster, ModuleType.RobotArm, ModuleType.AuxPower, ModuleType.Hangar,
            ModuleType.MannedMissile, ModuleType.MannedGatling, ModuleType.MannedRail,
            ModuleType.Armory, ModuleType.DomeShield, ModuleType.DroneBay,   // v064
        };

        // 주요 모듈: 3×3 카드 (그림 · 이름 · 설명 · Lv1 수치)
        private void DrawMainModules(Rect area, float k)
        {
            int cols = 3, rows = (MainTypes.Length + cols - 1) / cols;   // v064 대형 모듈 3종 → 4줄
            float gap = 12f * k;
            float cw = (area.width - gap * (cols - 1)) / cols, ch = Mathf.Min((area.height - gap * (rows - 1)) / rows, 190f * k);
            for (int i = 0; i < MainTypes.Length; i++)
            {
                ModuleType ty = MainTypes[i];
                ModuleDef d = ModuleDefs.Get(ty);
                Rect c = new Rect(area.x + (i % cols) * (cw + gap), area.y + (i / cols) * (ch + gap), cw, ch);
                Fill(c, BtnBg);
                Frame(c, new Color(Accent.r, Accent.g, Accent.b, 0.3f), 1f);
                float ip = 8f * k, side = Mathf.Round(Mathf.Min(ch - ip * 2f, 84f * k));
                Rect ir = new Rect(c.x + ip, c.y + ip, side, side);
                Fill(ir, new Color(0f, 0f, 0f, 0.25f));
                Texture tex = TechIcons.ForModule(ty);   // v058 사령부·코어·테더·추진기·격납고도 (지금 정거장에 있는 걸 찍음)
                if (tex != null) PixelRender.DrawImage(ir, tex);   // v089 PS1 색감
                else
                {
                    float px = Mathf.Max(2f, Mathf.Round(3f * k));
                    Icon(ty == ModuleType.Hangar ? 3 : ty == ModuleType.Tether ? 5 : ty == ModuleType.Thruster ? 3 : ty == ModuleType.Core ? 1 : 9, Mathf.Round(ir.center.x - px * 3.5f), Mathf.Round(ir.center.y - px * 3.5f), px, Accent);
                }
                float tx = ir.xMax + 10f * k, tw2 = c.xMax - tx - ip;
                Text(new Rect(tx, c.y + ip, tw2, uL * 1.4f), d.Name, title, MenuText, TextAnchor.MiddleLeft);
                float dh = c.yMax - ip - (c.y + ip + uL * 1.5f) - uS * 1.5f;
                Text(new Rect(tx, c.y + ip + uL * 1.5f, tw2, dh), d.Desc, wrap.CalcHeight(new GUIContent(d.Desc), tw2) > dh ? fineWrap : wrap, DimText, TextAnchor.UpperLeft);
                FitLeft(new Rect(c.x + ip, c.yMax - ip - uS * 1.4f, c.width - ip * 2f, uS * 1.4f), StatText(ty, d, 1), small, Accent);
            }
        }

        // 적대 세력 도감: 왼쪽 목록 · 오른쪽 자세히
        private void DrawEnemyCodex(Rect area, float k)
        {
            float lw = Mathf.Round(area.width * 0.3f), rh = uL * 2.2f, gap = 6f * k;
            for (int i = 0; i < Codex.Enemies.Length; i++)
            {
                Codex.Entry en = Codex.Enemies[i];
                EnemyDef ed = Codex.Def(en.Code);
                string nm = ed != null ? $"{en.Code}  {ed.Name}" : en.Code;
                if (Btn(new Rect(area.x, area.y + i * (rh + gap), lw, rh), nm, true, out _, TextAnchor.MiddleLeft, codexSel == i)) codexSel = i;
            }
            codexSel = Mathf.Clamp(codexSel, 0, Codex.Enemies.Length - 1);
            Codex.Entry e = Codex.Enemies[codexSel];
            EnemyDef def = Codex.Def(e.Code);
            Rect d = new Rect(area.x + lw + 24f * k, area.y, area.width - lw - 24f * k, area.height);
            Fill(d, BtnBg);
            Frame(d, new Color(EnemyCol.r, EnemyCol.g, EnemyCol.b, 0.4f), 1f);
            float x = d.x + 18f * k, w = d.width - 36f * k, y = d.y + 14f * k;
            Text(new Rect(x, y, w, uB * 1.3f), def != null ? def.Name : e.Code, head, EnemyCol, TextAnchor.MiddleLeft);
            Text(new Rect(x, y, w, uB * 1.3f), $"{e.Code} · {e.Kind}", label, DimText, TextAnchor.MiddleRight);
            y += uB * 1.3f + 8f * k;
            Fill(new Rect(x, y, w, 1f), new Color(1f, 1f, 1f, 0.12f));
            y += 10f * k;
            // v058 모델 그림 (오른쪽 위, 수치 옆)
            float img = Mathf.Round(Mathf.Min(170f * k, w * 0.36f));
            Rect ir = new Rect(x + w - img, y, img, img);
            Fill(ir, new Color(0f, 0f, 0f, 0.28f));
            Frame(ir, new Color(EnemyCol.r, EnemyCol.g, EnemyCol.b, 0.25f), 1f);
            Texture et = TechIcons.ForEnemy(e.Code);
            if (et != null) PixelRender.DrawImage(ir, et);
            else Text(ir, "모델 없음\n(나타나면 찍힘)", small, DimText, TextAnchor.MiddleCenter);
            float y0 = y;
            if (def != null)
            {
                string[,] rows =
                {
                    { "내구도", $"{def.Hp:0} (시간이 지날수록 늘어남)" },
                    { "속도", $"{def.Speed:0.#} m/s" },
                    { "약점", string.IsNullOrEmpty(def.WeakName) ? "없음" : $"{def.WeakName}" + (def.WeakMul > 1f ? $" ×{def.WeakMul:0.#}" : "") },
                    { "정면 장갑", def.FrontReduce > 0f ? $"피해 -{def.FrontReduce * 100f:0}%" : "없음" },
                    { "처치 보상", def.Reward > 0f ? $"He-3 +{def.Reward:0}" : "없음" },
                    { "등급", def.Elite ? "정예" : def.Light ? "경장갑" : "일반" },
                };
                float kw = uL * 6f;
                for (int i = 0; i < rows.GetLength(0); i++)
                {
                    Text(new Rect(x, y, kw, uL * 1.5f), rows[i, 0], label, DimText, TextAnchor.MiddleLeft);
                    Text(new Rect(x + kw, y, w - kw - img - 12f * k, uL * 1.5f), rows[i, 1], label, MenuText, TextAnchor.MiddleLeft);
                    y += uL * 1.5f;
                }
                y += 10f * k;
            }
            y = Mathf.Max(y, y0 + img + 10f * k);
            Text(new Rect(x, y, w, uL * 1.5f), "행동", label, Accent, TextAnchor.MiddleLeft);
            y += uL * 1.5f;
            float h1 = wrap.CalcHeight(new GUIContent(e.Desc), w);
            Text(new Rect(x, y, w, h1), e.Desc, wrap, MenuText, TextAnchor.UpperLeft);
            y += h1 + 12f * k;
            Text(new Rect(x, y, w, uL * 1.5f), "공략", label, Accent, TextAnchor.MiddleLeft);
            y += uL * 1.5f;
            float h2 = wrap.CalcHeight(new GUIContent(e.Tip), w);
            Text(new Rect(x, y, w, h2), e.Tip, wrap, MenuText, TextAnchor.UpperLeft);
        }

        // "#제목" 또는 "키|설명" 줄들
        private void DrawHelpColumn(Rect area, float k, string[] lines)
        {
            float y = area.y, keyW = area.width * 0.28f;
            foreach (string line in lines)   // v142 긴 키 이름이 설명과 겹치지 않게
                if (line[0] != '#') keyW = Mathf.Min(area.width * 0.42f, Mathf.Max(keyW, TextW(small, line.Substring(0, line.IndexOf('|'))) + 14f * k));
            foreach (string line in lines)
            {
                if (line.StartsWith("#"))
                {
                    if (y > area.y) y += 8 * k;
                    Text(new Rect(area.x, y, area.width, uL * 1.5f), line.Substring(1), label, Accent, TextAnchor.MiddleLeft);
                    y += uL * 1.5f;
                    continue;
                }
                int bar = line.IndexOf('|');
                string key = line.Substring(0, bar), desc = line.Substring(bar + 1);
                float dh = Mathf.Max(uS * 1.5f, wrap.CalcHeight(new GUIContent(desc), area.width - keyW));
                FitLeft(new Rect(area.x, y, keyW - 6f * k, uS * 1.5f), key, small, Accent);
                Text(new Rect(area.x + keyW, y, area.width - keyW, dh), desc, wrap, MenuText, TextAnchor.UpperLeft);
                y += dh + 4 * k;
            }
        }

        // ── 테크 트리 (Project_D처럼 왼쪽 → 오른쪽 단계, 상자 + 꺾인 연결선) ──
        //  상자엔 이름·비용만, 마우스를 올리면 아래 칸에 설명·수치·Project_D 원본. 갈래마다 테두리 색, 정거장에 지은 단계는 굵게
        private static Color BranchColor(string b)
        {
            switch (b)
            {
                case "속사": return new Color(1f, 0.86f, 0.5f);
                case "입자": return new Color(0.5f, 0.88f, 1f);
                case "제압": return new Color(1f, 0.62f, 0.35f);
                case "가속": return new Color(0.92f, 0.9f, 0.86f);
                case "유도탄": return new Color(1f, 0.5f, 0.45f);
            }
            return Accent;
        }

        private void DrawTree(Rect area, ModuleType type, float k)
        {
            string head = type == ModuleType.Interceptor
                ? "요격 기관포에서 다섯 줄기로: 속사(가까운 작은 것) · 입자(관통) · 제압(무리) · 가속(큰 덩어리) · 유도탄(아주 멀리). 모두 5단계 · 고른 줄기는 되돌릴 수 없음"
                : "데브리·적 투사체만 막음 (적대 세력은 공격하지 않음). 능동 요격 / 감속장(Project_D 디버프) / 방어막(Project_D 지원) 세 갈래";
            Text(new Rect(area.x, area.y, area.width, uS * 1.5f), head, small, Dim, TextAnchor.UpperLeft);
            float top = uS * 2.1f, infoH = uS * 1.5f * 3f + uL * 1.5f;
            Rect info = new Rect(area.x, area.yMax - infoH, area.width, infoH);
            area = new Rect(area.x, area.y + top, area.width, area.height - top - infoH - 10 * k);

            TechNode root = TechTree.Root(type);
            if (root == null) return;
            var rowOf = new Dictionary<string, float>();
            int leaves = 0, tiers = 1;
            PlaceRow(root, rowOf, ref leaves);
            foreach (TechNode n in TechTree.All) if (n.Type == type) tiers = Mathf.Max(tiers, n.Tier);
            var count = new Dictionary<string, int>();
            foreach (StationSection m in station.Sections)
                if (m != null && m.Node != null) count[m.Node.Code] = (count.TryGetValue(m.Node.Code, out int c0) ? c0 : 0) + 1;

            float colW = area.width / Mathf.Max(3, tiers), rowH = area.height / Mathf.Max(1, leaves);
            float bw = colW * 0.84f, t = Mathf.Max(1f, 2f * k);
            float bh = Mathf.Min(rowH * 0.82f, uL * 1.9f);
            Color wire = new Color(Accent.r, Accent.g, Accent.b, 0.45f);
            Vector2 mg = Event.current.mousePosition;
            string hovered = null;

            foreach (TechNode n in TechTree.All)
            {
                if (n.Type != type || n.Parent == null) continue;
                TechNode p = TechTree.Get(n.Parent);
                float px = area.x + (p.Tier - 1) * colW + bw, py = area.y + (rowOf[p.Code] + 0.5f) * rowH;
                float qx = area.x + (n.Tier - 1) * colW, qy = area.y + (rowOf[n.Code] + 0.5f) * rowH;
                float mx = (px + qx) * 0.5f;
                Fill(new Rect(px, py - t * 0.5f, mx - px, t), wire);
                Fill(new Rect(mx - t * 0.5f, Mathf.Min(py, qy) - t * 0.5f, t, Mathf.Abs(qy - py) + t), wire);
                Fill(new Rect(mx, qy - t * 0.5f, qx - mx, t), wire);
            }

            foreach (TechNode n in TechTree.All)
            {
                if (n.Type != type) continue;
                Rect b = new Rect(area.x + (n.Tier - 1) * colW, area.y + (rowOf[n.Code] + 0.5f) * rowH - bh * 0.5f, bw, bh);
                count.TryGetValue(n.Code, out int built);
                if (b.Contains(mg)) hovered = n.Code;
                Color bc = type == ModuleType.Interceptor ? BranchColor(n.Branch) : Accent;
                bool hov = b.Contains(mg);
                Fill(b, BtnBg);
                Frame(b, hov ? bc : built > 0 ? bc : new Color(bc.r, bc.g, bc.b, 0.45f), built > 0 || hov ? t * 1.5f : t);
                if (hov) Fill(new Rect(b.x, b.yMax - t * 2f, b.width, t * 2f), bc);   // 마우스: 아래 막대 (바탕·글자는 그대로)
                float ix = b.x + 8 * k, iw = b.width - 16 * k;
                Texture icon = TechIcons.Get(n.Code);
                if (icon != null)
                {
                    float isz = bh - 4f;
                    PixelRender.DrawImage(new Rect(b.x + 3f, b.y + 2f, isz, isz), icon);
                    ix = b.x + isz + 8 * k;
                    iw = b.xMax - 8 * k - ix;
                }
                Text(new Rect(ix, b.y, iw, bh), n.Name, label, hov ? bc : MenuText, TextAnchor.MiddleLeft, false);
                string right = (built > 0 ? $"×{built}  " : "") + n.Cost;
                Text(new Rect(ix, b.y, iw, bh), right, small, bc, TextAnchor.MiddleRight, false);
            }

            // 아래 칸: 마우스를 올린 단계 설명
            Fill(info, new Color(0f, 0f, 0f, 0.25f));
            TechNode h = hovered != null ? TechTree.Get(hovered) : null;
            float ly = info.y + 4 * k, lx = info.x + 10 * k, lw = info.width - 20 * k;
            if (h == null)
            {
                Text(new Rect(lx, ly, lw, uL * 1.5f), "상자에 마우스를 올리면 설명 · 숫자는 He-3 비용 (1단계는 건설, 나머지는 올리는 비용) · 굵은 테두리 = 정거장에 있음", small, Dim, TextAnchor.MiddleLeft);
                return;
            }
            string src = h.From == "(새로)" || string.IsNullOrEmpty(h.From) ? "새 갈래" : "Project_D: " + h.From + (string.IsNullOrEmpty(h.Code) || h.Code.Length < 4 || !h.Code.StartsWith("TR") ? "" : " (" + h.Code + ")");
            Texture big = TechIcons.Get(h.Code);   // 설명 칸 왼쪽: 크게 (아이콘 2배)
            if (big != null)
            {
                float bs = Mathf.Min(info.height - 8 * k, TechIcons.Size * 2f * Mathf.Max(1f, Mathf.Round(k)));
                Fill(new Rect(info.x + 4 * k, info.y + 4 * k, bs, bs), new Color(0f, 0f, 0f, 0.3f));
                PixelRender.DrawImage(new Rect(info.x + 4 * k, info.y + 4 * k, bs, bs), big);
                lx = info.x + bs + 14 * k;
                lw = info.xMax - 10 * k - lx;
            }
            Text(new Rect(lx, ly, lw, uL * 1.5f), $"{h.Name}   <size={uS}>{h.Tier}단계 · He-3 {h.Cost} · {src}</size>", title, MenuText, TextAnchor.MiddleLeft);
            ly += uL * 1.5f;
            Text(new Rect(lx, ly, lw, uS * 1.5f), h.Desc, small, Accent, TextAnchor.MiddleLeft);
            ly += uS * 1.5f;
            Text(new Rect(lx, ly, lw, uS * 1.5f), NodeStat(h) + $" · 내구도 {h.Hp:0}", small, MenuText, TextAnchor.MiddleLeft);
        }

        // 잎 노드에 차례로 줄 번호, 부모는 자식들의 가운데
        private static float PlaceRow(TechNode n, Dictionary<string, float> rowOf, ref int leaves)
        {
            List<TechNode> kids = TechTree.Children(n);
            float row;
            if (kids.Count == 0) row = leaves++;
            else
            {
                float sum = 0f;
                foreach (TechNode c in kids) sum += PlaceRow(c, rowOf, ref leaves);
                row = sum / kids.Count;
            }
            rowOf[n.Code] = row;
            return row;
        }

        // ── 그리기 도구 ──
        private void EnsureStyles()
        {
            if (label != null) return;
            label = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = false, clipping = TextClipping.Overflow, font = UIFont.Regular };
            small = new GUIStyle(label);
            tiny = new GUIStyle(label);
            center = new GUIStyle(label);
            wrap = new GUIStyle(label) { wordWrap = true };
            title = new GUIStyle(label) { font = UIFont.Bold, fontStyle = FontStyle.Normal };   // 굵게는 Bold 글꼴로
            big = new GUIStyle(title);
        }

        // 버튼: 짙은 남색 바탕 + 상아 테두리 · 마우스를 올리거나 고르면 왼쪽에 주황 막대
        private Rect hoverBtn, lastHoverBtn;

        // v052 지난 그리기에서 마우스를 올린 버튼이 바뀌었으면 소리 (그리기 시작에 부름)
        private void HoverSound()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (hoverBtn != lastHoverBtn && hoverBtn.width > 0f) Sfx.Play("ui.hover");
            lastHoverBtn = hoverBtn;
            hoverBtn = Rect.zero;
        }

        private bool Btn(Rect r, string text, bool enabled, out bool hover, TextAnchor anchor = TextAnchor.MiddleLeft, bool on = false)
        {
            // v021 강조: 바탕을 밝히거나 글자에 그림자를 겹치지 않고, 테두리·왼쪽 막대·글자색으로만 (도트 글씨가 겹쳐 보이지 않게)
            hover = enabled && r.Contains(Event.current.mousePosition);
            float lw = Mathf.Max(1f, Mathf.Round(Screen.height / 540f));
            Fill(r, on ? OnBg : BtnBg);
            Frame(r, new Color(Accent.r, Accent.g, Accent.b, on || hover ? 0.95f : 0.35f), lw);
            if (on || hover) Fill(new Rect(r.x, r.y, lw * 3f, r.height), Act);
            Color tc = !enabled ? new Color(MenuText.r, MenuText.g, MenuText.b, 0.35f) : on || hover ? Accent : MenuText;
            float p = uL * 0.45f;
            Text(new Rect(r.x + p, r.y, r.width - p * 2f, r.height), text, label, tc, anchor, false);
            if (hover && Event.current.type == EventType.Repaint) hoverBtn = r;   // v052 마우스를 올린 버튼이 바뀌면 소리
            bool hit = enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
            if (hit) Sfx.Play("ui.click");
            return hit;
        }

        // 월드 상자를 화면 사각형으로 (카메라 뒤에 걸치면 false)
        // v060 모듈 선택 테두리: 상자 콜라이더는 돌아간 상자의 꼭짓점 8개를 찍어 (대각으로 놓인 격납고의 세상 축 상자가 너무 커서)
        private bool SlotRect(ModuleSlot s, out Rect r)
        {
            r = default;
            Collider[] cs = s.Module != null ? s.Module.Targets : null;
            if (cs == null || cs.Length == 0) return ScreenRect(s.WorldBounds, out r);
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            bool any = false;
            foreach (Collider c in cs)
            {
                if (c == null || !c.enabled) continue;
                if (c is BoxCollider bc)
                {
                    Vector3 h = bc.size * 0.5f;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 p = bc.transform.TransformPoint(bc.center + new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z));
                        Vector3 vp = cam.WorldToViewportPoint(p);
                        if (vp.z <= 0f) return false;
                        float sx = vp.x * Screen.width, sy = (1f - vp.y) * Screen.height;
                        x0 = Mathf.Min(x0, sx); x1 = Mathf.Max(x1, sx); y0 = Mathf.Min(y0, sy); y1 = Mathf.Max(y1, sy);
                    }
                    any = true;
                }
                else if (ScreenRect(c.bounds, out Rect cr))
                {
                    x0 = Mathf.Min(x0, cr.xMin); x1 = Mathf.Max(x1, cr.xMax); y0 = Mathf.Min(y0, cr.yMin); y1 = Mathf.Max(y1, cr.yMax);
                    any = true;
                }
            }
            if (!any) return ScreenRect(s.WorldBounds, out r);
            r = Rect.MinMaxRect(x0, y0, x1, y1);
            return true;
        }

        private bool ScreenRect(Bounds b, out Rect r)
        {
            r = default;
            Vector3 mn = b.min, mx = b.max;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = new Vector3((i & 1) == 0 ? mn.x : mx.x, (i & 2) == 0 ? mn.y : mx.y, (i & 4) == 0 ? mn.z : mx.z);
                Vector3 vp = cam.WorldToViewportPoint(p);
                if (vp.z <= 0f) return false;
                float sx = vp.x * Screen.width, sy = (1f - vp.y) * Screen.height;
                x0 = Mathf.Min(x0, sx); x1 = Mathf.Max(x1, sx);
                y0 = Mathf.Min(y0, sy); y1 = Mathf.Max(y1, sy);
            }
            r = Rect.MinMaxRect(x0, y0, x1, y1);
            return true;
        }

        private static string Clock(float s) => $"{Mathf.FloorToInt(s / 60f):0}:{Mathf.FloorToInt(s % 60f):00}";

        private static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        // 둥근 판 (레이더)
        private static void Disc(Rect r, Color c)
        {
            if (disc == null)
            {
                const int N = 128;
                disc = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[N * N];
                float h = (N - 1) * 0.5f, rr = N * 0.5f;
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = x - h, dy = y - h;
                        px[y * N + x] = dx * dx + dy * dy <= rr * rr ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                    }
                disc.SetPixels32(px);
                disc.Apply(false, true);
            }
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, disc);
            GUI.color = old;
        }

        private static void Frame(Rect r, Color c, float t)
        {
            Fill(new Rect(r.x, r.y, r.width, t), c);
            Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
            Fill(new Rect(r.x, r.y, t, r.height), c);
            Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        // 꼭짓점만 남긴 괄호 (┌ ┐ └ ┘)
        private static void Corners(Rect r, Color c, float t, float len)
        {
            len = Mathf.Min(len, r.width * 0.5f, r.height * 0.5f);
            Fill(new Rect(r.x, r.y, len, t), c); Fill(new Rect(r.x, r.y, t, len), c);
            Fill(new Rect(r.xMax - len, r.y, len, t), c); Fill(new Rect(r.xMax - t, r.y, t, len), c);
            Fill(new Rect(r.x, r.yMax - t, len, t), c); Fill(new Rect(r.x, r.yMax - len, t, len), c);
            Fill(new Rect(r.xMax - len, r.yMax - t, len, t), c); Fill(new Rect(r.xMax - t, r.yMax - len, t, len), c);
        }

        private static void Text(Rect r, string s, GUIStyle st, Color c, TextAnchor anchor, bool shadow = true)
        {
            st.alignment = anchor;
            if (shadow)
            {
                // 그림자는 글씨 크기에 맞춰 (12px 글씨에 2px 그림자면 글자가 겹쳐 보임)
                float o = Mathf.Max(1f, Mathf.Round(st.fontSize / 12f));
                st.normal.textColor = new Color(0f, 0f, 0f, c.a * 0.6f);
                GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), s, st);
            }
            st.normal.textColor = c;
            GUI.Label(r, s, st);
        }
    }
}
